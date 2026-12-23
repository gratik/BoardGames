# Quiz games: the plan

Barry asked for two quiz games on 2026-12-23, to be the next items built: one like an open-source Trivial Pursuit, and one like the old PC game *You Don't Know Jack*, a quiz show with humour. This is the detailed plan; the tick list is in the [roadmap](roadmap.md). Nothing here is built yet. Numbers marked *to measure* are starting points to settle by playing computer-only games.

| | **Six Feathers** (trivia board game) | **Know Your Onions** (comedy quiz show) |
|---|---|---|
| Feels like | An evening round the table | A daft TV show with a rude-ish host |
| Players | 2 to 6, computers included | 2 to 4, computers included |
| Turn or race | Turns | First to buzz |
| Questions | A large bank of plain ones | A small bank, each written with its own jokes |
| Hardest part | Good, correct questions | Being funny, and fair buzzing |

As with the other versions of popular games, only the way of playing is borrowed. The names, boards, art, segment names, host and every line of script are ours. A web search on 2026-12-23 found no board or video game under either name; that is not a trademark search. The working names are easy to change until the first commit.

## Six Feathers

You are a young owl. Win a feather in each of six subjects, then fly home to the roost and answer one last question.

### Board

A woodland seen from above. It is deliberately not a spoked wheel with wedges, which is the look of the original.

- **Outer ring, 36 spaces**: 6 nests (one per subject, every sixth space), 24 subject spaces (4 per subject) and 6 *Second wind* spaces (roll again, no question).
- **Six branches, 1 space each**, from each nest to the inner ring: *Your choice*, where you pick the subject.
- **Inner ring, 12 subject spaces** (2 per subject), joined to **the roost** in the middle at three places.
- That is 55 spaces. A 16×16 `Board` holds them, with the turn, the die, each player's feathers and the secret question in the cells left over.

### Subjects

Places, The past, Nature and science, Books and art, Screen and music, Games and sport. Each has a colour, a symbol and its name, so nothing depends on colour alone.

### Turn

1. Roll one die. Every space exactly that many steps away is ringed; you may set off in any direction but not double back within a roll. Click one.
2. Answer a question on that space's subject: four choices, 30 seconds (or no timer).
3. **Right**: roll again, up to three questions a turn, so nobody sits out for long. On a nest, a right answer also wins that feather.
4. **Wrong or out of time**: the right answer is shown and the turn passes.
5. **With all six feathers**, head for the roost. You need not land on it exactly. The next player picks the subject of your last question; a computer picks the subject you have done worst in. Right wins the game. Wrong, and you try again next turn from the roost, on a newly picked subject.

**Lengths** (the variant): *Full*, six feathers; *Short*, any three feathers. Aim for about 20 minutes for a two-player Short game (*to measure*).

### Computer players

A computer "knows" each question with a chance that depends on its level and the question's difficulty. It never does better by looking at the answer. When it doesn't know, it guesses one of the four.

| | Easy question | Medium question | Hard question |
|---|---|---|---|
| Easy player | 55% | 30% | 10% |
| Medium player | 75% | 50% | 25% |
| Hard player | 92% | 75% | 50% |

These are *to measure*. Each computer also has one strong and one weak subject. Medium moves towards the nearest nest it needs; Hard looks two rolls ahead and weighs its strong subjects.

### On screen

3D woodland board with owl pieces whose won feathers show in their wings. The question is an ordinary HTML panel, not 3D text, so it is readable on a phone, works with a screen reader and scales with the browser's text size.

## Know Your Onions

*To know your onions* is an old phrase for knowing your subject. You are contestants on a cheap late-night quiz show whose host, **Monty Shallot**, would rather be elsewhere. The questions are real; the way they are asked isn't.

### A show

- **Full show**: 10 questions, then the final. **Short show**: 5 and the final.
- A question is worth 1,000 *onions* in the first half and 2,000 in the second. Its value falls steadily to half over 15 seconds.
- **First to buzz answers**, within 5 seconds. Right wins the current value; wrong or silent loses it, and the others may then buzz. Scores can go below zero.
- **Pass the onion**: once per show each player may hand their onion to a rival before anyone buzzes. The rival must answer within 8 seconds. If they are wrong they lose the value and you gain it; if they are right it is the other way round.

### Rounds

A full show has 6 straight questions, 2 Mangled, 1 The Fib and 1 This, That or Both, in a shuffled order that never opens with a special round. A short show has 3 straight, 1 Mangled and 1 This, That or Both.

| Round | How it works | Example |
|---|---|---|
| **Straight question** | General knowledge asked from an odd angle, four choices | See the sample below |
| **Mangled** | A title written as words that only sound like it. Two hints appear as the value falls; buzz, then pick from four | "Juror Sick Bark". Hint: a film. Hint: dinosaurs, poor fencing. (*Jurassic Park*) |
| **The Fib** | Three are true, one is made up. Find the made-up one | Which was never an Olympic event: tug of war, town planning, rope climbing, competitive ironing? (Ironing) |
| **This, That or Both** | Whoever is last plays alone: 7 names, 5 seconds each (planned as 30 seconds in all), a fifth of the question's value won or lost on each | Shakespeare character, moon of Uranus, or both? Puck (both), Umbriel (moon), Hamlet (character), Titania (both), Belinda (moon), Juliet (both), Macbeth (character) |
| **The Chop** (the final) | A linking clue, then 7 prompts. Possible matches drift past one at a time; hit your buzzer on the right one. 2,000 won or lost each time, scores hidden until the end | Clue: *capital cities*. Prompt: *Australia*. Past go Sydney, Melbourne, **Canberra**… |

### Tone, with a sample

Dry, silly and British. Monty mocks the answer, the show and himself; he doesn't mock who a player is. Suitable for a family: no swearing, no jokes about tragedies, groups of people or living private individuals. The jokes sit around the facts and never change them.

> **Monty**: This next one is military history, so do sit up straight.
>
> **In 1932 Australia sent soldiers with machine guns against an opponent, and is generally agreed to have lost. To whom?**
>
> 1. Rabbits: *"No. The rabbits won a different one."*
> 2. **Emus**: *"Correct. Twenty thousand birds, no generals, and a better press office."*
> 3. New Zealand: *"That's just the rugby."*
> 4. Kangaroos: *"They'd have settled it with boxing."*
>
> **Nobody buzzes**: *"Silence. Which, tactically, is more than the army managed."*

So every question carries its own script: a lead-in, the question, four choices, **a line for each choice**, a line for silence, the fact behind it and the source. That is where the humour comes from, and it is why the bank is written by hand and not imported. Around it sits a general script of about 200 lines (openings, someone passing the onion, a comeback, a terrible score, the sign-off), picked by the state of the game in the way `Commentator` does, never repeating a line within a show.

Captions are always on. A **voice** can be switched on, using the browser's built-in speech (`speechSynthesis`), so there are no recordings to store; it is off to begin with, because its quality varies by device. The game never waits on the voice.

### Buzzing

- **Pass and play**: one key each at a shared keyboard (Q, P, Z, M), or a large button in each corner of a touch screen. Keys are shown on the podiums.
- **Online**: everyone has their own buzzer. The server's order of arrival decides, so a slow connection is a small handicap; the help says so.
- **Computers** draw a buzz time and whether they know the answer when the question appears. Easy waits about 9 seconds, Medium 6, Hard 4, each varying (*to measure*). They answer Mangled questions more slowly.
- **Untimed**, for anyone who wants it: no falling value, and players answer in turn. This is also the accessible way to play, along with the reduced-motion setting, where matches in The Chop change in place without drifting.

### On screen

A small 3D studio: a podium for each player with name, score and onion, a big screen, a curtain, and Monty as an off-stage voice with a caption bar, so no character needs animating. Question text is the same HTML panel as Six Feathers. Sting, buzzer and ticking sounds are generated in `sound.js` like the rest.

## Where the questions come from

### Six Feathers

| Source | Licence | View |
|---|---|---|
| [Open Trivia Database](https://opentdb.com/api_config.php) | CC BY-SA 4.0 | **Main source.** User-written, 24 categories that map onto our six subjects, with a difficulty on each. No key needed; 50 questions a call, one call every 5 seconds |
| The app's own data (`Countries`, `GameOrigins`) and new ones written for it | Ours | **Second source**: where and when games come from, for Games and sport |
| [OpenTriviaQA](https://github.com/uberspot/OpenTriviaQA) | CC BY-SA 4.0 in its README | **Not used unless we run short.** Its 22 files hold about 49,700 questions, of which about 35,800 passed a quick shape check on 2026-12-23, but some have nonsense choices, and its README says only that they were "gathered", not from where |

- **Launch size**: 1,195 questions, at least 183 a subject, mixed in difficulty. *Done 2026-12-23.*
- **Copied in once, not fetched while playing**: the bank is a plain text file, `Core/Quiz/questions.tsv`, one question a line, so any question can be read, corrected or dropped by editing it. The site could not be reached from the build machine, so the questions came from a copy shared in December 2024 (see `Core/Quiz/CREDITS.md`).
- **Filter**: four different choices; question up to 160 characters, choices up to 45; no true/false; nothing that goes stale ("the current…", "the latest…"); no repeats or offensive content. Then every question is read, and doubtful answers are checked or dropped.
- **Licence**: the bank keeps its CC BY-SA licence in its own file, with a `CREDITS.md` next to it and a credit in the game's help. Anyone may reuse our edited bank on the same terms. My reading is that this covers the question file and not the app's code; that is not legal advice.

### Know Your Onions

All written for the app, each fact with a source link stored beside it. Launch size: 120 straight, 32 Mangled, 16 Fibs, 16 This, That or Both, and 16 finals. That is 16 full shows before any special round repeats. More can be added later as packs without touching the code.

### Both

- Each question has a permanent number that is never reused, so saved games and replays keep working as banks grow.
- Questions already seen are to be remembered in the browser and come back only when the unseen ones run out (*not built yet: see the backlog*).
- A **"Report this question"** button copies its number and text for Barry. Nothing is sent anywhere (*not built yet: see the backlog*).

## How it fits the engine

The first three are shared, so they are built with Six Feathers.

1. **Question bank** (`Core/Quiz/`): loads the embedded file as `WordList` does; picks by subject, difficulty and what has been seen. Tests check every entry: four different choices, one right answer, lengths, unique numbers, a source for each Know Your Onions fact.
2. **Asking is a move.** The move carries the question's number and the order of the choices, so replays, saved games and online rooms all show the same question. This is how shakes and deals already work. The question's number and right answer sit in cells that are never sent to the browser until the answer is in, and both games join `PieceVisibility.HidesInformation`.
3. **Question panel** (`QuizPanel.razor`): question, choices (keys 1 to 4), timer bar, result and fact. New to the app, since boards so far only hold short text in cells.
4. **Timers.** Rules have no clock, so whoever hosts the game (the page, or the online room) plays a "time's up" move when the time runs out. `GameClock` isn't reused: it is a whole-game clock for two players.
5. **Acting out of turn** (Know Your Onions only). Today the engine and `OnlineRoom.MoveAsync` accept moves only from the player whose turn it is. A new optional interface lets a ruleset accept a move from any seat, with the seat and the time taken stored in the move, so replays stay exact. The server checks that the seat in the move is the sender's. This is the riskiest change, so it comes first in that game and gets its own tests, including two buzzes arriving together.
6. **Turned off in both**: undo and hints, which would give answers away.

Each also needs the usual pieces in [Adding a game](adding-a-game.md): catalogue entry, help, history, tutorial, still, world tour and timeline entry (as families of the 1979 and 1995 originals; check the dates when building), sounds, accessible labels and tests. A new start-screen kind, **Quiz**, holds both.

## Build order

Six Feathers goes first: it takes turns, so it fits the engine as it stands, and it builds the question bank and panel that the second game needs. Each step is its own commit, with the game kept off the start screen until it is playable.

1. Question bank and the first 1,195 questions. *Done 2026-12-23.*
2. Six Feathers rules, computer players and tests; measure lengths and levels. *Done 2026-12-23.*
3. Six Feathers question panel, 3D board, help and the rest; then live. *Done 2026-12-23.*
4. A sample of 10 Know Your Onions questions for Barry to judge the humour, before the rest are written. *Approved 2026-12-23.*
5. Acting out of turn, in the engine and online. *Done 2026-12-23 (`IHostedPlay`).*
6. Know Your Onions rules, rounds, computer players and tests. *Done 2026-12-23.*
7. The rest of the script and questions. *106 questions 2026-12-23; more are on the roadmap.*
8. Studio, sounds, voice, help and the rest; then live. *Done 2026-12-23.*

## Left for later

To go in the roadmap's "Rules left out" list when each game is built:

- **Six Feathers**: typing the answer rather than choosing it; teams; choosing question packs; unlimited rolls while you keep answering correctly (ours stops at three questions); landing on the centre by exact roll.
- **Know Your Onions**: typed answers for Mangled; everyone answering privately at once online, rather than racing to buzz; more than four players; recorded voices.
