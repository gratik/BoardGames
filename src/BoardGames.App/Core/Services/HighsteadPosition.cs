using System;
using System.Collections.Generic;
using BoardGames.App.Core.Models;
using static BoardGames.App.Core.Services.HighsteadRules;

namespace BoardGames.App.Core.Services;

/// <summary>One part of a <see cref="HighsteadRules"/> turn: a step, a build, or a button (a code from <see cref="OfferFrom"/> up).</summary>
internal readonly record struct HighsteadMove(int From, int To);

/// <summary>
/// A Highstead position with everything the powers and extra players need: the rules play every move on
/// it, and the computer looks ahead from it when there are powers or three sides.
/// </summary>
internal sealed class HighsteadPosition : ITurnPosition<HighsteadPosition, HighsteadMove>
{
    private static readonly int Powers = Enum.GetValues<Power>().Length;

    /// <summary>Storeys, and the side (1 to 3) whose builder stands on each square.</summary>
    private readonly sbyte[] _high = new sbyte[Size * Size], _who = new sbyte[Size * Size];
    private readonly int[] _power = [-1, -1, -1], _offer = [-1, -1, -1];
    private int _seats, _seat, _climbed = -1, _winner = -1;
    /// <summary>The builder whose turn it is, and the square its extra step or build may not or must use (-1 for none).</summary>
    private int _builder = -1, _memo = -1;
    private Step _step;
    /// <summary>The side the computer is looking ahead for; everyone else is taken to be against it.</summary>
    private int _root;

    private int Sides => _seats == 3 ? 3 : 2;
    public int Side => _seats == 4 ? _seat % 2 : _seat;
    private Power? Mine => _power[Side] < 0 ? null : (Power)_power[Side];

    // ── To and from the board ───────────────────────────────────────

    public static HighsteadPosition Read(Board board, int root = 0)
    {
        var p = new HighsteadPosition
        {
            _seats = Math.Clamp(board.Players, 2, 4), _seat = Math.Max(0, (int)board[TurnCell] - 1), _climbed = (int)board[ClimbedCell] - 1,
            _winner = (int)board[WinnerCell] - 1, _builder = board.GetCount(BuilderCell) - 1, _memo = board.GetCount(WinnerCell) - 1,
            _step = StepOf(board), _root = root,
        };
        foreach (int s in Squares) (p._high[s], p._who[s]) = ((sbyte)board.GetCount(s), (sbyte)board[s]);
        for (int k = 0; k < 3; k++) (p._power[k], p._offer[k]) = (board.GetCount(PowerCells[k]) - 1, board.GetCount(OfferCells[k]) - 1);
        return p;
    }

    public void Write(Board board)
    {
        foreach (int s in Squares)
        {
            if (board.GetCount(s) == _high[s] && (int)board[s] == _who[s]) continue;
            board.SetCount(s, _high[s]);
            // A square's piece: a builder, a building with nobody on it, or nothing.
            board.MakeMove(s, (Player)_who[s], _who[s] != 0 ? PieceType.Pawn : _high[s] > 0 ? PieceType.Rook : PieceType.None);
        }
        for (int k = 0; k < 3; k++)
        {
            board.SetCount(PowerCells[k], _power[k] + 1);
            board.SetCount(OfferCells[k], _offer[k] + 1);
        }
        board.MakeMove(TurnCell, (Player)(_seat + 1), PieceType.None);
        board.MakeMove(ClimbedCell, (Player)(_climbed + 1), PieceType.None);
        board.MakeMove(WinnerCell, (Player)(_winner + 1), PieceType.None);
        board.SetCount(BuilderCell, _builder + 1);
        board.SetCount(WinnerCell, _memo + 1);
        board.SetCount(StepCell, (int)_step);
    }

    private HighsteadPosition Copy()
    {
        var p = new HighsteadPosition { _seats = _seats, _seat = _seat, _climbed = _climbed, _winner = _winner, _builder = _builder, _memo = _memo, _step = _step, _root = _root };
        Array.Copy(_high, p._high, _high.Length);
        Array.Copy(_who, p._who, _who.Length);
        for (int k = 0; k < 3; k++) (p._power[k], p._offer[k]) = (_power[k], _offer[k]);
        return p;
    }

    // ── What may be done ────────────────────────────────────────────

    private bool Free(int s) => _who[s] == 0 && _high[s] < Roof;

    /// <summary>The square a builder on <paramref name="to"/> is pushed to by one coming from <paramref name="from"/>, or -1 if there is no room.</summary>
    private int PushedTo(int from, int to)
    {
        int row = 2 * (to / Size) - from / Size, col = 2 * (to % Size) - from % Size;
        return row is >= 0 and < HighsteadRules.Side && col is >= 0 and < HighsteadRules.Side && Free(row * Size + col) ? row * Size + col : -1;
    }

    private bool MayStep(int from, int to, bool climb)
    {
        int up = _high[to] - _high[from];
        if (_high[to] >= Roof || up > (climb ? 1 : 0)) return false;
        if (_who[to] != 0 && (_who[to] == Side + 1 || !(Mine == Power.Trader || Mine == Power.Shover && PushedTo(from, to) >= 0))) return false;
        if (Wins(from, to)) return true;
        // It must be able to build afterwards. The square it left is free unless it swapped places.
        if (_who[to] == 0 || Mine == Power.Shover) return true;
        foreach (int s in Next[to]) if (Free(s)) return true;
        return false;
    }

    private bool Wins(int from, int to) => _high[to] == 3 && _high[from] < 3 || Mine == Power.Jumper && _high[from] - _high[to] >= 2;

    private bool MayClimb => _climbed < 0 || _climbed == Side;

    private bool HasStep(int from, bool climb)
    {
        foreach (int t in Next[from]) if (MayStep(from, t, climb)) return true;
        return false;
    }

    private bool HasAnyStep()
    {
        foreach (int s in Squares) if (_who[s] == Side + 1 && HasStep(s, MayClimb)) return true;
        return false;
    }

    /// <summary>Whether the side to move has lost for want of a step.</summary>
    public bool Stuck => _winner < 0 && _step == Step.Move && !HasAnyStep();

    /// <summary>Whether building there first would leave the builder a level or downward step.</summary>
    private bool MayBuildFirst(int builder, int at)
    {
        if (!Free(at)) return false;
        sbyte was = _high[at];
        _high[at]++;
        bool can = HasStep(builder, false);
        _high[at] = was;
        return can;
    }

    private List<HighsteadMove>? _moves;
    IReadOnlyList<HighsteadMove> ITurnPosition<HighsteadPosition, HighsteadMove>.Moves() => Sensible();

    /// <summary>The moves worth the computer's while: everything but changing its mind about a special build.</summary>
    public List<HighsteadMove> Sensible()
    {
        var list = new List<HighsteadMove>(Moves());
        if (_step is Step.BuildFirst or Step.RoofAny) list.RemoveAll(m => m.From == SwitchFrom);
        // Climbing, and building high, first: a good order makes the pruning bite.
        if (_step is Step.Move or Step.StepAgain or Step.Build) list.Sort((a, b) => Promise(b).CompareTo(Promise(a)));
        return list;
    }

    private int Promise(HighsteadMove m) => m.From >= OfferFrom ? 0 : _step == Step.Build ? _high[m.To] : Wins(m.From, m.To) ? 100 : 4 * _high[m.To] - _high[m.From];

    public List<HighsteadMove> Moves()
    {
        if (_moves is not null) return _moves;
        var list = _moves = [];
        if (_winner >= 0) return list;
        void Steps(int from, bool climb) { foreach (int t in Next[from]) if (MayStep(from, t, climb)) list.Add(new(from, t)); }
        switch (_step)
        {
            case Step.Offer:
                for (int k = 0; k < Powers; k++) if (Array.IndexOf(_offer, k) < 0) list.Add(new(OfferFrom + k, 0));
                break;
            case Step.Pick:
                foreach (int k in _offer) if (k >= 0) list.Add(new(PickFrom + k, 0));
                break;
            case Step.Place:
                foreach (int s in Squares) if (_who[s] == 0) list.Add(new(-1, s));
                break;
            case Step.Move:
                bool early = false;
                foreach (int s in Squares)
                {
                    if (_who[s] != Side + 1) continue;
                    Steps(s, MayClimb);
                    if (Mine == Power.EarlyBird) foreach (int t in Next[s]) early |= MayBuildFirst(s, t);
                }
                if (early && list.Count > 0) list.Add(new(SwitchFrom, 0));
                break;
            case Step.StepAgain:
                foreach (int t in Next[_builder]) if (t != _memo && MayStep(_builder, t, MayClimb)) list.Add(new(_builder, t));
                list.Add(new(SkipFrom, 0));
                break;
            case Step.MoveAfter:
                Steps(_builder, false);
                break;
            case Step.BuildFirst:
                foreach (int s in Squares)
                    if (_who[s] == Side + 1) foreach (int t in Next[s]) if (MayBuildFirst(s, t)) list.Add(new(s, t));
                list.Add(new(SwitchFrom, 0));
                break;
            case Step.BuildAgain:
                foreach (int t in Next[_builder])
                    if (Free(t) && (Mine == Power.Stacker ? t == _memo && _high[t] < 3 : t != _memo)) list.Add(new(_builder, t));
                list.Add(new(SkipFrom, 0));
                break;
            default:
                foreach (int t in Next[_builder]) if (Free(t)) list.Add(new(_builder, t));
                if (Mine == Power.Roofer) list.Add(new(SwitchFrom, 0));
                break;
        }
        return list;
    }

    // ── Doing it ────────────────────────────────────────────────────

    public HighsteadPosition Play(HighsteadMove move)
    {
        var p = Copy();
        p.Do(move.From, move.To);
        return p;
    }

    private void Do(int from, int to)
    {
        if (from is SwitchFrom)
        {
            _step = _step switch { Step.Move => Step.BuildFirst, Step.BuildFirst => Step.Move, Step.Build => Step.RoofAny, _ => Step.Build };
            return;
        }
        if (from is SkipFrom)
        {
            if (_step == Step.StepAgain) (_step, _memo) = (Step.Build, -1); else EndTurn();
            return;
        }
        switch (_step)
        {
            case Step.Offer:
                int next = Array.IndexOf(_offer, -1);
                _offer[next] = from - OfferFrom;
                if (next == Sides - 1) (_step, _seat) = (Step.Pick, 1);
                return;
            case Step.Pick:
                _power[Side] = from - PickFrom;
                _offer[Array.IndexOf(_offer, _power[Side])] = -1;
                if (++_seat < Sides) return;
                _seat = 0; // whoever laid them out gets the last
                int last = Array.FindIndex(_offer, k => k >= 0);
                _power[0] = _offer[last];
                _offer[last] = -1;
                _step = Step.Place;
                return;
            case Step.Place:
                _who[to] = (sbyte)(Side + 1);
                int placed = 0;
                foreach (int s in Squares) if (_who[s] != 0) placed++;
                // Two each in turn, or one each when partners share them.
                if (_seats == 4 || placed % BuildersEach == 0) _seat = (_seat + 1) % _seats;
                if (placed == Sides * BuildersEach) _step = Step.Move;
                return;
            case Step.Move or Step.StepAgain or Step.MoveAfter:
                bool won = Wins(from, to), first = _step == Step.Move;
                if (_high[to] > _high[from] && Mine == Power.HeavyBoots) _climbed = Side;
                sbyte met = _who[to];
                _who[from] = 0;
                if (met != 0) _who[Mine == Power.Trader ? from : PushedTo(from, to)] = met;
                _who[to] = (sbyte)(Side + 1);
                _builder = to;
                if (won) { _winner = Side; return; }
                (_step, _memo) = first && Mine == Power.Nimble ? (Step.StepAgain, from) : (Step.Build, -1);
                return;
            case Step.BuildFirst:
                _high[to]++;
                (_step, _builder) = (Step.MoveAfter, from);
                return;
            case Step.RoofAny:
                _high[to] = (sbyte)(_high[to] == 3 ? Roof : Roof + 1 + _high[to]);
                EndTurn();
                return;
            default:
                bool more = _step == Step.Build && Mine is Power.Mason or Power.Stacker;
                _high[to]++;
                if (more && _step == Step.Build)
                {
                    (_step, _memo) = (Step.BuildAgain, to);
                    if (Moves().Count > 1) { _moves = null; return; } // something besides stopping
                    _moves = null;
                }
                EndTurn();
                return;
        }
    }

    private void EndTurn()
    {
        (_step, _builder, _memo) = (Step.Move, -1, -1);
        for (int k = 0; k < _seats; k++)
        {
            _seat = (_seat + 1) % _seats;
            if (Sides == 3 && !InPlay(_seat)) continue;
            if (_climbed == Side) _climbed = -1;
            if (Sides == 2 || HasAnyStep()) break;
            // With three, a side that can't step drops out and its builders leave the hilltop.
            foreach (int s in Squares) if (_who[s] == Side + 1) _who[s] = 0;
            int left = -1, count = 0;
            for (int s = 0; s < 3; s++) if (InPlay(s)) (left, count) = (s, count + 1);
            if (count > 1) continue;
            _winner = left;
            return;
        }
    }

    private bool InPlay(int side) => Array.IndexOf(_who, (sbyte)(side + 1)) >= 0;

    // ── For the computer ────────────────────────────────────────────

    public bool FirstToMove => Side == _root;
    public bool IsOver => _winner >= 0 || Moves().Count == 0;

    private static readonly int[] HeightWorth = [0, 40, 100, 160];

    /// <summary>How well a side stands: high builders, the steps open to them (more for going up), and the middle.</summary>
    private int Standing(int side)
    {
        int score = 0;
        var power = _power[side] < 0 ? (Power?)null : (Power)_power[side];
        bool grounded = _climbed >= 0 && _climbed != side;
        foreach (int at in Squares)
        {
            if (_who[at] != side + 1) continue;
            int h = _high[at];
            score += HeightWorth[h] + 6 - 3 * Math.Max(Math.Abs(at / Size - 2), Math.Abs(at % Size - 2));
            foreach (int t in Next[at])
            {
                if (_high[t] > h + 1 || _high[t] >= Roof || _who[t] != 0 && (_who[t] == side + 1 || power is not (Power.Trader or Power.Shover))) continue;
                bool wins = _high[t] == 3 && h == 2 && !grounded || power == Power.Jumper && h - _high[t] >= 2;
                score += wins ? 220 : 4 + 9 * _high[t];
            }
        }
        return score;
    }

    public int Score()
    {
        if (_winner >= 0) return _winner == _root ? TurnSearch.Won : -TurnSearch.Won;
        if (Stuck) return Side == _root ? -TurnSearch.Won : TurnSearch.Won;
        int others = 0;
        for (int s = 0; s < Sides; s++) if (s != _root) others += Standing(s);
        return Standing(_root) - others / (Sides - 1);
    }
}
