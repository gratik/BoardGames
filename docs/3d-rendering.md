# 3D board rendering (Babylon.js)

The board is drawn by [Babylon.js](https://www.babylonjs.com/) in a `<canvas>` owned by `GameBoard.razor`. Game rules and state stay in C#; the browser only draws what it is sent and reports clicks back.

```
GameBoard.razor ──(JSON BoardSceneState, every render if changed)──► boardRenderer.js
       ▲                                                                   │
       └──── [JSInvokable] OnSceneCellClick / OnSceneCellHover / OnSceneHoverEnd ◄┘
```

## Files

| File | Role |
|------|------|
| `Components/Game/Rendering/BoardSceneState.cs` | Immutable snapshot sent to JS: owners, piece names, highlights, heatmap, camera options. Applies `PieceVisibility`, so hidden pieces never reach the browser. |
| `Core/Services/PieceVisibility.cs` | Shared fog-of-war rule (Battleship fleets, Code Breaker secret). Used by both `GameCell` and the scene state. |
| `Components/Game/GameBoard.razor` | Hosts the canvas, imports the JS module, pushes JSON when it changes, receives `[JSInvokable]` callbacks. |
| `wwwroot/js/board3d/babylonLoader.js` | Lazy-loads Babylon.js + earcut from `wwwroot/lib` (self-hosted), falling back to the pinned jsDelivr copy; both checked with the same SRI hash. |
| `wwwroot/js/board3d/boardRenderer.js` | The `BoardRenderer` class: scene, lights, picking, state diffing, piece sync. The rest of its methods live in mixin modules mixed into its prototype (`Object.assign(BoardRenderer.prototype, …)`) at the bottom of the file. |
| `wwwroot/js/board3d/palette.js` | Which games get which marker styles (`MOVEMENT_GAMES`, `GHOST_GAMES`…) and the marker colour palettes (`COLOURS` holds the active one). |
| `wwwroot/js/board3d/pieceVariants.js` | `variantFor`: the per-cell shape a piece needs (ship hull ends, seed counts, line direction, dice). |
| `wwwroot/js/board3d/markers.js` | Mixin: move markers, highlights, ghost previews, win lines, heat labels. |
| `wwwroot/js/board3d/landing.js` | Mixin: drop/move/capture/flip animations, landing dust and squash, particles. |
| `wwwroot/js/board3d/trays.js` | Mixin: capture trays beside the board. |
| `wwwroot/js/board3d/camera.js` | Mixin: framing the board and camera fly-to moves. |
| `wwwroot/js/board3d/quality.js` | Mixin: high-quality mode (reflections, soft shadows). |
| `wwwroot/js/board3d/autoQuality.js` | Mixin: automatic quality — measures the frame rate and turns graphics down on slow devices. |
| `wwwroot/js/board3d/boards.js` | Per-game board geometry and the cell index → world position map. |
| `wwwroot/js/board3d/pieces.js` | Procedural piece meshes (lathed chess set, checkers, discs, stones, pegs, ships, Take the Brain figurines). Templates are cached and cloned. |
| `wwwroot/js/board3d/backdrops.js` | Per-game background picture (panorama + perspective floor painted on a canvas), contact shadow, light tint and ambient particles. |
| `wwwroot/js/board3d/materials.js` | Material cache plus canvas-drawn textures (wood grain, felt, Go grid, ocean, labels) and special finishes: `marbled` resin, `slate`, `shell`, fresnel `glass`. |
| `wwwroot/js/board3d/tween.js` | Tiny tween runner ticked from the render loop. |

No binary assets are needed: every texture, background and model is generated in code. (The Take the Brain photos in `wwwroot/images/` are only used by the DOM fallback.)

## Fallback and accessibility

- The original DOM grid (`GameCell` buttons) is still rendered, visually hidden but focusable. Keyboard play (`navigation.js`) and screen readers keep working, and the focused cell gets a highlight in 3D. See *Accessibility* in [UI and components](ui-and-components.md).
- If Babylon.js fails to load or WebGL is unsupported, `GameBoard` switches to `engine-fallback` and shows the DOM grid as before.
- bUnit tests run against the DOM grid; the renderer is never started there.

## How updates animate

`boardRenderer.apply()` compares the new snapshot with the previous one:

| Change | Animation |
|--------|-----------|
| Layout key changed (game, size, depth, perspective spacing, player colours, number of players) | Rebuild the board; pieces drop in (or appear instantly if only colours/spacing changed) |
| Movement games: piece vanished in one cell and appeared in another for the same owner | Lift, carry in an arc while leaning into the move (longer moves and knights go higher), set down, then squash-and-spring with a puff of dust; promotion swaps the model with a pop |
| Piece removed, capture game (see below) | Knocked off in a high spinning arc into the capturer's tray |
| Piece removed, other games | Capture: shrink, sink and fade |
| Othello owner change | Disc flip |
| New piece | Drop with a squash and dust on landing (Connect Four drops from the top of the column with a bounce) |
| Battleship hit / miss | Peg drop plus fire / splash particles |
| Game won | Winning pieces outlined, glowing line for line games, particle burst |

Animation speed adapts to how quickly updates arrive, so fast CvC games never lag behind the engine. Dust needs the *effects* graphics switch; with *animations* off every move lands instantly.

### Phones

On a canvas up to 600px wide (`smallCanvas()` in `camera.js`) the width decides a flat board's size while the height goes spare. So `homeAngles()` looks from higher up, the fit leaves less margin, capture trays lie above and below the board, and `buildBoard` gets `state.compact`, which does the same for Shogi's piece stands. The board is rebuilt when a canvas crosses that width and the next change arrives. A new board with things at its sides should lay them out this way when `state.compact` is set.

### Capture trays

In Draughts, Take the Brain, Chess, Breakthrough, Hnefatafl, Xiangqi and Janggi (`CAPTURE_GAMES`, matching `GameDescriptor.ShowsCaptures`) `buildTrays()` adds two felt-lined wooden trays beside the board, as part of the board so the camera frames them. Pieces X has taken sit in the right tray from X's end of the board; pieces O has taken sit in the left tray from O's end.

The tray contents come from the server, not from the animation: `BoardSceneState.Captured` lists every lost piece (`CapturedPieces.Of(engine)`, which compares the start position with the current one and ignores promotions, cached per engine until the move list changes). So undo, reloads and replays always show the right trays. `syncTrays()` rebuilds them when the list changes; in a normal update a new tray piece stays hidden until `animateCapture` claims it (`claimTraySlot`) and flies the captured piece in. Anything not claimed is shown at the end of `apply()` (`releaseTrayPieces`). In a replay `GameBoard` passes `ReplayMoveCount`, and the trays show the pieces lost by that point (`CapturedPieces.At`), so stepping through a replay flies captures into the trays and back out.

### Markers

- **Last move:** `BoardSceneState.LastMove` holds the cells the engine's last move touched (decoded from `(from + 1) * 10000 + to`; in a replay, the last move shown). Chequered boards tint the from and to squares amber (`tile()`, kept out of the glow layer); Go, Gomoku, Hex, Nine Men's Morris, Chinese Checkers and Connect Four ring the last piece instead.
- **Legal moves:** a pulsing green dot on a soft halo; a capture is a red ring on a faint red disc.

## Backgrounds

Rewards can change three things: `boardLook` in `materials.js` tints wooden boards, `pieceMaterials` gives glass, metal or marble to pieces in the players' colours, and `PLACES` in `palette.js` borrows another game's background.

Each game has a themed background behind the board, drawn once per game switch by `backdrops.js`:

| Game | Scene |
|------|-------|
| Battleship | Open sea with warships, a lighthouse and gulls |
| Chess | Library study with bookcases and a lit window |
| Draughts | Parlour with a fireplace and a checked tablecloth (the light flickers gently) |
| Breakthrough | Castle walls and towers flying both players' banners |
| Take the Brain | 1970s swirl wallpaper and a shag carpet |
| Othello | Dark lounge with warm bokeh lights |
| Gomoku | Tea room with shoji screens, a mountain view and drifting blossom petals |
| Connect Four | Playroom with toy blocks and a rainbow |
| Tic-Tac-Toe | Synthwave sunset over a neon grid |
| Code Breaker | Spy HQ with monitors and floating data particles |
| Mancala | Savanna sunset with acacia trees over a woven mat |
| Nine Men's Morris | Medieval tavern with lanterns and barrels |
| Hex | Scandinavian room with a window onto a snowy pine forest |
| Dots and Boxes | Classroom with a chalkboard; the board is graph paper on a clipboard |
| Hnefatafl | Viking longhall with painted shields and a hearth fire |
| Xiangqi | Park in southern China: karst hills in the mist, a red pavilion and willows; falling petals |
| Janggi | Korean hanok courtyard: tiled roofs, paper-screened doors, a pine and mountains |
| Go | Zen garden with a temple, maple and raked sand; falling petals |
| Chinese Checkers | Lantern-lit courtyard at night with a moon gate |
| Backgammon | Mediterranean terrace overlooking the sea |
| Snakes and Ladders | Sunny meadow with rolling hills, round trees and clouds, on grass |
| Knockabout | Seaside pier at sunset: a big wheel, a neon games arcade and strings of bulbs, on boardwalk planks |
| Rainbow Trail | Cottage garden after the rain: a rainbow over soft hills, a hot-air balloon, a picket fence and flower beds, on grass; falling petals |
| Pachisi | Red sandstone palace courtyard with arches, domes, lanterns and bunting; falling petals |
| Patolli | Tenochtitlan on Lake Texcoco: the Templo Mayor's twin red and blue shrines, white flat-roofed houses and chinampas, snow-capped volcanoes beyond |
| Bao | Stone Town, Zanzibar: coral-stone house fronts with carved, brass-studded doors and baraza benches, and dhows on the sea at sunset |
| Shogi | A tatami hall open onto an autumn garden of maples and stone lanterns, with a scroll in the alcove |
| Lines of Action | A late-1960s den: teak panelling, a starburst clock, a picture window on a city at dusk |
| Fanorona | Madagascar's avenue of baobabs at sunset, over red earth and rice paddies |
| Surakarta | A pendopo of the Javanese court at dawn: a stepped joglo roof over a gamelan, frangipani in flower, Mount Merapi smoking beyond |
| Game of the Amazons | The Iguazú falls: a horseshoe of white water, mist and a rainbow, palms and a toucan in the rainforest |
| Mū Tōrere | A marae on the East Cape: a carved meeting house, flax and pōhutukawa in flower, the sea beyond |
| Hasami Shogi | A summer festival at a shrine at dusk: a torii, strings of paper lanterns, stalls, fireflies |
| Yoté | A village in the Sahel: mudbrick walls and granaries, an acacia, a baobab, a heat haze |
| Dominoes | A street in old Havana at sunset: pastel colonial houses with iron balconies, a 1950s car, royal palms |
| Kōnane | A Hawaiian shore at sunset: a volcano on the skyline, palms and surf on black lava rocks |
| Alquerque | An Andalusian courtyard: horseshoe arches over a zellige dado, orange trees and a fountain |
| Hare and Hounds | An autumn meadow at the edge of a wood: hedgerows and a château on the hill |
| Aadu Puli Aattam | A South Indian temple courtyard: a tiered gopuram, a pillared hall and coconut palms |
| Bagh Chal | A Himalayan hill village: snow peaks, terraced fields, a tiered temple roof and prayer flags |
| Fox and Geese | A snowy farmyard at dusk: a red barn, a fence and pines |
| Game of Goose | A flat Dutch polder under a big sky: a windmill, a canal and a V of geese |
| Senet | Afternoon on the Nile: pyramids across the river, papyrus and a painted temple colonnade |
| Royal Game of Ur | Evening on the Euphrates plain: a stepped ziggurat, date palms and a mud-brick wall; mud-brick floor |
| Ludo | Family den: striped wallpaper, bookshelf, curtained window and a standard lamp, on a patterned rug |

The picture is a screen-space `Layer`, cover-fitted through the texture's UV scale and offset (not `Layer.scale`, which shrinks the quad). It shifts slightly as you orbit for a bit of parallax. To add one, write a panorama painter and an `ENVIRONMENTS` entry (floor pattern, horizon, light tint).

## Take the Brain figurines

The pieces are modelled on the original moulded figures in `REFERENCE/TakeTheBrain`:
- **Brain:** a tall stem, an egg body with folded arms, spectacles and a black hair cap.
- **Numskull:** a pear body with a belt, a flat cap, and arms flung up with fists.
- **Ninny:** a round body, a big grin and pudding-bowl hair.

They face the camera so both players can see the characters.

The board is the printed card (`drawBrainBoard` in `boards.js`): one canvas with slightly crooked orange and yellow squares on yellow card, edged in red. Each square carries its printed pointers as bold flat arrows with an ink outline, joined in the middle. Straight arrows are blue on orange squares and green on yellow ones; diagonal ones are mustard corner wedges. Starting squares have the labelled circle (pink for the Brain). The board is 7 squares across and 8 deep, so `BoardSceneState.Columns` tells `buildFlat` to leave the grid's last column out.

## Snakes and Ladders

`buildSnakes` in `boards.js` paints the 10×10 board on one canvas (pastel squares numbered 1–100, winding up from the bottom-left, with START and FINISH squares and faint arrows showing which way each row runs). On top sit 3D ladders (two rails and rungs, lying on the board) and snakes: a tapering striped tube along a wiggly path (`slSnakePath`) with a head and eyes. A start mat beside square 1 holds tokens that haven't rolled yet: it is the extra cell `SL_START` (100), which picks as square 1, so clicking it rolls. `SL_LADDERS` and `SL_SNAKES` copy the layout in `SnakesAndLaddersRules`; keep the two in step.

Each square's count is a bitmask of the players on it (`BoardSceneState.Counts`), so one piece template shows every token on a square in a small ring (`raceTokens`: classic turned pawns in the player colours). After a roll, `syncRace` rebuilds the squares that changed and `hopToken` animates the token that moved: a hop per square to where the die took it, then a climb up the ladder or a slide down the snake's body, with dice, landing, ladder and snake sounds.

## Rainbow Trail

`buildTrail` in `boards.js` lays a winding garden path over a painted lawn (`drawTrailLawn`: grass, flowers, a dirt trail, a stream and a pond). `RAINBOW` copies the layout from `RainbowTrailRules`: five rows joined by half-circle turns, measured along the curve so the 72 stepping stones are evenly spaced (`RAINBOW.xz(square)`). The stones are coloured discs; the three landmark stones are white and wider, with a model beside each: a little arched wooden bridge over the stream, a windmill, and a tree with a hut in its branches. The Hollow Log lies across from square 4 to 23 and three pebbles cross the pond from 36 to 53. The Start is a white mat with a gate; the Rainbow's End is a gold disc under six coloured arches.

Tokens are the Snakes and Ladders pawns (`raceTokens`, counts are bitmasks). The card pile sits on the frame to the right (`cardPile`: a stack with a rainbow on its back that shrinks as cards are drawn), with the card just drawn face up beside it (`trailCard`: one or two blobs of colour, or a landmark picture). The 15 deck cells that count each kind of card have no position, so they are never drawn. `syncRace` handles the move: `hopTrail` hops stone by stone to the colour drawn, crawls through the log or hops across the pebbles, and flies straight to a landmark (or on undo and replays).

## Ludo

The board is a flat 15×15 grid (`buildFlat`) with one painted surface (`drawLudoBoard`): corner yards in each seat's player colour with four token spots, the white track with coloured start squares and grey stars on the safe squares, coloured home columns and four triangles in the centre. Empty seats (two or three players) are painted grey. `LUDO` in `boards.js` copies the geometry in `LudoBoard.cs` (track, seats, yards, home columns); keep the two in step.

A square's count holds every token on it as one base-5 digit per player, and `ludoTokens` stands them in a small ring (the same turned pawns as Snakes and Ladders). The die sits in the centre cell while it is in hand (the Backgammon die model). `syncLudo` rebuilds the squares that changed, hops the moving token square by square along its route, and once it lands flies any token it knocked off back to its yard.

## Knockabout

`buildKnockabout` builds Ludo's board (`buildFlat`, `drawLudoBoard` with its `knock` style: a slate board, striped lanes, chevrons round each base and no safe stars) and adds a card tray to the right. Two cells are moved onto the tray: the pile (`knockPile`, a stack with a starburst on its back that shrinks as it is drawn) and the card in hand (`knockCard`, a big number or sign and the card's name). The other bookkeeping cells (`KNOCK`: who draws next, the deck counts and a split in progress) have no piece model, so nothing shows on them. Tokens are Ludo's (`ludoTokens`). `syncCross` animates moves with `KNOCK_SYNC`, which skips the bookkeeping cells: forward moves hop square by square, and backward moves, swaps and knocks fly, with knocked tokens flying home last.

Island partners paint four long arrows on the arms (`drawLudoBoard` with `slides`) and lay each hand of five along the edge of its own corner (`KNOCK.hands`); a card with count 0 is a back.

## Pachisi

The board is a 19×19 grid (`buildFlat`) painted as an embroidered cloth (`drawPachisiBoard`): deep red velvet with a gold border, the cross of cream squares with a stitched diamond in each, a bold cross on the 12 castle squares, each seat's middle column banded in its colour, and the gold Charkoni with a lotus and every seat's waiting and home spots. `PACHISI` in `boards.js` copies `PachisiBoard.cs`; keep the two in step.

Pieces are turned wooden beehives with two rings and a gold bead (`beehive`). A square's count holds two base-5 digits per player, going out and coming back, since both use the same middle-column squares. The throw in hand is six cowrie shells in the Charkoni (`cowries`): mouth-up shells show a dark toothed slit, the others their spotted backs. Ludo and Pachisi share `syncCross`, which hops the moving piece along its route (long throws hop faster) and sends knocked-off pieces home after it lands.

## Senet

The board (`buildSenet`) is an ebony box with a drawer at one end and 30 ivory squares; the houses (15 and 26–30) carry painted signs (`drawSenetSquare`): an ankh, the nefer sign, water zigzags and three, two and one strokes. `SENET` in `boards.js` mirrors `SenetRules`' geometry. Borne-off pieces stand on the table past the right-hand end, and the throwing sticks land past the left-hand end.

X plays tall cones and O spools (`senetPieces`), as on the boards from Egyptian tombs. The sticks are flat, white on one side and dark and rounded on the other (`senetSticks`). `syncSenet` hops the moving piece square by square, flies a swapped opponent back to where the mover started, and splashes a piece from the House of Water back to its landing square.

## Patolli

The board (`buildPatolli`) is a woven reed mat (a canvas texture on a thin box) with the cross painted on: cream squares, red arm ends, black triangles. Painted rings mark each side's waiting and home stones and the throwing place. Stones are glossy pebbles (`patolliStones`), piled by count; the beans (`patolliBeans`) show a white mark on each bean whose marked side is up. As for Ur, `markers.js` rings movable stones and shows ghost beans when it's time to throw.

## Bao

The board (`buildBao`) is a dark carved slab with 32 bowls, the two nyumbas square (a four-sided lathe). Like Mancala's, the top is a canvas with the pits cut out (alpha-tested) over the bowls. Each side's seeds in hand sit in a long woven dish at its right (cells 32 and 33, drawn as a store pile). Seeds are Mancala's glass beads (`seeds`), and `markers.js` gives Bao Mancala's count labels and rings round the clickable pits, which also shows the pits to click for a direction or a kichwa.

## Shogi

The board (`buildShogi`) is a kaya block on four round legs, its squares a little longer than wide, with the four star points. Each player's komadai (piece stand) sits beside the board: Black's at the bottom right, White's mirrored at the top left. The hand cells (`SHOGI` in `boards.js`) are slots on the stands. Pieces (`shogiPiece`) are five-sided wooden koma extruded with `ExtrudePolygon`, sized by rank and turned to point at the opponent. Their characters are drawn on a canvas, in red once promoted. `pieceVariants.js` passes `1` for a promoted piece, which swaps the mesh in place when it promotes, and `h<n>` for a hand slot, which adds a "×n" tag when more than one is held.

## Lines of Action

The board (`buildLinesOfAction`) is a teak frame round squares cut from maple and walnut grain. The pieces are Go's slate (Black) and shell (White) stones. Taken pieces go to the capture trays.

## Fanorona

The board (`buildFanorona`) is rosewood with the 9×5 alquerque lines carved in. `FANO` in `boards.js` is `alquerque(5, 9, 4, 9)`: the helper takes a column count for non-square grids. The pieces are Go's stones, swapped so that White (the first player) gets the pale shell. When a step takes both ways, `markers.js` rings the nearest enemy piece of each line, which are the cells to click. Taken pieces go to the capture trays.

## Surakarta

The board (`buildSurakarta`) is teak with a batik border; the grid, the two circuits (inner terracotta, outer indigo) and their corner loops are painted on one canvas. `SURA` in `boards.js` holds the circuits and `route(owner, from, to)`, which finds the path a capture takes. Pieces are Go's stones (shell for White). A capture (`syncSurakarta` in `boardRenderer.js`) flies along the lines and round each loop, then knocks the victim off; steps use the ordinary diff.

## Game of the Amazons

The board (`buildAmazons`) is a 10×10 of cream and forest-green squares in a wooden frame. Queens are Chess's queens; an arrow (`amazonArrow` in `pieces.js`) is a charred block with a cane shaft stuck in it, fletched in the shooter's colour. Arrows land with their own sound (`arrow`).

## Mū Tōrere

The board (`buildMuTorere`) is a tōtara disc carved with the eight-point star, with a pāua inlay at the centre. `MUTORERE` in `boards.js` gives the ring points' positions; pieces are Go's stones.

## Hasami Shogi

The board (`buildHasamiShogi`) is Shogi's kaya board, 9×9 with no hand stands. Pieces are Shogi's pentagonal pieces: Black's read 歩, White's と. Captured pieces fly to the capture trays.

## The Landlord's Game

`buildLandlord` paints the 1904 board on one canvas: the ring of 40 spaces in the patent's colours (lots green, necessities blue, luxuries purple, franchises yellow), the title, and the patent's boxes in the middle. `landlordSpace` draws a space from its holder and the players on it: a little house in the holder's colour at the back, tokens in front. `landlordPurse` stacks banknotes by cash and leans a card in front reading the cash, the round and any notes, luxury tickets or jail; `landlordTreasury` heaps coins as the public treasury fills. `syncLandlord` walks a rolled token round the ring space by space, and flies it to jail or the poorhouse.

## L'Attaque

`buildLAttaque` paints a printed battlefield, 9 × 10, with the three lakes as water; cells are `row*10+col`, column 9 left for the rules' state. Each piece is a standing card in a wooden foot (`lattaqueCard`). Its variant is its rank (`counts & 15`), which `BoardSceneState` blanks wherever the viewer mustn't know it (a hidden card is sent as owner and `Concealed`, like a domino's back), so a card shows its rank on both faces where the viewer knows it, and the crossed-sabres back on both where they don't: the board never shows which way a card faces. A card revealed in a battle wears a white cap and pennant. The backdrop (`paintMapRoom`) is a 1910 map room.

## Klondike Solitaire

`buildCardTable` (shared with FreeCell) lays a blue-green baize in a mahogany rim, with soft outlines where the cards go: the stock (marked ↻), the waste, the four foundations (marked with their suits) and the seven columns. `KLONDIKE.place` puts each cell's card down the table a strip at a time and a little higher than the one before, so the overlap draws right; a column's first card has a whole-card pick area and the rest a strip, and the cards themselves are pickable over them.

`klondikeCards` draws a card as a thin box (`kl-face-N` or `kl-back`), the stock as a stack of backs as thick as the cards left (`s|n`), and the waste as its top card or, in Draw three, a fan of three (`w|count`, decoded as `KlondikeRules.FanOf`). The faces are this collection's own, and double-ended like real cards, so they read the same either way up: an index (rank and suit) at the top left, where a column's overlap leaves it showing, and again upside down at the bottom right; number cards with the usual pip layouts, the lower half's pips upside down; court cards with their letter and suit mirrored across a diagonal. A box's top face shows its texture a quarter turn round, so the canvases are landscape and `cardUpright` turns the drawing (Knockabout and Rainbow Trail cards use it too). The backdrop is a gold-rush cabin in the Yukon (`paintYukonCabin`), with fireside ambience, the lounge music and a papery card snap.

## FreeCell

FreeCell uses Klondike's table (`buildCardTable` with `FREECELL`, eight columns wide) and its cards: the four free cells are plain outlines and the four foundations carry their suits, all on the top row. Before the deal the pack lies face down on the first free cell (`s|52`). The backdrop is a 1970s university computer room, terminals glowing orange like PLATO's plasma screens (`paintTerminalRoom`), with cool jazz and the same card snap.

## Pyramid and Golf

Both use the card table and cards again. Golf is the plain table seven columns wide (`GOLF`), the stock and foundation top left. Pyramid passes its own layout (`PYRAMID`): `place` sets each card half-way between the two it rests on, each row a little further down the table and a little higher, so it covers the lower part of the row above; `picks` and `outlines` replace the usual columns, and `width`, `top` and `bottom` the usual size, so `buildCardTable` needs no columns for it. Pyramid's backdrop is a hotel terrace at Giza at dusk (`paintGizaTerrace`), with wind and the Nile music; Golf's is a clubhouse lounge with a window on the green (`paintGolfClubhouse`), with ragtime.

## Morabaraba and Chamgonu

Both use the morris board (`buildMorris`), which now draws the four diagonals for them and changes its surface by game: lines scratched in sandstone for Morabaraba (under baobabs, with savanna sounds), ink on oiled paper for Chamgonu (a hanok courtyard). The pieces are stones (`goStone`), the men in hand stand in rows of twelve beside the board, and Chamgonu's closed points get a red cross while placing (`markers.js`, from the bitmask on cell 13).

## Fourfold

A round wooden board with sixteen hollows (`buildFourfold`, geometry in `FOURFOLD`), the waiting pieces on a felt tray to its right and the piece in hand on a brass dish in front. Each piece is built from its traits (`fourfoldPiece`): maple or walnut, a cylinder or a square column, short or tall, with a dark pit in the top of the hollow ones. A lounge backdrop. The card still is taken with the computers playing (`DEALT` in render-previews) so it shows pieces on the board.

## Hedgerow

A lawn on a wooden bed (`buildHedgerow`, geometry in `HEDGEROW`): 81 paving stones drawn on the soil, a grid step of 0.56 so squares are 0.9 across with 0.22 gaps, the goal edges marked red and blue. Gap picks are a little wider than the gaps and sit just above the squares so they win the click. Hedges are leafy boxes with clipped tufts (`hedge`), one per gap cell plus a short piece for the crossing (variant `a`, `d`, `ca`, `cd`), so a planted hedge reads as one length; the pawns are turned red and blue pawns (`hedgePawn`). A meadow backdrop with garden sounds.

## Focus

An 8×8 board with three squares cut from each corner (`buildFocus`, geometry in `FOCUS`): a cross-shaped walnut slab with the 52 squares painted on, and felt trays on wooden blocks in two of the cut corners for each side's reserve and captures. Stacks are red and green discs built bottom to top from the square's count (`focusStack`, variant the stack's code or `pile|n` for a tray). A 1960s den backdrop, as Lines of Action (both from Sid Sackson's world), with cool jazz.

## Sprouts

A sheet of squared paper on a desk (`buildSprouts`, geometry in `SPROUTS`, 0.36 a cell), with a pencil beside it, in a book-lined den. Spots are ink dots, grey once they have three lines (`sproutSpot`); each line cell draws strokes from its middle toward the neighbours it joins, all the way into a spot (`sproutLine`, variant `bits|spotBits|pending`), blue ink for the first player, red for the second, pencil grey while the line is still being drawn.

## Ultimate Tic-Tac-Toe

Nine dark plates on a neon slab with channels between them (`buildUltimate`, geometry in `ULTIMATE`), Tic-Tac-Toe's marks on top and its synthwave backdrop. A won board's plate glows in the winner's colour under a big translucent X or O; the layout key carries the won boards (`ULTIMATE.winners`), so the board is rebuilt only when a small board is taken. The last move gets a ring, so you can see which board it sends you to.

## Know Your Onions

A television studio (`buildQuizShow`): a curtain, a sign ringed with bulbs, Monty (a shallot) at his desk and a podium for each player with their score on the front (`podium`, one texture per score) and the contestant, an onion in their colour, behind it. Cells 0-3 are the podiums, 4-7 the onions still to pass, 8-11 a red lamp for whoever is out of the question, 12-15 a lit one for whoever is answering. It is scenery, kept short by `.board-studio`, with the show itself in `ShowPanel.razor` below. The backdrop is `paintQuizStudio`.

## Swings and Roundabouts

A country road on a wooden board (`buildRoad`, `ROAD`), with a numbered wheel, a carousel and swings beside it. `ROAD.spaces` repeats the rules' `Track` (kind, picture, money; a test compares them) and the roads are smooth curves with the spaces evenly along them, all painted on one ground texture. Cars are pieces on their own cells (from 112, 14 apart), moved to their spaces before each sync (`placeCars`), with a head for everyone in the family. `syncRoad` whirls the arrow to the number, then drives the car along the road, turning with it. The prompt, buttons and table of players are HTML (`RoadPanel.razor`).

## Six Feathers

A clearing in a wood (`buildSixFeathers`, `FEATHERS`): 55 tree stumps on winding paths, each with its subject's colour and symbol painted on top, nests ringed with twigs and trees filling the gaps. `FEATHERS.links` repeats the rules' map. The owls are pieces on their own cells (from 96), moved to their spaces before each sync (`placeOwls`, side by side when they share one); `syncSixFeathers` flies an owl along the path between spaces. Feathers won show in the owl's wings. The question, the choices, the buttons and everyone's feathers are HTML (`QuizPanel.razor`), laid over the foot of the board, or below it on a phone.

## Highstead

A grassy hilltop on a stone slab (`modern/highstead.js`). A cell's building and the builder on it are one piece, drawn from the count; `sync` swaps the changed buildings in place and hops the builder from roof to roof.

## Cornerstones

Paving ten units wide whatever the size, shapes left on the right, points and the shape in hand on the left (`modern/cornerstones.js`). Each covered cell is a block joined to its neighbours of the same shape. Hovering shows the shape where it would go (`ICellLook.ShowsGhost`). The list of shapes and how they turn must match `CornerstonesRules`.

## Turn to Stone

Everything is in `turnToStone.js`: the round temple (`buildTurnToStone`, with `STONE` copying the layout in `TurnToStoneRules`: keep the two in step), the thieves and statues (`turnToStonePiece`), and a renderer mixin. The sisters stand on one node that turns, with a strip of light each that stops at the first thief or statue. The numbers 1, 2 and 3 at the rim and on the spaces a chosen thief can go to are the same numerals: move two spaces and the sisters stop at the 2. Pointing at a space previews their light there. `syncTurnToStone` plays a move out (the thief creeps, the sisters grind round a notch at a time, then flesh turns to stone, or a sack flies to the gang's stand); an undo or a jump in a replay is shown at once. A "zz" marks the thief who has to rest. Meshes with `unframed` set (the sisters) are left out of the camera's framing.

The floor's texture has clear corners, so it has `alphaIndex = 0`: without it, lights lying on the far half are drawn first and vanish under it.

## Under the Log

Six-sided tiles on a forest floor, the tiles left on a log at each side (`modern/underTheLog.js`). A hex's whole pile is one piece, drawn from the count; `sync` lifts the top tile off it and hops it from where it was. The creatures are drawn on canvas in `CREATURES`.

## Dameo

A plain 8×8 board from the kit's `squareBoard`, with the draughts set's men and kings (`modern/dameo.js`). Pieces already jumped shrink and fade until the chain ends.

## Tumbleweed

Desert hexes and stacks of discs with their height on top (`modern/tumbleweed.js`). The board is the same width whatever its size; `board.markScale` keeps the last-move ring in proportion.

## Arimaa

The kit's `squareBoard` with four pits, and counters that grow taller with strength (`modern/arimaa.js`).

## Homeworlds

A 5×3 table of star systems with the bank on the right (`modern/homeworlds.js`). Each kind of ship has its own place at a system, South's below the star and North's above.

## Motley

Dark tiles on a cloth, each player's hand along their edge (`modern/motley.js`). The kit's `sideOf`, `turned` and `facing` seat the viewer nearest the camera; `flyIn` moves pieces from where they were.

## Smallholding

The viewer's holding is always near left, the others round the two lines of dominoes in the middle (`modern/smallholding.js`). Hovering shows the domino where it would lie (`ShowsGhost`). A farmer in the player's colour stands on each chosen domino.

## Tilewright

Round trays in a ring about the middle, with the players' boards on both sides, the viewer's near left (`modern/tilewright.js`). The wall's colours are painted faintly on the board, and each colour has its own pattern, so nobody needs to tell colours apart.

## Tile Rummy

The viewer's rack lies in front, the others' along the far edge with their backs showing (`modern/tileRummy.js`). A tile's number is its identity, so `flyIn` can follow each one when the computer rearranges the table. Each colour also has its own small shape.

## Wordweave

Wooden letters on a painted cloth, a rack along each side with the viewer's in front (`modern/wordweave.js`). A blank that has been played shows its letter in red with no number.

## Whispers at Court

The eight characters lie in a row in the middle as a reminder of what each does, with the players round them (`modern/whispers.js`). What you have seen of a hand lies beside it, for you alone.

## Sneezing Dragons

The viewer's hand lies in front in one or two rows, the thirteen kinds in the middle as a reminder, and the others sit side by side across the table (`modern/sneezingDragons.js`). The cards at the top of the pack that you know lie to its left, for you alone.

## Picnic

A gingham blanket on the grass for each player in their colour, with the scoring chart painted between them and the viewer's hand in front (`modern/picnic.js`).

## Lapidary

A jeweller's counter: cards and patrons on the left, piles of gems in the middle, the others' shops on the right and the viewer's in front (`modern/lapidary.js`, which repeats the prices in `GemShop`). Each gem has its own shape as well as its colour.

## Last Marble Standing, Face Facts, Clatter, Mind the Teeth and Grumpy Donkey

A module may choose for itself what the pointer is on (`pick`) and show it (`hover`): Clatter, Mind the Teeth and Grumpy Donkey take whatever is nearest on screen (`nearest` in `toys.js`), as sticks are thin and the rest is crowded. A quick second click counts as a click in these games, and in any game when it lands on another cell.

One module each in `modern/`, with shared solid shapes, weight tags and flights through the air in `modern/toys.js`.

- **Last Marble Standing** (`lastMarble.js`): the slides really move, and stick out by their position. A resting slide is dull. The holes show the two layers under them, as far as they are known.
- **Face Facts** (`faceFacts.js`): the faces are painted on canvas from the same bits the questions ask about. The viewer's frame is in front, the other player's behind.
- **Clatter** (`clatter.js`): glass tube, sticks and marbles. `clatterTube.js` repeats the sums of `MarbleTube.cs` to show a fall, so change both together; where the marbles end up is what the rules say.
- **Mind the Teeth** (`mindTheTeeth.js`): the upper jaw hangs on a hinge, and how wide it stands follows the weight to spare. `PLACES` must match `LyingOn` in the rules.
- **Grumpy Donkey** (`grumpyDonkey.js`): the ears, eyes and head follow its temper, worked out as in `Burden`. The thing picked hangs over the place picked until it is lowered.

## Echo Cave

A dark cavern floor in a ring of rock, with a stone mouth at the end of every row and column (`modern/echoCave.js`). Discs in the mouths show what each call answered: a cross, an arrow that turns back, or a number shared by both ends. Marks are pale crystals; in the lit cave the right ones glow, wrong ones lie under a red cross and missed ones stand in an amber ring.

## The Penny Drops

The viewer's face of the board is large and the other one stands small beside it (`modern/pennyDrops.js`); with two at one screen they change places each turn. The module draws everything itself from the counts (`place` and `sync`; `piece` returns nothing) and moves it in a step before each frame. Wheels are dragged with `grab`: what falls is worked out in the browser click by click, by the same steps as `PennyTable`, so **the two must be changed together**. A green rim means the wheel may be let go there, going by the bits in row 15 of the grid. The board says `upright`, which stands rings up like a `vertical` board's but leaves the camera and hovering alone.

## Market Town

The market in two rows across the middle with every card's text on it, the cards in play below and the viewer's hand in front; the others' packs, discards and points along the top (`modern/marketTown.js`).

## Branch Lines

The map on the left with the lines painted in their colours (each with a sign of its own), carriages laid on them when built, and a panel with cards and tickets on the right (`modern/branchLines.js`, which repeats the lines of `Railway`). Gold rings show the towns on your tickets, to you alone.

## Landfall

The island of six-sided lands with trees, sheep, grain and hills on the left, and the bank, plates and your cards on a panel at the right (`modern/landfall.js`, which numbers corners and edges in the same order as `Island`).

## Continents

A map of the world drawn from the outlines of the world map (`modern/continentsMap.js`, generated and simplified), each region laid over in its holder's colour with its continent's colour along the edge, and a token with the number of armies (`modern/continents.js`).

## Firebreak

Veyra’s coastline, four landscapes, two public tracks, supply strip and crew cards are drawn in `modern/firebreak.js`. The town names and stride of 18 match `FirebreakRules`. Each region is painted with its terrain inside a wandering border, and each town shows its flames, a hut for a station and a figure in the player’s colour for each crew. A raised oval marks the towns and cards you can choose. RoadList drives breadth-first distances and a test compares the renderer copy. The eight spare columns hold open card slots. Cell 178 draws the tracks. The two packs and shuffle state stay in secret cells.

## Orchard Echo

Word tags lie on the orchard grass under a wooden sign that shows the clue and the fruit left (`modern/orchardEcho.js`). A guide sees a coloured edge and a small picture on each tag, and a picked tag turns over. The tags use a stride of 12. The server projects colours onto the words for the guides and strips the private key cells for every viewer.

## Blackthorn Manor

The house from above with rooms, doors and secret passages, people who walk from place to place, and a notebook that fills itself in with what you alone have seen (`modern/blackthornManor.js`, which repeats the plan in `Mystery`).

## Rattletrap

`modern/rattletrap.js`: a wall of parts with nine cups, a cage under each and the mice on the floor below. After a run, `film` works the marbles out again with `rattletrapPhysics.js` from the wall and drop kept in rows 6 to 8, and `play` shows it a third slower than life. News that arrives meanwhile (the computer's next moves) waits in `r._trap.waiting` until the marble is down. The chalk line is the same physics, stopped at the second knock.

If you change the physics, change both files, then work out the hash in `RattletrapTests` again: run the same 200 walls through `runAll` in Node.

## Muddle

Glazed counters on a slate board with a dish for each square, five or seven a side by the variant (`modern/muddle.js`). Behind it is the bag's rack, with how many of each colour are left; in front are the two scores with their roles, the counter in hand and what the board is worth now. Every colour has its own mark.

## Timberstack

A tower of wooden blocks on a round pub table (`buildTimberstack`, `TOWER`). Every place in the tower has an invisible block-sized box to click; the boxes and the table are left out of the camera's framing, which uses a fixed box a little taller than the starting tower. Each block is drawn along x or z by its level, in one of six wood shades; the picked block pokes out towards the player with a chalk dot on its ends for how tight it felt (green loose, yellow snug, orange tight, red wedged). Where blocks drag and twist, `TOWER.lie` reads how far each has slid and turned from its count, `cellPos` adds the slide and `turnBlocks` the turn. The pulled block lies on the table in front (`TOWER.hand`) until it is laid on top, where the free places show as pale blocks. `syncTimberstack` slides a pulled block out and onto the table, then lifts it over the top, turns it across and sets it down; `swayTower` runs every frame, leaning the tower towards its weakest side (the margin and shake the rules send) and making it tremble for a moment after a shaky pull. When the tower falls, `collapseTower` tips every block over and drops it onto the table, top first. The steady-hand control itself is an HTML panel (`wwwroot/js/steady.js`), so it works on the flat board too.

## Carrom

A plywood board with four baselines, the centre ornament and corner pockets painted on, in a wide dark frame on a table in the palace courtyard (`buildCarrom`, `CARROM_BOARD`). Coins and the striker have no fixed cell: `placeCarromCells` moves their cells to where the counts say (the board, or the trays beside it) before the pieces sync. After a shot, `syncCarrom` replays it with `carromPhysics.js`, a line-for-line copy of `CarromPhysics.cs` (only + − × ÷ and square roots, in the same order), so every disc slides, bounces and drops exactly as the server worked it out; the replay has its own tween owner so the next placing and aiming moves don't cut it short. The aim marker runs from the striker to its first contact (`firstContact`), with a ghost striker there and the line the coin will take.

## Minesweeper

A steel tray with a pale gridded floor (`buildMinesweeper`, geometry in `MINES`). Covered squares are raised grey tiles: the rules leave them empty, so `desiredPieces` adds a `Cover` piece for every field cell without one. Uncovered squares are the floor with the number printed in the classic colours (`minePiece`), flags stand on their tiles, and at a loss the mines show as spiked balls, the one that went off on red.

## Nonograms

A sheet of squared paper on a wooden drawing board in a tea room (`buildNonogram`, geometry in `NONO`), with tinted bands for the clues and a heavier rule every five squares. Clues are printed numbers that fade once their line matches; filled squares are inked blocks and crosses are pencil marks (`nonoPiece`).

## Concentration

The cards in a grid on green baize in the family den (`buildConcentration`, geometry in `PAIRS`), backs up until turned (`crazyCard` with 100 for a back). Each player's pairs are a stack of backs along the near edge with the count on a dark card in their colour (`pairsPile`, which borrows `goofScore`).

## Shires

A 13 × 13 map on a green table in the family den (`buildShires`, geometry in `SHIRES`), the tile in hand on a marked spot to the right, and points and wardens left on cards below it. Each tile is a thin block with a painted face (`shireFace`: fields, towns with walls and roofs, roads, wells where roads end, an abbey), turned by its quarter turns; a warden is a little figure in its owner's colour on the part it holds (`shireAnchor`), and a farmer lies down in its field (`shireFieldAnchor`, `SHIRE_FIELDS`). `SHIRE_TILES` in pieces.js mirrors `ShiresRules.Tiles`. Every place the tile in hand fits is ringed (`markers.js`).

## Letter Maze

Letter dice in a dark wooden tray on red baize in the study (`buildLetterMaze`, geometry in `MAZE`). Each die is a cube with its letter on top (`mazeDie`; M, W, N and Z are underlined); dice in the word being traced lift on a gold ring with their place in the word. The last word is laid out in small tiles edged in the player's colour above the tray (`mazeTile`), with what it scored (`mazeNote`), and each player's points sit along the near edge (`goofScore` labelled "points").

## Goofspiel

A navy baize card table in the study (`buildGoofspiel`, geometry in `GOOF`): the viewer's suit fanned along the near edge, the others' along the far side (side by side for three), all facing the viewer since every hand is known. Each seat has a "bid" outline, where its card lies face down until everyone has bid (a back for the others, `crazyCard` with 100), and a "last" outline for the card it bid last round. The prize is turned up in the middle beside last round's, and each score is chalked on a small dark card in the player's colour (`goofScore`). Open cards get a green glow under them.

## Liar's Dice

An oval of green baize on a long tavern table (`buildLiarsDice`, geometry in `LIARS`): the viewer sits nearest the camera and the others round the oval in turn order. Each seat has a leather cup in its colour (`liarCup`) that sits mouth down over the dice while they're hidden and is set down beside them once they show, with a pip for each die left. Dice are Yacht's at a little over half size. The bid standing is chalked in the middle (`liarChalk`), each player's last bid between their seat and the middle, and after a call "there were N" below it. The bid pad is a slate before the viewer, a column a face, its open bids chalked on (`liarPad`) and framed when they can be clicked. The felt is opaque so the chalk always draws over it.

## Farkle

Six of Yacht's dice on a red felt tray in the country pub (`buildFarkle`, geometry in `FARKLE`): picked dice wear Yacht's gold ring where they lie, and dice set aside stand forward in the dashed strip (`yachtDie(variant, true)`). The cup is Yacht's without its roll counters, the turn's points are inked beside it under "this turn", and the scores are inked on a ruled pad with each player's colour.

## Nim

Matches lie in rows on green baize in a card-table frame (`buildNim`, geometry in `NIM`), each a pale stick with a red head (`match`), turned a hair differently by its place in the heap. A Regency club backdrop with lounge music.

## Peg Solitaire

A round wooden marble-solitaire board (`buildPegSolitaire`, geometry in `PEG_SOLITAIRE`): the holes are drawn on its top for the English or European board, so the state carries `variant` and the layout key includes it (the board is rebuilt when the rules change). The pegs are blue glass marbles (`solitaireMarble`) that slide when they jump (it is in `MOVEMENT_GAMES`); the marbles taken off lie in the groove round the edge, drawn as markers like Nine Men's Morris's men in hand. A gilded parlour backdrop, with baroque music.

## Shut the Box

A felt-lined wooden box with a brass rail along the back (`buildShutTheBox`, geometry in `SHUT_BOX`), the numbers printed on the felt under the tiles, the dice cup beside the box and a slate of scores on its left with a chip of each player's colour. Each tile (`boxTile`, variant `number|state`) turns on a hinge at its foot: open tiles stand, a picked one tips forward and glows, a shut one lies flat. The dice and cup are Yacht's (the cup without its roll counters), the scores Yacht's ink numbers. A country pub backdrop with skiffle.

## Yacht

A felt dice tray with a wooden rim stands beside a paper score pad on a table (`buildYacht`, geometry in `YACHT`), on a yacht's deck (`paintDeck`, as Overboard's) with the sea ambience and shanty music. The pad is drawn once per card, player count and colours: the line names, a coloured head for each player and the unused columns shaded. Each die is its own piece (`yachtDie`, variant `face|kept`); a kept die stands forward in the tray's "kept" strip with a gold ring. The cup (`yachtCup`) carries the player to act's colour and three counters for the rolls of a turn. Scores are pieces too (`yachtScore`): ink in the player's colour, pencil grey while only a choice, bold on the bonus and total lines. A rise in the cup's count of rolls plays the dice sound.

## Mahjong Solitaire

The Turtle stands on its own lacquered table with a green cloth (`buildMahjongSolitaire`, geometry in `MJ_SOLITAIRE`), in the Shanghai salon backdrop with the pano shifted. The tiles are Mahjong's own (`mahjongTile`, always `tile|flat|0`). `place` turns each cell's half-tile place into a position, each layer a tile's height up and nudged a little up and left, as printed layouts draw it. The tiles take the clicks: an emptied upper place must not hide the tile under it, so the cells' pick boxes are not pickable, and each cell's `marker` and `hover` sit on the tile's top face (`updateHoverMesh` reads `hover` where a cell has one).

## Mahjong

Mahjong has its own layout (`MAHJONG` in `boards.js`): each seat's hand stands along its edge of a 22 × 22 green cloth table, its claimed sets and flowers lie in front of it, and its discards lie in rows of seven around the middle. The wall is a single piece (`mahjongWall`): an instanced ring of two-high stacks that shrinks as tiles are drawn, with the round's wind on a lacquer disc and a 莊 marker on the dealer's side. It sets `passClicks`, so clicks reach the discard spot under it. Each tile's variant is `tile|pose|yaw`: your hand stands (`stand`), other hands tilt open in CvC (`tilt`) or stand face away, claimed sets and discards lie flat, and the ends of a concealed kong lie face down. The faces are drawn on a canvas: dots, bamboo, 萬 characters, winds, dragons, flowers and seasons. The backdrop is a 1920s Shanghai salon (`paintShanghaiSalon`) with a moon window, lanterns and a 福壽康 scroll, with the teahouse music.

## Omweso

Bao's carved board (`buildBao`) without the square nyumbas or the dishes for seeds in hand, in the savanna at sunset.

## Belot

Whist's table layout (`buildBelot`) on a green cloth with an embroidered red-and-black border, each player's call on a small card beside their tricks (`belotBid`: "pass", a suit, "No trumps", "All trumps", "contra" or "recontra"), in the Kaffeehaus with the parlour waltz.

## Baloot

Whist's table layout (`buildBaloot` uses `WHIST` and `handsTable`) on a carpet-red cloth with woven Sadu borders. The turned-up card lies on the mat's "BUY" spot (the Whist trump-card cell), and each player's call lies on a small dark card beside their tricks (`balootBid`: "pass", "Sun" with a sun, "Hokm" and its suit, "ashkal", or a double and its answers). The backdrop is a majlis at dusk (`paintMajlis`): lattice windows, floor cushions, a brass lantern and a dallah, with the Harbour Café music.

## Spades

Whist's table layout (`buildSpades` uses `WHIST` and `handsTable`) with a blue cloth in the family den, a ♠ on the mat for "trumps", and each player's bid on a small dark card beside their tricks (`spadesBid`; "nil" for nil).

## Whist

Whist uses the Hearts layout (`WHIST` shares `trickPos` and `wonPos`) on a mahogany table with green baize and a gilt border, with the turned-up trump card where Hearts has its pass spot. The backdrop is a Regency gentlemen's club (`paintRegencyClub`): panelling, sash windows, a portrait and candle sconces, with the parlour waltz.

## Hearts

Hearts uses `handsTable` (`HEARTS`) with four hands round a walnut table with burgundy felt. Each player's card in the trick lies on the mat in front of them, turned to face them (`trickPos`), the tricks each has won stack in their left-hand corner (`wonPos`), and the pass spot sits on the left of the mat. The backdrop is a Gilded Age parlour (`paintGildedParlour`) with ragtime.

## Cribbage

Cribbage uses `handsTable` too (`CRIB`): an oak pub table with the stock, starter, crib and a spot to play on, each player's played cards laid in a row between their hand and the mat, and the crib shown beside it after the play. Down the right is a pegboard (`buildCribbage`): a wooden block with a flat top drawn with two tracks of three lanes of 40 holes and the game hole. Each player's two pegs are pieces at the board's centre whose mesh is set at the hole for their score (`CRIB.hole`, `cribPeg`), so a peg moves when its count changes. The backdrop is an English country pub (`paintCountryPub`), with the fireside ambience and the parlour waltz.

## Crazy Eights and Gin Rummy

Both use `handsTable`, a card table with a cream mat in the middle for the stock and the discard pile, laid out by `handsLayout` (`CRAZY`, `GIN`). Crazy Eights (`buildCrazyEights`) is a red-and-cream oilcloth kitchen table, with the token for a called suit (`suitChip`) and the four suits to call on the mat; Gin Rummy (`buildGinRummy`) is green baize with a knock spot, in a 1930s railway club car (`paintClubCar`) with cool jazz. Each seat's hand runs along its own edge in rows (13 for Crazy Eights, 11 for Gin), the viewer's nearest the camera and the others round the table in turn, as at Dominoes, so the renderer rebuilds the layout when the viewer changes. Cards are the patience cards (`crazyCard` turns each to face its holder); a hand you can't see shows backs. The backdrop is a 1940s American kitchen (`paintFortiesKitchen`), with the room ambience and skiffle.

## Spider

Spider uses the same table again (`SPIDER`: ten columns on its 30-wide grid, a little closer together, with longer columns) and the same cards, the stock top left and eight outlines marked ♠ for the cleared runs, each shown as its king. Face-down cards in the columns are counts of 100 and up, as in Klondike. The backdrop is a Victorian parlour at night, gaslit, with a cobweb in the corner (`paintSpiderParlour`), with fireside ambience and a harpsichord card snap.

## Pegbridge

`buildPegbridge` paints the whole pegboard face on one canvas texture (`drawPegboard`: warm grey, 572 holes, and the red and black lines that fence off each side's edge rows) over a wooden slab, with an invisible pick box per hole; `PEGBRIDGE.xz` places hole `r*24+c`. A peg (`pegbridgePeg`) carries a bar for each of its links that runs down the board (bits 0–3 of the link mask the rules keep in the cell's count, sent as its variant), so each link is drawn once, by its top end. Pegs and lines are a fixed red and black, since the sides are named for them. The backdrop is a 1960s den with a shelf of book-like game boxes (`paintBookshelfDen`).

## Threeways

`buildThreeways` lays walnut hexagons in a hexagon, 8 to a side, on an ebony frame; cells are `g*15+c` on the rules' axial grid, each row shifted half a hex, so the board's top and bottom are flat and its corners point left and right, as a cylinder's six sides do. Corner tiles are brass and side tiles pale maple, since corners and sides are what bridges and forks join. Stones are amber and jade glass (`glassStone`), landing with a chime. The backdrop is a Dutch canal-house attic at dusk (`paintCanalAttic`).

## Y

`buildY` lays birch hexagons in a triangle, 13 to a side, over a dark triangular base; cells are `r*13+c` with `c <= r` (row 0 is the apex), each row starting half a hex further left. A border hex runs beyond each side in its own colour (left teal, right rose, bottom amber), since both players need all three. Stones are Go's (`STONE_GAMES`, so the Traditional Go stones setting covers Y). The backdrop is a 1950s university common room with hexagons and proofs on the blackboard (`paintCommonRoom`).

## Overboard

`buildOverboard` lays a hexagonal oak tray with a raised rim and blue-green felt, dimpled with 61 holes. Holes are `(row+1)*10+col` on the rules' 10×10 grid (row 0 keeps count); `OVERBOARD.xz` turns that axial grid into hex positions, each row shifted half a hole. A cylinder's six sides already put a corner left and right, like the rows of holes, but a torus's start 30° round, so the rim is turned by `OVERBOARD_RIM_TURN`. Marbles (`overboardMarble`) are glossy copper or steel spheres. Pushed-off marbles go to the capture trays (`CAPTURE_GAMES`, and `ShowsCaptures` in the catalog). The backdrop is a sailing ship's deck at sea (`paintDeck`), with the 'sea' ambience and shanties.

## Outbreak

`buildOutbreak` paints the 7×7 grid on agar inside a glass petri dish (a double-sided open cylinder and a torus lip) on a white bench; cells are `row*8+col` with row 0 left for the rules' counter. Each piece is two half-domes, its own colour over the other side's, on a `pivot`, so an infected piece flips over with the same animation as Reversi. Jumps slide (it's in `MOVEMENT_GAMES`); grows pop in. The backdrop (`paintLab`) is a laboratory with flasks, a microscope and a window on the city, over a new `labTile` floor.

## Camelot

`buildCamelot` paints the 160 squares on one canvas, in the stepped outline (`CAMELOT.span` gives each rank's files, as `CamelotRules`), with the castles in red and a gilt edge. Knights are the chess knight turned side-on (the long board is seen from behind, where a forward-facing head is only an edge); men are squat turned pieces. Both are ivory or ebony with a band in the player's colour. Captured pieces go to the trays. The backdrop (`paintGreatHall`) is a torchlit hall with banners and a round table.

## Lasca

The board is a `buildFlat` checker style (`CHECKER_STYLES.Lasca`): 7×7 with the light squares, the corners among them, played on, labelled a–g and 1–7 on the frame. `lascaColumn` draws a column from its count (`LascaColumn.Encode`: own and prisoner counts, then the officer flags of each), bottom to top: the prisoners, then the commander's men. White's men are ivory and Black's ebony whatever the player colours, as Mak-yek's stones; every officer has a gold band, and an officer in command a crown. The backdrop (`paintKaffeehaus`) is a Berlin chess café of about 1911.

## Puluc

`buildPuluc` lays ten sticks across swept earth to make the nine spaces, with a ring scratched at each end for the waiting warriors and the kernels thrown in front. `pulucStack` draws a stack from its count (8 × own + prisoners): prisoners lie at the bottom in the other side's colour, own warriors on top, the top one with a face. `cornKernels` shows a burnt spot on each marked kernel.

## Kolowis Awithlaknannai

`buildKolowis` paints the strip of triangles on a sandstone slab from `kolowisPlace` (which mirrors `KolowisGrid.Place`: half-step x positions, the middle row offset). Pieces are Alquerque's draughtsmen.

## Mak-yek

The board (`buildMakYek`) is a plain makruk board: pale lines on dark teak, no chequering, 8×8 with the cells at `(row + 1) * 9 + col`. Pieces are Go stones, shells for White (moving first) and slate for Black, as in Surakarta.

## Toguz Korgool

Mancala's board (`buildMancala`) with 9 pits a side (`mancalaLayout` gives 9 for a 6×6 board). The tuzdyks, kept after the stores as pit + 1, get a ring in their owner's colour (`markers.js`).

## Yoté

The board (`buildYote`) is sand-coloured clay with 30 holes. `YOTE` in `boards.js` puts each side's hand cell beside the board, drawn as a heap whose size comes from the cell's count (variant `hN`). Pieces are pale pebbles and dark sticks.

## Dominoes

The table (`buildDominoes`) is green baize in a wooden frame. `DOMINOES` in `boards.js` lays out the cells:
- the line of play snakes out both ways from the lead in the centre, turning at the table's edge;
- each seat's hand runs along one edge, two rows deep. The viewer's seat is nearest the camera (`state.viewer`), the others round the table in turn order;
- the boneyard is a face-down pile, its size from `BoneyardCell`'s count.

Tiles are ivory with black pips and a brass spinner (`pieces.js` `domino`); the variant is `code|yaw`, and code 0 is a face-down tile. Doubles lie across the line. Hidden tiles reach JS with their owner but count 0, and the boneyard's order never does (`BoardSceneState`).

## Kōnane

The board (`buildKonane`) is a *papamū*: a lava slab with a cup pecked in for each point, built for whichever size (6, 8 or 10) the game uses. The stones are Go's slate and shell (`goStone`), for black basalt and white coral. In the opening (fewer than two holes), `markers.js` rings the stones that may be lifted, which are the clickable cells, since a lift is a move from -1.

## Alquerque

The board (`buildAlquerque`) is walnut with the alquerque lines inlaid in boxwood and a border of zellige-coloured tiles. `ALQ` in `boards.js` is Bagh Chal's `alquerque(5, 6, 1)` pattern spaced 1.25 apart, so draughts' men (`checker`) fit between the points. Taken pieces go to the capture trays.

## Hare and Hounds

The board (`buildHareAndHounds`) is an oak panel with the 11 points inked on and *les chiens* and *le lièvre* burnt in at each end. `HARE` in `boards.js` mirrors `HareAndHoundsRules`' lines. The hounds (`hound`) run towards the hare (+x); the hare (`hare`) sits up looking back at them. Both stand on the hunt games' coloured base.

## Aadu Puli Aattam

The board (`buildAaduPuli`) is a granite slab with the lines cut in as grooves, as on the boards carved into temple floors. `AADU` in `boards.js` mirrors `AaduPuliRules`' lines and gives each point its place on the printed board, the fan lines spreading out from the apex. Tigers, goats and the hand and taken piles are Bagh Chal's.

## Bagh Chal

The board (`buildBaghChal`) is a plate of hammered brass with engraved lines and a petal border on a carved wooden stand. `alquerque(size, stride, firstRow)` in `boards.js` mirrors `AlquerqueGrid`, and `BAGH` holds Bagh Chal's layout (the top grid row keeps count, so points start on row 1). Tigers are striped and crouched, facing down the board; goats are white with curled horns (`tiger`, `goat`, on the same coloured bases as Fox and Geese). The markers draw the goats still to place on the table to the left and the taken goats to the right, from the count cells.

## Fox and Geese

The board (`buildFoxBoard`) is a cross of pale ash: two crossed slabs, with the lines and 33 points painted on a canvas clipped to the cross. `FOX` in `boards.js` mirrors `FoxAndGeeseRules`' points and lines (diagonals through points whose row + column is even). The geese are white goose figures facing up the board and the fox a sitting red fox facing them (`goose`, `fox`), each on a base in its side's colour. Moves and captures use the shared movement and capture-tray animations.

## Game of Goose

The board (`buildGoose`) is one painted canvas on a wooden slab: 64 squares (the start and 1–63) spiralling inwards round an 8×8 board, with geese, a bridge, an inn, a well, a maze, a prison, a skull and a golden goose on 63 (`drawGooseBoard`, `drawGoosePicture`). `GOOSE` in `boards.js` mirrors `GooseRules`' spiral and `Journey`. Tokens are the Snakes and Ladders race pawns (several share a square), and the two dice land on the table to the right.

`syncGoose` walks the token square by square, honks and flies it on again from each goose, counts back from 63 on an overshoot, and jumps it over the bridge, back from the maze or home from death.

## Royal Game of Ur

The board (`buildUr`) is three bitumen-black boxes, the block of 12 squares, the 2-square bridge and the block of 6, each with a lapis band, laid along x with X's side nearest the camera. Each square is a tile with its inlay painted on a canvas (`drawUrSquare`, chosen by `urPattern`): rosettes, eyes, five dots, chequers and studs in shell, lapis and red. `UR` in `boards.js` mirrors `UrRules`' geometry (cells, routes, `stepOf`). The two gaps in the outer rows hold clay dishes on the table for each side's waiting and finished pieces, and the dice land on the table to the right.

Pieces are flat discs with five inlaid dots (`urStack`; a cell's count is how many, so the dishes draw a pile). The dice are four dark pyramids; a marked tip pointing up gets a white cap (`urDice`, from the throw's bit mask). `syncUr` hops the piece that moved square by square along its route and flies a taken piece back to its dish once the mover lands.

## Mancala

A carved wooden board: the top is a wood plane with the pit openings cut out (alpha-tested, so it never hides the far row's labels), with lathed bowls beneath. Each pit's stones are one cached template per seed count (`seeds` in `pieces.js`); each stone is coloured glass (`mats.glass`: clear in the middle, denser and brighter at the edges through fresnel opacity and emission). Count labels sit on the rim. A move swaps the changed piles and pops them in a ripple around the board in sowing order (`sowMancala`).

## Shatranj, Makruk, Senterej, Shatar and Sittuyin

All five are in `heritage.js`: `buildHeritageBoard` rules the board to each game's `STYLES` entry (cloth, wood or Shatar's painted squares; Sittuyin adds the two diagonals and a shelf at each end for the pieces still to place), and `heritagePiece` turns the sets: domes and thrones for Shatranj and Senterej, stupas, boats and cowries for Makruk and Sittuyin, carved animals and carts for Shatar.

## Start-screen previews

`renderPreview(json)` builds a throwaway `BoardRenderer` on a hidden 480×270 canvas (render loop stopped, animations and particles off), waits for `scene.executeWhenReady`, renders one frame and returns a JPEG data URL. It is marked `preview` so disposing it doesn't switch off the live board's sounds. `lobbyPreviews.js` queues one game at a time and skips games once the start screen has closed. It only renders games without a shipped still in `wwwroot/images/previews` (see `tools/render-previews`, which calls its `renderAll` to make them).

## Piece finishes

- **Backgammon checkers** are lathed with a bevelled rim and two face grooves, in marbled resin (`mats.marbled`) of the player's colour. A stack is clones of one checker, each turned so the marbling differs.
- **Go and Gomoku stones** are biconvex lenses (`lensProfile`): slate for the first player (black) and clam shell for the second (white), whatever the player colours. Turning off **Traditional Go stones** (`GraphicsSettings.TraditionalStones`, under *Appearance*) gives lens stones in the player colours instead; the switch is part of the layout key for Go and Gomoku, so toggling it rebuilds the pieces. Hex keeps lens stones in the player colours.
- **Mancala seeds** are glass beads (see Mancala).

## Battleship and Code Breaker extras

- Battleship's two layers render side by side with an "X FLEET" / "O FLEET" plate. While you place ships, `BoardSceneState.Ghost` carries a translucent preview of the hovered placement. `GameBoard` builds it by simulating the click on a copy of the board.
- Hull segments pick their bow and stern shape from neighbouring cells *within the same layer* (`shipVariant`).
- Code Breaker's secret row has clickable holes and a ✓ lock button (cell 114). The shield opens whenever the viewer is the code maker or the game is over.

## Camera

`ArcRotateCamera`: drag to orbit, pinch to zoom on touch. The mouse wheel is left for page scrolling. Double-clicking empty space resets the view. The view is fitted to the board's bounding box for the current aspect ratio (`frameCamera` / `fitDistance`).

Every game shares one stage: the canvas fills the game card edge to edge at a height set by the window (`clamp(380px, 100vh − 15rem, 880px)`), with a CSS vignette on top. There are no per-game canvas shapes; the camera fitting does the work, so a wide board like Backgammon simply sits closer to the camera.

**Fly-in:** when a new game's board is built (the game or board size changed, or the board appears for the first time, e.g. leaving the start screen), `flyIn()` frames the home view, starts the camera higher, wider and turned about 50° round, and swoops it home over 1.15 s (`moveCamera(..., ease.outCubic)`) while the canvas fades in. Colour or spacing changes that rebuild the board keep the plain `frameCamera`. With *Animations* off the camera jumps straight home.

Camera gotchas:

- Call `setTarget(target, false, false, true)`. With the default arguments, Babylon keeps the camera's old *position* and recomputes alpha, beta and radius from it, which silently undoes the fitted distance whenever the board centre moves (it used to leave every game at the previous game's distance).
- A resize during a camera move (switching games can change the page layout) re-aims the move: `moveCamera` records `cameraGoal`, and the resize observer calls `refitCameraGoal` to refit the distance for the new canvas shape instead of letting the old tween finish at a stale distance.

In 3D Tic-Tac-Toe the perspective sliders drive the camera angles and the layer gap.

## Adding a game

1. Add a board style in `boards.js` (a `CHECKER_STYLES` entry, a textured surface, or a custom builder like Connect Four / Code Breaker), and a background in `backdrops.js`. Give the game a soundscape in `SCENES` in `ambience.js`.
2. Add a case in `PieceFactory.build` in `pieces.js` for the game's pieces.
3. If pieces move between cells, add the game to `MOVEMENT_GAMES` in `palette.js` so moves slide instead of drop.
4. If some pieces must stay hidden, extend `PieceVisibility.IsVisible`. That keeps both renderers consistent.

## Gotchas

- `BoardSceneState` is compared as a JSON string; only changed snapshots cross the circuit.
- Piece templates are built per (game, piece, owner, variant); changing player colours rebuilds the factory.
- Players 3–6 (owners 3–6) take their colour from `state.colours` (every player's colour, X first; `BoardSceneState.Colours`), via `PieceFactory.ownerHex`. The Chinese Checkers star tints each player's home point in their colour and the empty points in pastels (`SEATS` in `boards.js` must match `ChineseCheckersRules.Seats`).
- The glow layer only picks up meshes with `metadata.glow` set (markers), so pieces and boards never bloom by accident.
- When the browser tab is hidden, `requestAnimationFrame` pauses and so do animations. They resume when the tab is visible again.
- The page loads the renderer through fingerprinted URLs (e.g. `boardRenderer.<hash>.js`) fixed at build time, so after editing a file in `wwwroot/js/board3d/` restart the app; a browser reload alone keeps the old script.
- Bumping the Babylon.js version means replacing `wwwroot/lib/babylonjs/babylon.js`, the CDN URL and the `integrity` hash in `babylonLoader.js`.

## Sound

`wwwroot/js/sound.js` synthesises every sound with WebAudio, themed per game (`KITS`). Each game has its own instrument and tune style for results: a harpsichord fanfare for Chess, a koto in a pentatonic scale for Go and Gomoku, a funky synth for Take the Brain, a horn for Battleship and Hnefatafl, an oud for Backgammon, a xylophone for Snakes and Ladders (a climbing scale up a ladder, a slide whistle down a snake), bells, a card flick and a sparkle on shortcuts for Rainbow Trail, brass, a card snap and a rubber bonk for Knockabout, a piano and a cartoon boing for a Ludo token knocked home, temple bells, scattering cowries and a tabla stroke for Pachisi, chip-tune for Tic-Tac-Toe, and so on.

- **Board sounds:** the renderer calls `tttSound.effect(kind, delay, game)` as animations land. The generic kinds `land`, `capture`, `promote` and `dice` become the game's own sound: a felted thunk and a knock for Chess, disc clacks for Draughts, a rattle as a Connect Four disc drops, rolling dice in Backgammon. Specific kinds (`stone`, `neon`, `peg`, `flip`, `splash`, `boom`, `seed`, `chime`, `scribble`) play as they are. While the 3D board is active it owns move sounds, so the generic `move` sound from Blazor is skipped.
- **Cues from Blazor:** `tttSound.play(name, game)` through `HomeViewModel.PlaySoundAsync`. Names: `move`, `win`, `loss`, `draw`, `check` (Chess, when the side to move is in check), `illegal` (a soft buzz when you click a full square or a piece that can't move) and `achievement`.
- **Win or loss:** `HomeViewModel.ResultSound` plays `loss` when the side you play loses, against the computer or online. In PvP and CvC every result is a win. Battleship's loss is a sinking ship.
- **Volume:** everything goes through one gain node, read from `bg_sfx_volume` (0–1, default 1). All sounds respect the mute button.

### Background music

`wwwroot/js/music.js` (`window.bgMusic`) plays music for each game. Each game has a playlist:
- **Composed music:** written live in WebAudio in a style that suits the game (`STYLES`, chosen by `STYLE_FOR`): a baroque harpsichord prelude for Chess, a waltz for Draughts, 70s funk for Take the Brain, a sea shanty for Battleship, koto in a pentatonic scale for Go and Gomoku (a slow teahouse tune for Xiangqi, a 12-beat zither piece over a frame drum for Janggi), a Viking horn and frame drum for Hnefatafl, oud and darbuka for Backgammon, a fairground waltz for Snakes and Ladders, a music box over marimba for Rainbow Trail, boardwalk surf rock for Knockabout, skiffle for Ludo, a raga in the evening scale over a drone for Pachisi, a plucked lyre over a drone and frame drum for the Royal Game of Ur, a harp with clappers for Senet, a whistle jig for the Game of Goose, a hunting horn for Fox and Geese, a bamboo flute for Bagh Chal, a veena over a drone for Aadu Puli Aattam, a hunting-horn fanfare for Hare and Hounds, a lute over a frame drum for Alquerque, a slack-key guitar for Kōnane, an accordion salegy for Fanorona, cool jazz piano for Lines of Action, koto in the in scale for Shogi, taarab oud and darbuka for Bao, clay flute and log drums for Patolli, chip-tune for Tic-Tac-Toe, and so on. Each style has a tempo, key, scale, chord progression, instruments, and bass, chord, melody and drum patterns. A seeded generator writes a 4-bar melody over the chords, plays it twice, then writes a new one, so the music changes but keeps each game's own character.
- **Recorded tracks:** free-licensed recordings listed in `TRACKS` play first where a game has one: Bach for Chess, Chopin for Draughts, Satie for Othello, Joplin for Connect Four and a sea shanty for Battleship. The files are in `wwwroot/audio` and credited in `wwwroot/audio/CREDITS.md`. Only CC0, public domain or CC-BY (with credit) are allowed. They stream through an `<audio>` element into the same gain chain; if a browser can't play one, the playlist moves on to the composed music.

The renderer calls `bgMusic.set(game)` when a game appears and `stop()` when the board goes away. Music fades in and out, starts after the first click or key (browser autoplay rules), and pauses while the tab is hidden. `duck()` lowers it while a win or loss tune plays. It has its own switch and volume (`bg_music`, `bg_music_volume`; on by default at 0.6) and also follows Mute.

### Ambient sound

`wwwroot/js/ambience.js` (`window.bgAmbience`) plays a quiet looping soundscape matched to the game's backdrop. It is built from WebAudio noise beds, pads and randomly timed one-shots, with no audio files.

| Scene | Games | Sound |
|-------|-------|-------|
| `sea`, `shore` | Battleship, Backgammon, Knockabout, Kōnane, Bao, Mū Tōrere | Swelling surf, distant gulls |
| `fireside` | Draughts, Nine Men's Morris, Hnefatafl | Low fire rumble, random crackles |
| `study` | Chess, Dots and Boxes | Room tone and a ticking clock |
| `wind` | Breakthrough, Hex, Janggi, Senet, Fox and Geese, Bagh Chal, Patolli | Gusting wind |
| `garden` | Go, Gomoku, Shogi, Xiangqi, Snakes and Ladders, Game of Goose, Pachisi, Rainbow Trail, Aadu Puli Aattam, Hare and Hounds, Alquerque, Surakarta, Hasami Shogi | Breeze, wind chimes, water drips |
| `savanna`, `night` | Mancala, Royal Game of Ur, Fanorona, Chinese Checkers, Game of the Amazons, Yoté | Wind and insects; night crickets |
| `synth` | Tic-Tac-Toe, Take the Brain | Detuned pad with sparse notes |
| `hq` | Code Breaker | Mains hum, terminal blips |
| `room` | Othello, Connect Four, Lines of Action, Dominoes | Soft room tone |

- **When it plays:** `syncBackdrop` calls `bgAmbience.set(game)` once the backdrop is built, and `stop()` when backgrounds are off. Disposing the board (the start screen) also calls `stop()`. Start-screen preview renders never touch it. Scenes cross-fade over 1.2 s.
- **Switches:** it has its own switch and volume on the sound bar under the board (`SoundControls` → `bgAudio.setAmbient` / `setAmbientVolume`, stored as `bg_ambient` and `bg_ambient_volume`, on by default). Mute silences it too: `ToggleMuteAsync` calls `bgAmbience.refresh()` and `bgMusic.refresh()`.
- **Browser rules:** browsers only start audio after a user gesture, so the first click or key press starts the soundscape. The audio context is suspended while the tab is hidden.

## Graphics settings and replays

- `BoardSceneState.Graphics` carries the user's switches. Backgrounds off disposes the backdrop and makes the canvas transparent. Shadows toggle `shadowEnabled` on the sun. Effects off skips particles. Animations off finishes every tween immediately.
- **High quality** (off by default) is `syncQuality()`: shadows switch from PCF to contact-hardening (soft) shadows, and the playing surface is lacquered. Board meshes that are flat, wide and level with the cells get a cloned material with a glossier finish and a blurred `MirrorTexture` that reflects the pieces (`renderListPredicate` picks meshes with `metadata.pieceRoot`). Vertical boards (Connect Four) and the capture trays are skipped. Turning it off (or a rebuild) restores the original materials (`clearReflections`).
- **Colours** (`GraphicsSettings.Palette`, set under *Accessibility* in the game controls):
  - **What changes:** `apply()` copies the palette's marker colours from `PALETTES` (standard, Okabe–Ito `colourBlind`, `highContrast`) into `COLOURS`. High contrast also draws rings thicker and fully opaque.
  - **Player colours:** choosing a palette also sets its player colours (`Palettes.PlayerColours`: blue/orange for colour-blind safe), replacing any custom colours. They can still be changed afterwards.
  - **Page styles:** `tttEffects.setPageMode` puts `palette-colour-blind` / `palette-high-contrast` on `<html>`. In `app.css`, colour-blind safe recolours wins/losses (stats, record bar, puzzle verdicts), and high contrast strengthens muted text, borders and focus rings.
- **Reduce motion** (`GraphicsSettings.ReduceMotion`; on by default on a first visit if the system has *prefers-reduced-motion*):
  - **In the 3D board:** no camera fly-in, no pulsing markers, no particles (it forces Effects off), and tweens run at 3× speed (`Tweens.speed`), so pieces still visibly move but quickly.
  - **In the page:** no confetti or board shake. The `reduce-motion` class on `<html>` cuts CSS animations and transitions to nothing.
- **Automatic quality** (`GraphicsSettings.AutoQuality`, on by default; *Automatic quality* under *3D graphics*) is the `autoQuality.js` mixin:
  - **Measuring:** `tickAutoQuality(dt)` runs after every frame. It waits 2.5 s after a game starts (fly-in, shader compiles, backdrop building), then counts frames in 3 s windows. It pauses while the tab is hidden and ignores gaps over a second. Measuring restarts when the game changes or the switch is turned back on, and stops after two smooth windows in a row.
  - **Turning down:** two windows in a row under 30 fps turn down one thing, then it waits and measures again. The order is high quality, then particles and effects, then shadows. Each is turned off in the scene at once and reported through `OnAutoQualityLowered(step)` → `GameBoard.OnQualityLowered` → `HomeViewModel.LowerGraphicsAsync`. That saves the setting (so the panel shows it) and shows a short notice (`QualityNotice`, bottom-left). After that it lowers the render resolution (`setHardwareScalingLevel` × 1.5, up to twice), for this session only.
  - **Turning back on:** nothing turns itself back on. A switch turned on by hand can be turned off again on a slow device unless *Automatic quality* is off.
  - **Testing it:** throttle `requestAnimationFrame` in the console (`const raf = requestAnimationFrame.bind(window); window.requestAnimationFrame = cb => setTimeout(() => raf(cb), 60);`), then switch games. `console.info` logs each step.
- Gotcha: `StandardMaterial.clone()` copies textures, and a copy of a canvas (`DynamicTexture`) is never ready, so the mesh silently stops drawing. The lacquer clone shares the original textures instead.
- During a replay `GameBoard` renders `ReplayBoard` instead of the live board and accepts no input. Because the renderer diffs snapshots, stepping through a replay animates the moves.

### The shared card table
`traditional/cards.js` draws every game on C#'s `CardRules`: `cardTable({...})` takes the pack, the cloth, the size of a hand and where the cards in the middle lie, and returns the module. `traditional/faces.js` paints the Latin, German and tarot packs; the French one is Klondike's.

### Shax, Dara and Zamma
Shax is Morabaraba's ground without the diagonals (`buildMorris`). Dara borrows Yoté's sand board (`buildYote`) with doum nuts and peeled sticks, and shows the pieces still to drop beside it (`traditional/dara.js`). Zamma is a 9 × 9 alquerque on tooled leather (`traditional/zamma.js`). `traditional/index.js` is merged into the table in `modern/index.js`, so a new traditional game needs only a module and a line there.

## Koi-Koi

The 48 flower cards are painted in `modern/flowerCards.js`, a function for each flower and one for each special card, with the month's number in the corner. `modern/koiKoi.js` lays the table: each taken card has its own place in a row sorted by kind, so a gap is a card still to be had.

## Lafo

`modern/lafo.js` repeats `Core/Services/LafoPhysics.cs` step for step, in the same order, to show each pitch: change one and change the other. The discs' cells move with their counts (`setPlaces`), and the slide has its own tween owner so that the next aim doesn't cut it short.

## Hanahuda

`modern/hanahuda.js` uses the cards of `flowerCards.js`. A taken card has one cell whoever took it, so `sync` moves the cell to that side's row first. The rows are worked out from the number of sides (`rows`), and the other players' hands share the top row.


## Photorealistic 3D PBR Pipeline & Quality Tiers (2026-12-31)

The renderer supports three active tiers controlled by `GraphicsSettings.Quality` (`GraphicsQuality.Auto` default, persisted in `ttt_graphics` with full backwards compatibility for older saves):

| Tier | Mode | Materials | Environment & Post | Shadows & Scaling |
|------|------|-----------|--------------------|-------------------|
| `photo` | Photorealistic 3D | `PBRMaterial` with procedural tangent-space normal maps, pore-depth roughness maps, clearcoat, velvet felt sheen, metallic reflections, glass IOR 1.52, veined marble, slate, clam-shell | Zero-download procedural studio HDR `RawCubeTexture` (`environment.js`, presets `warm`/`daylight`/`cool`), ACES Filmic tone mapping, subtle warm vignette (off in `HighContrast`), FXAA + sharpen `DefaultRenderingPipeline` (WebGL2 live view) | High-quality PCF / PCSS (hardware WebGL2), DPR scaling up to `2×` |
| `standard` | Standard 3D | Crisp `StandardMaterial` | Direct lights (sun/hemi/rim), no post-processing | Medium PCF shadows, `1×` scaling |
| `simple` | Simple 3D (fast) | Crisp `StandardMaterial` | Brighter ambient/sun fill (`hemi 0.85`, `sun 1.0`) so scenes stay clear without shadows | Shadows, glow/highlight layers, and mirror reflections off; `1.25×` hardware scaling |

- **Capability detection (`capabilities.js`):** Probes WebGL2, software renderer strings (`SwiftShader`, `llvmpipe`, `Basic Render Driver`, etc.), `maxTextureSize`, `maxAnisotropy`, `deviceMemory`, `hardwareConcurrency`, and `navigator.connection.saveData`. Logs a compact summary on `window.bgBoard3dCaps` via `formatCapabilitySummary`.
- **Automatic step-down (`autoQuality.js`):** On two consecutive 3 s windows under 30 fps, lowers in order: `highQuality` (mirror reflections) → `quality:standard` (PBR → Standard) → `effects` → `shadows` → `quality:simple` (Standard → Simple) → session render scaling. Each saved change surfaces `QualityNotice`.
- **UI & live feedback:** The `3D graphics` selector appears in both `#settings-drawer` (`MainLayout.razor`, with a `Reset` button back to `Automatic` and live `Active: <tier> (<reason>)` hint reported via `GameBoard.NotifyQualityTierChanged`) and `GameControls.razor` (`Appearance & AI Visuals`), plus quick-switch commands in `CommandPalette`.
- **Safety:** `BoardRenderer.init()` guards against early disposal right after capability detection, and `MaterialLibrary.setPbr()` disposes all cached textures (including normal, roughness, and shared micro-normal maps) before switching tiers. `boards.js` updates the Focus surface alpha flag for both `albedoTexture` and `diffuseTexture`.
