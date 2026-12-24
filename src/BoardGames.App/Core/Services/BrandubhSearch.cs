using System;
using System.Collections.Generic;
using System.Diagnostics;
using BoardGames.App.Core.Models;

namespace BoardGames.App.Core.Services;

/// <summary>
/// The Hard computer player for Brandubh. On 49 squares an alpha-beta search a few moves deep is quick, and
/// the attackers need it: without looking ahead they can't keep all four corners closed. Works on a plain
/// array with the same rules as <see cref="HnefataflRules"/>.
/// </summary>
internal sealed class BrandubhSearch
{
    private const int Size = HnefataflRules.BrandubhSize, Cells = Size * Size, Throne = Cells / 2;
    private const int Attacker = 1, Defender = 2, King = 3;
    private const int Win = 100_000;
    private static readonly int[] Corners = [0, Size - 1, Cells - Size, Cells - 1];

    /// <summary>For each square and direction, the squares a rook passes going that way.</summary>
    private static readonly int[][][] Rays = BuildRays();

    private readonly int[] _cells = new int[Cells];
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Random _random;
    private readonly long _limitMs;
    private bool _outOfTime;
    private int _nodes;

    private BrandubhSearch(Board board, Random random, long limitMs)
    {
        for (int i = 0; i < Cells; i++)
            _cells[i] = board[i] == Player.X ? Attacker : board[i] != Player.O ? 0 : board.GetPiece(i) == PieceType.King ? King : Defender;
        _random = random;
        _limitMs = limitMs;
    }

    /// <summary>The best move found within the time, or null when <paramref name="player"/> has none.</summary>
    public static (int From, int To)? Choose(Board board, Player player, Random random, int maxDepth = 8, long limitMs = 700) =>
        new BrandubhSearch(board, random, limitMs).Run(player == Player.X, maxDepth);

    private static int[][][] BuildRays()
    {
        var rays = new int[Cells][][];
        for (int i = 0; i < Cells; i++)
        {
            rays[i] = new int[4][];
            for (int d = 0; d < 4; d++)
            {
                var (dr, dc) = d switch { 0 => (-1, 0), 1 => (1, 0), 2 => (0, -1), _ => (0, 1) };
                var ray = new List<int>();
                for (int r = i / Size + dr, c = i % Size + dc; r is >= 0 and < Size && c is >= 0 and < Size; r += dr, c += dc) ray.Add(r * Size + c);
                rays[i][d] = [.. ray];
            }
        }
        return rays;
    }

    private static bool IsCorner(int cell) => Array.IndexOf(Corners, cell) >= 0;

    private (int From, int To)? Run(bool attackers, int maxDepth)
    {
        var moves = Moves(attackers);
        if (moves.Count == 0) return null;
        for (int i = moves.Count - 1; i > 0; i--) // equal moves in any order
        {
            int j = _random.Next(i + 1);
            (moves[i], moves[j]) = (moves[j], moves[i]);
        }
        var best = moves[0];
        for (int depth = 1; depth <= maxDepth; depth++)
        {
            int alpha = -Win * 2;
            var found = best;
            foreach (var move in moves)
            {
                var taken = Play(move.From, move.To, attackers);
                int value = -Search(!attackers, depth - 1, 1, -Win * 2, -alpha);
                TakeBack(move.From, move.To, taken, attackers);
                if (_outOfTime) return best;
                if (value > alpha) { alpha = value; found = move; }
            }
            best = found;
            if (Math.Abs(alpha) > Win / 2) break; // decided either way
            moves.Remove(best);
            moves.Insert(0, best); // try it first next time
        }
        return best;
    }

    private int Search(bool attackers, int depth, int ply, int alpha, int beta)
    {
        if ((++_nodes & 1023) == 0 && _clock.ElapsedMilliseconds > _limitMs) _outOfTime = true;
        if (_outOfTime) return 0;
        int king = Array.IndexOf(_cells, King);
        if (king < 0) return attackers ? Win - ply : ply - Win;
        if (IsCorner(king)) return attackers ? ply - Win : Win - ply;
        if (depth == 0) return attackers ? -Evaluate(king) : Evaluate(king);

        var moves = Moves(attackers);
        if (moves.Count == 0) return ply - Win;
        int best = -Win * 2;
        foreach (var (from, to) in moves)
        {
            var taken = Play(from, to, attackers);
            int value = -Search(!attackers, depth - 1, ply + 1, -beta, -alpha);
            TakeBack(from, to, taken, attackers);
            if (_outOfTime) return 0;
            if (value > best) best = value;
            if (best > alpha) alpha = best;
            if (alpha >= beta) break;
        }
        return best;
    }

    /// <summary>Legal moves, the king's first and captures next, which cuts the search most.</summary>
    private List<(int From, int To)> Moves(bool attackers)
    {
        var first = new List<(int, int)>(64);
        var rest = new List<(int, int)>(64);
        for (int i = 0; i < Cells; i++)
        {
            int piece = _cells[i];
            if (piece == 0 || (piece == Attacker) != attackers) continue;
            foreach (var ray in Rays[i])
                foreach (int to in ray)
                {
                    if (_cells[to] != 0) break;
                    if (piece != King && to == Throne) continue;
                    if (piece != King && IsCorner(to)) break;
                    if (piece == King || Captures(i, to, attackers)) first.Add((i, to)); else rest.Add((i, to));
                }
        }
        first.AddRange(rest);
        return first;
    }

    private bool Captures(int from, int to, bool attackers)
    {
        int piece = _cells[from];
        _cells[from] = 0;
        bool any = false;
        for (int d = 0; d < 4 && !any; d++) any = Taken(to, d, attackers) >= 0;
        _cells[from] = piece;
        return any;
    }

    /// <summary>The enemy taken in direction <paramref name="d"/> by a piece arriving on <paramref name="to"/>, or -1.</summary>
    private int Taken(int to, int d, bool attackers)
    {
        var ray = Rays[to][d];
        if (ray.Length == 0) return -1;
        int victim = ray[0], piece = _cells[victim];
        if (piece == 0 || (piece == Attacker) == attackers) return -1;
        if (piece == King && NearThrone(victim))
        {
            foreach (var side in Rays[victim])
                if (side.Length == 0 || side[0] != Throne && side[0] != to && _cells[side[0]] != Attacker) return -1;
            return victim;
        }
        if (ray.Length < 2) return -1;
        int behind = ray[1], other = _cells[behind];
        bool hostile = IsCorner(behind)
            || (attackers ? other == Attacker || behind == Throne && other == 0 : other is Defender or King || behind == Throne);
        return hostile ? victim : -1;
    }

    private static bool NearThrone(int cell) =>
        Math.Abs(cell / Size - Throne / Size) + Math.Abs(cell % Size - Throne % Size) <= 1;

    /// <summary>Plays a move; returns the squares captured from, packed as cell + 1 in base 50.</summary>
    private int Play(int from, int to, bool attackers)
    {
        _cells[to] = _cells[from];
        _cells[from] = 0;
        int packed = 0;
        for (int d = 0; d < 4; d++)
        {
            int victim = Taken(to, d, attackers);
            if (victim < 0) continue;
            packed = packed * 50 + victim + 1;
            if (_cells[victim] == King) _kingTaken = victim;
            _cells[victim] = 0;
        }
        return packed;
    }

    private int _kingTaken = -1;

    private void TakeBack(int from, int to, int packed, bool attackers)
    {
        for (; packed > 0; packed /= 50)
        {
            int cell = packed % 50 - 1;
            _cells[cell] = !attackers ? Attacker : cell == _kingTaken ? King : Defender;
            if (cell == _kingTaken) _kingTaken = -1;
        }
        _cells[from] = _cells[to];
        _cells[to] = 0;
    }

    /// <summary>From the defenders' side: men, open lines to the corners, and attackers beside the king.</summary>
    private int Evaluate(int king)
    {
        int attackers = 0, defenders = 0;
        foreach (int c in _cells)
            if (c == Attacker) attackers++;
            else if (c == Defender) defenders++;

        // How far the king could run, and how many edge lines lead on to a corner.
        int reach = 0, doors = 0, pressure = 0;
        foreach (var ray in Rays[king])
        {
            if (ray.Length > 0 && _cells[ray[0]] == Attacker) pressure++;
            foreach (int cell in ray)
            {
                if (_cells[cell] != 0) break;
                reach++;
                if (IsCorner(cell)) { doors += 4; continue; }
                foreach (var next in Rays[cell])
                    if (next.Length > 0 && IsCorner(next[^1]) && Array.TrueForAll(next, c => _cells[c] == 0)) doors++;
            }
        }
        return 30 * defenders - 22 * attackers + 3 * reach + 14 * doors - 12 * pressure;
    }
}
