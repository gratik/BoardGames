using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Services;

namespace BoardGames.Tests.Core;

/// <summary>Every button a table game shows must still work by the time it is pressed.</summary>
public class TableGameButtonTests
{
    public static TheoryData<GameType> TableGames() =>
        [.. GameCatalog.All.Where(g => typeof(TableGame).IsAssignableFrom(g.RulesType)).Select(g => g.Type)];

    /// <summary>Some buttons carry a number drawn at random, and draw a new one each time they are looked at.</summary>
    [Theory, MemberData(nameof(TableGames))]
    public void AButton_CanBePressed_AfterTheTableIsLookedAtAgain(GameType game)
    {
        var (info, random) = (GameCatalog.Get(game), new Random(7));
        for (int g = 0; g < Math.Max(3, info.Variants?.Count ?? 0); g++)
        {
            var rules = (TableGame)Activator.CreateInstance(info.RulesType)!;
            var board = new Board(new BoardConfiguration(info.BoardSize, info.WinLength ?? info.BoardSize, info.Depth) { Players = info.DefaultPlayers, Variant = info.Variants is { Count: > 0 } v ? g % v.Count : 0 });
            rules.InitializeBoard(board);
            for (int move = 0; move < 120 && rules.CheckResult(board) == GameResult.InProgress; move++)
            {
                var player = TableGame.ToAct(board);
                var buttons = rules.GetActions(board, player);
                foreach (var button in buttons)
                    Assert.True(rules.GetValidDestinations(board, button.From, player).Contains(button.To), $"{game}: \"{button.Label}\" does nothing");
                var moves = rules.GetAvailableMoves(board, player).Where(f => f < board.CellCount || buttons.Count == 0)
                    .SelectMany(f => rules.GetValidDestinations(board, f, player).Select(t => (From: f, To: t)))
                    .Concat(buttons.Select(b => (b.From, b.To))).ToList();
                if (moves.Count == 0) break;
                var (from, to) = buttons.Count > 0 && random.Next(3) == 0 ? (buttons[0].From, buttons[0].To) : moves[random.Next(moves.Count)];
                rules.ExecuteMove(board, from, to, player);
            }
        }
    }
}
