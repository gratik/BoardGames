using System;
using System.Linq;
using BoardGames.App.Core.Models;
using BoardGames.App.Core.Services;

namespace BoardGames.App.Core.Quiz;

/// <summary>
/// What Monty Shallot says between and around the questions (their own jokes are in <c>onions.txt</c>).
/// Each list is shuffled by the show's seed and used in order, so no line comes round twice in a show, and
/// a replay says the same again. In the lines, {0} is the player concerned and {1} another.
/// </summary>
public static class OnionScript
{
    private const string Waiting = "Good evening. I'm Monty Shallot, and this is Know Your Onions. We go on air when somebody presses the button. Take your time. I have.";

    private static readonly string[] Welcome =
    [
        "Good evening, and welcome to Know Your Onions, the show that comes on when you can't find the remote.",
        "Good evening. I'm Monty Shallot. The part you're about to enjoy is what they had left.",
        "Welcome to the show. We asked for bright lights and big prizes, and there's one light.",
        "Good evening. Our prize tonight is onions. We'd like to thank the greengrocer, and he'd like them back.",
        "Welcome. Fingers on buzzers, please. Not that one, madam, that's the fire alarm.",
        "Good evening. If you're watching at home, you've made the same mistakes I have.",
    ];

    private static readonly string[] Next =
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

    private static readonly string[] Leading =
    [
        "{0} is in front. Somebody has to be.",
        "{0} leads. Try not to let it change you.",
        "{0} is winning, which I find as strange as you do.",
        "In the lead, {0}. The rest of you may want to look at that.",
        "{0} is ahead. It's early. It's always early until it's late.",
        "{0} has the most onions. We ask the others to breathe through their mouths.",
    ];

    private static readonly string[] Trailing =
    [
        "{0} is last. I've been there. It's quiet.",
        "{0}, you're at the bottom. The view's the same, but nobody asks you about it.",
        "Spare a thought for {0}. That's one more than they've had.",
        "{0} is having what we call a learning evening.",
        "At the foot of the table, {0}, holding it up.",
    ];

    private static readonly string[] Buzzed =
    [
        "{0}. Go on, then.", "{0}, with some confidence.", "That was {0}. Your answer?", "{0} is in. Quickly now.", "{0}. I admire the speed.",
        "It's {0}. What do you say?", "{0}, first on the buzzer. Now for the hard part.", "{0}, let's have it.", "{0}! You've woken the band.", "Yes, {0}?",
        "{0}. Think of the onions.", "{0} thinks they know. We'll see.", "{0}, over to you.", "{0}. You did mean to press that?",
    ];

    private static readonly string[] Gibbering =
    [
        "{0}. You're sure? Say it out loud, it helps. It helps me.",
        "{0} has cracked it. Or cracked.",
        "{0}, from one mumbler to another: what is it?",
        "{0} heard something in there. Go on.",
    ];

    private static readonly string[] AnyoneElse =
    [
        "Anyone else?", "The buzzers are open again.", "That leaves the rest of you.", "Anybody braver?", "One down. Who's next?", "It's still worth something. Not a lot.", "Would someone else like to be wrong?",
        "Back to the floor.", "Going spare, that one.", "Any advance on that?", "Somebody put them out of their misery.",
    ];

    private static readonly string[] YourTurn =
    [
        "Over to {0}.", "{0}, your turn.", "Perhaps {0} knows.", "{0}, do better.", "Let's ask {0}.", "{0}, no pressure.", "And {0}?", "Try it, {0}.",
    ];

    private static readonly string[] TimedOut =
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

    private static readonly string[] TypedWrong =
    [
        "That's not it, though it was nicely spelt.",
        "No. I read it out to the band and they put their instruments down.",
        "Not that. The keyboard did its best.",
        "No. We'll frame it, but no.",
        "Wrong, and now it's in writing.",
    ];

    private static readonly string[] DidNotKnow =
    [
        "Honest. It won't win you anything, but well done.",
        "No idea? You could host this.",
        "A pass. Very dignified.",
        "Never mind. Nobody was listening.",
        "Good. Admit it early and get home sooner.",
        "You don't know. I don't either, and I've got the card.",
    ];

    private static readonly string[] OnionPassed =
    [
        "Oh, an onion! {1} has passed it to {0}. {0}, you have to answer. Those are the rules, and I wrote them down.",
        "{1} hands {0} an onion. It's not a gift, {0}. Answer the question.",
        "There goes {1}'s onion, straight to {0}. Don't cry. Answer.",
        "{0}, you've been given an onion by {1}. In some countries that's a proposal.",
    ];

    private static readonly string[] OnionBackfired =
    [
        "And {1} pays for it. That's the trouble with onions. They come back.",
        "{1}, that was your onion, and your money.",
        "Straight back at you, {1}. There'll be tears.",
        "{1}, never throw an onion at someone who's done the reading.",
    ];

    private static readonly string[] OnionWorked =
    [
        "And {1} collects. Cold. Very cold.",
        "{1} knew you wouldn't know. That's friendship, that is.",
        "Lovely work, {1}. Horrible, but lovely.",
        "{1} takes the onions, and nobody's making eye contact.",
    ];

    private static readonly string[] SortedWell =
    [
        "That's a comeback. Would the others please look worried?",
        "Marvellous. Where's that been all evening?",
        "Very nearly perfect. We don't have a card for this.",
    ];

    private static readonly string[] SortedSoSo =
    [
        "Some of those were right. We needn't say which.",
        "Not bad. Not good. Very much the spirit of the show.",
        "Half a triumph. I'd take it.",
    ];

    private static readonly string[] SortedBadly =
    [
        "We apologise for the delay to this contestant.",
        "Well. That's what being last is for, I suppose.",
        "A coin would have done better, and we'd not have had to feed it.",
    ];

    private static readonly string[] ChopRight =
    [
        "Chop! {0} has it.", "{0}, clean through.", "Yes, {0}. Very sharp.", "{0} takes it.", "That's {0}'s.", "Got it, {0}.", "Sliced, {0}.", "{0}. Correct, and quick with it.",
    ];

    private static readonly string[] ChopWrong =
    [
        "No, {0}. Mind your fingers.", "{0}, not that one.", "Too keen, {0}.", "That's the wrong one, {0}. It'll cost you.", "No. Put the knife down, {0}.", "{0}, no.", "Not even close, {0}.", "Ouch, {0}.",
    ];

    private static readonly string[] Winner =
    [
        "{0} wins! We'll send the onions on. Leave your windows open.",
        "And it's {0}. Try to be gracious. We've only the one camera.",
        "{0} knows their onions. Nobody can take that away. We did check.",
        "It's {0}! Tell your family. Tell them slowly.",
        "The winner is {0}. I'm as proud as my contract allows.",
    ];

    private static readonly string[] SignOff =
    [
        "That's all we have. That's all we've ever had. Good night.",
        "I've been Monty Shallot. I'll be him again tomorrow. Good night.",
        "Good night. Do turn the lights off. Somebody has to pay for them.",
        "Until next time, which I'm told there is. Good night.",
        "Mind how you go. The floor's still wet from the emotion.",
    ];

    private const string Tie = "It's a draw. Nobody's won, and in a way, haven't we all?";

    /// <summary>What Monty says in this position.</summary>
    public static string Say(Board board, Func<Player, string> name)
    {
        var question = KnowYourOnionsRules.QuestionNow(board);
        var (by, outcome, choice, _) = KnowYourOnionsRules.LastAnswer(board);
        var passer = KnowYourOnionsRules.Passer(board);
        int number = KnowYourOnionsRules.Number(board), step = KnowYourOnionsRules.Step(board);
        int gone = PlayerTurns.InPlay(board.Players).Count(p => KnowYourOnionsRules.IsOut(board, p));
        string Pick(string[] lines, int nth, Player who = Player.None, Player other = Player.None) =>
            string.Format(Shuffled(lines, KnowYourOnionsRules.Seed(board))[nth % lines.Length], who == Player.None ? "" : name(who), other == Player.None ? "" : name(other));
        // What the last answer got: the choice's own joke, or a line for silence.
        string Verdict() => outcome switch
        {
            KnowYourOnionsRules.Outcome.TimedOut => Pick(TimedOut, number + gone * 5),
            KnowYourOnionsRules.Outcome.DidNotKnow => Pick(DidNotKnow, number + gone * 3),
            _ => choice is { } c ? KnowYourOnionsRules.LineFor(board, c) : Pick(TypedWrong, number + gone),
        };

        switch (KnowYourOnionsRules.PhaseOf(board))
        {
            case KnowYourOnionsRules.Phase.Opening:
                return Waiting;
            case KnowYourOnionsRules.Phase.Ready:
                return number == 0 ? Pick(Welcome, 0) : Between(board, number, Pick);
            case KnowYourOnionsRules.Phase.Listen:
                return outcome == KnowYourOnionsRules.Outcome.None ? question?.LeadIn ?? "" : $"{Verdict()} {Pick(AnyoneElse, number + gone * 7)}";
            case KnowYourOnionsRules.Phase.Everyone:
                return question?.LeadIn ?? "";
            case KnowYourOnionsRules.Phase.Answer when passer != Player.None:
                return Pick(OnionPassed, (int)passer, KnowYourOnionsRules.Answering(board), passer);
            case KnowYourOnionsRules.Phase.Answer when KnowYourOnionsRules.IsTimed(board):
                return KnowYourOnionsRules.RoundOf(board) == Round.Mangled
                    ? Pick(Gibbering, number + gone, KnowYourOnionsRules.Answering(board)) : Pick(Buzzed, number + gone * 6, KnowYourOnionsRules.Answering(board));
            case KnowYourOnionsRules.Phase.Answer:
                bool chop = KnowYourOnionsRules.RoundOf(board) == Round.Chop;
                return (chop ? step == 0 : gone == 0) ? $"{question?.LeadIn} {Pick(YourTurn, number + step, KnowYourOnionsRules.Answering(board))}"
                    : $"{(chop ? "" : Verdict() + " ")}{Pick(YourTurn, number + step + gone * 3, KnowYourOnionsRules.Answering(board))}";
            case KnowYourOnionsRules.Phase.Reveal when KnowYourOnionsRules.RoundOf(board) == Round.ThisThat:
                int right = KnowYourOnionsRules.Passing(board);
                return $"{question?.Names.LastOrDefault()?.Line} {Pick(right >= 6 ? SortedWell : right <= 2 ? SortedBadly : SortedSoSo, 0)}";
            case KnowYourOnionsRules.Phase.Reveal:
                if (outcome == KnowYourOnionsRules.Outcome.None) return question?.Silence ?? "";
                string tail = passer == Player.None ? "" : " " + Pick(outcome == KnowYourOnionsRules.Outcome.Right ? OnionBackfired : OnionWorked, (int)passer, by, passer);
                return Verdict() + tail;
            case KnowYourOnionsRules.Phase.Sort:
                return step == 0 ? question?.LeadIn ?? "" : question?.Names[step - 1].Line ?? "";
            case KnowYourOnionsRules.Phase.Chop:
                return step == 0 && KnowYourOnionsRules.Passing(board) == 0 && gone == 0 ? question?.LeadIn ?? "" : "";
            case KnowYourOnionsRules.Phase.Chopped:
                return Pick(outcome == KnowYourOnionsRules.Outcome.Right ? ChopRight : ChopWrong, step + (int)by, by);
            default:
                var seats = PlayerTurns.InPlay(board.Players).OrderByDescending(p => KnowYourOnionsRules.Score(board, p)).ToList();
                bool tied = KnowYourOnionsRules.Score(board, seats[0]) == KnowYourOnionsRules.Score(board, seats[1]);
                return $"{(tied ? Tie : Pick(Winner, 0, seats[0]))} {Pick(SignOff, 0)}";
        }
    }

    private delegate string Picker(string[] lines, int nth, Player who = Player.None, Player other = Player.None);

    // Between questions: mostly a word to move on, now and then one on the scores.
    private static string Between(Board board, int number, Picker pick)
    {
        var seats = PlayerTurns.InPlay(board.Players).OrderByDescending(p => KnowYourOnionsRules.Score(board, p)).ToList();
        bool clear = KnowYourOnionsRules.Score(board, seats[0]) > KnowYourOnionsRules.Score(board, seats[1]);
        bool last = KnowYourOnionsRules.Score(board, seats[^1]) < KnowYourOnionsRules.Score(board, seats[^2]);
        if (number == KnowYourOnionsRules.Questions(board))
            return "Time for The Chop. A word stands still and its matches drift by. Buzz on the right one for 2,000. Buzz on a wrong one and lose it. And nobody sees the scores until the end, for the drama.";
        return number % 3 == 0 && clear ? pick(Leading, number / 3, seats[0])
            : number % 3 == 1 && number > 1 && last ? pick(Trailing, number / 3, seats[^1])
            : pick(Next, number);
    }

    private static string[] Shuffled(string[] lines, int seed)
    {
        var copy = lines.ToArray();
        new Random(seed ^ lines.Length * 7919).Shuffle(copy);
        return copy;
    }
}
