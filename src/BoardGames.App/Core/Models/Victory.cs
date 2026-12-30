using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Services.Interfaces;

namespace BoardGames.App.Core.Models;

/// <summary>Who has won a finished game, partners included.</summary>
public static class Victory
{
    public static Player EncajeLoser(this IGameEngine engine) =>
        engine.GameType == GameType.Mus && engine.Result.IsWin()
            ? Services.Cards.MusRules.EncajeLoser(engine.Board) : Player.None;

    /// <summary>Whether this player won, alone, with a partner or with everybody.</summary>
    public static bool WonBy(this IGameEngine engine, Player side) =>
        engine.EncajeLoser() is var loser && loser != Player.None
        ? side != loser && PlayerTurns.InPlay(engine.Board.Players).Contains(side)
        : engine.Result.WonBy(side)
        || side != Player.None && engine.Result.Winner() is var winner && winner != Player.None && Together(engine, winner, side);

    /// <summary>The names of the winner and any partners: "Ann" or "Ann and Bo".</summary>
    public static string WinnerNames(this IGameEngine engine, Func<Player, string> name) =>
        string.Join(" and ", Winners(engine).Select(name));

    private static IEnumerable<Player> Winners(IGameEngine engine) =>
        engine.Result.Winner() is var w && w == Player.None ? []
        : engine.Board is null || !PlayOptions.Team(engine.GameType, engine.Board.Players) && engine.Rules is not IPartnerships ? [w]
        : PlayerTurns.InPlay(engine.Board.Players).Where(p => WonBy(engine, p));

    private static bool Together(IGameEngine engine, Player a, Player b) =>
        engine.Board is null ? false : PlayOptions.Team(engine.GameType, engine.Board.Players) ? (int)a % 2 == (int)b % 2
        : engine.Rules is IPartnerships partners && partners.ArePartners(engine.Board, a, b);
}
