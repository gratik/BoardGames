using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using BoardGames.App.Core.Models;
using static BoardGames.App.Core.Services.KalikPhysics;

namespace BoardGames.App.Core.Services;

public sealed partial class KalikRules
{
    // The rack and shooter occupy otherwise empty aim cells. Keep the hole counters intact.
    public static readonly int[] Row = [10 * Size + 10, 7 * Size + 10, 4 * Size + 10];
    public static readonly int[] Box = [8 * Size + 8, 8 * Size + 12, 4 * Size + 8, 4 * Size + 12];
    public const int Shooter = 23 * Size + 10, Attempt = 53, Played = 54, Best = 55,
        BestOther = 81, Cleared = 82, Taken = 83, Launch = 109, RackShot = 2200;
    public static bool Targets(Board b) => b.Variant is 3 or 4;
    private static int[] Rack(Board b) => b.Variant == 3 ? Row : Box;
    private static int Side(Player p) => ((int)p - 1) & 1;
    public bool ArePartners(Board board, Player a, Player b) => board.Variant is >= 3 and <= 5 &&
        a != b && a != Player.None && b != Player.None && Side(a) == Side(b);

    private void Award(Board b, Player p, int score)
    {
        foreach (var seat in Everyone(b))
            if (seat == p || ArePartners(b, seat, p)) b.SetCount(Cell((int)seat - 1) + 1, score);
    }

    public override GameResult CheckResult(Board board, Player playerToMove = Player.None) =>
        board.Variant is < 3 or 6 || StageOf(board) != Stage.Over ? base.CheckResult(board, playerToMove) :
        (ScoreOf(board, Player.X) - ScoreOf(board, Player.O)) switch
        {
            > 0 => GameResult.XWins, < 0 => GameResult.OWins, _ => GameResult.Draw
        };

    public const int StageDistance = 111, LastLot = 137;
    private static readonly int[] StandingRange = [2000, 2500, 3000, 3500, 4000];
    private static readonly int[] SquareRange = [3000, 3800, 4600, 5400, 6200];
    private static int Range(Board b) => (b.Variant == 3 ? StandingRange : SquareRange)[Math.Max(1, b.GetCount(StageDistance)) - 1];
    /// <summary>The distance of a tie-break, or nothing in an ordinary round.</summary>
    public static string TieBreak(Board b) => b.GetCount(StageDistance) > 1
        ? FormattableString.Invariant($"Tie-break from {Range(b) / 1000.0:0.#} m") : "";

    private void SetRack(Board b)
    {
        foreach (var p in Everyone(b))
            Set(b, Cell((int)p - 1) + 1, p, PieceType.Mark, ScoreOf(b, p));
        Set(b, Hole, Player.None, PieceType.Mark, Rack(b).Length - b.GetCount(Attempt));
        int lane = (b.GetCount(Lots) + b.GetCount(Shots)) % 3;
        Set(b, Shooter, ToAct(b), PieceType.Pawn, Pack(400 + lane * 600, 300));
        int[] cells = Rack(b);
        for (int k = 0; k < cells.Length; k++)
        {
            int front = 300 + Range(b);
            int place = b.Variant == 3 ? Pack(1000, front + k * 220) : Pack(800 + k % 2 * 400, front + k / 2 * 400);
            bool gone = (b.GetCount(Cleared) & (1 << k)) != 0;
            Set(b, cells[k], Player.None, gone ? PieceType.None : PieceType.Pawn, gone ? 0 : place);
        }
    }

    private static IEnumerable<int> Options(Board b)
    {
        if (b.Variant == 3) return [RackShot, RackShot + 100, RackShot + 200];
        return Enumerable.Range(0, 4).Where(i => (b.GetCount(Cleared) & (5 << (i / 2))) != (5 << (i / 2)))
            .Select(i => RackShot + 100 * i);
    }

    public static string ShotName(Board b, int from) => (b.Variant == 3
        ? new[] { "Left edge", "Centre", "Right edge" }
        : new[] { "Left ↖", "Left ↗", "Right ↖", "Right ↗" })[(from - RackShot) / 100];

    private static bool Inside(Board b, Bean a) => a.X is >= 780 and <= 1220 && a.Y - Range(b) is >= 280 and <= 720;

    private static (int Mask, int Aim, bool Foul) TryShot(Board b, int from)
    {
        int choice = (from - RackShot) / 100, mask = b.GetCount(Cleared);
        bool standing = b.Variant == 3;
        var list = Rack(b).Select(c => Read(b.GetCount(c))).Append(Read(b.GetCount(Shooter))).ToArray();
        for (int i = 0; i < list.Length - 1; i++) list[i].Upright = standing && list[i].State == 0;
        int first = standing ? BitOperations.TrailingZeroCount(~(uint)mask) : choice / 2;
        if (!standing && (mask & (1 << first)) != 0) first += 2;
        double x = list[first].X + (standing ? (choice - 1) * 36 : choice switch { 0 => -45, 1 => 15, 2 => -15, _ => 45 });
        double y = list[first].Y;
        Run(list, list.Length - 1, x, y, 1150, from % 100 - 10, yard: 4200);
        if (!standing && Inside(b, list[^1])) return (mask, Pack(x, y), true);
        for (int k = 0; k < list.Length - 1; k++)
            if (standing ? !list[k].Upright : !Inside(b, list[k])) mask |= 1 << k;
        return (mask, Pack(x, y), false);
    }

    private static int Total(int mask) => BitOperations.PopCount((uint)mask);

    private void ThrowAtRack(Board b, Player p, int from)
    {
        var (mask, aim, foul) = TryShot(b, from);
        int count = Total(mask), attempt = b.GetCount(Attempt) + 1, limit = Rack(b).Length;
        b.SetCount(Taken, count - Total(b.GetCount(Cleared)));
        b.SetCount(Launch, b.GetCount(Shooter));
        b.SetCount(Shots, b.GetCount(Shots) + 1);
        b.SetCount(Force, from);
        b.SetCount(Target, aim);
        b.SetCount(Foul, foul ? 1 : 0);
        b.SetCount(Last, (int)p);
        b.SetCount(LastLot, 0);
        if (attempt == limit || count == limit)
        {
            // Everyone gets a reply. Rank a player's run by beans, then fewer throws.
            int best = Side(p) == 0 ? Best : BestOther;
            b.SetCount(best, Math.Max(b.GetCount(best), count * 10 + limit - attempt));
            int played = b.GetCount(Played) + 1;
            int stage = b.GetCount(StageDistance);
            if (played == (stage > 1 ? 2 : PlayersIn(b)))
            {
                int round = ScoreOf(b, Player.X) + ScoreOf(b, Player.O);
                int diff = b.GetCount(Best) - b.GetCount(BestOther);
                if (diff == 0 && stage < StandingRange.Length)
                {
                    b.SetCount(StageDistance, stage + 1);
                }
                else
                {
                    if (diff == 0) b.SetCount(LastLot, 1);
                    // Draw after the shuffle, using a fresh random number for each round.
                    var lots = new Random(b.GetCount(Lots));
                    for (int i = 0; i < PlayersIn(b) - 1 + round; i++) lots.Next();
                    var winner = diff == 0 ? (Player)(1 + lots.Next(2))
                        : diff > 0 ? Player.X : Player.O;
                    Award(b, winner, ScoreOf(b, winner) + 1);
                    if (ScoreOf(b, winner) == 2) Finish(b);
                    else b.SetCount(StageDistance, 1);
                }
                if (StageOf(b) != Stage.Over)
                {
                    b.SetCount(Best, 0);
                    b.SetCount(BestOther, 0);
                }
                played = 0;
            }
            b.SetCount(Played, played);
            if (StageOf(b) != Stage.Over)
            {
                SetTurn(b, After(b, p));
                mask = attempt = 0;
            }
        }
        b.SetCount(Cleared, mask);
        b.SetCount(Attempt, attempt);
        SetRack(b);
    }

    private int ChooseRack(Board b, Difficulty level)
    {
        int[] options = Options(b).ToArray();
        int Value(int shot) => Total(TryShot(b, shot + 10).Mask) * 3 +
            (level == Difficulty.Hard ? Total(TryShot(b, shot + 9).Mask) + Total(TryShot(b, shot + 11).Mask) : 0);
        int pick = level == Difficulty.Easy ? options[Random.Next(options.Length)] : options.MaxBy(Value);
        int miss = SteadyHand.Try(Random, level, 0.45);
        return Encode(pick + 10 + (Random.Next(2) == 0 ? miss : -miss), TurnCellOf(b));
    }

    private static string RackHint(Board b) =>
        (TieBreak(b) is { Length: > 0 } tie ? tie + ". " : "") +
        (b.GetCount(Foul) != 0 ? "The last bean stayed inside. " : "") +
        (b.Variant == 3 ? "Strike the nearest bean towards the next." : "Choose a column and pass to the side shown. Finish outside.") +
        $" You have {Counted.Of(Rack(b).Length - b.GetCount(Attempt), "throw")} left.";

    private string DescribeRack(Board before, Board after, int from)
    {
        string result = after.GetCount(Foul) != 0 ? "stayed inside" : $"cleared {after.GetCount(Taken)}";
        string victory = ScoreOf(after, Player.X) > ScoreOf(before, Player.X) ? ", A won the round" :
            ScoreOf(after, Player.O) > ScoreOf(before, Player.O) ? ", B won the round" : "";
        string next = after.GetCount(StageDistance) > before.GetCount(StageDistance) ? ", a tie" : "";
        string lot = after.GetCount(LastLot) == 1 ? " by lot" : "";
        string tie = TieBreak(before) is { Length: > 0 } label ? label + ": " : "";
        return $"{tie}{(tie == "" ? ShotName(before, from) : ShotName(before, from).ToLowerInvariant())}, {result}{victory}{lot}{next}";
    }
}
