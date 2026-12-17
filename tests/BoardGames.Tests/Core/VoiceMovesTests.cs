using BoardGames.App.Core.Voice;

namespace BoardGames.Tests.Core;

public class VoiceMovesTests
{
    private static readonly VoiceCandidate[] Chessish =
    [
        new(12, 28, "e2", "e4", "e4"),
        new(6, 21, "g1", "f3", "Nf3"),
        new(1, 21, "b1", "f3", "Nbf3"), // pretend a second knight can reach f3
        new(5, 21, "f1", "f3", "Bf3"),
        new(4, 6, "e1", "g1", "O-O"),
        new(4, 2, "e1", "c1", "O-O-O"),
    ];

    [Theory]
    [InlineData("e4", "e4")]
    [InlineData("E4", "e4")]
    [InlineData("e two e four", "e4")]
    [InlineData("echo four", "e4")]
    [InlineData("bishop to f3", "Bf3")]
    [InlineData("castle king side", "O-O")]
    [InlineData("short castle", "O-O")]
    [InlineData("castles queen side", "O-O-O")]
    [InlineData("knight g1 to f3", "Nf3")]
    [InlineData("g1 f3", "Nf3")]
    public void Understands(string heard, string notation) =>
        Assert.Equal(notation, VoiceMoves.Match(heard, Chessish).Move?.Notation);

    [Fact]
    public void TwoMovesFit_AsksWhichOne()
    {
        var match = VoiceMoves.Match("knight to f3", Chessish);
        Assert.Null(match.Move);
        Assert.Equal(["Nf3", "Nbf3"], match.Choices.Select(c => c.Notation));
    }

    [Theory]
    [InlineData("")]
    [InlineData("hello there")]
    [InlineData("h8")]
    public void NothingFits(string heard) => Assert.Null(VoiceMoves.Match(heard, Chessish).Move);

    [Theory]
    [InlineData("column four")]
    [InlineData("column 4")]
    [InlineData("column d")]
    public void Columns_ForDropGames(string heard)
    {
        VoiceCandidate[] drops = [new(-1, 35, null, "a1", "a"), new(-1, 38, null, "d1", "d"), new(-1, 40, null, "f1", "f")];
        Assert.Equal(38, VoiceMoves.Match(heard, drops).Move?.To);
    }
}
