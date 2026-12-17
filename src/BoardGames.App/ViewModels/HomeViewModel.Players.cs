using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Interfaces;
using BoardGames.App.Core.Tutorials;
using BoardGames.App.Core.Puzzles;
using BoardGames.App.Core.Progress;
using System.Text.Json;

namespace BoardGames.App.ViewModels;

public sealed partial class HomeViewModel
{
    // ── Player names, colours and seats ─────────────────────────────

    public string PlayerXName { get; private set; } = "Player X";
    public string PlayerOName { get; private set; } = "Player O";
    public string PlayerXColor { get; private set; } = "#1976d2";
    public string PlayerOColor { get; private set; } = "#d32f2f";

    /// <summary>Current names for players 3–6 (computer names in PvC/CvC).</summary>
    private readonly Dictionary<Player, string> _extraNames = new();

    /// <summary>
    /// Names the players chose for PvP (X, O and 3–6), and colours for players 3–6. Only these are saved
    /// with the player prefs, so the computer's names in PvC/CvC never replace them.
    /// </summary>
    private readonly Dictionary<Player, string> _customNames = new();
    private readonly Dictionary<Player, string> _extraColours = new();

    /// <summary>The players in the current game, in turn order, with their names and colours.</summary>
    public IReadOnlyList<PlayerInfo> PlayersInPlay =>
        PlayerTurns.InPlay(_engine.Board.Players).Select(p => new PlayerInfo(p, NameOf(p), ColourOf(p))).ToList();

    public string NameOf(Player side) => side switch
    {
        Player.X => PlayerXName,
        Player.O => PlayerOName,
        _ => _extraNames.TryGetValue(side, out var name) ? name
            : _customNames.TryGetValue(side, out var custom) ? custom
            : PlayerTurns.DefaultName(side),
    };

    public string ColourOf(Player side) => side switch
    {
        Player.X => PlayerXColor,
        Player.O => PlayerOColor,
        _ => _extraColours.TryGetValue(side, out var colour) ? colour : PlayerTurns.DefaultColour(side),
    };

    /// <summary>Rename or recolour player 3–6 (X and O have their own setters).</summary>
    public async Task SetExtraPlayerAsync(PlayerInfo player)
    {
        if (player.Side < Player.P3) return;
        var name = string.IsNullOrWhiteSpace(player.Name) ? PlayerTurns.DefaultName(player.Side) : player.Name.Trim();
        if (Mode == GameMode.PvP) _customNames[player.Side] = name;
        _extraNames[player.Side] = name;
        _extraColours[player.Side] = player.Colour;
        await SavePlayerPrefsAsync();
        NotifyStateChanged();
    }

    private static readonly string[] AiNames =
    [
        "AIDEN", "NEXUS", "CIPHER", "ORION", "VERTEX",
        "AXIOM", "PULSE", "ECHO", "NOVA", "ZENITH",
        "QUBIT", "LYRA", "TITAN", "VEGA", "HELIX",
        "ARGO", "SYREN", "OBERON", "KIRA", "DRACO"
    ];

    /// <summary>Friendly name for a side in the current game, used by the "play as" picker.</summary>
    public string SideLabel(Player side) => PlayerCount > 2 ? PlayerTurns.SeatLabel(side) : GameCatalog.SideLabel(SelectedGame, side);

    /// <summary>The seats the human can take against the computer.</summary>
    public IReadOnlyList<Player> Seats => PlayerTurns.InPlay(PlayerCount);

    private void AssignAiNamesIfNeeded()
    {
        var rng = new Random();
        _extraNames.Clear();
        if (Mode is GameMode.PvC or GameMode.CvC)
        {
            // Everyone is a computer except the human's seat in PvC.
            var taken = new List<string>();
            string NameFor(Player side)
            {
                if (Mode == GameMode.PvC && side == HumanSide) return "Player";
                var name = ActivePersonality is { } p && !taken.Contains(p.Name) ? p.Name : PickAiName(rng, taken);
                taken.Add(name);
                return name;
            }
            PlayerXName = NameFor(Player.X);
            PlayerOName = NameFor(Player.O);
            foreach (var side in PlayerTurns.InPlay(PlayerCount).Skip(2)) _extraNames[side] = NameFor(side);
        }
        else { PlayerXName = PvpName(Player.X); PlayerOName = PvpName(Player.O); } // players 3–6 use theirs via NameOf
    }

    /// <summary>The name a player chose for PvP, or the default.</summary>
    private string PvpName(Player side) =>
        _customNames.TryGetValue(side, out var name) ? name
        : side == Player.X ? "Player X" : side == Player.O ? "Player O" : PlayerTurns.DefaultName(side);

    private static string PickAiName(Random rng, IReadOnlyCollection<string> exclude)
    {
        var name = AiNames[rng.Next(AiNames.Length)];
        while (exclude.Contains(name)) name = AiNames[rng.Next(AiNames.Length)];
        return name;
    }

    private static string GetPlayerLabel(Player player) => player switch
    {
        Player.X => "X (AI)",
        Player.O => "O (AI)",
        _ => $"Player {(int)player} (AI)",
    };
}
