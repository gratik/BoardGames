# Handhelds and tabletops

Our own versions of the pocket LCD games of the 1980s: most have one player against the clock, two or four buttons and three misses. They borrow how a game plays; the names, stories and drawings are ours. Some, such as Low Tide, are new games altogether; those have no `like`.

They are **not** board games to the app. They have no turns, so they are not in `GameCatalog` and have no `IGameRules`. They run wholly in the browser on a plain page of their own (`wwwroot/handhelds/index.html`), outside Blazor, so a dropped connection can't interrupt one. The start screen's **Handhelds & tabletops** tab (`HandheldShelf.razor`) links to them with `target="_top"`, or Blazor's router would take the click.

| File | What it does |
|------|--------------|
| `rules.js` | `Game`, which every game extends: beats, pace, score, misses, the hold after a miss. No browser in it, so tests can play it |
| `lcd.js` | The screen: SVG segments switched on and off, the digits, and the helpers for drawing (`ink` dark, `gap` see-through) |
| `beeps.js` | The piezo speaker. Follows the app's Mute and Effects settings |
| `main.js` | The console: buttons, keys, taps, clock, pause, best scores (`bg_handhelds_v1`, so they are in the progress file) |
| `games/*.js` | One game each: its rules and its drawings |

## How a game works

- **Beats.** Things jump from one printed place to the next every `beatMs()`. `pace(slow, quick)` shortens it with the score and eases off after each hundred. `crowd(few, many)` says how many things may be on the move.
- **Catching is kind.** A thing that has come down waits a whole beat, and is caught if you are there at any point in it.
- **Never unfair.** Before anything new sets off, `reachable` checks that everything it will need leaves time to get there from everything already coming. Where one thing depends on another (a tilting plank, waves and shells), `wayThrough` searches ahead for a way to do it all with one move a beat instead. `keepsClear` answers the other question, whether there is a way to stay out of trouble until it has passed. A test plays each ordinary score game to 1,200 points with a quick player who must never miss.
- **Misses** hold everything still for a second and a half and flash what happened. Three end the game; all are forgiven at 200 and 500.
- **`advise()`** says which button a good player would press now, or null. The demo behind the clock uses it, and so do the tests.
- **Every place is a segment.** Everything that can ever show is drawn once and shows faintly when off, so `lit()` just lists ids. Tests check that every id lit is drawn and that everything drawn can show.

## Buttons

A game has two buttons (`left`, `right`) unless it says `pad: 'corners'`, which gives it four: `ul`, `ll`, `ur`, `lr` (upper or lower, left or right). A corner game keeps where it is in `this.corner`, so that the arrow keys can change the side or the height alone. Two more ways to use four buttons: `pad: 'lifts'` for two workers who go up and down, one each side, and `pad: 'rows'` for an upper and a lower row that slide left and right. The buttons have the same four names. `pad: 'bat'` is for one player with a swing: `up`, `down` and `hit`. `pad: 'arrows'` is for one who goes every way: `left`, `right`, `up` and `down`. The console handles buttons, keys and taps for them all.

Some originals have a lucky spell at 200 and 500 points for a player without a miss. A game gets one with `get chanceMs()`, and does what it likes while `this.chance` is above 0. The score blinks meanwhile. With misses, they are forgiven instead, as in every game. A game whose original forgave at other scores says so with `get forgivenAt()`, and with `forgiven`, the line for the page. One that scores by the ten sets `get progress()`, or it would speed up ten times too soon.

Spill the Beans uses `pad: 'pull'`. The left thumb moves the mole and the right thumb pulls. The arrow keys move and Enter pulls. Space still pauses. Tap the middle third to pull. The game checks the lift route to the handles before sending beans to a full hopper. Each pair of scoops visits both sides in random order.

Bats in the Belfry and Pop Goes the Weasel use `pad: 'jump'` and `pad: 'flap'`. They share the Pull layout. Up, Enter and the middle third work the action button. The first press in a beat chooses the move for that beat.

With `arrows: false`, corners only take direct presses (Q, A, P and L). The memory game sets `memory: true`. It counts three misses across all rows without forgiveness. Tests play whole growing rows in Game A and go to 1,200 in Game B.

Pie Noon sets `pad: 'duel'` and `target: 99`. W and S play the left baker. Up and Down play the right one. Both sides play the left baker in Game A. Each pointer acts on contact. The first choice on each side stands. Early choices take effect together when the signs appear. A simultaneous dodge beats a throw on different numbers. On matching numbers, throws within 32 ms score 1 point each. Two simultaneous mistakes pay both players. A guess before the signs go up scores 2 if it is right and gives away 3 if it is wrong (our own rule: at the ordinary prices, throwing blind every time won every game). Both can reach 99 together for a draw.

`Screen.duel` gives each baker two clock digits. Omit `misses` from the drawing to leave out the marks. The game ends at the target. Tests check the race instead of three misses. `Game.record` normally returns the score. Pie Noon returns the winning margin for a solo win and null otherwise.

A card table (`pad: 'cards'`) has buttons with words on them. A game that turns on luck says `luck: true`: it has no misses, and the tests for quick players leave it out, so it needs tests of its own.

Hose There? uses `pad: 'hose'`. W and S move the hedgehog up and down. The left and right arrows move the otter. The upper screen splits left and right for taps. The lower one splits at its own middle, below the hinge.

## Tall colour screens

Set `tall: true` for one 300 by 480 pane without a hinge. The case uses the same height limits as two screens. The card centres the pane on the plate colour. Draw the tinted bands and a sign for each in `print`. Leave the moving shapes in dark ink.

## Two screens

`screens: 2` puts a second screen under the first. It is one drawing, 480 by 612: the upper screen is y 0 to 300, the lower one starts at `LOWER` (312), and the hinge covers what lies between.

Bill Collector and Let Sleeping Bears Lie set `freshFrame` so the console starts timing from the moment play resumes. The bears set `demoLimit` to 1,500 so the demo reaches the moving wall. Their `idleMs` gives the test time for three full 40-second mazes and all three holds. Their misses are never forgiven. The maze tests visit every layout and reflection.

## Tabletops

The tabletop machines (`wwwroot/tabletops/`) have a joystick, two big buttons and a glowing coloured display. They are our own games in the spirit of the early-1980s machines, not copies of any. They share the handhelds' `Game`, beeps and best scores (`scores.js`), and have a page, console (`main.js`) and display of their own.

- **The display** (`glow.js`) is a vacuum fluorescent one: every shape has a fixed place and one colour out of five, and `lit()` lists what is on. It is a canvas, because hundreds of glowing SVG shapes would be slow. `places()` gives the shapes; overlaps cut holes in them.
- **`machine.js`** has `Machine`, which every tabletop game extends: the joystick, timers beside the beat, and an extra life at 1,000. `drops` names the second button.
- **The joystick** calls `lean(dx, dy)`, -1, 0 or 1 each way, for as long as it is held. `firing` is true while Fire is down; `press('drop')` is the second button.
- **`advise()`** returns `{ dx, dy, drop }`. The machine plays itself with it until someone presses a skill button.
- `tests/handhelds/tabletops.test.mjs` plays every game listed in `tabletops/games.js`; `HandheldCatalog.Tabletops` lists them for the start screen.

## Vectrex-style vector games

The vector console (`wwwroot/vectrex/`) is a separate plain page with a tall 3:4 canvas. `vector.js` draws
every frame from lines, with a short phosphor fade, glow and a translucent colour overlay. The stick is
analogue, and the deck has the console's four buttons in a row. Its games use `star-sapper.js` as the first
example: continuous physics and browser-free rules in `games/`, with `main.js` handling controls, demo play,
pause, sound and best scores.

Each release is an original game in the style of a Vectrex game. It may closely follow the play and controls,
but not copy the original's name, art, characters or code. `HandheldCatalog.Vectrex` lists the cards in the
same order as `vectrex/games.js`. The shared `render-handhelds.mjs` script makes their 640 by 400 previews.

## Adding a handheld

1. `games/your-game.js`, as `flying-lessons.js` (or `beaver-bridge.js` for four corners): a class with `beatMs`, `beat`, `button`, `restart`, `lit` and `advise`, an `art()` and the facts (name, plate colour, how to play, `still` for the card's picture).
2. Add it to `games.js` and, in the same order, to `Core/Handhelds/HandheldCatalog.cs` with the same words.
3. Picture: run the app in Development mode (so static assets aren't fingerprinted and dynamic `import('/handhelds/games.js')` resolves), then run `tools/render-previews/render-handhelds.mjs`. For example in PowerShell:
   ```powershell
   $env:ASPNETCORE_ENVIRONMENT = "Development"
   node tools/render-previews/render-handhelds.mjs
   ```
   Outputs are written to `src/BoardGames.App/wwwroot/images/previews/handhelds/<id>.webp` (shared by handhelds, tabletops, and Vectrex).
4. `node --test tests/handhelds/*.test.mjs`. It covers every game listed, including metadata contracts and SVG path validation. Then try it by hand on a phone.
5. A changelog file, and move it from the backlog to `completed.md`.
