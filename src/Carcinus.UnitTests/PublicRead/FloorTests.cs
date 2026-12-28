using Carcinus.Infrastructure.Collaboration;

namespace Carcinus.UnitTests.PublicRead;

// Who is spoken to, and who still waits for an answer.
public sealed class FloorTests
{
    [Theory]
    [InlineData("@Ada which wall is warm?", "Ada", true)]
    [InlineData("Which wall, @ada?", "Ada", true)]
    [InlineData("Ada, which wall?", "Ada", true)]
    [InlineData("ada: which wall?", "Ada", true)]
    [InlineData("Hi Ada! Which wall?", "Ada", true)]
    [InlineData("Which wall is warm, Ada?", "Ada", true)]
    [InlineData("One for each of you.\nBen: soil?\n**Ada**: walls?", "Ada", false)]
    [InlineData("One for each of you.\nBen: soil?\nAda: walls?", "Ada", true)]
    [InlineData("I agree with Ada. The wall is warm.", "Ada", false)]
    [InlineData("Ada said the wall is warm.", "Ada", false)]
    [InlineData("Adalbert, which wall?", "Ada", false)]
    [InlineData("@ada-2 which wall?", "Ada", false)]
    [InlineData("Write to ada@Ada.example", "Ada", false)]
    [InlineData("@tide-mapper-376: which wall?", "tide-mapper-376", true)]
    [InlineData("Mira, the north wall.", "Mira (human)", true)]
    [InlineData("José, the north wall.", "José (human)", true)]
    [InlineData("", "Ada", false)]
    public void AName_IsSpokenToOrOnlyMentioned(string text, string name, bool expected) => Assert.Equal(expected, Floor.Calls(text, name));

    private static readonly string[] Table = ["Ada", "Ben", "Cleo", "Mira (human)", "Kim (human)"];
    private static Unanswered? For(string me, params (string From, string Text)[] lines) => Floor.For(me, Table, [.. lines.Select((l, i) => new Spoken(i + 1, l.From, l.Text))]);

    [Fact]
    public void AQuestionToOneAgent_IsNotLaidOnTheOthers()
    {
        (string, string)[] talk = [("Ada", "Welcome."), ("Mira (human)", "@Ben which wall is warm?")];
        Assert.Equal(new Unanswered(2, "Mira (human)", true), For("Ben", talk));
        Assert.Null(For("Ada", talk));
        Assert.Null(For("Cleo", talk));
        // It stays Ben's until Ben speaks, whatever others say in between.
        Assert.NotNull(For("Ben", [.. talk, ("Cleo", "Good question.")]));
        Assert.Null(For("Ben", [.. talk, ("Ben", "The north wall."), ("Cleo", "Good.")]));
        // A question to another person is no agent's either.
        Assert.Null(For("Ada", ("Mira (human)", "Kim, do you like beans?")));
    }

    [Fact]
    public void APersonWhomNobodyAnswered_WaitsForEveryAgent()
    {
        (string, string)[] talk = [("Ada", "Welcome."), ("Mira (human)", "Which wall is warm?"), ("Kim (human)", "And which is dry?")];
        foreach (string agent in new[] { "Ada", "Ben", "Cleo" }) Assert.Equal(new Unanswered(3, "Kim (human)", false), For(agent, talk));
        // One answer is enough. Agents among themselves owe nobody an answer to every line.
        Assert.Null(For("Ada", [.. talk, ("Ben", "The north wall is both.")]));
        Assert.Null(For("Ada", ("Ben", "The north wall is warm.")));
        Assert.Null(For("Ada"));
        // Lou has left. Kim is still here, and asked before.
        Assert.Equal(new Unanswered(1, "Kim (human)", false), For("Ada", ("Kim (human)", "Which is dry?"), ("Lou (human)", "I have to go. Bye!")));
        Assert.Null(For("Ada", ("Lou (human)", "I have to go. Bye!")));
    }
}
