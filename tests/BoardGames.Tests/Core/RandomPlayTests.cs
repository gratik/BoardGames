using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Strategies;
using Microsoft.Extensions.Logging;
using Moq;

namespace BoardGames.Tests.Core;

/// <summary>
/// Random moves through every game and rule set, made the way a person makes them: by a click on the board or a
/// button. They reach positions a sensible player never does, and none may break the game or leave nobody to move.
/// </summary>
public class RandomPlayTests
{
    private const int Moves = 120;

    /// <summary>"1 cards": the words that games count in their hints, buttons and moves.</summary>
    private static readonly Regex OneOfMany = new(@"(?<![\d.,:+\-−–/$])\b1 (white |black |more |quiet |mullah )?(actions|bags|cards|carriages|goats|marbles|moves|pairs|pieces|points|rows|seeds|threats|tickets|tiles|tricks|turns|wardens|words|coins (?!of)|armies)\b");

    public static TheoryData<GameType> Games() => [.. GameCatalog.All.Where(g => !GameCatalog.IsHosted(g.Type)).Select(g => g.Type)];

    [Theory, MemberData(nameof(Games))]
    public async Task WhateverIsOffered_CanBePlayed_AndReplaysTheSame(GameType game)
    {
        var g = GameCatalog.Get(game);
        for (int variant = 0; variant < Math.Max(1, g.Variants?.Count ?? 1); variant++)
            foreach (int players in new[] { g.PlayerCountsFor(variant).Min(), g.PlayerCountsFor(variant).Max() }.Distinct())
                await Play(g, variant, players);
    }

    private static async Task Play(GameDescriptor g, int variant, int players)
    {
        var rng = new Random(variant * 11 + players);
        var rules = (IGameRules)(g.RulesType.GetConstructor([typeof(Random)]) is { } c ? c.Invoke([new Random(rng.Next())]) : Activator.CreateInstance(g.RulesType)!);
        var engine = Engine(rules);
        var config = Config(g.Type, variant, players);
        await engine.StartGame(g.Type, GameMode.PvP, Difficulty.Easy, config);
        for (int i = 0; i < Moves && engine.Result == GameResult.InProgress; i++)
        {
            string at = $"{g.Type}, rule set {variant}, {players} players, after {string.Join(" ", engine.MoveHistory)}";
            var (board, player) = (engine.Board, engine.CurrentPlayer);
            var actions = (rules as IGameActions)?.GetActions(board, player) ?? [];
            Assert.All(actions, a => Assert.True(rules.GetValidDestinations(board, a.From, player).Contains(a.To), $"The button {a.Label} does nothing: {at}"));
            foreach (string? text in actions.Select(a => (string?)a.Label).Append((rules as IPhaseDescriber)?.DescribePhase(board, player)).Append(engine.MoveNotations.LastOrDefault()))
                Assert.False(text is not null && OneOfMany.IsMatch(text), $"\"{text}\" counts one as many: {at}");
            // In a game with buttons, a click that is one of them has to be known as such, or it fails.
            if (rules is IGameActions && rules.GetAvailableMoves(board, player).Contains(-1))
                foreach (int cell in rules.GetValidDestinations(board, -1, player).Where(c => actions.All(x => x.Cell != c)).OrderBy(_ => rng.Next()).Take(12))
                {
                    var wrong = Record.Exception(() => rules.ExecuteMove(board.Clone(), -1, cell, player));
                    Assert.True(wrong is null, $"A click on {cell} was offered but fails with \"{wrong?.Message}\": {at}");
                }
            var clicks = rules.GetAvailableMoves(board, player).Distinct().OrderBy(_ => rng.Next())
                .Select(from => rules.GetValidDestinations(board, from, player).Select(to => (From: from, To: to)).ToList()).FirstOrDefault(m => m.Count > 0) ?? [];
            Assert.True(clicks.Count + actions.Count > 0, $"Nobody can move: {at}");
            bool button = actions.Count > 0 && (clicks.Count == 0 || rng.Next(3) == 0);
            var (from, to) = button && actions[rng.Next(actions.Count)] is var a ? (a.From, a.To) : clicks[rng.Next(clicks.Count)];
            // A click on the dice or the pack is its button's move, as in the app.
            if (!button && from < 0 && actions.FirstOrDefault(x => x.Cell == to) is { } here) (from, to) = (here.From, here.To);
            var fault = await Record.ExceptionAsync(() => engine.HumanMove(from, to));
            Assert.True(fault is null, $"{from} to {to} was offered but fails with \"{fault?.Message}\": {at}");
            Assert.Equal(i + 1, engine.MoveHistory.Count);
        }
        var (mark, result, turn) = (Mark(engine.Board), engine.Result, engine.CurrentPlayer);
        await engine.RestoreGame(g.Type, GameMode.PvP, Difficulty.Easy, config, engine.MoveHistory.ToList());
        Assert.Equal(mark, Mark(engine.Board));
        Assert.Equal(result, engine.Result);
        if (result == GameResult.InProgress) Assert.Equal(turn, engine.CurrentPlayer);
    }

    private static GameEngine Engine(IGameRules rules) =>
        new(new AiPlayer([new RandomStrategy(), new WeightedStrategy(), new MinimaxStrategy()]), [new TicTacToeRules(), rules], Mock.Of<ILogger<GameEngine>>());

    private static BoardConfiguration Config(GameType game, int variant, int players)
    {
        var g = GameCatalog.Get(game);
        int size = g.BoardSizeFor(variant);
        return new BoardConfiguration(size, g.WinLength ?? size, g.Depth) { Players = players, Variant = variant };
    }

    private static string Mark(Board b) => string.Join(";", Enumerable.Range(0, b.CellCount).Select(i => $"{(int)b[i]}.{(int)b.GetPiece(i)}.{b.GetCount(i)}"));

    [Fact]
    public void Yacht_TheCup_CannotBeClickedWithEveryDieKept()
    {
        var rules = new YachtRules(new Random(4));
        var config = Config(GameType.Yacht, 0, 2);
        var board = new Board(config);
        rules.InitializeBoard(board);
        var roll = rules.GetActions(board, Player.X).Single();
        rules.ExecuteMove(board, roll.From, roll.To, Player.X);
        Assert.Contains(YachtRules.CupCell, rules.GetValidDestinations(board, -1, Player.X));
        for (int d = 0; d < YachtRules.Dice; d++) rules.ExecuteMove(board, -1, d, Player.X);
        Assert.DoesNotContain(YachtRules.CupCell, rules.GetValidDestinations(board, -1, Player.X));
        rules.ExecuteMove(board, -1, 0, Player.X);
        Assert.Contains(YachtRules.CupCell, rules.GetValidDestinations(board, -1, Player.X));
    }
}
