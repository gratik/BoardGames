using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// An online room as saved between server restarts: the game and its settings, the moves so far,
/// and who sits where. Players are kept only as <see cref="RoomSnapshot.ClientKey"/> hashes of the id
/// their browser holds, so a copy of the store can't be used to take anyone's seat.
/// </summary>
public sealed record RoomSnapshot
{
    public const int CurrentVersion = 2; // 2: a seat list for games of up to six, with computers

    public int Version { get; init; } = CurrentVersion;
    public required string Code { get; init; }
    public required string Game { get; init; }
    public int Size { get; init; }
    public int WinLength { get; init; }
    public int Depth { get; init; } = 1;
    public int Players { get; init; } = 2;
    public int Variant { get; init; }
    public string? Clock { get; init; }
    public int[] Moves { get; init; } = [];
    public string? XKey { get; init; }
    public string? OKey { get; init; }
    public string XName { get; init; } = "Host";
    public string OName { get; init; } = "Guest";

    /// <summary>How well computers in the room play.</summary>
    public string? Difficulty { get; init; }
    public string? PinHash { get; init; }

    /// <summary>Every seat (version 2 on); older saves have only <see cref="XKey"/> and <see cref="OKey"/>.</summary>
    public List<SeatSnapshot>? Seats { get; init; }

    /// <summary>True for a quick match's room, where anyone may be given a free seat.</summary>
    public bool Open { get; init; }

    /// <summary>One seat as saved: the side, the hashed key of whoever holds it, their name, and whether a computer plays it.</summary>
    public sealed record SeatSnapshot(string Side, string? Key, string Name, bool Computer, int NightPlayer = 0);

    /// <summary>A games night under way: its games, who won the finished ones, and whether one is being played.</summary>
    public string[]? NightGames { get; init; }
    public int[]? NightWinners { get; init; }
    public bool NightPlaying { get; init; }

    /// <summary>The seats, from the seat list or, in a version 1 save, from the two fixed seats.</summary>
    public IReadOnlyList<SeatSnapshot> AllSeats() => Seats is { Count: > 0 } seats ? seats :
        [new("X", XKey, XName, false), new("O", OKey, OName, false)];
    public DateTime UpdatedUtc { get; init; }

    /// <summary>The stored form of a browser's client id: its SHA-256, in hex.</summary>
    public static string ClientKey(string clientId) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(clientId)));

    /// <summary>A room PIN as saved: SHA-256 hash in hex, or null when no PIN protects the room.</summary>
    public static string? PinKey(string? pin)
    {
        if (string.IsNullOrWhiteSpace(pin)) return null;
        var clean = pin.Trim();
        return clean.Length == 0 ? null : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(clean)));
    }

    /// <summary>The board settings, or null if they no longer make a valid board (a game changed since).</summary>
    public BoardConfiguration? Configuration()
    {
        try
        {
            return new BoardConfiguration(Size, WinLength, Depth) { Players = Players, Variant = Variant, Clock = TimeControl.Parse(Clock) };
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}

/// <summary>Where online rooms are kept between restarts.</summary>
public interface IRoomStore
{
    Task SaveAsync(RoomSnapshot room, CancellationToken cancellationToken = default);
    Task DeleteAsync(string code, CancellationToken cancellationToken = default);

    /// <summary>Every room saved, skipping any that can't be read.</summary>
    Task<IReadOnlyList<RoomSnapshot>> LoadAllAsync(CancellationToken cancellationToken = default);
}

/// <summary>No storage: rooms last as long as the server does (tests, or no store configured).</summary>
public sealed class NoRoomStore : IRoomStore
{
    public Task SaveAsync(RoomSnapshot room, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task DeleteAsync(string code, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task<IReadOnlyList<RoomSnapshot>> LoadAllAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<RoomSnapshot>>([]);
}

/// <summary>Rooms kept in memory only, as a store: for tests that restart the room service.</summary>
public sealed class MemoryRoomStore : IRoomStore
{
    private readonly ConcurrentDictionary<string, RoomSnapshot> _rooms = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, RoomSnapshot> Rooms => _rooms;

    public Task SaveAsync(RoomSnapshot room, CancellationToken cancellationToken = default)
    {
        _rooms[room.Code] = room;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(string code, CancellationToken cancellationToken = default)
    {
        _rooms.TryRemove(code, out _);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<RoomSnapshot>> LoadAllAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<RoomSnapshot>>([.. _rooms.Values]);
}

/// <summary>
/// Each room as a small JSON file in one folder (on Azure, a mounted file share). Writes go to a
/// temporary file first and are then moved into place, so a crash mid-write never leaves half a room.
/// File names come only from room codes, which must be five letters or digits: nothing a player types
/// can reach another path.
/// </summary>
public sealed partial class FileRoomStore : IRoomStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };
    private const int MaxFileBytes = 256 * 1024; // a long game is a few KB; anything bigger isn't ours
    private readonly string _folder;
    private readonly SemaphoreSlim _write = new(1, 1);

    public FileRoomStore(string folder)
    {
        _folder = Path.GetFullPath(folder);
        Directory.CreateDirectory(_folder);
    }

    public string Folder => _folder;

    [GeneratedRegex("^[A-Z0-9]{5}$")]
    private static partial Regex CodePattern();

    public static bool IsValidCode(string code) => CodePattern().IsMatch(code);

    private string PathOf(string code)
    {
        code = code.ToUpperInvariant();
        if (!IsValidCode(code)) throw new ArgumentException("Not a room code.", nameof(code));
        return Path.Combine(_folder, code + ".json");
    }

    public async Task SaveAsync(RoomSnapshot room, CancellationToken cancellationToken = default)
    {
        string target = PathOf(room.Code);
        string temp = target + ".tmp";
        await _write.WaitAsync(cancellationToken);
        try
        {
            await File.WriteAllBytesAsync(temp, JsonSerializer.SerializeToUtf8Bytes(room, Json), cancellationToken);
            File.Move(temp, target, overwrite: true);
        }
        finally { _write.Release(); }
    }

    public async Task DeleteAsync(string code, CancellationToken cancellationToken = default)
    {
        string target = PathOf(code);
        await _write.WaitAsync(cancellationToken);
        try { File.Delete(target); }
        finally { _write.Release(); }
    }

    public async Task<IReadOnlyList<RoomSnapshot>> LoadAllAsync(CancellationToken cancellationToken = default)
    {
        var rooms = new List<RoomSnapshot>();
        foreach (var file in Directory.EnumerateFiles(_folder, "*.json"))
        {
            try
            {
                if (new FileInfo(file).Length > MaxFileBytes) continue;
                var room = JsonSerializer.Deserialize<RoomSnapshot>(await File.ReadAllBytesAsync(file, cancellationToken), Json);
                if (room is not null && room.Version is >= 1 and <= RoomSnapshot.CurrentVersion && IsValidCode(room.Code)
                    && Path.GetFileNameWithoutExtension(file).Equals(room.Code, StringComparison.OrdinalIgnoreCase))
                    rooms.Add(room);
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException) { } // skip a bad file
        }
        return rooms;
    }
}
