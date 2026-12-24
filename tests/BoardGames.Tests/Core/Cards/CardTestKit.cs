using System;
using System.Collections.Generic;
using System.Linq;
using BoardGames.App.Core.Interfaces;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;
using BoardGames.App.Core.Services.Cards;

namespace BoardGames.Tests.Core.Cards;

/// <summary>Helpers for the tests of the games on <see cref="CardRules"/>.</summary>
public static class CardTestKit
{
    private const string Ranks = "A23456789TJQK", Suits = "SHDC";

    /// <summary>Cards written as "AS TH 7D": rank (T for ten), then suit.</summary>
    public static List<int> Pack(string text) =>
        text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(c => Card.Of(Suits.IndexOf(c[1]), Ranks.IndexOf(c[0]) + 1)).ToList();

    public static int C(string card) => Pack(card)[0];

    public static Board Board(int players, int variant = 0) =>
        new(new BoardConfiguration(CardRules.Size, CardRules.Size) { Players = players, Variant = variant });

    /// <summary>A board after the deal with the given seed; the first seat deals.</summary>
    public static Board Dealt(CardRules rules, int players, int variant = 0, int seed = 7)
    {
        var board = Board(players, variant);
        rules.InitializeBoard(board);
        rules.ExecuteMove(board, CardRules.DealFrom + seed, CardTable.StockCell, Player.X);
        return board;
    }

    public static CardTable Read(Board board) => CardTable.Load(board);

    /// <summary>Changes the position with <paramref name="edit"/>.</summary>
    public static Board Arrange(Board board, Action<CardTable> edit)
    {
        var t = CardTable.Load(board);
        edit(t);
        t.Save(board);
        return board;
    }

    public static void SetHands(CardTable t, params string[] hands)
    {
        for (int s = 0; s < hands.Length; s++) { t.Hands[s].Clear(); t.Hands[s].AddRange(Pack(hands[s])); }
    }
}
