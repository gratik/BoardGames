# Handhelds

Our own versions of the pocket LCD games of the 1980s: one player against the clock, two (or four) buttons, three misses. They borrow how a game plays; the names, stories and drawings are ours.

They are **not** board games to the app. They have no turns, so they are not in `GameCatalog` and have no `IGameRules`. They run wholly in the browser on a plain page of their own (`wwwroot/handhelds/index.html`), outside Blazor, so a dropped connection can't interrupt one. The start screen's **Handhelds** tab (`HandheldShelf.razor`) links to them with `target="_top"`, or Blazor's router would take the click.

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
- **Never unfair.** Before anything new sets off, `reachable` checks that everything it will need leaves time to get there from everything already coming. A test plays each game to 1,200 points with a quick player who must never miss.
- **Misses** hold everything still for a second and a half and flash what happened. Three end the game; all are forgiven at 200 and 500.
- **`advise()`** says which button a good player would press now, or null. The demo behind the clock uses it, and so do the tests.
- **Every place is a segment.** Everything that can ever show is drawn once and shows faintly when off, so `lit()` just lists ids. Tests check that every id lit is drawn and that everything drawn can show.

## Buttons

A game has two buttons (`left`, `right`) unless it says `pad: 'corners'`, which gives it four: `ul`, `ll`, `ur`, `lr` (upper or lower, left or right). A corner game keeps where it is in `this.corner`, so that the arrow keys can change the side or the height alone. Two more ways to use four buttons: `pad: 'lifts'` for two workers who go up and down, one each side, and `pad: 'rows'` for an upper and a lower row that slide left and right. The buttons have the same four names. The console handles buttons, keys and taps for them all.

## Two screens

`screens: 2` puts a second screen under the first. It is one drawing, 480 by 612: the upper screen is y 0 to 300, the lower one starts at `LOWER` (312), and the hinge covers what lies between.

## Adding one

1. `games/your-game.js`, as `flying-lessons.js` (or `beaver-bridge.js` for four corners): a class with `beatMs`, `beat`, `button`, `restart`, `lit` and `advise`, an `art()` and the facts (name, plate colour, how to play, `still` for the card's picture).
2. Add it to `games.js` and, in the same order, to `Core/Handhelds/HandheldCatalog.cs` with the same words.
3. Picture: run the app, then `tools/render-previews/render-handhelds.mjs`.
4. `node --test tests/handhelds/*.test.mjs`. It covers every game listed. Then try it by hand on a phone.
5. A changelog file, and move it from the backlog to `completed.md`.
