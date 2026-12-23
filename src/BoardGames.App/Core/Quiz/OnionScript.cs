using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;

namespace BoardGames.App.Core.Quiz;

/// <summary>
/// What Monty Shallot says between and around the questions (their own jokes are in <c>onions.txt</c>).
/// Each list is shuffled by the show's seed and used in order, so no line comes round twice in a show, and
/// a replay says the same again. In the lines, {0} is the player concerned and {1} another. Monty's voice is
/// recorded (<c>tools/monty-voice</c>), and a recording can't know a player's name, so those lines have
/// other words to say aloud.
/// </summary>
public static class OnionScript
{
    private const string Waiting = "Good evening. I'm Monty Shallot, and this is Know Your Onions. We go on air when somebody presses the button. Take your time. I have.";

    private static readonly Line[] Welcome =
    [
        "Good evening, and welcome to Know Your Onions, the show that comes on when you can't find the remote.",
        "Good evening. I'm Monty Shallot. The part you're about to enjoy is what they had left.",
        "Welcome to the show. We asked for bright lights and big prizes, and there's one light.",
        "Good evening. Our prize tonight is onions. We'd like to thank the greengrocer, and he'd like them back.",
        "Welcome. Fingers on buzzers, please. Not that one, madam, that's the fire alarm.",
        "Good evening. If you're watching at home, you've made the same mistakes I have.",
    ];

    private static readonly Line[] Next =
    [
        "Moving on, because we have to.",
        "Next question. Do sit up.",
        "Onwards. Gently.",
        "Here comes another one. There's no stopping them.",
        "The next card. It's a bit sticky.",
        "And on we go, like a slow bus.",
        "Right. Where were we? Ah yes. Here. Still.",
        "Another question, fresh from the bottom of the box.",
        "Let's have the next one before anybody leaves.",
        "I'm told there are more. There are more.",
        "Straighten your podiums, please.",
        "Next. And let's all try to look surprised.",
    ];

    private static readonly Line[] Leading =
    [
        new("{0} is in front. Somebody has to be.", "Somebody's in front. Somebody has to be."),
        new("{0} leads. Try not to let it change you.", "We have a leader. Try not to let it change you."),
        new("{0} is winning, which I find as strange as you do.", "Somebody's winning, which I find as strange as you do."),
        new("In the lead, {0}. The rest of you may want to look at that.", "We have somebody in the lead. The rest of you may want to look at that."),
        new("{0} is ahead. It's early. It's always early until it's late.", "Somebody's ahead. It's early. It's always early until it's late."),
        new("{0} has the most onions. We ask the others to breathe through their mouths.", "One of you has the most onions. We ask the others to breathe through their mouths."),
    ];

    private static readonly Line[] Trailing =
    [
        new("{0} is last. I've been there. It's quiet.", "Somebody's last. I've been there. It's quiet."),
        new("{0}, you're at the bottom. The view's the same, but nobody asks you about it.", "As for the bottom, the view's the same, but nobody asks you about it."),
        new("Spare a thought for {0}. That's one more than they've had.", "Spare a thought for whoever's last. That's one more than they've had."),
        new("{0} is having what we call a learning evening.", "One of you is having what we call a learning evening."),
        new("At the foot of the table, {0}, holding it up.", "And at the foot of the table, somebody's holding it up."),
    ];

    private static readonly Line[] Buzzed =
    [
        new("{0}. Go on, then.", "Go on, then."), new("{0}, with some confidence.", "A buzz, with some confidence."), new("That was {0}. Your answer?", "We have a buzz. Your answer?"), new("{0} is in. Quickly now.", "Somebody's in. Quickly now."), new("{0}. I admire the speed.", "I admire the speed."),
        new("It's {0}. What do you say?", "And who's this? What do you say?"), new("{0}, first on the buzzer. Now for the hard part.", "First on the buzzer. Now for the hard part."), new("{0}, let's have it.", "Let's have it."), new("{0}! You've woken the band.", "You've woken the band."), new("Yes, {0}?", "Yes?"),
        new("{0}. Think of the onions.", "Think of the onions."), new("{0} thinks they know. We'll see.", "Somebody thinks they know. We'll see."), new("{0}, over to you.", "Over to you."), new("{0}. You did mean to press that?", "You did mean to press that?"),
    ];

    private static readonly Line[] Gibbering =
    [
        new("{0}. You're sure? Say it out loud, it helps. It helps me.", "You're sure? Say it out loud, it helps. It helps me."),
        new("{0} has cracked it. Or cracked.", "Somebody's cracked it. Or cracked."),
        new("{0}, from one mumbler to another: what is it?", "From one mumbler to another: what is it?"),
        new("{0} heard something in there. Go on.", "Somebody heard something in there. Go on."),
    ];

    private static readonly Line[] AnyoneElse =
    [
        "Anyone else?", "The buzzers are open again.", "That leaves the rest of you.", "Anybody braver?", "One down. Who's next?", "It's still worth something. Not a lot.", "Would someone else like to be wrong?",
        "Back to the floor.", "Going spare, that one.", "Any advance on that?", "Somebody put them out of their misery.",
    ];

    private static readonly Line[] YourTurn =
    [
        new("Over to {0}.", "Over to you."), new("{0}, your turn.", "Your turn."), new("Perhaps {0} knows.", "Perhaps you know."), new("{0}, do better.", "You, do better."), new("Let's ask {0}.", "Let's ask you."), new("{0}, no pressure.", "No pressure."), new("And {0}?", "And you?"), new("Try it, {0}.", "Try it."),
    ];

    private static readonly Line[] TimedOut =
    [
        "Time's up. You buzzed, and then you thought. It's the other way round.",
        "Too slow. The buzzer isn't decoration.",
        "Nothing? You rang the bell and ran away.",
        "I've had livelier chats with the furniture.",
        "Out of time. We'd have waited, but we didn't want to.",
        "Silence. It's a bold answer, and it's wrong.",
        "You had five seconds and you've used them to blink.",
        "The clock's beaten you, and it only has two hands.",
        "Gone. Like the budget.",
        "I'll take that as a no.",
        "And the moment has passed. It didn't wave.",
        "That was a long nothing.",
    ];

    private static readonly Line[] TypedWrong =
    [
        "That's not it, though it was nicely spelt.",
        "No. I read it out to the band and they put their instruments down.",
        "Not that. The keyboard did its best.",
        "No. We'll frame it, but no.",
        "Wrong, and now it's in writing.",
    ];

    private static readonly Line[] DidNotKnow =
    [
        "Honest. It won't win you anything, but well done.",
        "No idea? You could host this.",
        "A pass. Very dignified.",
        "Never mind. Nobody was listening.",
        "Good. Admit it early and get home sooner.",
        "You don't know. I don't either, and I've got the card.",
    ];

    private static readonly Line[] OnionPassed =
    [
        new("Oh, an onion! {1} has passed it to {0}. {0}, you have to answer. Those are the rules, and I wrote them down.", "Oh, an onion! It's been passed. And now you have to answer. Those are the rules, and I wrote them down."),
        new("{1} hands {0} an onion. It's not a gift, {0}. Answer the question.", "You've been handed an onion. It's not a gift. Answer the question."),
        new("There goes {1}'s onion, straight to {0}. Don't cry. Answer.", "There goes an onion. Don't cry. Answer."),
        new("{0}, you've been given an onion by {1}. In some countries that's a proposal.", "You've been given an onion. In some countries that's a proposal."),
    ];

    private static readonly Line[] OnionBackfired =
    [
        new("And {1} pays for it. That's the trouble with onions. They come back.", "And somebody pays for it. That's the trouble with onions. They come back."),
        new("{1}, that was your onion, and your money.", "That was your onion, and your money."),
        new("Straight back at you, {1}. There'll be tears.", "Straight back at you. There'll be tears."),
        new("{1}, never throw an onion at someone who's done the reading.", "Never throw an onion at someone who's done the reading."),
    ];

    private static readonly Line[] OnionWorked =
    [
        new("And {1} collects. Cold. Very cold.", "And the onion pays out. Cold. Very cold."),
        new("{1} knew you wouldn't know. That's friendship, that is.", "Somebody knew you wouldn't know. That's friendship, that is."),
        new("Lovely work, {1}. Horrible, but lovely.", "Lovely work. Horrible, but lovely."),
        new("{1} takes the onions, and nobody's making eye contact.", "Somebody takes the onions, and nobody's making eye contact."),
    ];

    private static readonly Line[] SortedWell =
    [
        "That's a comeback. Would the others please look worried?",
        "Marvellous. Where's that been all evening?",
        "Very nearly perfect. We don't have a card for this.",
    ];

    private static readonly Line[] SortedSoSo =
    [
        "Some of those were right. We needn't say which.",
        "Not bad. Not good. Very much the spirit of the show.",
        "Half a triumph. I'd take it.",
    ];

    private static readonly Line[] SortedBadly =
    [
        "We apologise for the delay to this contestant.",
        "Well. That's what being last is for, I suppose.",
        "A coin would have done better, and we'd not have had to feed it.",
    ];

    private static readonly Line[] ChopRight =
    [
        new("Chop! {0} has it.", "Chop! You have it."), new("{0}, clean through.", "Clean through."), new("Yes, {0}. Very sharp.", "Yes. Very sharp."), new("{0} takes it.", "Taken."), new("That's {0}'s.", "That's yours."), new("Got it, {0}.", "Got it."), new("Sliced, {0}.", "Very neatly sliced."), new("{0}. Correct, and quick with it.", "Correct, and quick with it."),
    ];

    private static readonly Line[] ChopWrong =
    [
        new("No, {0}. Mind your fingers.", "No. Mind your fingers."), new("{0}, not that one.", "Not that one."), new("Too keen, {0}.", "You were too keen."), new("That's the wrong one, {0}. It'll cost you.", "That's the wrong one. It'll cost you."), new("No. Put the knife down, {0}.", "No. Put the knife down."), new("{0}, no.", "No."), new("Not even close, {0}.", "Not even close."), new("Ouch, {0}.", "Ouch. That'll smart."),
    ];

    private static readonly Line[] Winner =
    [
        new("{0} wins! We'll send the onions on. Leave your windows open.", "We have a winner! We'll send the onions on. Leave your windows open."),
        new("And it's {0}. Try to be gracious. We've only the one camera.", "And that's our winner. Try to be gracious. We've only the one camera."),
        new("{0} knows their onions. Nobody can take that away. We did check.", "Somebody knows their onions. Nobody can take that away. We did check."),
        new("It's {0}! Tell your family. Tell them slowly.", "We have a winner! Tell your family. Tell them slowly."),
        new("The winner is {0}. I'm as proud as my contract allows.", "That's your winner. I'm as proud as my contract allows."),
    ];

    private static readonly Line[] SignOff =
    [
        "That's all we have. That's all we've ever had. Good night.",
        "I've been Monty Shallot. I'll be him again tomorrow. Good night.",
        "Good night. Do turn the lights off. Somebody has to pay for them.",
        "Until next time, which I'm told there is. Good night.",
        "Mind how you go. The floor's still wet from the emotion.",
    ];

    private const string Tie = "It's a draw. Nobody's won, and in a way, haven't we all?";

    /// <summary>One line: as it is written on screen, and the words of its recording.</summary>
    public readonly record struct Line(string Text, string Aloud)
    {
        public static implicit operator Line(string text) => new(text, text);
    }

    private const string Chopping = "Time for The Chop. A word stands still and its matches drift by. Buzz on the right one for 2,000. Buzz on a wrong one and lose it. And nobody sees the scores until the end, for the drama.";

    /// <summary>The name of a recording: the start of a hash of its words, so a changed line needs a new one.</summary>
    public static string ClipOf(string aloud) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(aloud)))[..12];

    /// <summary>Everything Monty can say aloud, to be recorded.</summary>
    public static IReadOnlyList<string> AllAloud() =>
        new Line[][]
            {
                [Waiting, Tie, Chopping], Welcome, Next, Leading, Trailing, Buzzed, Gibbering, AnyoneElse, YourTurn, TimedOut, TypedWrong, DidNotKnow,
                OnionPassed, OnionBackfired, OnionWorked, SortedWell, SortedSoSo, SortedBadly, ChopRight, ChopWrong, Winner, SignOff,
            }
            .SelectMany(l => l).Select(l => l.Aloud)
            .Concat(OnionBank.All.SelectMany(q => q.Choices.Select(c => c.Line).Concat(q.Names.Select(n => n.Line)).Append(q.LeadIn).Append(q.Silence)))
            .Select(l => l.Trim()).Where(l => l.Length > 0).Distinct().ToList();

    /// <summary>What Monty says in this position, as written on screen.</summary>
    public static string Say(Board board, Func<Player, string> name) => string.Join(" ", Lines(board, name).Select(l => l.Text));

    /// <summary>What Monty says in this position, line by line.</summary>
    public static IReadOnlyList<Line> Lines(Board board, Func<Player, string> name) =>
        Script(board, name).Select(l => new Line(l.Text.Trim(), l.Aloud.Trim())).Where(l => l.Text.Length > 0).ToList();

    private static Line[] Script(Board board, Func<Player, string> name)
    {
        var question = KnowYourOnionsRules.QuestionNow(board);
        var (by, outcome, choice, _) = KnowYourOnionsRules.LastAnswer(board);
        var passer = KnowYourOnionsRules.Passer(board);
        int number = KnowYourOnionsRules.Number(board), step = KnowYourOnionsRules.Step(board);
        int gone = PlayerTurns.InPlay(board.Players).Count(p => KnowYourOnionsRules.IsOut(board, p));
        Line Pick(Line[] lines, int nth, Player who = Player.None, Player other = Player.None)
        {
            var line = Shuffled(lines, KnowYourOnionsRules.Seed(board))[nth % lines.Length];
            return line with { Text = string.Format(line.Text, who == Player.None ? "" : name(who), other == Player.None ? "" : name(other)) };
        }
        // What the last answer got: the choice's own joke, or a line for silence.
        Line Verdict() => outcome switch
        {
            KnowYourOnionsRules.Outcome.TimedOut => Pick(TimedOut, number + gone * 5),
            KnowYourOnionsRules.Outcome.DidNotKnow => Pick(DidNotKnow, number + gone * 3),
            _ => choice is { } c ? KnowYourOnionsRules.LineFor(board, c) : Pick(TypedWrong, number + gone),
        };

        switch (KnowYourOnionsRules.PhaseOf(board))
        {
            case KnowYourOnionsRules.Phase.Opening:
                return [Waiting];
            case KnowYourOnionsRules.Phase.Ready:
                return [number == 0 ? Pick(Welcome, 0) : Between(board, number, Pick)];
            case KnowYourOnionsRules.Phase.Listen:
                return outcome == KnowYourOnionsRules.Outcome.None ? [question?.LeadIn ?? ""] : [Verdict(), Pick(AnyoneElse, number + gone * 7)];
            case KnowYourOnionsRules.Phase.Everyone:
                return [question?.LeadIn ?? ""];
            case KnowYourOnionsRules.Phase.Answer when passer != Player.None:
                return [Pick(OnionPassed, (int)passer, KnowYourOnionsRules.Answering(board), passer)];
            case KnowYourOnionsRules.Phase.Answer when KnowYourOnionsRules.IsTimed(board):
                return [KnowYourOnionsRules.RoundOf(board) == Round.Mangled
                    ? Pick(Gibbering, number + gone, KnowYourOnionsRules.Answering(board)) : Pick(Buzzed, number + gone * 6, KnowYourOnionsRules.Answering(board))];
            case KnowYourOnionsRules.Phase.Answer:
                bool chop = KnowYourOnionsRules.RoundOf(board) == Round.Chop;
                return (chop ? step == 0 : gone == 0) ? [question?.LeadIn ?? "", Pick(YourTurn, number + step, KnowYourOnionsRules.Answering(board))]
                    : [chop ? "" : Verdict(), Pick(YourTurn, number + step + gone * 3, KnowYourOnionsRules.Answering(board))];
            case KnowYourOnionsRules.Phase.Reveal when KnowYourOnionsRules.RoundOf(board) == Round.ThisThat:
                int right = KnowYourOnionsRules.Passing(board);
                return [question?.Names.LastOrDefault()?.Line ?? "", Pick(right >= 6 ? SortedWell : right <= 2 ? SortedBadly : SortedSoSo, 0)];
            case KnowYourOnionsRules.Phase.Reveal:
                if (outcome == KnowYourOnionsRules.Outcome.None) return [question?.Silence ?? ""];
                return passer == Player.None ? [Verdict()] : [Verdict(), Pick(outcome == KnowYourOnionsRules.Outcome.Right ? OnionBackfired : OnionWorked, (int)passer, by, passer)];
            case KnowYourOnionsRules.Phase.Sort:
                return [step == 0 ? question?.LeadIn ?? "" : question?.Names[step - 1].Line ?? ""];
            case KnowYourOnionsRules.Phase.Chop:
                return step == 0 && KnowYourOnionsRules.Passing(board) == 0 && gone == 0 ? [question?.LeadIn ?? ""] : [];
            case KnowYourOnionsRules.Phase.Chopped:
                return [Pick(outcome == KnowYourOnionsRules.Outcome.Right ? ChopRight : ChopWrong, step + (int)by, by)];
            default:
                var seats = PlayerTurns.InPlay(board.Players).OrderByDescending(p => KnowYourOnionsRules.Score(board, p)).ToList();
                bool tied = KnowYourOnionsRules.Score(board, seats[0]) == KnowYourOnionsRules.Score(board, seats[1]);
                return [tied ? Tie : Pick(Winner, 0, seats[0]), Pick(SignOff, 0)];
        }
    }

    private delegate Line Picker(Line[] lines, int nth, Player who = Player.None, Player other = Player.None);

    // Between questions: mostly a word to move on, now and then one on the scores.
    private static Line Between(Board board, int number, Picker pick)
    {
        var seats = PlayerTurns.InPlay(board.Players).OrderByDescending(p => KnowYourOnionsRules.Score(board, p)).ToList();
        bool clear = KnowYourOnionsRules.Score(board, seats[0]) > KnowYourOnionsRules.Score(board, seats[1]);
        bool last = KnowYourOnionsRules.Score(board, seats[^1]) < KnowYourOnionsRules.Score(board, seats[^2]);
        if (number == KnowYourOnionsRules.Questions(board))
            return Chopping;
        return number % 3 == 0 && clear ? pick(Leading, number / 3, seats[0])
            : number % 3 == 1 && number > 1 && last ? pick(Trailing, number / 3, seats[^1])
            : pick(Next, number);
    }

    private static Line[] Shuffled(Line[] lines, int seed)
    {
        var copy = lines.ToArray();
        new Random(seed ^ lines.Length * 7919).Shuffle(copy);
        return copy;
    }
}
