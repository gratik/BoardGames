// Static board geometry per game, plus the cell → world position map used for pieces and picking.

import { drawWoodGrain, drawNoise } from './materials.js';
import { buildHeritageBoard } from './heritage.js';
import { CARROM } from './carromPhysics.js';
import { MODERN } from './modern/index.js';
import { buildTurnToStone } from './turnToStone.js';

const TILE_H = 0.05;

const CHECKER_STYLES = {
    Chess: { light: ['maple', '#ecd3a8', '#c79c68', 3], dark: ['walnut', '#86552f', '#4d2b14', 5], frame: ['frame-walnut', '#4a2c1a', '#1f1009', 7], labels: true },
    Draughts: { light: ['cream', '#efe1c3', '#cdb48a', 13], dark: ['mahogany', '#5a2a1d', '#2a0f08', 17], frame: ['frame-dark', '#2d1d14', '#120905', 19] },
    // Lasca: played on the light squares (the corners); a green-stained board in a café frame, labelled a–g, 1–7.
    Lasca: { light: ['lasca-maple', '#ead9b4', '#c4a676', 251], dark: ['lasca-green', '#2f4a38', '#15261b', 253], frame: ['lasca-frame', '#3a2414', '#170c05', 257], labels: true },
    Breakthrough: { light: ['ash', '#d9d4c7', '#a9a291', 29], dark: ['slate-wood', '#59626e', '#353c45', 31], frame: ['frame-grey', '#33373d', '#1b1d21', 37] },
};

/**
 * @returns {{
 *   root: any,
 *   cells: Map<number, {pos:any, pick:any}>,
 *   vertical: boolean,
 *   camera: {alpha:number, beta:number},
 *   shield?: any,
 *   markerLift: number,
 * }}
 */
export function buildBoard(B, scene, mats, state) {
    if (MODERN[state.game]) return MODERN[state.game].build(B, scene, mats, state);
    switch (state.game) {
        case 'TurnToStone': return buildTurnToStone(B, scene, mats, state);
        case 'ConnectFour': return buildConnectFour(B, scene, mats, state);
        case 'CodeBreaker': return buildCodeBreaker(B, scene, mats, state);
        case 'Mancala':
        case 'ToguzKorgool': return buildMancala(B, scene, mats, state);
        case 'NineMensMorris':
        case 'Morabaraba':
        case 'Shax':
        case 'Chamgonu': return buildMorris(B, scene, mats, state);
        case 'Hex': return buildHex(B, scene, mats, state);
        case 'Y': return buildY(B, scene, mats, state);
        case 'Threeways': return buildThreeways(B, scene, mats, state);
        case 'Pegbridge': return buildPegbridge(B, scene, mats, state);
        case 'DotsAndBoxes': return buildDots(B, scene, mats, state);
        case 'ChineseCheckers': return buildStar(B, scene, mats, state);
        case 'Backgammon': return buildBackgammon(B, scene, mats, state);
        case 'SnakesAndLadders': return buildSnakes(B, scene, mats, state);
        case 'RainbowTrail': return buildTrail(B, scene, mats, state);
        case 'Knockabout': return buildKnockabout(B, scene, mats, state);
        case 'Ur': return buildUr(B, scene, mats, state);
        case 'Senet': return buildSenet(B, scene, mats, state);
        case 'Goose': return buildGoose(B, scene, mats, state);
        case 'FoxAndGeese': return buildFoxBoard(B, scene, mats, state);
        case 'BaghChal': return buildBaghChal(B, scene, mats, state);
        case 'AaduPuli': return buildAaduPuli(B, scene, mats, state);
        case 'HareAndHounds': return buildHareAndHounds(B, scene, mats, state);
        case 'Alquerque': return buildAlquerque(B, scene, mats, state);
        case 'Konane': return buildKonane(B, scene, mats, state);
        case 'Fanorona': return buildFanorona(B, scene, mats, state);
        case 'LinesOfAction': return buildLinesOfAction(B, scene, mats, state);
        case 'Surakarta': return buildSurakarta(B, scene, mats, state);
        case 'Amazons': return buildAmazons(B, scene, mats, state);
        case 'MuTorere': return buildMuTorere(B, scene, mats, state);
        case 'HasamiShogi': return buildHasamiShogi(B, scene, mats, state);
        case 'MakYek': return buildMakYek(B, scene, mats, state);
        case 'Shatranj': case 'Makruk': case 'Senterej': case 'Shatar': case 'Sittuyin': return buildHeritageBoard(B, scene, mats, state);
        case 'Camelot': return buildCamelot(B, scene, mats, state);
        case 'Outbreak': return buildOutbreak(B, scene, mats, state);
        case 'LAttaque': return buildLAttaque(B, scene, mats, state);
        case 'Overboard': return buildOverboard(B, scene, mats, state);
        case 'Kolowis': return buildKolowis(B, scene, mats, state);
        case 'Yote': return buildYote(B, scene, mats, state);
        case 'Dominoes': return buildDominoes(B, scene, mats, state);
        case 'CrazyEights': return buildCrazyEights(B, scene, mats, state);
        case 'GinRummy': return buildGinRummy(B, scene, mats, state);
        case 'Cribbage': return buildCribbage(B, scene, mats, state);
        case 'Hearts': return buildHearts(B, scene, mats, state);
        case 'Mahjong': return buildMahjong(B, scene, mats, state);
        case 'MahjongSolitaire': return buildMahjongSolitaire(B, scene, mats);
        case 'Whist': return buildWhist(B, scene, mats, state);
        case 'Spades': return buildSpades(B, scene, mats, state);
        case 'Baloot': return buildBaloot(B, scene, mats, state);
        case 'Belot': return buildBelot(B, scene, mats, state);
        case 'Klondike': return buildCardTable(B, scene, mats, KLONDIKE, [[0, '↻'], [1], [3, '♠'], [4, '♥'], [5, '♦'], [6, '♣']]);
        case 'Pyramid': return buildCardTable(B, scene, mats, PYRAMID, []);
        case 'Golf': return buildCardTable(B, scene, mats, GOLF, [[0, '↻'], [1]]);
        case 'Spider': return buildCardTable(B, scene, mats, SPIDER, [[0, '↻'], ...[2, 3, 4, 5, 6, 7, 8, 9].map(c => [c, '♠'])]);
        case 'FreeCell': return buildCardTable(B, scene, mats, FREECELL, [[0], [1], [2], [3], [4, '♠'], [5, '♥'], [6, '♦'], [7, '♣']]);
        case 'Shogi': return buildShogi(B, scene, mats, state);
        case 'Bao':
        case 'Omweso': return buildBao(B, scene, mats, state);
        case 'Patolli': return buildPatolli(B, scene, mats, state);
        case 'Puluc': return buildPuluc(B, scene, mats, state);
        case 'LandlordsGame': return buildLandlord(B, scene, mats, state);
        case 'Yacht': return buildYacht(B, scene, mats, state);
        case 'Farkle': return buildFarkle(B, scene, mats, state);
        case 'LiarsDice': return buildLiarsDice(B, scene, mats, state);
        case 'Goofspiel': return buildGoofspiel(B, scene, mats, state);
        case 'Concentration': return buildConcentration(B, scene, mats, state);
        case 'LetterMaze': return buildLetterMaze(B, scene, mats, state);
        case 'Shires': return buildShires(B, scene, mats, state);
        case 'SwingsAndRoundabouts': return buildRoad(B, scene, mats, state);
        case 'SixFeathers': return buildSixFeathers(B, scene, mats, state);
        case 'KnowYourOnions': return buildQuizShow(B, scene, mats, state);
        case 'Timberstack': return buildTimberstack(B, scene, mats, state);
        case 'Minesweeper': return buildMinesweeper(B, scene, mats, state);
        case 'Nonogram': return buildNonogram(B, scene, mats, state);
        case 'Carrom': return buildCarrom(B, scene, mats, state);
        case 'ShutTheBox': return buildShutTheBox(B, scene, mats, state);
        case 'Nim': return buildNim(B, scene, mats, state);
        case 'UltimateTicTacToe': return buildUltimate(B, scene, mats, state);
        case 'Focus': return buildFocus(B, scene, mats, state);
        case 'Hedgerow': return buildHedgerow(B, scene, mats, state);
        case 'Fourfold': return buildFourfold(B, scene, mats, state);
        case 'Sprouts': return buildSprouts(B, scene, mats, state);
        case 'PegSolitaire': return buildPegSolitaire(B, scene, mats, state);
        default: return buildFlat(B, scene, mats, state);
    }
}

// ── Flat, square-grid boards (optionally several layers) ─────────────

function layerOffset(B, state, layer, margin) {
    if (state.depth <= 1) return B.Vector3.Zero();
    if (state.perspective) {
        const gap = 1 + (Math.max(-300, Math.min(0, state.spacing)) + 300) / 100; // 1 … 4 units
        return new B.Vector3(0, layer * gap, 0);
    }
    // Side by side, with a channel between the frames.
    return new B.Vector3((layer - (state.depth - 1) / 2) * (state.size + margin * 2 + 0.6), 0, 0);
}

function buildFlat(B, scene, mats, state) {
    const { size, depth, game } = state;
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const checker = CHECKER_STYLES[game];
    const stacked = depth > 1 && state.perspective;
    const margin = game === 'Battleship' ? 0.75 : checker?.labels ? 0.55 : 0.4;
    const half = (size - 1) / 2;
    const cols = state.columns || size;  // Take the Brain plays on 7 of the grid's 8 columns
    const halfX = (cols - 1) / 2;

    for (let layer = 0; layer < depth; layer++) {
        const offset = layerOffset(B, state, layer, margin);
        const layerRoot = new B.TransformNode(`layer-${layer}`, scene);
        layerRoot.parent = root;
        layerRoot.position.copyFrom(offset);

        // Frame slab
        const slabW = size + margin * 2, slabX = cols + margin * 2;
        const slab = B.MeshBuilder.CreateBox('slab', { width: slabX, height: 0.25, depth: slabW }, scene);
        slab.position.y = -TILE_H - 0.125;
        slab.parent = layerRoot;
        slab.receiveShadows = true;
        slab.isPickable = false;

        const frameTop = B.MeshBuilder.CreateGround('frame-top', { width: slabX, height: slabW }, scene);
        frameTop.position.y = -TILE_H + 0.001;
        frameTop.parent = layerRoot;
        frameTop.receiveShadows = true;
        frameTop.isPickable = false;

        let surface = null; // single textured play surface instead of individual tiles
        if (checker) {
            const [fName, fBase, fGrain, fSeed] = checker.frame;
            slab.material = mats.wood(fName, fBase, fGrain, fSeed, 0.35);
            frameTop.material = checker.labels
                ? chessFrameMaterial(mats, size, margin, fBase, fGrain, fSeed)
                : slab.material;
        } else if (game === 'Hnefatafl') {
            slab.material = mats.wood('tafl-frame', '#3e2614', '#1a0d05', 137, 0.35);
            frameTop.material = mats.canvas(`tafl-frame-${size}`, 1024, 1024, (ctx, w) => {
                drawWoodGrain(ctx, w, '#4a2e18', '#1f1008', 139, 120);
                // a band of interlace along the frame
                ctx.strokeStyle = 'rgba(214, 170, 96, 0.55)'; ctx.lineWidth = 6;
                const m = w * margin / (size + margin * 2);
                for (let k = 0; k < 2; k++) {
                    ctx.beginPath();
                    for (let x = 0; x <= w; x += 8) {
                        const y = m / 2 + Math.sin(x / 18 + k * Math.PI) * m * 0.22;
                        if (x === 0) ctx.moveTo(x, y); else ctx.lineTo(x, y);
                    }
                    ctx.stroke();
                }
            }, { gloss: 0.3 });
        } else if (game === 'TicTacToe') {
            slab.material = mats.plastic(stacked ? '#3b4252' : '#262b36', { gloss: 0.4, alpha: stacked ? 0.35 : 1 });
            frameTop.material = slab.material;
        } else if (game === 'TakeTheBrain') {
            // Painted card: tilted squares and bold outlined arrows (see drawBrainBoard), red surround.
            slab.material = mats.plastic('#c9361a', { gloss: 0.25 });
            frameTop.material = mats.canvas(`ttb-frame-${cols}x${size}`, Math.round(slabX * 64), Math.round(slabW * 64),
                (ctx, w, h) => drawBrainFrame(ctx, w, h, 64), { gloss: 0.15 });
            const ptrs = state.pointers ?? [];
            surface = mats.canvas(`ttb-board-${cols}x${size}-${ptrs.join('.')}`, cols * 160, size * 160,
                (ctx, w, h) => drawBrainBoard(ctx, w, h, cols, size, ptrs), { gloss: 0.15 });
        } else if (game === 'Ludo' || game === 'Knockabout') {
            const knock = game === 'Knockabout';
            slab.material = knock ? mats.plastic('#1f2a36', { gloss: 0.4 }) : mats.wood('ludo-frame', '#8a5a2b', '#4f2f12', 227, 0.35);
            frameTop.material = slab.material;
            const seatColours = ludoSeatColours(state);
            surface = mats.canvas(`${game}-${seatColours.join('.')}${knock && state.variant === 1 ? '-slides' : ''}`, 15 * 96, 15 * 96, (ctx, w) => drawLudoBoard(ctx, w, seatColours, knock, state.variant === 1), { gloss: knock ? 0.35 : 0.25 });
        } else if (game === 'Pachisi') {
            slab.material = mats.wood('pachisi-frame', '#5a2d14', '#2a1206', 229, 0.35);
            frameTop.material = slab.material;
            const seatColours = pachisiSeatColours(state);
            surface = mats.canvas(`pachisi-${seatColours.join('.')}`, 19 * 80, 19 * 80, (ctx, w) => drawPachisiBoard(ctx, w, seatColours), { gloss: 0.12 });
        } else if (game === 'Othello') {
            slab.material = mats.wood('frame-othello', '#3a2416', '#170c05', 53, 0.35);
            frameTop.material = slab.material;
            surface = mats.canvas(`felt-${size}`, size * 64, size * 64, (ctx, w) => drawFelt(ctx, w, size), { gloss: 0.05 });
        } else if (game === 'Xiangqi' || game === 'Janggi') {
            // Pieces stand on the points: one painted surface of lines, river and palaces.
            const janggi = game === 'Janggi';
            slab.material = janggi ? mats.wood('janggi-edge', '#b9894f', '#8a5f2c', 151, 0.3) : mats.wood('xq-edge', '#a8743e', '#6e4520', 149, 0.3);
            frameTop.material = slab.material;
            surface = mats.canvas(`${game}-board`, cols * 64, size * 64, (ctx, w, h) => drawPalaceBoard(ctx, w, h, cols, size, janggi), { gloss: 0.25 });
        } else if (game === 'Gomoku' || game === 'Go') {
            slab.material = mats.wood('kaya-edge', '#c99a55', '#9a6b2f', 59, 0.3);
            frameTop.material = slab.material;
            surface = mats.canvas(`kaya-${size}`, size * 48, size * 48, (ctx, w) => drawGoBoard(ctx, w, size), { gloss: 0.3 });
        } else if (game === 'Battleship') {
            slab.material = mats.plastic('#24313f', { gloss: 0.4 });
            frameTop.material = mats.canvas(`ocean-frame-${size}`, 1024, 1024, (ctx, w) => drawBattleFrame(ctx, w, size, margin), { gloss: 0.2 });
            surface = mats.canvas(`ocean-${size}`, size * 64, size * 64, (ctx, w) => drawOcean(ctx, w, size), { gloss: 0.9 });
        } else {
            slab.material = mats.plastic('#333a46');
            frameTop.material = slab.material;
        }

        if (game === 'Battleship' && depth === 2) {
            // Name plate over each ocean: layer 0 is X's fleet, layer 1 is O's.
            const owner = layer === 0 ? 'X' : 'O';
            const colour = layer === 0 ? state.xColor : state.oColor;
            const plate = B.MeshBuilder.CreatePlane('fleet-label', { width: 6, height: 1.05 }, scene);
            plate.material = mats.canvas(`fleet-label-${owner}-${colour}`, 512, 90, (ctx, w, h) => {
                ctx.clearRect(0, 0, w, h);
                ctx.fillStyle = 'rgba(15, 25, 40, 0.85)';
                ctx.beginPath(); ctx.roundRect(4, 4, w - 8, h - 8, 20); ctx.fill();
                ctx.fillStyle = colour;
                ctx.font = '800 52px "Segoe UI", system-ui, sans-serif';
                ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
                ctx.fillText(`${owner} FLEET`, w / 2, h / 2 + 3);
            }, { alpha: true, emissive: 0.9 });
            plate.material.backFaceCulling = false;
            plate.position.set(0, 0.9, half + margin + 0.3);
            plate.rotation.x = -0.35; // lean back towards the camera
            plate.parent = layerRoot;
            plate.isPickable = false;
        }

        if (surface) {
            const s = B.MeshBuilder.CreateGround('surface', { width: cols, height: size }, scene);
            s.position.y = 0.0005;
            s.material = surface;
            s.parent = layerRoot;
            s.receiveShadows = true;
            s.isPickable = false;
        }

        for (let row = 0; row < size; row++) {
            for (let col = 0; col < cols; col++) {
                const index = layer * size * size + row * size + col;
                const x = col - halfX, z = half - row;
                // Gaps between tiles let the frame show through as grid lines.
                const tileSize = game === 'TicTacToe' ? 0.9 : game === 'Hnefatafl' ? 0.94 : 1;
                const tile = B.MeshBuilder.CreateBox(`tile-${index}`, { width: tileSize, height: TILE_H, depth: tileSize }, scene);
                tile.position.set(x, -TILE_H / 2, z);
                tile.parent = layerRoot;
                tile.receiveShadows = true;
                tile.metadata = { cell: index };
                if (surface) {
                    tile.isVisible = false;
                } else if (checker) {
                    const dark = (row + col) % 2 === 1;
                    const [n, b, g, seed] = dark ? checker.dark : checker.light;
                    tile.material = mats.wood(n, b, g, seed, 0.45);
                } else if (game === 'Hnefatafl') {
                    // Throne and corners (not Tablut's 9×9) are dark, carved squares; everything else is pale
                    // birch. Tablut's king escapes to any edge square, so its edge is a darker birch.
                    const last = size - 1;
                    const throne = row === last / 2 && col === last / 2;
                    const corner = size !== 9 && (row === 0 || row === last) && (col === 0 || col === last);
                    const special = throne || corner;
                    const escapeEdge = size === 9 && (row === 0 || row === last || col === 0 || col === last);
                    tile.material = special
                        ? mats.canvas('tafl-special', 256, 256, ctx => {
                            drawWoodGrain(ctx, 256, '#5b3519', '#2a1406', 141, 80);
                            ctx.strokeStyle = 'rgba(232, 190, 110, 0.85)'; ctx.lineWidth = 9; ctx.lineCap = 'round';
                            for (let k = 0; k < 4; k++) {
                                ctx.save(); ctx.translate(128, 128); ctx.rotate(k * Math.PI / 2);
                                ctx.beginPath(); ctx.arc(0, -46, 34, Math.PI * 0.15, Math.PI * 0.85, true); ctx.stroke();
                                ctx.restore();
                            }
                            ctx.beginPath(); ctx.arc(128, 128, 22, 0, Math.PI * 2); ctx.stroke();
                        }, { gloss: 0.4 })
                        : escapeEdge
                            ? mats.wood('tafl-edge', '#b48a55', '#86643a', 147, 0.35)
                            : mats.wood('tafl-birch', '#e2cfa6', '#bfa577', 143, 0.35);
                } else if (game === 'TicTacToe') {
                    tile.material = mats.plastic(stacked ? '#7c8aa5' : '#3a4150', { gloss: 0.5, alpha: stacked ? 0.45 : 1 });
                } else {
                    tile.material = mats.plastic((row + col) % 2 ? '#5b6472' : '#8a94a3');
                }
                cells.set(index, { pos: new B.Vector3(x, 0, z).addInPlace(offset), pick: tile });
            }
        }
    }

    return {
        root,
        cells,
        vertical: false,
        camera: defaultFlatCamera(state, stacked),
        markerLift: 0.012,
    };
}

function defaultFlatCamera(state, stacked) {
    if (state.perspective) {
        return {
            alpha: -Math.PI / 2 + (state.rotationZ * Math.PI) / 180,
            beta: Math.max(0.05, Math.min(1.45, (state.rotationX * Math.PI) / 180)),
        };
    }
    if (state.depth > 1 && !stacked) return { alpha: -Math.PI / 2, beta: 0.55 };
    return { alpha: -Math.PI / 2, beta: state.game === 'Gomoku' ? 0.62 : 0.78 };
}

function chessFrameMaterial(mats, size, margin, base, grain, seed) {
    const res = 96;
    const total = size + margin * 2;
    return mats.canvas(`chess-frame-${size}`, Math.round(total * res), Math.round(total * res), (ctx, w) => {
        drawWoodGrain(ctx, w, base, grain, seed);
        ctx.fillStyle = 'rgba(240, 220, 190, 0.85)';
        ctx.font = `600 ${Math.round(res * 0.3)}px Georgia, serif`;
        ctx.textAlign = 'center';
        ctx.textBaseline = 'middle';
        const m = margin * res;
        for (let i = 0; i < size; i++) {
            const c = m + (i + 0.5) * res;
            const file = String.fromCharCode(97 + i);
            const rank = String(size - i);
            ctx.fillText(file, c, w - m / 2);   // near edge
            ctx.fillText(file, c, m / 2);       // far edge
            ctx.fillText(rank, m / 2, c);
            ctx.fillText(rank, w - m / 2, c);
        }
    }, { gloss: 0.35 });
}

// ── Take the Brain: a printed card board ─────────────────────────────

/** Small deterministic hash → 0…1, so the "hand-drawn" wobble is the same every time. */
function wobble(n) {
    const s = Math.sin(n * 127.1 + 311.7) * 43758.5453;
    return s - Math.floor(s);
}

/** The yellow card around the squares, edged in red; <res> pixels per board unit. */
function drawBrainFrame(ctx, w, h, res) {
    const band = res * 0.16;
    drawNoise(ctx, Math.max(w, h), '#f3cf3a', '#a87a10', 83, w * 10, 0.18);
    ctx.fillStyle = '#d4381a';
    ctx.fillRect(0, 0, w, band); ctx.fillRect(0, h - band, w, band);
    ctx.fillRect(0, 0, band, h); ctx.fillRect(w - band, 0, band, h);
}

const BRAIN_DIRS = [[0, -1], [1, -1], [1, 0], [1, 1], [0, 1], [-1, 1], [-1, 0], [-1, -1]];

/** Starting squares on the 7 × 8 board (same as TakeTheBrainRules): Brain in the middle of each
 *  back row, Numskulls either side, Ninnies across the row in front. */
function brainStart(row, col) {
    if (row === 0 || row === 7) return col === 3 ? 'BRAIN' : col >= 1 && col <= 5 ? 'NUMSKULL' : null;
    return row === 1 || row === 6 ? 'NINNY' : null;
}

/**
 * The play area like the original printed board: a yellow card with slightly crooked orange and
 * yellow squares, each printed with bold flat pointers outlined in ink. Straight pointers are blue
 * on orange squares and green on yellow ones; diagonal ones are mustard corner wedges. Starting
 * squares carry a labelled circle (pink for the Brain) with the pointers growing out of it.
 */
function drawBrainBoard(ctx, w, ht, cols, size, pointers) {
    const c = w / cols;
    drawNoise(ctx, Math.max(w, ht), '#f1d23a', '#a87a10', 89, w * 14, 0.18);
    ctx.lineJoin = 'round';
    ctx.lineCap = 'round';
    for (let row = 0; row < size; row++) {
        for (let col = 0; col < cols; col++) {
            const i = row * size + col;
            // Turned a quarter turn from the printed board, whose top-left square is yellow.
            const orange = (row + col) % 2 === 0;
            ctx.save();
            ctx.translate((col + 0.5) * c + (wobble(i) - 0.5) * c * 0.05, (row + 0.5) * c + (wobble(i + 99) - 0.5) * c * 0.05);
            ctx.rotate((wobble(i + 7) - 0.5) * 0.09);

            // The square, with a little shading towards one edge like printed card.
            const h = c * 0.47;
            const g = ctx.createLinearGradient(0, -h, 0, h);
            g.addColorStop(0, orange ? '#f28a2e' : '#fbe15a');
            g.addColorStop(1, orange ? '#e06a1c' : '#f0cb36');
            ctx.fillStyle = g;
            ctx.fillRect(-h, -h, h * 2, h * 2);
            ctx.strokeStyle = 'rgba(40, 22, 6, 0.85)';
            ctx.lineWidth = c * 0.02;
            ctx.strokeRect(-h, -h, h * 2, h * 2);

            const mask = pointers[i] ?? 0;
            const start = size === 8 && cols === 7 ? brainStart(row, col) : null;
            if (mask) drawBrainArrows(ctx, c, mask, orange, start);
            if (start) drawBrainSpot(ctx, c, start);
            ctx.restore();
        }
    }
}

const BRAIN_INK = '#24160a';

function drawBrainArrows(ctx, c, mask, orange, start) {
    const straight = orange ? '#1e6fe0' : '#1f7f3a';
    const diagonal = '#d8a62a';
    const hasStraight = [0, 2, 4, 6].some(b => mask & (1 << b));
    const shapes = [];
    BRAIN_DIRS.forEach(([dx, dy], bit) => {
        if (!(mask & (1 << bit))) return;
        const diag = dx !== 0 && dy !== 0;
        const len = Math.hypot(dx, dy);
        const ux = dx / len, uy = dy / len, px = -uy, py = ux;
        const at = (r, s) => [(ux * r + px * s) * c, (uy * r + py * s) * c];
        // Straight pointers meet in the middle (or grow from the start circle); diagonal ones on a
        // square without straight pointers are separate wedges tucked into the corners.
        const from = start ? 0.2 : diag && !hasStraight ? 0.36 : 0.08;
        const reach = diag ? 0.6 : 0.44;
        const neck = reach - (diag ? 0.17 : 0.17);
        const shaft = diag ? 0.05 : 0.065, head = diag ? 0.15 : 0.16;
        const pts = neck - from < 0.06
            ? [at(neck, -head), at(reach, 0), at(neck, head)]               // all head, no shaft
            : [at(from, -shaft), at(neck, -shaft), at(neck, -head), at(reach, 0), at(neck, head), at(neck, shaft), at(from, shaft)];
        shapes.push({ fill: diag ? diagonal : straight, diag, pts });
    });
    const path = pts => { ctx.beginPath(); pts.forEach(([x, y], k) => (k ? ctx.lineTo(x, y) : ctx.moveTo(x, y))); ctx.closePath(); };
    // All outlines first, then all fills, so joined pointers read as one shape with a single outline.
    ctx.strokeStyle = BRAIN_INK;
    ctx.lineWidth = c * 0.03;
    shapes.forEach(s => { path(s.pts); ctx.stroke(); });
    const hub = hasStraight && !start;
    if (hub) { ctx.beginPath(); ctx.arc(0, 0, c * 0.085, 0, Math.PI * 2); ctx.stroke(); }
    // Diagonals sit underneath the straight pointers, as on the printed board.
    [...shapes.filter(s => s.diag), ...shapes.filter(s => !s.diag)]
        .forEach(s => { ctx.fillStyle = s.fill; path(s.pts); ctx.fill(); });
    if (hub) { ctx.fillStyle = straight; ctx.beginPath(); ctx.arc(0, 0, c * 0.085, 0, Math.PI * 2); ctx.fill(); }
    // A soft highlight on one side of each head keeps the flat print from looking like a sticker.
    ctx.strokeStyle = 'rgba(255, 255, 255, 0.3)';
    ctx.lineWidth = c * 0.012;
    shapes.forEach(s => {
        const n = s.pts.length, a = s.pts[n === 3 ? 0 : 2], b = s.pts[n === 3 ? 1 : 3];
        ctx.beginPath(); ctx.moveTo(...a); ctx.lineTo(...b); ctx.stroke();
    });
}

/** The labelled circle printed on each starting square; the Brain's is pink with a burst of lines. */
function drawBrainSpot(ctx, c, label) {
    const brain = label === 'BRAIN';
    const r = c * 0.19;
    if (brain) {
        ctx.strokeStyle = BRAIN_INK; ctx.lineWidth = c * 0.012;
        for (let k = 0; k < 8; k++) {
            const a = k * Math.PI / 4 + Math.PI / 8;
            ctx.beginPath(); ctx.moveTo(Math.cos(a) * r * 1.25, Math.sin(a) * r * 1.25);
            ctx.lineTo(Math.cos(a) * r * 1.55, Math.sin(a) * r * 1.55); ctx.stroke();
        }
    }
    ctx.fillStyle = brain ? '#f4d6e6' : '#a9b03e';
    ctx.strokeStyle = BRAIN_INK;
    ctx.lineWidth = c * 0.02;
    ctx.beginPath(); ctx.arc(0, 0, r, 0, Math.PI * 2); ctx.fill(); ctx.stroke();
    ctx.fillStyle = BRAIN_INK;
    ctx.font = `italic 800 ${Math.round(c * (brain ? 0.085 : 0.06))}px "Arial Black", Arial, sans-serif`;
    ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
    ctx.fillText(label, 0, 0, r * 1.8);
}

function drawFelt(ctx, w, size) {
    drawNoise(ctx, w, '#1d6b43', '#0b2f1c', 71, w * 12, 0.25);
    const cell = w / size;
    ctx.strokeStyle = 'rgba(5, 25, 14, 0.9)';
    ctx.lineWidth = Math.max(2, cell * 0.045);
    for (let i = 0; i <= size; i++) {
        ctx.beginPath(); ctx.moveTo(i * cell, 0); ctx.lineTo(i * cell, w); ctx.stroke();
        ctx.beginPath(); ctx.moveTo(0, i * cell); ctx.lineTo(w, i * cell); ctx.stroke();
    }
    if (size === 8) {
        ctx.fillStyle = 'rgba(5, 25, 14, 0.95)';
        for (const [a, b] of [[2, 2], [2, 6], [6, 2], [6, 6]]) {
            ctx.beginPath(); ctx.arc(a * cell, b * cell, cell * 0.07, 0, Math.PI * 2); ctx.fill();
        }
    }
}

function drawGoBoard(ctx, w, size) {
    drawWoodGrain(ctx, w, '#ddb06a', '#a8783a', 61, 120);
    const cell = w / size;
    ctx.strokeStyle = 'rgba(40, 22, 8, 0.85)';
    ctx.lineWidth = Math.max(1.5, cell * 0.035);
    const a = cell / 2, b = w - cell / 2;
    for (let i = 0; i < size; i++) {
        const p = a + i * cell;
        ctx.beginPath(); ctx.moveTo(p, a); ctx.lineTo(p, b); ctx.stroke();
        ctx.beginPath(); ctx.moveTo(a, p); ctx.lineTo(b, p); ctx.stroke();
    }
    if (size >= 9) {
        const edge = size >= 13 ? 3 : 2;
        const mid = (size - 1) / 2;
        const pts = [[edge, edge], [edge, size - 1 - edge], [size - 1 - edge, edge], [size - 1 - edge, size - 1 - edge]];
        if (Number.isInteger(mid)) pts.push([mid, mid]);
        if (size >= 19) pts.push([edge, mid], [size - 1 - edge, mid], [mid, edge], [mid, size - 1 - edge]);
        ctx.fillStyle = 'rgba(40, 22, 8, 0.9)';
        for (const [x, y] of pts) {
            ctx.beginPath(); ctx.arc(a + x * cell, a + y * cell, cell * 0.09, 0, Math.PI * 2); ctx.fill();
        }
    }
}

/**
 * Xiangqi / Janggi: lines through the centre of each cell (pieces sit on the crossings), the palace
 * diagonals, and for Xiangqi the river (inner files break there) and the starting-point marks.
 */
function drawPalaceBoard(ctx, w, h, cols, rows, janggi) {
    if (janggi) drawWoodGrain(ctx, Math.max(w, h), '#e9c88f', '#c49a5c', 153, 120);
    else drawWoodGrain(ctx, Math.max(w, h), '#e6c48a', '#c09155', 157, 120);
    const cell = w / cols, at = (c, r) => [(c + 0.5) * cell, (r + 0.5) * cell];
    const ink = janggi ? 'rgba(60, 30, 12, 0.9)' : 'rgba(80, 22, 14, 0.9)';
    ctx.strokeStyle = ink; ctx.lineCap = 'round';
    ctx.lineWidth = Math.max(2, cell * 0.035);
    const line = (c1, r1, c2, r2) => {
        const [x1, y1] = at(c1, r1), [x2, y2] = at(c2, r2);
        ctx.beginPath(); ctx.moveTo(x1, y1); ctx.lineTo(x2, y2); ctx.stroke();
    };
    for (let r = 0; r < rows; r++) line(0, r, cols - 1, r);
    for (let c = 0; c < cols; c++) {
        if (janggi || c === 0 || c === cols - 1) line(c, 0, c, rows - 1);
        else { line(c, 0, c, 4); line(c, 5, c, rows - 1); }
    }
    for (const top of [0, 7]) { line(3, top, 5, top + 2); line(5, top, 3, top + 2); }
    // A heavier border just outside the outermost lines.
    ctx.lineWidth = Math.max(3, cell * 0.06);
    const [bx, by] = at(0, 0), [ex, ey] = at(cols - 1, rows - 1), pad = cell * 0.18;
    ctx.strokeRect(bx - pad, by - pad, ex - bx + pad * 2, ey - by + pad * 2);
    if (janggi) return;

    // The river: "楚河 漢界" (Chu river, Han border).
    ctx.fillStyle = 'rgba(80, 22, 14, 0.75)';
    ctx.font = `${Math.round(cell * 0.52)}px 'KaiTi', 'STKaiti', 'BiauKai', 'Noto Serif SC', 'Noto Serif CJK SC', 'SimSun', serif`;
    ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
    const riverY = (at(0, 4)[1] + at(0, 5)[1]) / 2;
    ctx.fillText('楚 河', at(2, 0)[0], riverY);
    ctx.fillText('漢 界', at(6, 0)[0], riverY);

    // Small corner marks where the cannons and soldiers start.
    ctx.lineWidth = Math.max(1.5, cell * 0.025);
    const g = cell * 0.08, l = cell * 0.18;
    const mark = (c, r) => {
        const [x, y] = at(c, r);
        for (const sx of [-1, 1]) {
            if ((c === 0 && sx < 0) || (c === cols - 1 && sx > 0)) continue;
            for (const sy of [-1, 1]) {
                ctx.beginPath();
                ctx.moveTo(x + sx * g, y + sy * (g + l)); ctx.lineTo(x + sx * g, y + sy * g); ctx.lineTo(x + sx * (g + l), y + sy * g);
                ctx.stroke();
            }
        }
    };
    for (const r of [2, 7]) { mark(1, r); mark(7, r); }
    for (const r of [3, 6]) for (let c = 0; c < cols; c += 2) mark(c, r);
}

function drawOcean(ctx, w, size) {
    const g = ctx.createLinearGradient(0, 0, w, w);
    g.addColorStop(0, '#1a5b8a');
    g.addColorStop(1, '#0f3d63');
    ctx.fillStyle = g;
    ctx.fillRect(0, 0, w, w);
    // soft wave streaks
    for (let i = 0; i < size * 14; i++) {
        const x = Math.random() * w, y = Math.random() * w, len = 10 + Math.random() * 30;
        ctx.strokeStyle = `rgba(190, 230, 255, ${0.05 + Math.random() * 0.12})`;
        ctx.lineWidth = 1.5;
        ctx.beginPath();
        ctx.moveTo(x, y);
        ctx.quadraticCurveTo(x + len / 2, y - 4, x + len, y);
        ctx.stroke();
    }
    const cell = w / size;
    ctx.strokeStyle = 'rgba(200, 235, 255, 0.35)';
    ctx.lineWidth = 2;
    for (let i = 0; i <= size; i++) {
        ctx.beginPath(); ctx.moveTo(i * cell, 0); ctx.lineTo(i * cell, w); ctx.stroke();
        ctx.beginPath(); ctx.moveTo(0, i * cell); ctx.lineTo(w, i * cell); ctx.stroke();
    }
}

function drawBattleFrame(ctx, w, size, margin) {
    drawNoise(ctx, w, '#2a3a4a', '#0f1820', 83, 9000, 0.25);
    const total = size + margin * 2;
    const unit = w / total;
    const m = margin * unit;
    ctx.fillStyle = 'rgba(200, 225, 245, 0.85)';
    ctx.font = `700 ${Math.round(unit * 0.36)}px "Segoe UI", system-ui, sans-serif`;
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    for (let i = 0; i < size; i++) {
        const c = m + (i + 0.5) * unit;
        ctx.fillText(String(i + 1), c, m / 2);
        ctx.fillText(String.fromCharCode(65 + i), m / 2, c);
    }
}

// ── Connect Four: upright frame ──────────────────────────────────────

function buildConnectFour(B, scene, mats, state) {
    const { size } = state;
    const first = state.variant === 1 ? 1 : 0;
    const rows = size - first;
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const m = 0.3, base = 0.35;
    const width = size + m * 2, height = rows + m * 2;
    const half = (size - 1) / 2;
    const panelMat = mats.canvas(`c4-panel-${size}-${rows}`, Math.round(width * 80), Math.round(height * 80), (ctx, w, h) => {
        const unit = w / width;
        const g = ctx.createLinearGradient(0, 0, 0, h);
        g.addColorStop(0, '#2f5fe0');
        g.addColorStop(1, '#1c3fae');
        ctx.fillStyle = g;
        ctx.fillRect(0, 0, w, h);
        for (let r = 0; r < rows; r++) {
            for (let c = 0; c < size; c++) {
                const cx = (m + c + 0.5) * unit, cy = (m + r + 0.5) * unit;
                ctx.globalCompositeOperation = 'source-over';
                ctx.strokeStyle = 'rgba(10, 25, 80, 0.6)';
                ctx.lineWidth = unit * 0.06;
                ctx.beginPath(); ctx.arc(cx, cy, unit * 0.41, 0, Math.PI * 2); ctx.stroke();
                ctx.globalCompositeOperation = 'destination-out';
                ctx.beginPath(); ctx.arc(cx, cy, unit * 0.38, 0, Math.PI * 2); ctx.fill();
            }
        }
        ctx.globalCompositeOperation = 'source-over';
    }, { alpha: true, gloss: 0.6 });
    panelMat.backFaceCulling = false;

    for (const z of [-0.14, 0.14]) {
        const p = B.MeshBuilder.CreatePlane('c4-panel', { width, height, sideOrientation: B.Mesh.DOUBLESIDE }, scene);
        p.position.set(0, base + height / 2, z);
        p.material = panelMat;
        p.parent = root;
        p.isPickable = false;
        p.receiveShadows = true;
    }
    const railMat = mats.plastic('#1b3a9e', { gloss: 0.6 });
    for (const side of [-1, 1]) {
        const rail = B.MeshBuilder.CreateBox('c4-rail', { width: 0.16, height: height + 0.1, depth: 0.42 }, scene);
        rail.position.set(side * (width / 2 + 0.08), base + height / 2, 0);
        rail.material = railMat; rail.parent = root; rail.isPickable = false;
        const foot = B.MeshBuilder.CreateBox('c4-foot', { width: 0.3, height: 0.12, depth: 1.6 }, scene);
        foot.position.set(side * (width / 2 + 0.08), 0.06, 0);
        foot.material = railMat; foot.parent = root; foot.isPickable = false;
    }
    const bottom = B.MeshBuilder.CreateBox('c4-bottom', { width: width + 0.32, height: 0.12, depth: 0.42 }, scene);
    bottom.position.set(0, base - 0.06, 0);
    bottom.material = railMat; bottom.parent = root; bottom.isPickable = false;

    // Table top for the frame to stand on (catches shadows)
    const table = B.MeshBuilder.CreateGround('c4-table', { width: width + 3, height: 4 }, scene);
    table.material = mats.wood('table', '#8b5e3c', '#5b3a22', 89, 0.3);
    table.receiveShadows = true; table.isPickable = false; table.parent = root;

    for (let row = first; row < size; row++) {
        for (let col = 0; col < size; col++) {
            const index = row * size + col;
            const pos = new B.Vector3(col - half, base + m + (size - 1 - row) + 0.5, 0);
            const pick = B.MeshBuilder.CreateBox(`pick-${index}`, { width: 1, height: 1, depth: 0.5 }, scene);
            pick.position.copyFrom(pos);
            pick.isVisible = false;
            pick.metadata = { cell: index };
            pick.parent = root;
            cells.set(index, { pos, pick });
        }
    }

    return { root, cells, vertical: true, rows, camera: { alpha: -Math.PI / 2, beta: 1.32 }, markerLift: 0, dropHeight: base + height + 0.8 };
}

// ── Code Breaker: peg board ──────────────────────────────────────────

export const CODE_ROW = 11;
const CODE_ROWS = 10;

function buildCodeBreaker(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const rowZ = r => -4.6 + r * 0.92;
    const guessX = c => -2.05 + c * 0.92;
    const keyX = 1.95;
    const secretZ = rowZ(CODE_ROWS) + 0.35;

    const slab = B.MeshBuilder.CreateBox('cb-slab', { width: 5.4, height: 0.3, depth: 11.8 }, scene);
    slab.position.set(0, -0.15, 0.35);
    slab.material = mats.plastic('#232a36', { gloss: 0.55 });
    slab.receiveShadows = true; slab.isPickable = false; slab.parent = root;

    const divider = B.MeshBuilder.CreateBox('cb-divider', { width: 0.05, height: 0.02, depth: 9.4 }, scene);
    divider.position.set(1.45, 0.005, rowZ(4.5));
    divider.material = mats.plastic('#3a4354'); divider.parent = root; divider.isPickable = false;

    const holeMat = mats.plastic('#0d1016', { gloss: 0.1 });
    const hole = (x, z, d) => {
        const h = B.MeshBuilder.CreateCylinder('hole', { diameter: d, height: 0.02, tessellation: 20 }, scene);
        h.position.set(x, 0.0, z);
        h.material = holeMat; h.parent = root; h.isPickable = false;
    };

    for (let r = 0; r <= CODE_ROWS; r++) {
        const z = r === CODE_ROWS ? secretZ : rowZ(r);
        for (let c = 0; c < 4; c++) {
            const index = r * CODE_ROW + c;
            const pos = new B.Vector3(guessX(c), 0.01, z);
            hole(pos.x, z, 0.3);
            // Every hole is clickable: guess rows for the breaker, the secret row for the maker.
            const pick = B.MeshBuilder.CreateBox(`pick-${index}`, { width: 0.88, height: 0.1, depth: 0.88 }, scene);
            pick.position.copyFrom(pos);
            pick.isVisible = false;
            pick.metadata = { cell: index };
            pick.parent = root;
            cells.set(index, { pos, pick });
        }
        if (r === CODE_ROWS) {
            // The maker's "lock code" button sits beside the secret, in the feedback column.
            const index = r * CODE_ROW + 4;
            const pos = new B.Vector3(keyX, 0.01, z);
            const pick = B.MeshBuilder.CreateBox(`pick-${index}`, { width: 0.8, height: 0.1, depth: 0.8 }, scene);
            pick.position.copyFrom(pos);
            pick.isVisible = false;
            pick.metadata = { cell: index };
            pick.parent = root;
            cells.set(index, { pos, pick, slotCentre: pos.clone() });
            continue;
        }
        for (let k = 0; k < 4; k++) {
            const index = r * CODE_ROW + 4 + k;
            const pos = new B.Vector3(keyX + (k % 2 ? 0.18 : -0.18), 0.01, z + (k < 2 ? 0.18 : -0.18));
            hole(pos.x, pos.z, 0.12);
            let pick = null;
            if (k === 0) {
                // Column 4 doubles as the "submit guess" button for the active row.
                pick = B.MeshBuilder.CreateBox(`pick-${index}`, { width: 0.8, height: 0.1, depth: 0.8 }, scene);
                pick.position.set(keyX, 0.01, z);
                pick.isVisible = false;
                pick.metadata = { cell: index };
                pick.parent = root;
            }
            cells.set(index, { pos, pick, slotCentre: new B.Vector3(keyX, 0.01, z) });
        }
    }

    const shield = B.MeshBuilder.CreateBox('cb-shield', { width: 4.0, height: 0.55, depth: 0.85 }, scene);
    shield.setPivotPoint(new B.Vector3(0, -0.275, 0.425));
    shield.position.set(guessX(1.5), 0.275, secretZ);
    shield.material = mats.canvas('cb-shield', 512, 128, (ctx, w, h) => {
        const g = ctx.createLinearGradient(0, 0, 0, h);
        g.addColorStop(0, '#3a4252');
        g.addColorStop(1, '#1d222c');
        ctx.fillStyle = g;
        ctx.fillRect(0, 0, w, h);
        ctx.fillStyle = 'rgba(255,255,255,0.75)';
        ctx.font = '700 64px "Segoe UI", system-ui, sans-serif';
        ctx.textAlign = 'center';
        ctx.textBaseline = 'middle';
        ctx.fillText('? ? ? ?', w / 2, h / 2 + 4);
    }, { gloss: 0.5 });
    shield.parent = root;
    shield.isPickable = false;

    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.7 }, shield, markerLift: 0.02 };
}

// ── Mancala: carved wooden board ─────────────────────────────────────

/**
 * Pits a side and the cells of the stores: 6 pits on Kalah and Oware's 4×4 board, 7 on Congkak and Songo's 5×5,
 * 8 on Ohvalhu's 7×7 (and 6, 7 and 10 on its 8×8, 9×9 and 10×10), 12 on Anywoli's 11×11, 9 on Toguz Korgool's 6×6 (mirrors MancalaRules.PitsFor).
 */
export function mancalaLayout(size) {
    const pits = { 5: 7, 6: 9, 7: 8, 9: 7, 10: 10, 11: 12 }[size] ?? 6;
    return { pits, xStore: pits, oStore: 2 * pits + 1, ring: 2 * pits + 2 };
}

const MANCALA_SPACING = 1.15;

/** World position of a Mancala cell's bowl centre (X's pits near row, O's far row, stores at the ends). */
export function mancalaCellXZ(i, pits = 6) {
    const mid = (pits - 1) / 2, storeX = (pits / 2) * MANCALA_SPACING + 0.9;
    if (i < pits) return [(i - mid) * MANCALA_SPACING, -0.75];                    // X's pits, left → right
    if (i === pits) return [storeX, 0];                                           // X's store (right)
    if (i <= 2 * pits) return [(mid - (i - pits - 1)) * MANCALA_SPACING, 0.75];   // O's pits, right → left
    return [-storeX, 0];                                                          // O's store (left)
}

const MANCALA_D = 3.3, PIT_DEPTH = 0.28;

function buildMancala(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const { pits, xStore, oStore, ring } = mancalaLayout(state.size);
    const MANCALA_W = 2 * mancalaCellXZ(xStore, pits)[0] + 1.7;
    const cells = new Map();
    const wood = mats.wood('mancala', '#9a5b2c', '#5e3416', 97, 0.45);
    const bowlWood = mats.wood('mancala-bowl', '#6e3d1b', '#3c1e0a', 101, 0.35);

    // Top surface: wood with the pit openings cut out (alpha), so the bowls below show through.
    const res = 100;
    const top = B.MeshBuilder.CreateGround('mancala-top', { width: MANCALA_W, height: MANCALA_D }, scene);
    top.material = mats.canvas(`mancala-top-${pits}`, MANCALA_W * res, MANCALA_D * res, (ctx, w, h) => {
        drawWoodGrain(ctx, Math.max(w, h), '#a0602e', '#5e3416', 97, 160);
        // rounded ends: clear the corners outside a stadium shape
        ctx.globalCompositeOperation = 'destination-in';
        ctx.beginPath(); ctx.roundRect(0, 0, w, h, h / 2); ctx.fill();
        ctx.globalCompositeOperation = 'source-over';
        ctx.strokeStyle = 'rgba(40, 18, 5, 0.6)';
        ctx.lineWidth = 6;
        ctx.beginPath(); ctx.roundRect(8, 8, w - 16, h - 16, h / 2 - 8); ctx.stroke();
        for (let i = 0; i < ring; i++) {
            const [x, z] = mancalaCellXZ(i, pits);
            const store = i === xStore || i === oStore;
            const cx = (x + MANCALA_W / 2) * res, cy = (MANCALA_D / 2 - z) * res;
            const rx = 0.5 * res, ry = (store ? 1.3 : 0.5) * res;
            ctx.strokeStyle = 'rgba(30, 12, 2, 0.75)'; ctx.lineWidth = 10;
            ctx.beginPath(); ctx.ellipse(cx, cy, rx + 4, ry + 4, 0, 0, Math.PI * 2); ctx.stroke();
            ctx.globalCompositeOperation = 'destination-out';
            ctx.beginPath(); ctx.ellipse(cx, cy, rx, ry, 0, 0, Math.PI * 2); ctx.fill();
            ctx.globalCompositeOperation = 'source-over';
        }
    }, { alpha: true, gloss: 0.4 });
    // Alpha-test (not blend) the cut-outs: a blended top is depth-sorted from its centre and
    // would draw over the far row's count labels.
    top.material.transparencyMode = B.Material.MATERIAL_ALPHATEST;
    top.material.alphaCutOff = 0.5;
    top.receiveShadows = true; top.isPickable = false; top.parent = root;

    // Body: base slab, long side walls and rounded end caps (open-topped, so they never hide the bowls).
    const base = B.MeshBuilder.CreateBox('mancala-base', { width: MANCALA_W - MANCALA_D, height: 0.2, depth: MANCALA_D }, scene);
    base.position.y = -0.42; base.material = wood; base.parent = root; base.isPickable = false;
    for (const side of [-1, 1]) {
        const wall = B.MeshBuilder.CreateBox('mancala-wall', { width: MANCALA_W - MANCALA_D, height: 0.52, depth: 0.06 }, scene);
        wall.position.set(0, -0.26, side * (MANCALA_D / 2 - 0.03));
        wall.material = wood; wall.parent = root; wall.isPickable = false;
        const end = B.MeshBuilder.CreateCylinder('mancala-end', { diameter: MANCALA_D, height: 0.52, tessellation: 48, cap: B.Mesh.CAP_START }, scene);
        end.position.set(side * (MANCALA_W - MANCALA_D) / 2, -0.26, 0);
        end.material = wood; end.parent = root; end.isPickable = false;
    }

    // Bowls (lathed dishes) and pick targets
    for (let i = 0; i < ring; i++) {
        const [x, z] = mancalaCellXZ(i, pits);
        const store = i === xStore || i === oStore;
        const bowl = B.MeshBuilder.CreateLathe('bowl', {
            shape: [[0, -PIT_DEPTH], [0.22, -PIT_DEPTH + 0.02], [0.38, -PIT_DEPTH + 0.08], [0.47, -0.12], [0.51, 0]].map(([r, y]) => new B.Vector3(r, y, 0)),
            tessellation: 40, sideOrientation: B.Mesh.DOUBLESIDE,
        }, scene);
        bowl.position.set(x, -0.002, z);
        if (store) bowl.scaling.z = 2.6;
        bowl.material = bowlWood; bowl.receiveShadows = true; bowl.isPickable = false; bowl.parent = root;

        const pos = new B.Vector3(x, -PIT_DEPTH + 0.02, z);
        let pick = null;
        if (!store) {
            pick = B.MeshBuilder.CreateBox(`pick-${i}`, { width: 1.0, height: 0.5, depth: 1.0 }, scene);
            pick.position.set(x, -0.1, z);
            pick.isVisible = false;
            pick.metadata = { cell: i };
            pick.parent = root;
        }
        cells.set(i, { pos, pick, store, labelPos: new B.Vector3(x, 0.006, store ? -1.45 : z + (i < pits ? -0.6 : 0.6)) });
    }

    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.82 }, markerLift: PIT_DEPTH - 0.01 };
}

// ── Nine Men's Morris: oak board with inlaid lines ────────────────────

export const MORRIS_POINTS = [0, 3, 6, 8, 10, 12, 16, 17, 18, 21, 22, 23, 25, 26, 27, 30, 31, 32, 36, 38, 40, 42, 45, 48];

function buildMorris(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const W = 7.8, res = 110;
    const frame = mats.wood('morris-frame', '#5a3418', '#2c170a', 113, 0.4);

    const slab = B.MeshBuilder.CreateBox('morris-slab', { width: W, height: 0.3, depth: W }, scene);
    slab.position.y = -0.15;
    slab.material = frame; slab.receiveShadows = true; slab.isPickable = false; slab.parent = root;

    // Morabaraba: lines scratched into a slab of sandstone; Chamgonu: ink on oiled paper over a low table.
    // Shax is scratched in the same ground as Morabaraba, without the diagonals. The other two
    // both add the diagonals from the outer corners to the inner ones.
    const style = state.game === 'Morabaraba' || state.game === 'Shax' ? 'rock' : state.game === 'Chamgonu' ? 'paper' : 'wood';
    if (style === 'rock') slab.material = mats.canvas('morabaraba-stone', 256, 256, (ctx, w) => drawNoise(ctx, w, '#8a6a4a', '#c9a57a', 41, 6000, 0.25), { gloss: 0.1 });
    const top = B.MeshBuilder.CreateGround('morris-top', { width: W, height: W }, scene);
    top.position.y = 0.001;
    top.material = mats.canvas(`morris-top-${style}${state.game === 'Shax' ? '-shax' : ''}`, W * res, W * res, (ctx, w) => {
        if (style === 'rock') drawNoise(ctx, w, '#9a7752', '#d8b488', 43, 40000, 0.3);
        else if (style === 'paper') {
            ctx.fillStyle = '#ecdcb4'; ctx.fillRect(0, 0, w, w);
            for (let k = 0; k < 6000; k++) { ctx.strokeStyle = `rgba(120, 90, 40, ${0.03 + (k % 5) * 0.01})`; const x = (k * 7919) % w, y = (k * 104729) % w; ctx.beginPath(); ctx.moveTo(x, y); ctx.lineTo(x + 18, y + (k % 7) - 3); ctx.stroke(); }
        } else drawWoodGrain(ctx, w, '#b07a43', '#6e4520', 117, 150);
        const at = v => (v + W / 2) * res;          // board units → pixels (v in -3.9 … 3.9)
        ctx.strokeStyle = style === 'rock' ? 'rgba(60, 36, 18, 0.85)' : style === 'paper' ? 'rgba(20, 16, 14, 0.9)' : 'rgba(35, 18, 6, 0.95)';
        ctx.lineWidth = res * (style === 'paper' ? 0.05 : 0.07);
        ctx.lineCap = 'round';
        for (const half of [3, 2, 1]) ctx.strokeRect(at(-half), at(-half), half * 2 * res, half * 2 * res);
        const spokes = [[0, -3, 0, -1], [0, 1, 0, 3], [-3, 0, -1, 0], [1, 0, 3, 0]];
        if (style !== 'wood' && state.game !== 'Shax') spokes.push([-3, -3, -1, -1], [3, -3, 1, -1], [-3, 3, -1, 1], [3, 3, 1, 1]);
        for (const [x1, y1, x2, y2] of spokes) {
            ctx.beginPath(); ctx.moveTo(at(x1), at(y1)); ctx.lineTo(at(x2), at(y2)); ctx.stroke();
        }
        for (const p of MORRIS_POINTS) {
            const x = at((p % 7) - 3), y = at(Math.floor(p / 7) - 3);
            if (style === 'wood') {
                // brass inlays at every point
                const g = ctx.createRadialGradient(x - 4, y - 4, 2, x, y, res * 0.16);
                g.addColorStop(0, '#fff1b8'); g.addColorStop(0.5, '#d4a640'); g.addColorStop(1, '#7a5612');
                ctx.fillStyle = g;
            } else ctx.fillStyle = style === 'rock' ? 'rgba(50, 30, 14, 0.8)' : 'rgba(20, 16, 14, 0.95)';
            ctx.beginPath(); ctx.arc(x, y, res * (style === 'wood' ? 0.15 : 0.1), 0, Math.PI * 2); ctx.fill();
        }
    }, { gloss: style === 'wood' ? 0.45 : 0.1 });
    top.receiveShadows = true; top.isPickable = false; top.parent = root;

    for (const p of MORRIS_POINTS) {
        const col = p % 7, row = Math.floor(p / 7);
        const pos = new B.Vector3(col - 3, 0, 3 - row);
        const pick = B.MeshBuilder.CreateBox(`pick-${p}`, { width: 0.9, height: 0.1, depth: 0.9 }, scene);
        pick.position.copyFrom(pos);
        pick.isVisible = false;
        pick.metadata = { cell: p };
        pick.parent = root;
        cells.set(p, { pos, pick });
    }

    // Where each side keeps the men still to be placed (beside the board, X left, O right).
    const hand = { X: new B.Vector3(-W / 2 - 0.8, -0.3, 0), O: new B.Vector3(W / 2 + 0.8, -0.3, 0) };
    // Invisible extents so the camera framing includes the men waiting beside the board.
    for (const at of [hand.X, hand.O]) {
        const extent = B.MeshBuilder.CreateBox('hand-extent', { width: 0.8, height: 0.3, depth: 7.2 }, scene);
        extent.position.copyFrom(at);
        extent.isVisible = false; extent.isPickable = false; extent.parent = root;
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.78 }, markerLift: 0.012, hand };
}

// ── Hex: rhombus of hexagonal tiles with coloured edges ───────────────

const HEX_R = 0.55;                       // hexagon circumradius
const HEX_W = Math.sqrt(3) * HEX_R;       // width across flats
const HEX_ROW = 1.5 * HEX_R;              // vertical distance between rows

function buildHex(B, scene, mats, state) {
    const { size } = state;
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const centre = (size - 1) / 2;
    // (r, c) → world; rows slide half a hex to the right as they go down (a rhombus).
    const place = (r, c) => new B.Vector3((c - centre + (r - centre) * 0.5) * HEX_W, 0, -(r - centre) * HEX_ROW);

    const tileMat = mats.wood('hex-birch', '#e9dcc0', '#c9b48c', 127, 0.4);
    const baseMat = mats.plastic('#2a2f38', { gloss: 0.35 });
    const tileTemplate = B.MeshBuilder.CreateCylinder('hex-tile', { diameter: HEX_R * 2 * 0.93, height: 0.12, tessellation: 6 }, scene);
    tileTemplate.rotation.y = Math.PI / 6; // pointy-top
    tileTemplate.material = tileMat;
    tileTemplate.receiveShadows = true;
    tileTemplate.setEnabled(false);

    for (let r = 0; r < size; r++) {
        for (let c = 0; c < size; c++) {
            const index = r * size + c;
            const pos = place(r, c);
            const tile = tileTemplate.clone(`tile-${index}`);
            tile.setEnabled(true);
            tile.position.set(pos.x, -0.06, pos.z);
            tile.metadata = { cell: index };
            tile.parent = root;
            cells.set(index, { pos, pick: tile });
        }
    }

    // Border hexes: X owns top and bottom, O owns left and right (corners stay neutral).
    const xEdge = mats.plastic(state.xColor, { gloss: 0.6, emissive: 0.1 });
    const oEdge = mats.plastic(state.oColor, { gloss: 0.6, emissive: 0.1 });
    for (let k = -1; k <= size; k++) {
        for (const [r, c, mat] of [[-1, k, xEdge], [size, k, xEdge], [k, -1, oEdge], [k, size, oEdge]]) {
            const corner = (r < 0 || r >= size) && (c < 0 || c >= size);
            const edgeTile = tileTemplate.clone('hex-edge');
            edgeTile.setEnabled(true);
            const pos = place(r, c);
            edgeTile.position.set(pos.x, -0.1, pos.z);
            edgeTile.scaling.set(0.96, 0.6, 0.96);
            edgeTile.material = corner ? baseMat : mat;
            edgeTile.isPickable = false;
            edgeTile.parent = root;
        }
    }

    // Dark rhombus base under everything
    const corners = [place(-1.6, -1.6), place(-1.6, size + 0.6), place(size + 0.6, size + 0.6), place(size + 0.6, -1.6)];
    const base = B.MeshBuilder.ExtrudePolygon('hex-base', { shape: corners.map(p => new B.Vector3(p.x, 0, p.z)), depth: 0.3 }, scene, window.earcut);
    base.position.y = -0.14;
    base.material = baseMat;
    base.receiveShadows = true;
    base.isPickable = false;
    base.parent = root;

    tileTemplate.dispose();
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.72 }, markerLift: 0.012 };
}

// ── Y: a triangle of hexagons, each side edged in its own colour ─────

function buildY(B, scene, mats, state) {
    const { size } = state;
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const middle = (size - 1) * 0.62;
    // Row r (0 at the apex) holds columns 0..r, centred: each row down starts half a hex further left.
    const place = (r, c) => new B.Vector3((c - r / 2) * HEX_W, 0, -(r - middle) * HEX_ROW);

    const tileMat = mats.wood('y-birch', '#eadfc6', '#cdb894', 131, 0.4);
    const tileTemplate = B.MeshBuilder.CreateCylinder('y-tile', { diameter: HEX_R * 2 * 0.93, height: 0.12, tessellation: 6 }, scene);
    tileTemplate.rotation.y = Math.PI / 6; // pointy-top
    tileTemplate.material = tileMat;
    tileTemplate.receiveShadows = true;
    tileTemplate.setEnabled(false);
    for (let r = 0; r < size; r++) for (let c = 0; c <= r; c++) {
        const index = r * size + c;
        const pos = place(r, c);
        const tile = tileTemplate.clone(`tile-${index}`);
        tile.setEnabled(true);
        tile.position.set(pos.x, -0.06, pos.z);
        tile.metadata = { cell: index };
        tile.parent = root;
        cells.set(index, { pos, pick: tile });
    }

    // A border hex beyond each side: left teal, right rose, bottom amber. Both players need all three.
    const edge = ['#3a8a8a', '#b85a6a', '#c8962e'].map(hex => mats.plastic(hex, { gloss: 0.6, emissive: 0.08 }));
    const border = [];
    for (let r = 0; r < size; r++) { border.push([r, -1, 0]); border.push([r, r + 1, 1]); }
    for (let c = 0; c <= size; c++) border.push([size, c, 2]);
    border.push([-1, -1, 0], [-1, 0, 1]); // close the apex
    for (const [r, c, side] of border) {
        const t = tileTemplate.clone('y-edge');
        t.setEnabled(true);
        const pos = place(r, c);
        t.position.set(pos.x, -0.1, pos.z);
        t.scaling.set(0.96, 0.6, 0.96);
        t.material = edge[side];
        t.isPickable = false;
        t.parent = root;
    }

    // A dark triangular base under it all, pushed out past the border.
    const corners = [place(0, 0), place(size - 1, 0), place(size - 1, size - 1)];
    const centre = corners.reduce((a, p) => a.add(p), B.Vector3.Zero()).scale(1 / 3);
    const shape = corners.map(p => { const d = p.subtract(centre); return centre.add(d.scale(1 + 2.6 * HEX_W / d.length())); });
    const base = B.MeshBuilder.ExtrudePolygon('y-base', { shape, depth: 0.3 }, scene, window.earcut);
    base.position.y = -0.14;
    base.material = mats.plastic('#2a2f38', { gloss: 0.35 });
    base.receiveShadows = true;
    base.isPickable = false;
    base.parent = root;

    tileTemplate.dispose();
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.72 }, markerLift: 0.012 };
}

// ── Threeways: a hexagon of walnut hexagons, brass corners, a pale inlay along each side ─

function buildThreeways(B, scene, mats, state) {
    const { size } = state;
    const mid = (size - 1) / 2;
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    // Axial grid (column − mid, row − mid): each row shifted half a hex, so the board's top and bottom are flat.
    const place = (g, c) => new B.Vector3(((c - mid) + (g - mid) / 2) * HEX_W, 0, -(g - mid) * HEX_ROW);
    const isPoint = (g, c) => { const q = c - mid, r = g - mid; return Math.abs(q) <= mid && Math.abs(r) <= mid && Math.abs(q + r) <= mid; };
    const corner = (g, c) => { const q = c - mid, r = g - mid, s = -q - r; return [Math.abs(q), Math.abs(r), Math.abs(s)].filter(v => v === mid).length === 2; };
    const side = (g, c) => { const q = c - mid, r = g - mid, s = -q - r; return Math.max(Math.abs(q), Math.abs(r), Math.abs(s)) === mid; };

    const walnut = mats.wood('threeways-walnut', '#6a4428', '#3e2614', 1601, 0.5);
    const inlay = mats.wood('threeways-maple', '#d8c49a', '#b89c6c', 1603, 0.45);
    const brass = mats.metal('#c8a050');
    const template = B.MeshBuilder.CreateCylinder('threeways-tile', { diameter: HEX_R * 2 * 0.94, height: 0.12, tessellation: 6 }, scene);
    template.rotation.y = Math.PI / 6; // pointy-top
    template.receiveShadows = true;
    template.setEnabled(false);
    for (let g = 0; g < size; g++) for (let c = 0; c < size; c++) {
        if (!isPoint(g, c)) continue;
        const index = g * size + c;
        const pos = place(g, c);
        const tile = template.clone(`tile-${index}`);
        tile.setEnabled(true);
        tile.material = corner(g, c) ? brass : side(g, c) ? inlay : walnut;
        tile.position.set(pos.x, -0.06, pos.z);
        tile.metadata = { cell: index };
        tile.parent = root;
        cells.set(index, { pos, pick: tile });
    }
    template.dispose();

    // A dark hexagonal frame under it all; a cylinder's corners point left and right, as the board's do.
    const frame = B.MeshBuilder.CreateCylinder('threeways-frame', { diameter: (2 * mid + 2.4) * HEX_W, height: 0.24, tessellation: 6 }, scene);
    frame.position.y = -0.16;
    frame.material = mats.wood('threeways-ebony', '#2a1a10', '#140c06', 1605, 0.55);
    frame.receiveShadows = true;
    frame.isPickable = false;
    frame.parent = root;
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.7 }, markerLift: 0.012 };
}

// ── Pegbridge: a grey pegboard of 24 × 24 holes, with red and black lines fencing each side's edge rows ─

/** As PegbridgeRules: cell r*24+c, row 0 at the far end. `step` is the distance between holes. */
export const PEGBRIDGE = {
    size: 24,
    step: 0.42,
    xz(cell) { const r = Math.floor(cell / 24), c = cell % 24; return [(c - 11.5) * 0.42, -(r - 11.5) * 0.42]; },
};

function buildPegbridge(B, scene, mats, state) {
    const { size, step } = PEGBRIDGE;
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const span = size * step, margin = 0.5;
    const slab = B.MeshBuilder.CreateBox('pegbridge-slab', { width: span + margin * 2, height: 0.24, depth: span + margin * 2 }, scene);
    slab.position.y = -0.12;
    slab.material = mats.wood('pegbridge-frame', '#5a4030', '#38261a', 1701, 0.45);
    slab.receiveShadows = true; slab.isPickable = false; slab.parent = root;
    const surface = B.MeshBuilder.CreateGround('pegbridge-surface', { width: span + 0.3, height: span + 0.3 }, scene);
    surface.position.y = 0.002;
    surface.material = mats.canvas('pegbridge-board', 1536, 1536, (ctx, w) => drawPegboard(ctx, w, state), { gloss: 0.25 });
    surface.receiveShadows = true; surface.isPickable = false; surface.parent = root;
    for (let cell = 0; cell < size * size; cell++) {
        const r = Math.floor(cell / size), c = cell % size;
        if ((r === 0 || r === size - 1) && (c === 0 || c === size - 1)) continue; // no corner holes
        const [x, z] = PEGBRIDGE.xz(cell);
        const pick = B.MeshBuilder.CreateBox(`tile-${cell}`, { width: step, height: 0.1, depth: step }, scene);
        pick.position.set(x, -0.05, z);
        pick.isVisible = false; pick.metadata = { cell }; pick.parent = root;
        cells.set(cell, { pos: new B.Vector3(x, 0, z), pick });
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.78 }, markerLift: 0.01 };
}

/** The pegboard's face: warm grey, a hole at every point but the corners, and the lines that fence off each side's edge rows. */
function drawPegboard(ctx, w, state) {
    const n = PEGBRIDGE.size, pad = w * 0.3 / (n * PEGBRIDGE.step + 0.3) / 2, cell = (w - pad * 2) / n;
    ctx.fillStyle = '#c4bcac'; ctx.fillRect(0, 0, w, w);
    const at = k => pad + (k + 0.5) * cell;
    // Red's lines run across, between its edge rows and the rest; Black's run down, between its edge columns and the rest.
    ctx.lineWidth = cell * 0.12;
    ctx.strokeStyle = '#c8322a';
    for (const k of [1, n - 1]) { ctx.beginPath(); ctx.moveTo(at(1) - cell / 2, pad + k * cell); ctx.lineTo(at(n - 2) + cell / 2, pad + k * cell); ctx.stroke(); }
    ctx.strokeStyle = '#141414';
    for (const k of [1, n - 1]) { ctx.beginPath(); ctx.moveTo(pad + k * cell, at(1) - cell / 2); ctx.lineTo(pad + k * cell, at(n - 2) + cell / 2); ctx.stroke(); }
    for (let r = 0; r < n; r++) for (let c = 0; c < n; c++) {
        if ((r === 0 || r === n - 1) && (c === 0 || c === n - 1)) continue;
        ctx.fillStyle = '#2a2622';
        ctx.beginPath(); ctx.arc(at(c), at(r), cell * 0.17, 0, Math.PI * 2); ctx.fill();
        ctx.strokeStyle = 'rgba(255, 255, 255, 0.45)'; ctx.lineWidth = cell * 0.04;
        ctx.beginPath(); ctx.arc(at(c), at(r), cell * 0.19, Math.PI * 0.1, Math.PI * 0.9); ctx.stroke();
    }
}

// ── Dots and Boxes: graph paper on a clipboard ────────────────────────

export const DOTS_STEP = 0.55; // world distance between neighbouring grid cells (a dot gap is two steps)

function buildDots(B, scene, mats, state) {
    const { size } = state;
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const half = (size - 1) / 2;
    const at = (r, c) => new B.Vector3((c - half) * DOTS_STEP, 0, (half - r) * DOTS_STEP);
    const W = (size - 1) * DOTS_STEP + 1.4, D = W + 0.6;

    const board = B.MeshBuilder.CreateBox('clipboard', { width: W + 0.4, height: 0.12, depth: D + 0.6 }, scene);
    board.position.set(0, -0.08, 0.2);
    board.material = mats.wood('clipboard', '#a57a4f', '#6f4c2b', 131, 0.35);
    board.receiveShadows = true; board.isPickable = false; board.parent = root;
    const clip = B.MeshBuilder.CreateBox('clip', { width: 1.6, height: 0.12, depth: 0.5 }, scene);
    clip.position.set(0, 0.02, D / 2 + 0.25);
    clip.material = mats.metal('#b8bec8'); clip.isPickable = false; clip.parent = root;

    const paper = B.MeshBuilder.CreateGround('paper', { width: W, height: D }, scene);
    paper.position.set(0, -0.015, 0.1);
    paper.material = mats.canvas(`graph-paper-${size}`, 1024, Math.round(1024 * D / W), (ctx, w, h) => {
        ctx.fillStyle = '#fbfaf5'; ctx.fillRect(0, 0, w, h);
        const px = w / W;
        ctx.strokeStyle = 'rgba(80, 140, 200, 0.22)'; ctx.lineWidth = 1;
        for (let x = 0; x < w; x += px * DOTS_STEP / 2) { ctx.beginPath(); ctx.moveTo(x, 0); ctx.lineTo(x, h); ctx.stroke(); }
        for (let y = 0; y < h; y += px * DOTS_STEP / 2) { ctx.beginPath(); ctx.moveTo(0, y); ctx.lineTo(w, y); ctx.stroke(); }
        ctx.strokeStyle = 'rgba(220, 80, 80, 0.4)'; ctx.lineWidth = 3;
        ctx.beginPath(); ctx.moveTo(px * 0.45, 0); ctx.lineTo(px * 0.45, h); ctx.stroke(); // margin line
    }, { gloss: 0.05 });
    paper.receiveShadows = true; paper.isPickable = false; paper.parent = root;

    const ink = mats.plastic('#1d1f24', { gloss: 0.3 });
    for (let r = 0; r < size; r++) {
        for (let c = 0; c < size; c++) {
            const index = r * size + c;
            const pos = at(r, c);
            if (r % 2 === 0 && c % 2 === 0) {
                const dot = B.MeshBuilder.CreateCylinder('dot', { diameter: 0.14, height: 0.02, tessellation: 16 }, scene);
                dot.position.set(pos.x, 0.005, pos.z);
                dot.material = ink; dot.isPickable = false; dot.parent = root;
                continue;
            }
            let pick = null;
            if ((r + c) % 2 === 1) { // a line: generous click target along the gap between two dots
                const across = r % 2 === 0;
                pick = B.MeshBuilder.CreateBox(`pick-${index}`, { width: across ? DOTS_STEP * 1.6 : DOTS_STEP * 0.8, height: 0.1, depth: across ? DOTS_STEP * 0.8 : DOTS_STEP * 1.6 }, scene);
                pick.position.copyFrom(pos);
                pick.isVisible = false;
                pick.metadata = { cell: index };
                pick.parent = root;
            }
            cells.set(index, { pos, pick });
        }
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.6 }, markerLift: 0.012 };
}

// ── Chinese Checkers: wooden star with dimpled holes ──────────────────

const STAR_GAP = 0.75; // distance between neighbouring holes

/** Axial (q, r) of a 17×17 grid index, and whether that hole is on the star. */
function starAxial(i) { return [i % 17 - 8, Math.floor(i / 17) - 8]; }
function onStar(q, r) {
    const y = -q - r;
    if (Math.abs(q) > 8 || Math.abs(r) > 8 || Math.abs(y) > 8) return false;
    return (Math.abs(q) > 4) + (Math.abs(r) > 4) + (Math.abs(y) > 4) <= 1;
}
function starXZ(q, r) { return [(q + r / 2) * STAR_GAP, -(r * Math.sqrt(3) / 2) * STAR_GAP]; }

function buildStar(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();

    // Star outline: six tips and six inner corners, pushed outwards for a rim.
    const outline = [[4, -8], [4, -4], [8, -4], [4, 0], [4, 4], [0, 4], [-4, 8], [-4, 4], [-8, 4], [-4, 0], [-4, -4], [0, -4]]
        .map(([q, r]) => { const [x, z] = starXZ(q, r); return new B.Vector3(x * 1.13, 0, z * 1.13); })
        .sort((a, b) => Math.atan2(a.z, a.x) - Math.atan2(b.z, b.x));
    const base = B.MeshBuilder.ExtrudePolygon('star-base', { shape: outline, depth: 0.3 }, scene, window.earcut);
    base.position.y = 0.001;
    base.material = mats.wood('star-wood', '#b98a55', '#7a532b', 149, 0.4);
    base.receiveShadows = true; base.isPickable = false; base.parent = root;

    // Tint each point: a player's home point in their colour, empty points in soft pastels.
    // Points go round the star: near (r > 4), y < -4, q > 4, far (r < -4), y > 4, q < -4
    // (same numbering as ChineseCheckersRules); SEATS says which point each player starts in.
    const SEATS = { 2: [0, 3], 3: [0, 2, 4], 4: [0, 1, 3, 4], 6: [0, 1, 2, 3, 4, 5] };
    const PASTELS = ['#7fa8d6', '#f0a35e', '#e8c547', '#d68f8f', '#b58fd6', '#7fbf7f'];
    const colours = state.colours?.length ? state.colours : [state.xColor, state.oColor];
    const seats = SEATS[state.players] ?? SEATS[2];
    const pointOf = (q, r) => {
        const y = -q - r;
        if (r > 4) return 0; if (y < -4) return 1; if (q > 4) return 2;
        if (r < -4) return 3; if (y > 4) return 4; if (q < -4) return 5;
        return -1;
    };
    const pointColour = (q, r) => {
        const point = pointOf(q, r);
        if (point < 0) return null;
        const player = seats.indexOf(point);
        return player >= 0 ? colours[player] ?? PASTELS[point] : PASTELS[point];
    };
    const dimple = mats.plastic('#3a2412', { gloss: 0.2 });
    for (let i = 0; i < 17 * 17; i++) {
        const [q, r] = starAxial(i);
        if (!onStar(q, r)) continue;
        const [x, z] = starXZ(q, r);
        const pos = new B.Vector3(x, 0.01, z);
        const tint = pointColour(q, r);
        if (tint) {
            const disc = B.MeshBuilder.CreateCylinder('point-tint', { diameter: 0.62, height: 0.005, tessellation: 24 }, scene);
            disc.position.set(x, 0.004, z);
            disc.material = mats.plastic(tint, { gloss: 0.3, alpha: 0.75 });
            disc.isPickable = false; disc.parent = root;
        }
        const hole = B.MeshBuilder.CreateCylinder('hole', { diameter: 0.3, height: 0.02, tessellation: 16 }, scene);
        hole.position.set(x, 0.008, z);
        hole.material = dimple; hole.isPickable = false; hole.parent = root;
        const pick = B.MeshBuilder.CreateBox(`pick-${i}`, { width: 0.7, height: 0.1, depth: 0.7 }, scene);
        pick.position.copyFrom(pos);
        pick.isVisible = false;
        pick.metadata = { cell: i };
        pick.parent = root;
        cells.set(i, { pos, pick });
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.72 }, markerLift: 0.012 };
}

// ── Backgammon: wooden case with felt, points, bar and tray ───────────

/** World layout for a Backgammon cell: where its stack starts and which way it grows (+z/−z). */
export function backgammonCell(i) {
    if (i < 24) {
        const point = i + 1;
        const bottom = point <= 12;
        const k = bottom ? 12 - point : point - 13;            // column, left → right
        const x = (k - 5.5) * 1.0 + (k >= 6 ? 0.7 : -0.7);
        return { x, z: bottom ? -4.55 : 4.55, dir: bottom ? 1 : -1, kind: 'pt' };
    }
    switch (i) {
        case 24: return { x: 0, z: -1.0, dir: -1, kind: 'bar' };   // X's checkers on the bar
        case 25: return { x: 0, z: 1.0, dir: 1, kind: 'bar' };     // O's
        case 26: return { x: 8.0, z: -3.6, dir: 1, kind: 'off' };  // X's tray (near side)
        case 27: return { x: 8.0, z: 3.6, dir: -1, kind: 'off' };  // O's tray
        case 28: return { x: 3.5, z: 0, dir: 0, kind: 'dice' };
        case 33: return { x: -3.5, z: 0, dir: 0, kind: 'cube' };   // the doubling cube, in matches
        default: return null;
    }
}

function buildBackgammon(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const W = 15.2, D = 10.4;

    const frame = mats.wood('bg-frame', '#5a3317', '#2a1608', 151, 0.45);
    const caseBox = B.MeshBuilder.CreateBox('bg-case', { width: W + 2.4, height: 0.4, depth: D }, scene);
    caseBox.position.set(0.9, -0.22, 0);
    caseBox.material = frame; caseBox.receiveShadows = true; caseBox.isPickable = false; caseBox.parent = root;

    const res = 64;
    const felt = B.MeshBuilder.CreateGround('bg-felt', { width: W - 1.2, height: D - 0.6 }, scene);
    felt.position.y = -0.01;
    felt.material = mats.canvas('bg-felt', Math.round((W - 1.2) * res), Math.round((D - 0.6) * res), (ctx, w, h) => {
        drawNoise(ctx, Math.max(w, h), '#1f5a4a', '#0b2a22', 157, 30000, 0.25);
        const toX = x => (x + (W - 1.2) / 2) * res, toY = z => ((D - 0.6) / 2 - z) * res;
        for (let i = 0; i < 24; i++) {
            const c = backgammonCell(i);
            const tip = c.z + c.dir * 4.2;
            ctx.fillStyle = i % 2 === 0 ? '#e8d9b5' : '#a3322a';
            ctx.beginPath();
            ctx.moveTo(toX(c.x - 0.46), toY(c.z)); ctx.lineTo(toX(c.x + 0.46), toY(c.z)); ctx.lineTo(toX(c.x), toY(tip));
            ctx.closePath(); ctx.fill();
            ctx.strokeStyle = 'rgba(0,0,0,0.25)'; ctx.lineWidth = 2; ctx.stroke();
        }
    }, { gloss: 0.1 });
    felt.receiveShadows = true; felt.isPickable = false; felt.parent = root;

    const bar = B.MeshBuilder.CreateBox('bg-bar', { width: 1.2, height: 0.3, depth: D }, scene);
    bar.position.set(0, -0.05, 0);
    bar.material = frame; bar.receiveShadows = true; bar.isPickable = false; bar.parent = root;
    const tray = B.MeshBuilder.CreateBox('bg-tray', { width: 1.4, height: 0.12, depth: D - 0.8 }, scene);
    tray.position.set(8.0, -0.04, 0);
    tray.material = mats.wood('bg-tray', '#3d2210', '#1a0d04', 163, 0.3);
    tray.receiveShadows = true; tray.isPickable = false; tray.parent = root;

    for (let i = 0; i <= 33; i++) {
        const c = backgammonCell(i);
        if (!c || (c.kind === 'cube' && !((state.variant ?? 0) >= 2 && state.variant <= 4))) continue;
        const pos = new B.Vector3(c.x, 0, c.z);
        let size = [1.0, 4.4], centre = pos.add(new B.Vector3(0, 0, c.dir * 2.2));
        if (c.kind === 'bar') { size = [1.2, 3.2]; centre = pos.add(new B.Vector3(0, 0, c.dir * 1.4)); }
        if (c.kind === 'off') { size = [1.4, 4.2]; centre = new B.Vector3(c.x, 0, c.z * 0.6); }
        if (c.kind === 'dice') { size = [2.6, 1.6]; centre = pos; }
        if (c.kind === 'cube') { size = [1.4, 1.4]; centre = pos; }
        const pick = B.MeshBuilder.CreateBox(`pick-${i}`, { width: size[0], height: 0.4, depth: size[1] }, scene);
        pick.position.copyFrom(centre);
        pick.isVisible = false;
        pick.metadata = { cell: i };
        pick.parent = root;
        cells.set(i, { pos, pick, marker: centre.add(new B.Vector3(0, 0.02, 0)) });
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.78 }, markerLift: 0.012 };
}


// ── Snakes and Ladders: painted 10×10 board with 3D ladders and snakes ─

/** Ladders (foot → top) and snakes (head → tail): the same layout as SnakesAndLaddersRules. */
export const SL_LADDERS = { 3: 22, 8: 30, 17: 44, 28: 55, 36: 57, 50: 69, 63: 82, 71: 92 };
export const SL_SNAKES = { 25: 6, 34: 12, 48: 26, 62: 19, 66: 46, 77: 58, 87: 64, 93: 73, 98: 79 };
/** Not a board cell: where tokens wait before their first roll, beside square 1. */
export const SL_START = 100;
const SL_SNAKE_COLOURS = ['#3fa34d', '#d64545', '#8e44ad', '#e67e22', '#1f8fb5'];

/** Square 1–100 → cell index: row 1 is the bottom row, and rows alternate direction. */
export function slCell(square) {
    const r = Math.floor((square - 1) / 10), k = (square - 1) % 10;
    return (9 - r) * 10 + (r % 2 === 0 ? k : 9 - k);
}

export function slSquare(cell) {
    const r = 9 - Math.floor(cell / 10), col = cell % 10;
    return r * 10 + (r % 2 === 0 ? col : 9 - col) + 1;
}

/** World x/z of a square's centre (0 = the start area). */
export function slXZ(square) {
    if (square <= 0) return [-6.1, -4.5];
    const cell = slCell(square);
    return [(cell % 10) - 4.5, 4.5 - Math.floor(cell / 10)];
}

/** Where a token on <from> ends after rolling <die> (exact finish; ladders and snakes). */
export function slDestination(from, die) {
    const to = from + die;
    if (to > 100) return from;
    return SL_LADDERS[to] ?? SL_SNAKES[to] ?? to;
}

/** The wiggly line a snake's body follows, head first, as [x, z] pairs. */
export function slSnakePath(head, tail, steps = 48) {
    const [hx, hz] = slXZ(head), [tx, tz] = slXZ(tail);
    const dx = tx - hx, dz = tz - hz, len = Math.hypot(dx, dz);
    const px = -dz / len, pz = dx / len;               // sideways
    const waves = Math.max(1.5, Math.round(len / 2.2) + 0.5);
    const amp = Math.min(0.42, 0.18 + len * 0.03);
    const pts = [];
    for (let i = 0; i <= steps; i++) {
        const s = i / steps;
        const w = Math.sin(s * Math.PI * waves) * amp * Math.sin(Math.PI * Math.min(1, s * 1.2 + 0.08));
        pts.push([hx + dx * s + px * w, hz + dz * s + pz * w]);
    }
    return pts;
}

function drawSnakesBoard(ctx, w) {
    const c = w / 10;
    const fills = ['#fff4c7', '#ffd6d1', '#d6efff', '#dff5d6', '#f0dcff'];
    for (let cell = 0; cell < 100; cell++) {
        const row = Math.floor(cell / 10), col = cell % 10, sq = slSquare(cell);
        ctx.fillStyle = fills[(row + col * 2) % fills.length];
        ctx.fillRect(col * c, row * c, c, c);
        ctx.strokeStyle = 'rgba(90, 60, 40, 0.35)'; ctx.lineWidth = 2;
        ctx.strokeRect(col * c + 1, row * c + 1, c - 2, c - 2);
        const special = sq === 100 || sq === 1;
        if (special) {
            ctx.fillStyle = sq === 100 ? '#ffd54a' : '#9be39b';
            ctx.fillRect(col * c + 4, row * c + 4, c - 8, c - 8);
        }
        ctx.fillStyle = 'rgba(70, 45, 30, 0.85)';
        ctx.font = `800 ${Math.round(c * 0.26)}px "Segoe UI", system-ui, sans-serif`;
        ctx.textAlign = 'left'; ctx.textBaseline = 'top';
        ctx.fillText(String(sq), col * c + c * 0.08, row * c + c * 0.06);
        if (special) {
            ctx.font = `800 ${Math.round(c * 0.2)}px "Segoe UI", system-ui, sans-serif`;
            ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
            ctx.fillText(sq === 100 ? 'FINISH' : 'START', col * c + c / 2, row * c + c * 0.68);
        }
    }
    // Faint arrows show which way each row runs.
    ctx.fillStyle = 'rgba(90, 60, 40, 0.18)';
    for (let r = 0; r < 10; r++) {
        const row = 9 - r, right = r % 2 === 0, y = row * c + c * 0.82;
        for (let col = 0; col < 9; col++) {
            const x = (col + 1) * c;
            ctx.beginPath();
            ctx.moveTo(x + (right ? 6 : -6), y); ctx.lineTo(x + (right ? -5 : 5), y - 6); ctx.lineTo(x + (right ? -5 : 5), y + 6);
            ctx.fill();
        }
    }
}

function buildSnakes(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const margin = 0.45;

    const slab = B.MeshBuilder.CreateBox('sl-slab', { width: 10 + margin * 2 + 2.6, height: 0.25, depth: 10 + margin * 2 }, scene);
    slab.position.set(-1.3, -TILE_H - 0.125, 0);
    slab.material = mats.wood('sl-frame', '#b5793f', '#7a4a1f', 211, 0.35);
    slab.receiveShadows = true; slab.isPickable = false; slab.parent = root;

    const surface = B.MeshBuilder.CreateGround('sl-surface', { width: 10, height: 10 }, scene);
    surface.position.y = 0.0005;
    surface.material = mats.canvas('sl-board', 1280, 1280, (ctx, w) => drawSnakesBoard(ctx, w), { gloss: 0.2 });
    surface.receiveShadows = true; surface.isPickable = false; surface.parent = root;

    // Start mat beside square 1, where tokens wait for their first roll.
    const mat = B.MeshBuilder.CreateGround('sl-start', { width: 1.9, height: 1.9 }, scene);
    mat.position.set(slXZ(0)[0], 0.0005, slXZ(0)[1]);
    mat.material = mats.canvas('sl-start', 256, 256, (ctx, w) => {
        ctx.fillStyle = '#9be39b'; ctx.fillRect(0, 0, w, w);
        ctx.strokeStyle = 'rgba(40, 90, 40, 0.6)'; ctx.lineWidth = 8; ctx.strokeRect(6, 6, w - 12, w - 12);
        ctx.fillStyle = 'rgba(30, 70, 30, 0.75)'; ctx.font = '800 40px "Segoe UI", system-ui, sans-serif';
        ctx.textAlign = 'center'; ctx.textBaseline = 'bottom'; ctx.fillText('START', w / 2, w - 16);
    }, { gloss: 0.2 });
    mat.receiveShadows = true; mat.isPickable = false; mat.parent = root;

    // Ladders: two rails and rungs, lying on the board.
    const wood = mats.wood('sl-ladder', '#c8894a', '#8a5528', 223, 0.5);
    for (const [foot, top] of Object.entries(SL_LADDERS)) {
        const [ax, az] = slXZ(+foot), [bx, bz] = slXZ(top);
        const len = Math.hypot(bx - ax, bz - az), angle = Math.atan2(bx - ax, bz - az);
        const ladder = new B.TransformNode(`ladder-${foot}`, scene);
        ladder.position.set((ax + bx) / 2, 0.07, (az + bz) / 2);
        ladder.rotation.y = angle;
        ladder.parent = root;
        for (const side of [-0.2, 0.2]) {
            const rail = B.MeshBuilder.CreateBox('rail', { width: 0.08, height: 0.09, depth: len + 0.3 }, scene);
            rail.position.x = side; rail.material = wood; rail.parent = ladder; rail.isPickable = false;
        }
        for (let z = -len / 2; z <= len / 2 + 1e-3; z += 0.36) {
            const rung = B.MeshBuilder.CreateCylinder('rung', { diameter: 0.06, height: 0.42, tessellation: 8 }, scene);
            rung.rotation.z = Math.PI / 2; rung.position.set(0, 0.02, z);
            rung.material = wood; rung.parent = ladder; rung.isPickable = false;
        }
    }

    // Snakes: tapering tubes from head to tail, with a head and eyes.
    const eyeWhite = mats.plastic('#ffffff', { gloss: 0.8 }), pupil = mats.plastic('#111111', { gloss: 1 });
    Object.entries(SL_SNAKES).forEach(([head, tail], k) => {
        const pts = slSnakePath(+head, tail);
        const path = pts.map(([x, z]) => new B.Vector3(x, 0.11, z));
        const colour = SL_SNAKE_COLOURS[k % SL_SNAKE_COLOURS.length];
        const skin = mats.canvas(`sl-skin-${colour}`, 64, 256, (ctx, w, h) => {
            ctx.fillStyle = colour; ctx.fillRect(0, 0, w, h);
            ctx.fillStyle = 'rgba(255, 240, 160, 0.55)';
            for (let y = 0; y < h; y += 32) ctx.fillRect(0, y, w, 10);
        }, { gloss: 0.6 });
        const body = B.MeshBuilder.CreateTube(`snake-${head}`, {
            path, tessellation: 14, cap: B.Mesh.CAP_END,
            radiusFunction: (i, d) => 0.15 * (1 - (i / (path.length - 1)) * 0.8),
        }, scene);
        body.material = skin; body.parent = root; body.isPickable = false;
        const h = B.MeshBuilder.CreateSphere('snake-head', { diameter: 0.42, segments: 16 }, scene);
        const [hx, hz] = pts[0], [nx, nz] = pts[2];
        const dirX = hx - nx, dirZ = hz - nz, dl = Math.hypot(dirX, dirZ) || 1;
        h.scaling.set(1, 0.6, 1.25);
        h.position.set(hx + dirX / dl * 0.1, 0.14, hz + dirZ / dl * 0.1);
        h.rotation.y = Math.atan2(dirX, dirZ);
        h.material = mats.plastic(colour, { gloss: 0.6 }); h.parent = root; h.isPickable = false;
        for (const side of [-1, 1]) {
            const ex = hx + dirX / dl * 0.22 + (-dirZ / dl) * side * 0.1, ez = hz + dirZ / dl * 0.22 + (dirX / dl) * side * 0.1;
            const eye = B.MeshBuilder.CreateSphere('eye', { diameter: 0.1, segments: 8 }, scene);
            eye.position.set(ex, 0.24, ez); eye.material = eyeWhite; eye.parent = root; eye.isPickable = false;
            const p = B.MeshBuilder.CreateSphere('pupil', { diameter: 0.05, segments: 6 }, scene);
            p.position.set(ex + dirX / dl * 0.03, 0.27, ez + dirZ / dl * 0.03); p.material = pupil; p.parent = root; p.isPickable = false;
        }
    });

    for (let cell = 0; cell < 100; cell++) {
        const x = (cell % 10) - 4.5, z = 4.5 - Math.floor(cell / 10);
        const pick = B.MeshBuilder.CreateBox(`tile-${cell}`, { width: 1, height: TILE_H, depth: 1 }, scene);
        pick.position.set(x, -TILE_H / 2, z);
        pick.isVisible = false; pick.metadata = { cell }; pick.parent = root;
        cells.set(cell, { pos: new B.Vector3(x, 0, z), pick });
    }
    // The start mat: clicking it is the same as clicking square 1 (which rolls for a token still waiting).
    const [sx, sz] = slXZ(0);
    const startPick = B.MeshBuilder.CreateBox('tile-start', { width: 1.9, height: TILE_H, depth: 1.9 }, scene);
    startPick.position.set(sx, -TILE_H / 2, sz);
    startPick.isVisible = false; startPick.metadata = { cell: slCell(1) }; startPick.parent = root;
    cells.set(SL_START, { pos: new B.Vector3(sx, 0, sz), pick: startPick });

    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.7 }, markerLift: 0.012 };
}

// ── Ludo: the cross-shaped board (same geometry as LudoBoard.cs) ───────

export const LUDO = (() => {
    const S = 15, cell = (r, c) => r * S + c;
    const rotate = (i, k) => {
        let r = Math.floor(i / S), c = i % S;
        for (let n = 0; n < ((k % 4) + 4) % 4; n++) [r, c] = [c, S - 1 - r];
        return cell(r, c);
    };
    const quarter = [];
    for (let c = 1; c <= 5; c++) quarter.push(cell(6, c));
    for (let r = 5; r >= 0; r--) quarter.push(cell(r, 6));
    quarter.push(cell(0, 7), cell(0, 8));
    const track = [0, 1, 2, 3].flatMap(k => quarter.map(i => rotate(i, k)));
    const seats = n => n === 2 ? [3, 1] : n === 3 ? [3, 0, 1] : [3, 0, 1, 2];
    const yard = seat => [cell(2, 2), cell(2, 3), cell(3, 2), cell(3, 3)].map(i => rotate(i, seat));
    const home = seat => rotate(cell(7, 6), seat);
    const cellAt = (seat, step) => step <= 50 ? track[(13 * seat + step) % 52] : step < 56 ? rotate(cell(7, step - 50), seat) : home(seat);
    const stepOf = (seat, i) => {
        if (yard(seat).includes(i)) return -1;
        for (let s = 0; s <= 56; s++) if (cellAt(seat, s) === i) return s;
        return null;
    };
    const safe = new Set(track.filter((_, i) => i % 13 === 0 || i % 13 === 8));
    return { S, rotate, track, seats, yard, home, cellAt, stepOf, safe, dice: 7 * S + 7, roller: 0 };
})();

/** Each seat's colour (null for an empty seat): player k sits in LUDO.seats(players)[k]. */
export function ludoSeatColours(state) {
    const out = [null, null, null, null];
    const colours = state.colours?.length ? state.colours : [state.xColor, state.oColor];
    LUDO.seats(state.players ?? 2).forEach((seat, k) => { out[seat] = colours[k] ?? '#888888'; });
    return out;
}

function drawStar(ctx, x, y, r, fill) {
    ctx.fillStyle = fill;
    ctx.beginPath();
    for (let k = 0; k < 10; k++) {
        const a = -Math.PI / 2 + k * Math.PI / 5, rr = k % 2 ? r * 0.45 : r;
        ctx.lineTo(x + Math.cos(a) * rr, y + Math.sin(a) * rr);
    }
    ctx.closePath(); ctx.fill();
}

/** The Ludo cross; <knock> paints Knockabout's version: a slate board, lane stripes and no safe stars. */
function drawLudoBoard(ctx, w, seatColours, knock = false, slides = false) {
    const c = w / 15;
    const tint = (seat, fallback = knock ? '#56606b' : '#d4d0c8') => seatColours[seat] ?? fallback;
    ctx.fillStyle = knock ? '#2b3844' : '#fbf7ee'; ctx.fillRect(0, 0, w, w);

    // Yards in the corners: a coloured block, a white panel and four token spots.
    [[0, 0], [0, 9], [9, 9], [9, 0]].forEach(([r0, c0], seat) => {
        ctx.fillStyle = tint(seat); ctx.fillRect(c0 * c, r0 * c, 6 * c, 6 * c);
        ctx.fillStyle = knock ? '#e9eef2' : '#fffdf7';
        ctx.beginPath(); ctx.roundRect((c0 + 0.75) * c, (r0 + 0.75) * c, 4.5 * c, 4.5 * c, c * 0.5); ctx.fill();
        if (knock) { // chevrons round the base
            ctx.strokeStyle = 'rgba(255, 255, 255, 0.5)'; ctx.lineWidth = c * 0.08;
            for (let k = 1; k < 6; k += 2) { ctx.beginPath(); ctx.moveTo((c0 + k) * c, (r0 + 0.35) * c); ctx.lineTo((c0 + k + 0.5) * c, (r0 + 0.15) * c); ctx.lineTo((c0 + k + 1) * c, (r0 + 0.35) * c); ctx.stroke(); }
        }
        for (const i of LUDO.yard(seat)) {
            const x = (i % 15 + 0.5) * c, y = (Math.floor(i / 15) + 0.5) * c;
            ctx.fillStyle = tint(seat); ctx.globalAlpha = 0.35;
            ctx.beginPath(); ctx.arc(x, y, c * 0.42, 0, Math.PI * 2); ctx.fill();
            ctx.globalAlpha = 1; ctx.strokeStyle = tint(seat); ctx.lineWidth = c * 0.06; ctx.stroke();
        }
    });

    const square = (i, fill) => {
        const x = (i % 15) * c, y = Math.floor(i / 15) * c;
        ctx.fillStyle = fill; ctx.fillRect(x, y, c, c);
        ctx.strokeStyle = 'rgba(60, 50, 40, 0.45)'; ctx.lineWidth = 2; ctx.strokeRect(x + 1, y + 1, c - 2, c - 2);
    };
    LUDO.track.forEach((i, k) => {
        const seat = Math.floor(k / 13);
        square(i, k % 13 === 0 ? tint(seat) : knock ? (k % 2 ? '#f4f6f8' : '#dfe5ea') : '#ffffff');
        if (k % 13 === 8 && !knock) drawStar(ctx, (i % 15 + 0.5) * c, (Math.floor(i / 15) + 0.5) * c, c * 0.34, 'rgba(90, 80, 70, 0.55)');
        if (k % 13 === 0) { // an arrow into the start square
            ctx.fillStyle = 'rgba(255, 255, 255, 0.85)';
            const x = (i % 15 + 0.5) * c, y = (Math.floor(i / 15) + 0.5) * c;
            ctx.beginPath(); ctx.arc(x, y, c * 0.16, 0, Math.PI * 2); ctx.fill();
        }
    });
    if (slides) for (let seat = 0; seat < 4; seat++) { // a long arrow up each arm, for everybody
        const [a, b] = [6, 8].map(s => LUDO.track[13 * seat + s]).map(i => [(i % 15 + 0.5) * c, (Math.floor(i / 15) + 0.5) * c]);
        ctx.save();
        ctx.translate(...a); ctx.rotate(Math.atan2(b[1] - a[1], b[0] - a[0]));
        ctx.fillStyle = '#ffb300'; ctx.strokeStyle = '#7a4a00'; ctx.lineWidth = c * 0.05; ctx.lineJoin = 'round';
        ctx.beginPath();
        [[-0.3, -0.16], [1.75, -0.16], [1.75, -0.4], [2.4, 0], [1.75, 0.4], [1.75, 0.16], [-0.3, 0.16]].forEach(([x, y]) => ctx.lineTo(x * c, y * c));
        ctx.closePath(); ctx.fill(); ctx.stroke();
        ctx.restore();
    }
    for (let seat = 0; seat < 4; seat++)
        for (let s = 51; s <= 55; s++) square(LUDO.cellAt(seat, s), tint(seat));

    // The centre: four triangles, one per seat, pointing in.
    const m = 7.5 * c, lo = 6 * c, hi = 9 * c;
    [[[lo, lo], [lo, hi]], [[lo, lo], [hi, lo]], [[hi, lo], [hi, hi]], [[lo, hi], [hi, hi]]].forEach(([a, b], seat) => {
        ctx.fillStyle = tint(seat);
        ctx.beginPath(); ctx.moveTo(a[0], a[1]); ctx.lineTo(b[0], b[1]); ctx.lineTo(m, m); ctx.closePath(); ctx.fill();
        ctx.strokeStyle = 'rgba(60, 50, 40, 0.45)'; ctx.lineWidth = 2; ctx.stroke();
    });
    ctx.strokeStyle = 'rgba(60, 50, 40, 0.6)'; ctx.lineWidth = 4; ctx.strokeRect(2, 2, w - 4, w - 4);
}

// ── Pachisi: the embroidered cross (same geometry as PachisiBoard.cs) ──

export const PACHISI = (() => {
    const S = 19, cell = (r, c) => r * S + c;
    // A quarter turn anticlockwise: the bottom arm becomes the right arm.
    const rotate = (i, k) => {
        let r = Math.floor(i / S), c = i % S;
        for (let n = 0; n < ((k % 4) + 4) % 4; n++) [r, c] = [S - 1 - c, r];
        return cell(r, c);
    };
    const quarter = [cell(18, 9)];
    for (let r = 18; r >= 11; r--) quarter.push(cell(r, 10));
    for (let c = 11; c <= 18; c++) quarter.push(cell(10, c));
    const loop = [0, 1, 2, 3].flatMap(k => quarter.map(i => rotate(i, k)));
    const castles = new Set([0, 1, 2, 3].flatMap(k => [cell(18, 9), cell(15, 8), cell(15, 10)].map(i => rotate(i, k))));
    const seats = n => n === 2 ? [0, 2] : n === 3 ? [0, 1, 2] : [0, 1, 2, 3];
    const waiting = seat => rotate(cell(10, 8), seat);
    const home = seat => rotate(cell(10, 9), seat);
    const middle = (seat, k) => rotate(cell(10 + k, 9), seat);
    const cellAt = (seat, step) => step < 7 ? middle(seat, step + 1)
        : step <= 74 ? loop[(17 * seat + step - 7) % 68]
        : step < 82 ? middle(seat, 82 - step) : home(seat);
    /** The step of a piece on <cell>: pieces coming back up the middle column are told apart by <returning>. */
    const stepOf = (seat, i, returning) => {
        if (i === waiting(seat)) return -1;
        for (let s = 0; s <= 82; s++) if (cellAt(seat, s) === i && (s > 74 && s < 82) === !!returning) return s;
        return null;
    };
    return { S, rotate, loop, castles, seats, waiting, home, cellAt, stepOf, dice: 9 * S + 9, marker: 0 };
})();

export function pachisiSeatColours(state) {
    const out = [null, null, null, null];
    const colours = state.colours?.length ? state.colours : [state.xColor, state.oColor];
    PACHISI.seats(state.players ?? 2).forEach((seat, k) => { out[seat] = colours[k] ?? '#888888'; });
    return out;
}

function drawPachisiBoard(ctx, w, seatColours) {
    const c = w / 19;
    // The cloth: deep red velvet with a gold border, and the cross of embroidered squares on top.
    drawNoise(ctx, w, '#6e1420', '#3a0610', 233, 20000, 0.25);
    ctx.strokeStyle = 'rgba(222, 178, 82, 0.7)'; ctx.lineWidth = c * 0.12; ctx.strokeRect(c * 0.3, c * 0.3, w - c * 0.6, w - c * 0.6);

    const inArm = (r, col) => (col >= 8 && col <= 10) !== (r >= 8 && r <= 10);
    for (let r = 0; r < 19; r++) for (let col = 0; col < 19; col++) {
        if (!inArm(r, col)) continue;
        const i = r * 19 + col, x = col * c, y = r * c;
        const midCol = (col === 9 && (r < 8 || r > 10)) || (r === 9 && (col < 8 || col > 10));
        ctx.fillStyle = midCol ? '#e9c97a' : (r + col) % 2 ? '#f3e2b3' : '#ead39a';
        ctx.fillRect(x, y, c, c);
        // Embroidered edging and a little diamond in each square.
        ctx.strokeStyle = 'rgba(110, 20, 32, 0.75)'; ctx.lineWidth = c * 0.05; ctx.strokeRect(x + c * 0.06, y + c * 0.06, c * 0.88, c * 0.88);
        ctx.fillStyle = 'rgba(110, 20, 32, 0.18)';
        ctx.beginPath(); ctx.moveTo(x + c / 2, y + c * 0.3); ctx.lineTo(x + c * 0.7, y + c / 2); ctx.lineTo(x + c / 2, y + c * 0.7); ctx.lineTo(x + c * 0.3, y + c / 2); ctx.closePath(); ctx.fill();
        if (PACHISI.castles.has(i)) { // castle: a bold cross
            ctx.strokeStyle = '#7a1424'; ctx.lineWidth = c * 0.1; ctx.lineCap = 'round';
            ctx.beginPath(); ctx.moveTo(x + c * 0.2, y + c * 0.2); ctx.lineTo(x + c * 0.8, y + c * 0.8); ctx.moveTo(x + c * 0.8, y + c * 0.2); ctx.lineTo(x + c * 0.2, y + c * 0.8); ctx.stroke();
        }
    }
    // Each seat's middle column carries a band of its colour.
    for (let seat = 0; seat < 4; seat++) {
        const colour = seatColours[seat];
        if (!colour) continue;
        for (let k = 1; k <= 7; k++) {
            const i = PACHISI.cellAt(seat, k - 1), x = (i % 19) * c, y = Math.floor(i / 19) * c;
            ctx.fillStyle = colour; ctx.globalAlpha = 0.32; ctx.fillRect(x + c * 0.12, y + c * 0.12, c * 0.76, c * 0.76); ctx.globalAlpha = 1;
        }
    }
    // The Charkoni: a gold square with a lotus, and each seat's waiting and home spots.
    const x0 = 8 * c, m = 9.5 * c;
    ctx.fillStyle = '#c9962f'; ctx.fillRect(x0, x0, 3 * c, 3 * c);
    ctx.strokeStyle = '#7a1424'; ctx.lineWidth = c * 0.08; ctx.strokeRect(x0 + c * 0.08, x0 + c * 0.08, 3 * c - c * 0.16, 3 * c - c * 0.16);
    ctx.fillStyle = 'rgba(122, 20, 36, 0.55)';
    for (let k = 0; k < 8; k++) {
        ctx.save(); ctx.translate(m, m); ctx.rotate(k * Math.PI / 4);
        ctx.beginPath(); ctx.ellipse(0, -c * 0.55, c * 0.2, c * 0.5, 0, 0, Math.PI * 2); ctx.fill();
        ctx.restore();
    }
    for (let seat = 0; seat < 4; seat++) {
        const colour = seatColours[seat] ?? '#8a7a5a';
        for (const i of [PACHISI.waiting(seat), PACHISI.home(seat)]) {
            const x = (i % 19 + 0.5) * c, y = (Math.floor(i / 19) + 0.5) * c;
            ctx.fillStyle = colour; ctx.globalAlpha = i === PACHISI.home(seat) ? 0.75 : 0.4;
            ctx.beginPath(); ctx.arc(x, y, c * 0.4, 0, Math.PI * 2); ctx.fill();
            ctx.globalAlpha = 1;
        }
    }
}

// ── Rainbow Trail: a winding garden path of coloured stepping stones ──

/** The same layout as RainbowTrailRules: six colours, three landmarks, two shortcuts, the deck cells. */
export const RAINBOW = (() => {
    const colours = ['#e53935', '#fb8c00', '#fdd835', '#43a047', '#1e88e5', '#8e24aa'];
    const names = ['red', 'orange', 'yellow', 'green', 'blue', 'purple'];
    const landmarks = { 10: 'Old Bridge', 31: 'Windmill', 55: 'Treehouse' };
    const shortcuts = { 4: 23, 36: 53 };
    const finish = 73, stones = 72;
    const colourOf = [-1];
    for (let sq = 1, k = 0; sq <= stones; sq++) colourOf.push(landmarks[sq] ? -1 : k++ % 6);
    colourOf.push(-1);

    // Five rows joined by half-circle turns, from the Start gate (front left) to the Rainbow's End (back right).
    const rows = [-4, -2, 0, 2, 4], half = 5, lead = 0.9, segs = [];
    rows.forEach((z, r) => {
        const right = r % 2 === 0;
        const x0 = right ? -half - (r === 0 ? lead : 0) : half, x1 = right ? half + (r === rows.length - 1 ? lead : 0) : -half;
        segs.push({ len: Math.abs(x1 - x0), at: u => [x0 + (x1 - x0) * u, z] });
        if (r < rows.length - 1) {
            const cx = right ? half : -half, side = right ? 1 : -1;
            segs.push({ len: Math.PI, at: u => { const a = -Math.PI / 2 + Math.PI * u; return [cx + side * Math.cos(a), z + 1 + Math.sin(a)]; } });
        }
    });
    const total = segs.reduce((t, s) => t + s.len, 0);
    const at = s => {
        for (const g of segs) { if (s <= g.len) return g.at(Math.max(0, s) / g.len); s -= g.len; }
        return segs[segs.length - 1].at(1);
    };
    const along = sq => sq <= 0 ? 0 : sq >= finish ? total : 0.75 + (sq - 1) * (total - 1.5) / (stones - 1);
    const xz = sq => at(along(sq));
    /** Where a token on <from> lands after drawing <card> (0–5 colour, 6–11 double, 12–14 landmark), before any shortcut. */
    const landing = (from, card) => {
        if (card >= 12) return +Object.keys(landmarks)[card - 12];
        let sq = from;
        for (let k = 0; k < (card >= 6 ? 2 : 1); k++) {
            let next = 0;
            for (let s = sq + 1; s <= stones; s++) if (colourOf[s] === card % 6) { next = s; break; }
            if (!next) return finish;
            sq = next;
        }
        return sq;
    };
    return { colours, names, landmarks, shortcuts, finish, stones, colourOf, total, at, along, xz, landing, lastCard: 95, pile: 96 };
})();

/** The lawn: grass, a dirt trail under the stones, the stream at the Old Bridge, the pond under the Stepping Stones. */
function drawTrailLawn(ctx, w, h, W, D) {
    const px = x => (x + W / 2) / W * w, pz = z => (D / 2 - z) / D * h, s = w / W;
    ctx.fillStyle = '#7cc35a'; ctx.fillRect(0, 0, w, h);
    drawNoise(ctx, w, '#6ab04c', '#9bd46e', 9, 9000, 0.35);
    // Stream across the front row at the Old Bridge.
    const [bx] = RAINBOW.xz(10);
    ctx.strokeStyle = '#5fb4e6'; ctx.lineWidth = s * 0.7; ctx.lineCap = 'round';
    ctx.beginPath(); ctx.moveTo(px(bx - 0.3), pz(-D / 2)); ctx.bezierCurveTo(px(bx + 0.4), pz(-4.6), px(bx - 0.4), pz(-3.4), px(bx + 0.2), pz(-2.9)); ctx.stroke();
    // The pond the Stepping Stones cross.
    const [ax, az] = RAINBOW.xz(36), [cx, cz] = RAINBOW.xz(53);
    ctx.fillStyle = '#4fa3d9';
    ctx.beginPath(); ctx.ellipse(px((ax + cx) / 2), pz((az + cz) / 2), s * 1.15, s * 0.62, 0, 0, Math.PI * 2); ctx.fill();
    ctx.fillStyle = 'rgba(255,255,255,0.25)';
    ctx.beginPath(); ctx.ellipse(px((ax + cx) / 2 - 0.3), pz((az + cz) / 2 + 0.2), s * 0.4, s * 0.12, 0, 0, Math.PI * 2); ctx.fill();
    // Dirt trail.
    ctx.strokeStyle = '#c9a26b'; ctx.lineWidth = s * 0.78; ctx.lineJoin = 'round';
    ctx.beginPath();
    for (let t = 0; t <= RAINBOW.total; t += 0.1) { const [x, z] = RAINBOW.at(t); t === 0 ? ctx.moveTo(px(x), pz(z)) : ctx.lineTo(px(x), pz(z)); }
    ctx.stroke();
    // Flowers dotted over the lawn, kept off the trail.
    const petals = ['#ffffff', '#ffd1e8', '#fff176', '#ce93d8', '#ff8a80'];
    let seed = 7;
    const rand = () => (seed = (seed * 16807) % 2147483647) / 2147483647;
    for (let i = 0; i < 260; i++) {
        const x = (rand() - 0.5) * W, z = (rand() - 0.5) * D;
        if (Math.abs(((z + 5) % 2 + 2) % 2 - 1) > 0.62 && Math.abs(x) < 5.4) continue; // on a row of the trail
        ctx.fillStyle = petals[i % petals.length];
        ctx.beginPath(); ctx.arc(px(x), pz(z), s * 0.05, 0, Math.PI * 2); ctx.fill();
        ctx.fillStyle = '#f9a825';
        ctx.beginPath(); ctx.arc(px(x), pz(z), s * 0.02, 0, Math.PI * 2); ctx.fill();
    }
}

function buildTrail(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const W = 13.4, D = 10.6, STONE_Y = 0.08;
    const add = (mesh, mat) => { mesh.material = mat; mesh.parent = root; mesh.isPickable = false; mesh.receiveShadows = true; return mesh; };

    const slab = B.MeshBuilder.CreateBox('rt-slab', { width: W + 3.2, height: 0.25, depth: D + 0.6 }, scene);
    slab.position.set(1.6, -TILE_H - 0.125, 0);
    add(slab, mats.wood('rt-frame', '#a8743f', '#6f4520', 157, 0.35));
    const lawn = B.MeshBuilder.CreateGround('rt-lawn', { width: W, height: D }, scene);
    lawn.position.y = 0.0005;
    add(lawn, mats.canvas('rt-lawn', 1340, 1060, (ctx, w, h) => drawTrailLawn(ctx, w, h, W, D), { gloss: 0.08 }));

    const stoneMat = RAINBOW.colours.map(c => mats.plastic(c, { gloss: 0.5 }));
    const plain = mats.plastic('#f3efe6', { gloss: 0.4 });
    const pos = sq => { const [x, z] = RAINBOW.xz(sq); return new B.Vector3(x, STONE_Y, z); };
    const register = (cell, p, size) => {
        const pick = B.MeshBuilder.CreateBox(`tile-${cell}`, { width: size, height: TILE_H, depth: size }, scene);
        pick.position.set(p.x, -TILE_H / 2, p.z);
        pick.isVisible = false; pick.metadata = { cell }; pick.parent = root;
        cells.set(cell, { pos: p, pick });
    };

    for (let sq = 1; sq <= RAINBOW.stones; sq++) {
        const p = pos(sq), colour = RAINBOW.colourOf[sq];
        const stone = B.MeshBuilder.CreateCylinder(`rt-stone-${sq}`, { diameter: sq in RAINBOW.landmarks ? 0.74 : 0.62, height: STONE_Y, tessellation: 24 }, scene);
        stone.position.set(p.x, STONE_Y / 2, p.z);
        add(stone, colour < 0 ? plain : stoneMat[colour]);
        register(sq, p, 0.8);
    }

    // Start gate and the Rainbow's End.
    const s0 = pos(0), sEnd = pos(RAINBOW.finish);
    const mat = B.MeshBuilder.CreateCylinder('rt-start', { diameter: 0.9, height: STONE_Y, tessellation: 32 }, scene);
    mat.position.set(s0.x, STONE_Y / 2, s0.z); add(mat, mats.plastic('#ffffff', { gloss: 0.3 }));
    const post = mats.wood('rt-post', '#f5f0e6', '#d6cbb8', 41, 0.3);
    for (const dz of [-0.55, 0.55]) {
        const p = B.MeshBuilder.CreateBox('rt-gatepost', { width: 0.1, height: 0.8, depth: 0.1 }, scene);
        p.position.set(s0.x - 0.25, 0.4, s0.z + dz); add(p, post);
    }
    const bar = B.MeshBuilder.CreateBox('rt-gatebar', { width: 0.08, height: 0.08, depth: 1.2 }, scene);
    bar.position.set(s0.x - 0.25, 0.78, s0.z); add(bar, post);
    register(0, s0, 1);

    const gold = B.MeshBuilder.CreateCylinder('rt-end', { diameter: 1, height: STONE_Y, tessellation: 32 }, scene);
    gold.position.set(sEnd.x, STONE_Y / 2, sEnd.z); add(gold, mats.metal('#f2c037'));
    RAINBOW.colours.forEach((c, k) => {
        const arc = B.MeshBuilder.CreateTorus('rt-rainbow', { diameter: 1.7 - k * 0.12, thickness: 0.06, tessellation: 48 }, scene);
        arc.rotation.x = Math.PI / 2; arc.rotation.y = Math.PI / 2;
        arc.position.set(sEnd.x + 0.05, 0, sEnd.z);
        add(arc, mats.plastic(c, { gloss: 0.6, emissive: 0.15 }));
    });
    register(RAINBOW.finish, sEnd, 1.1);

    // Old Bridge: a little arched wooden bridge over the stream, beside the landmark stone.
    const plank = mats.wood('rt-bridge', '#9c6b3c', '#6a4322', 77, 0.3);
    const b = pos(10);
    for (let k = -2; k <= 2; k++) {
        const pl = B.MeshBuilder.CreateBox('rt-plank', { width: 0.14, height: 0.04, depth: 0.5 }, scene);
        pl.position.set(b.x + k * 0.15, 0.16 + 0.06 * Math.cos(k * 0.6), b.z - 0.7);
        pl.rotation.z = -k * 0.18; add(pl, plank);
    }
    for (const dz of [-0.47, -0.93]) {
        const rail = B.MeshBuilder.CreateBox('rt-rail', { width: 0.8, height: 0.04, depth: 0.04 }, scene);
        rail.position.set(b.x, 0.36, b.z + dz); add(rail, plank);
    }

    // Windmill, between the rows beside its stone.
    const m = pos(31);
    const tower = B.MeshBuilder.CreateCylinder('rt-mill', { diameterTop: 0.3, diameterBottom: 0.5, height: 1, tessellation: 16 }, scene);
    tower.position.set(m.x + 0.1, 0.5, m.z + 1); add(tower, mats.plastic('#f6efe0', { gloss: 0.2 }));
    const cap = B.MeshBuilder.CreateCylinder('rt-mill-cap', { diameterTop: 0, diameterBottom: 0.38, height: 0.3, tessellation: 16 }, scene);
    cap.position.set(m.x + 0.1, 1.15, m.z + 1); add(cap, mats.plastic('#c0392b', { gloss: 0.3 }));
    const sail = mats.plastic('#fffaf0', { gloss: 0.1 });
    for (let k = 0; k < 4; k++) {
        const blade = B.MeshBuilder.CreateBox('rt-sail', { width: 0.12, height: 0.6, depth: 0.02 }, scene);
        const a = k * Math.PI / 2 + Math.PI / 4;
        blade.position.set(m.x + 0.1 + Math.sin(a) * 0.3, 0.9 + Math.cos(a) * 0.3, m.z + 0.78);
        blade.rotation.z = -a; add(blade, sail);
    }

    // Treehouse: a round tree with a little red-roofed hut in its branches.
    const t = pos(55);
    const trunk = B.MeshBuilder.CreateCylinder('rt-trunk', { diameterTop: 0.14, diameterBottom: 0.24, height: 1, tessellation: 12 }, scene);
    trunk.position.set(t.x, 0.5, t.z + 1); add(trunk, mats.wood('rt-trunk', '#7a5230', '#4e321b', 93, 0.2));
    for (const [dx, dy, dz, d] of [[0, 1.25, 1, 0.8], [-0.3, 1.05, 1.1, 0.55], [0.3, 1.1, 0.9, 0.55]]) {
        const leaf = B.MeshBuilder.CreateSphere('rt-leaves', { diameter: d, segments: 12 }, scene);
        leaf.position.set(t.x + dx, dy, t.z + dz); add(leaf, mats.plastic('#2e8b3a', { gloss: 0.15 }));
    }
    const hut = B.MeshBuilder.CreateBox('rt-hut', { width: 0.34, height: 0.24, depth: 0.3 }, scene);
    hut.position.set(t.x, 0.8, t.z + 0.72); add(hut, plank);
    const roof = B.MeshBuilder.CreateCylinder('rt-roof', { diameter: 0.42, height: 0.36, tessellation: 3 }, scene);
    roof.rotation.z = Math.PI / 2; roof.rotation.y = Math.PI / 2;
    roof.position.set(t.x, 0.98, t.z + 0.72); add(roof, mats.plastic('#d84315', { gloss: 0.3 }));

    // Hollow Log: a mossy log lying across from square 4 to square 23.
    const [l0, l1] = [pos(4), pos(23)];
    const dir = l1.subtract(l0), len = dir.length();
    const log = B.MeshBuilder.CreateCylinder('rt-log', { diameter: 0.34, height: len - 0.7, tessellation: 18 }, scene);
    log.position.set((l0.x + l1.x) / 2 + 0.35, 0.17, (l0.z + l1.z) / 2);
    log.rotation.x = Math.PI / 2; log.rotation.y = Math.atan2(dir.x, dir.z);
    add(log, mats.wood('rt-log', '#8d6038', '#5a3a1e', 61, 0.2));
    const holeMat = mats.plastic('#2b1a0e', { gloss: 0 });
    for (const end of [-1, 1]) {
        const hole = B.MeshBuilder.CreateDisc('rt-log-hole', { radius: 0.13, tessellation: 18, sideOrientation: B.Mesh.DOUBLESIDE }, scene);
        const f = end * (len - 0.7) / 2 / len;
        hole.position.set(log.position.x + dir.x * f * 1.001, 0.17, log.position.z + dir.z * f * 1.001);
        hole.rotation.y = Math.atan2(dir.x, dir.z);
        add(hole, holeMat);
    }

    // Stepping Stones: grey pebbles across the pond from square 36 to 53.
    const [p0, p1] = [pos(36), pos(53)];
    const pebble = mats.plastic('#9e9e9e', { gloss: 0.3 });
    for (let k = 1; k <= 3; k++) {
        const u = k / 4;
        const pb = B.MeshBuilder.CreateCylinder('rt-pebble', { diameter: 0.34, height: 0.07, tessellation: 12 }, scene);
        pb.position.set(p0.x + (p1.x - p0.x) * u + (k % 2 ? 0.12 : -0.12), 0.035, p0.z + (p1.z - p0.z) * u);
        add(pb, pebble);
    }

    // The card pile and the card just drawn, on the frame to the right.
    register(RAINBOW.pile, new B.Vector3(W / 2 + 1.5, 0, -1.4), 1.3);
    register(RAINBOW.lastCard, new B.Vector3(W / 2 + 1.5, 0, 1.2), 1.3);

    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.72 }, markerLift: 0.012 };
}

// ── Knockabout: the Ludo cross with a card tray beside it ───────────

/** Board cells Knockabout uses for its cards (KnockaboutRules): the pile and the card in hand sit on a tray to the right. */
export const KNOCK = {
    pile: 14, hand: 29, drawer: 0, split: 44, counts: [1, 2, 3, 4, 5, 15, 16, 17, 18, 19, 20],
    // Island partners: the four hands, and what has been played, how the pile lies and where a pair was parted.
    hands: [[195, 196, 197, 198, 199], [204, 205, 206, 207, 208], [210, 211, 212, 213, 214], [220, 221, 222, 223, 224]],
    played: [9, 10, 11, 12, 13, 24, 25, 26, 27, 28, 200, 185, 219],
};

function buildKnockabout(B, scene, mats, state) {
    const board = buildFlat(B, scene, mats, state);
    const tray = B.MeshBuilder.CreateBox('knock-tray', { width: 2.6, height: 0.25, depth: 5.4 }, scene);
    tray.position.set(9.35, -TILE_H - 0.125, 0);
    tray.material = mats.plastic('#1f2a36', { gloss: 0.4 });
    tray.receiveShadows = true; tray.isPickable = false; tray.parent = board.root;
    for (const [cell, z] of [[KNOCK.pile, -1.25], [KNOCK.hand, 1.25]]) {
        const entry = board.cells.get(cell);
        entry.pick.position.set(9.35, -TILE_H / 2, z);
        entry.pick.scaling.set(1.8, 1, 2);
        entry.pos = new B.Vector3(9.35, 0, z);
    }
    // Each partner's five cards lie along the edge of their own corner.
    if (state.variant === 1) KNOCK.hands.forEach((hand, p) => hand.forEach((cell, k) => {
        const entry = board.cells.get(cell), seat = LUDO.seats(4)[p];
        const x = (seat === 0 || seat === 3 ? -4.55 : 4.55) + (k - 2) * 1.16, z = seat === 0 || seat === 1 ? 6.6 : -6.6;
        entry.pick.position.set(x, -TILE_H / 2, z);
        entry.pick.scaling.set(1.1, 1, 1.5);
        entry.pos = new B.Vector3(x, 0, z);
    }));
    return board;
}


// ── Royal Game of Ur: a box board inlaid with shell, lapis lazuli and red limestone ─

/**
 * The same geometry as UrRules: cell = file × 8 + lane (lane 0 X's side, 1 the shared middle
 * row, 2 O's side). Player 1 (X) sits on the near side. Files 4 and 5 of the side lanes are the
 * gap in the board, where a player's waiting (file 4) and finished (file 5) pieces sit.
 */
export const UR = (() => {
    const N = 8, cell = (f, lane) => f * N + lane, lane = p => p === 2 ? 2 : 0;
    const start = p => cell(4, lane(p)), off = p => cell(5, lane(p));
    const cellAt = (p, s) => s <= 0 ? start(p) : s <= 4 ? cell(4 - s, lane(p)) : s <= 12 ? cell(s - 5, 1) : s <= 14 ? cell(20 - s, lane(p)) : off(p);
    const stepOf = (p, i) => { for (let s = 0; s <= 15; s++) if (cellAt(p, s) === i) return s; return null; };
    const isSquare = i => i % N < 3 && i < N * N && (i % N === 1 || ![4, 5].includes(Math.floor(i / N)));
    const rosettes = new Set([cell(0, 0), cell(0, 2), cell(3, 1), cell(6, 0), cell(6, 2)]);
    const TILE = 1.04;
    const xz = i => ({ x: (Math.floor(i / N) - 3.5) * TILE, z: ((i % N) - 1) * TILE }); // X's side nearest the camera
    return { N, cell, start, off, cellAt, stepOf, isSquare, rosettes, xz, TILE, dice: 3 };
})();

/** The inlay on each square, after the boards found at Ur: rosettes, eyes, five dots and chequers. */
function urPattern(i) {
    if (UR.rosettes.has(i)) return 'rosette';
    const f = Math.floor(i / UR.N), lane = i % UR.N;
    if (lane !== 1) return { 1: 'eyes', 2: 'dots', 3: 'eyes', 7: 'dots' }[f] ?? 'dots';
    return { 0: 'chequer', 1: 'dots', 2: 'chequer', 4: 'studs', 5: 'dots', 6: 'chequer', 7: 'eyes' }[f] ?? 'chequer';
}

function drawUrSquare(ctx, w, pattern) {
    const shell = '#efe6d2', lapis = '#1f3f8f', red = '#a8382a', black = '#1b1611';
    ctx.fillStyle = shell; ctx.fillRect(0, 0, w, w);
    drawNoise(ctx, w, 'rgba(239,230,210,0)', 'rgba(120,100,70,0.5)', w, 900, 0.12);
    ctx.strokeStyle = black; ctx.lineWidth = w * 0.05; ctx.strokeRect(w * 0.025, w * 0.025, w * 0.95, w * 0.95);
    const c = w / 2;
    const dot = (x, y, r, outer, inner) => {
        ctx.fillStyle = outer; ctx.beginPath(); ctx.arc(x, y, r, 0, Math.PI * 2); ctx.fill();
        if (inner) { ctx.fillStyle = inner; ctx.beginPath(); ctx.arc(x, y, r * 0.45, 0, Math.PI * 2); ctx.fill(); }
    };
    switch (pattern) {
        case 'rosette': {
            ctx.fillStyle = lapis; ctx.beginPath(); ctx.arc(c, c, w * 0.4, 0, Math.PI * 2); ctx.fill();
            for (let k = 0; k < 8; k++) {
                const a = k * Math.PI / 4;
                ctx.save(); ctx.translate(c, c); ctx.rotate(a);
                ctx.fillStyle = shell; ctx.beginPath(); ctx.ellipse(0, -w * 0.2, w * 0.075, w * 0.17, 0, 0, Math.PI * 2); ctx.fill();
                ctx.fillStyle = red; ctx.beginPath(); ctx.ellipse(0, -w * 0.21, w * 0.03, w * 0.1, 0, 0, Math.PI * 2); ctx.fill();
                ctx.restore();
            }
            dot(c, c, w * 0.09, red, shell);
            break;
        }
        case 'eyes':
            for (const [x, y] of [[0.3, 0.3], [0.7, 0.3], [0.3, 0.7], [0.7, 0.7], [0.5, 0.5]]) dot(x * w, y * w, w * 0.1, black, shell);
            for (const [x, y] of [[0.3, 0.3], [0.7, 0.3], [0.3, 0.7], [0.7, 0.7], [0.5, 0.5]]) dot(x * w, y * w, w * 0.035, lapis);
            break;
        case 'dots':
            for (const [x, y] of [[0.25, 0.25], [0.75, 0.25], [0.5, 0.5], [0.25, 0.75], [0.75, 0.75]]) dot(x * w, y * w, w * 0.095, lapis, red);
            break;
        case 'studs':
            for (let r = 0; r < 3; r++) for (let k = 0; k < 4; k++) dot((0.2 + k * 0.2) * w, (0.28 + r * 0.22) * w, w * 0.06, red, shell);
            break;
        default: { // chequer of small squares with a dot in each
            const n = 4, q = (w * 0.86) / n, o = w * 0.07;
            for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) {
                ctx.fillStyle = (x + y) % 2 ? lapis : shell;
                ctx.fillRect(o + x * q, o + y * q, q, q);
                if ((x + y) % 2) dot(o + (x + 0.5) * q, o + (y + 0.5) * q, q * 0.22, shell);
            }
        }
    }
}

function buildUr(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const T = UR.TILE, H = 0.36;
    const bitumen = mats.wood('ur-bitumen', '#2b211a', '#0f0b08', 173, 0.35);
    // The two blocks and the bridge, each a box with a lapis band round its sides.
    const block = (name, f0, f1, lanes) => {
        const w = (f1 - f0 + 1) * T + 0.24, d = lanes * T + 0.24;
        const x = ((f0 + f1) / 2 - 3.5) * T;
        const box = B.MeshBuilder.CreateBox(name, { width: w, height: H, depth: d }, scene);
        box.position.set(x, -H / 2 - 0.035, 0);
        box.material = bitumen; box.receiveShadows = true; box.isPickable = false; box.parent = root;
        const band = B.MeshBuilder.CreateBox(`${name}-band`, { width: w + 0.02, height: 0.07, depth: d + 0.02 }, scene);
        band.position.set(x, -H * 0.55, 0);
        band.material = mats.plastic('#24479b', { gloss: 0.5 }); band.isPickable = false; band.parent = root;
    };
    block('ur-big', 0, 3, 3);
    block('ur-bridge', 4, 5, 1);
    block('ur-small', 6, 7, 3);

    for (let i = 0; i < UR.N * UR.N; i++) {
        if (!UR.isSquare(i)) continue;
        const { x, z } = UR.xz(i);
        const pattern = urPattern(i);
        const tile = B.MeshBuilder.CreateBox(`ur-sq-${i}`, { width: T * 0.96, height: 0.06, depth: T * 0.96 }, scene);
        tile.position.set(x, -0.03, z);
        tile.material = mats.canvas(`ur-${pattern}`, 256, 256, (ctx, w) => drawUrSquare(ctx, w, pattern), { gloss: 0.35 });
        tile.receiveShadows = true; tile.isPickable = false; tile.parent = root;
        const pick = B.MeshBuilder.CreateBox(`pick-${i}`, { width: T, height: 0.3, depth: T }, scene);
        pick.position.set(x, 0, z);
        pick.isVisible = false; pick.metadata = { cell: i }; pick.parent = root;
        cells.set(i, { pos: new B.Vector3(x, 0, z), pick });
    }

    // Where the board has no squares, a clay dish on the table holds each side's waiting and finished pieces.
    const clay = mats.plastic('#b5734a', { gloss: 0.15 });
    for (const p of [1, 2]) for (const i of [UR.start(p), UR.off(p)]) {
        const { x, z } = UR.xz(i);
        const tray = B.MeshBuilder.CreateCylinder(`ur-tray-${i}`, { diameterTop: T * 0.9, diameterBottom: T * 0.62, height: H + 0.035, tessellation: 32 }, scene);
        tray.position.set(x, -(H + 0.035) / 2, z * 1.06);
        tray.material = clay; tray.receiveShadows = true; tray.isPickable = false; tray.parent = root;
        const pick = B.MeshBuilder.CreateBox(`pick-${i}`, { width: T, height: 0.4, depth: T }, scene);
        pick.position.set(x, 0, z * 1.06);
        pick.isVisible = false; pick.metadata = { cell: i }; pick.parent = root;
        cells.set(i, { pos: new B.Vector3(x, 0, z * 1.06), pick });
    }

    // The dice are thrown on the table to the right of the board.
    const dx = 4 * T + 1.5, dz = -0.4;
    const pick = B.MeshBuilder.CreateBox(`pick-${UR.dice}`, { width: 2.4, height: 0.4, depth: 1.4 }, scene);
    pick.position.set(dx, 0, dz);
    pick.isVisible = false; pick.metadata = { cell: UR.dice }; pick.parent = root;
    cells.set(UR.dice, { pos: new B.Vector3(dx, -H - 0.035, dz), pick });

    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.86 }, markerLift: 0.012 };
}


// ── Senet: an ebony box board with ivory squares and painted houses ─

/**
 * The same geometry as SenetRules: cell = place along the board × 10 + row (0 far, 1 middle,
 * 2 near). Squares 1–10 run left to right along the far row, 11–20 back along the middle row and
 * 21–30 left to right along the near row. Column 3 holds each side's borne-off pieces.
 */
export const SENET = (() => {
    const N = 10, TILE = 1.0;
    const cellOf = s => { const row = Math.floor((s - 1) / 10), j = (s - 1) % 10; return (row % 2 === 0 ? j : 9 - j) * N + row; };
    const off = p => (p === 2 ? 8 : 9) * N + 3;
    const squareAt = i => {
        if (i === off(1) || i === off(2)) return 31;
        const along = Math.floor(i / N), row = i % N;
        return row > 2 ? 0 : row * 10 + (row % 2 === 0 ? along : 9 - along) + 1;
    };
    const xz = i => ({ x: (Math.floor(i / N) - 4.5) * TILE, z: (1 - (i % N)) * TILE });
    return { N, TILE, cellOf, off, squareAt, xz, sticks: 4 };
})();

/** An ivory square, with the house's sign painted on squares 15 and 26–30. */
function drawSenetSquare(ctx, w, square) {
    ctx.fillStyle = '#efe2c4'; ctx.fillRect(0, 0, w, w);
    drawNoise(ctx, w, 'rgba(239,226,196,0)', 'rgba(140,110,70,0.5)', square * 7 + 3, 700, 0.12);
    ctx.strokeStyle = '#3a2614'; ctx.lineWidth = w * 0.04; ctx.strokeRect(w * 0.02, w * 0.02, w * 0.96, w * 0.96);
    const ink = '#1d3f7a', red = '#a8382a', c = w / 2;
    ctx.lineCap = 'round'; ctx.lineJoin = 'round';
    const strokes = n => {
        ctx.strokeStyle = ink; ctx.lineWidth = w * 0.08;
        for (let k = 0; k < n; k++) { const x = c + (k - (n - 1) / 2) * w * 0.2; ctx.beginPath(); ctx.moveTo(x, w * 0.25); ctx.lineTo(x, w * 0.75); ctx.stroke(); }
    };
    switch (square) {
        case 15: // ankh: life, the House of Rebirth
            ctx.strokeStyle = red; ctx.lineWidth = w * 0.07;
            ctx.beginPath(); ctx.ellipse(c, w * 0.3, w * 0.1, w * 0.13, 0, 0, Math.PI * 2); ctx.stroke();
            ctx.beginPath(); ctx.moveTo(c, w * 0.43); ctx.lineTo(c, w * 0.82); ctx.moveTo(c - w * 0.2, w * 0.5); ctx.lineTo(c + w * 0.2, w * 0.5); ctx.stroke();
            break;
        case 26: // nefer, "beautiful": a heart with a windpipe and cross-bars
            ctx.fillStyle = red; ctx.beginPath(); ctx.ellipse(c, w * 0.66, w * 0.16, w * 0.17, 0, 0, Math.PI * 2); ctx.fill();
            ctx.strokeStyle = ink; ctx.lineWidth = w * 0.06;
            ctx.beginPath(); ctx.moveTo(c, w * 0.52); ctx.lineTo(c, w * 0.16);
            ctx.moveTo(c - w * 0.12, w * 0.28); ctx.lineTo(c + w * 0.12, w * 0.28); ctx.moveTo(c - w * 0.1, w * 0.38); ctx.lineTo(c + w * 0.1, w * 0.38); ctx.stroke();
            break;
        case 27: // water: three zigzags
            ctx.strokeStyle = ink; ctx.lineWidth = w * 0.05;
            for (let k = 0; k < 3; k++) {
                const y = w * (0.32 + k * 0.18);
                ctx.beginPath();
                for (let x = 0; x <= 6; x++) ctx.lineTo(w * (0.15 + x * 0.117), y + (x % 2 ? -1 : 1) * w * 0.05);
                ctx.stroke();
            }
            break;
        case 28: strokes(3); break;
        case 29: strokes(2); break;
        case 30: strokes(1); break;
    }
}

function buildSenet(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const T = SENET.TILE, H = 0.42;
    const ebony = mats.wood('senet-ebony', '#2a1a10', '#0e0804', 191, 0.4);
    const box = B.MeshBuilder.CreateBox('senet-box', { width: 10 * T + 0.5, height: H, depth: 3 * T + 0.5 }, scene);
    box.position.set(0, -H / 2 - 0.035, 0);
    box.material = ebony; box.receiveShadows = true; box.isPickable = false; box.parent = root;
    // The drawer that held the pieces and sticks, at the right-hand end.
    const drawer = B.MeshBuilder.CreateBox('senet-drawer', { width: 0.06, height: H * 0.55, depth: 1.6 }, scene);
    drawer.position.set(5 * T + 0.27, -H / 2 - 0.035, 0);
    drawer.material = mats.wood('senet-drawer', '#6b4423', '#3a2412', 193, 0.3); drawer.isPickable = false; drawer.parent = root;
    const knob = B.MeshBuilder.CreateSphere('senet-knob', { diameter: 0.12, segments: 10 }, scene);
    knob.position.set(5 * T + 0.32, -H / 2 - 0.035, 0);
    knob.material = mats.plastic('#c9a227', { gloss: 0.8 }); knob.isPickable = false; knob.parent = root;

    for (let s = 1; s <= 30; s++) {
        const i = SENET.cellOf(s);
        const { x, z } = SENET.xz(i);
        const house = [15, 26, 27, 28, 29, 30].includes(s);
        const tile = B.MeshBuilder.CreateBox(`senet-sq-${s}`, { width: T * 0.95, height: 0.06, depth: T * 0.95 }, scene);
        tile.position.set(x, -0.03, z);
        tile.material = mats.canvas(house ? `senet-${s}` : 'senet-plain', 256, 256, (ctx, w) => drawSenetSquare(ctx, w, house ? s : 0), { gloss: 0.3 });
        tile.receiveShadows = true; tile.isPickable = false; tile.parent = root;
        const pick = B.MeshBuilder.CreateBox(`pick-${i}`, { width: T, height: 0.3, depth: T }, scene);
        pick.position.set(x, 0, z);
        pick.isVisible = false; pick.metadata = { cell: i }; pick.parent = root;
        cells.set(i, { pos: new B.Vector3(x, 0, z), pick });
    }

    // Borne-off pieces wait on the table past the end of the board: X's on the near side, O's on the far.
    const tableY = -H - 0.035;
    for (const [p, z] of [[1, -1.1], [2, 1.1]]) {
        const i = SENET.off(p);
        const pick = B.MeshBuilder.CreateBox(`pick-${i}`, { width: 1.4, height: 0.4, depth: 1.4 }, scene);
        pick.position.set(5 * T + 1.3, tableY, z);
        pick.isVisible = false; pick.metadata = { cell: i }; pick.parent = root;
        cells.set(i, { pos: new B.Vector3(5 * T + 1.3, tableY, z), pick });
    }
    // The sticks are thrown on the table before the left-hand end.
    const sx = -5 * T - 1.6;
    const pick = B.MeshBuilder.CreateBox(`pick-${SENET.sticks}`, { width: 2, height: 0.4, depth: 2.4 }, scene);
    pick.position.set(sx, tableY, 0);
    pick.isVisible = false; pick.metadata = { cell: SENET.sticks }; pick.parent = root;
    cells.set(SENET.sticks, { pos: new B.Vector3(sx, tableY, 0), pick });

    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.86 }, markerLift: 0.012 };
}


// ── Game of Goose: a painted spiral of 63 squares ────────────────────

/**
 * The same geometry as GooseRules: squares 0 (start) to 63 spiral inwards round an 8×8 board from
 * the bottom-left corner, in a 9-wide grid (cell = row × 9 + column); the 9th row keeps the turn.
 */
export const GOOSE = (() => {
    const N = 9, spiral = [];
    let top = 0, bottom = 7, left = 0, right = 7;
    while (top <= bottom && left <= right) {
        for (let c = left; c <= right; c++) spiral.push(bottom * N + c);
        bottom--;
        for (let r = bottom; r >= top; r--) spiral.push(r * N + right);
        right--;
        if (top <= bottom) { for (let c = right; c >= left; c--) spiral.push(top * N + c); top++; }
        if (left <= right) { for (let r = top; r <= bottom; r++) spiral.push(r * N + left); left++; }
    }
    const geese = new Set([5, 9, 14, 18, 23, 27, 32, 36, 41, 45, 50, 54, 59]);
    const jumps = { 6: [12, 'bridge'], 42: [30, 'maze'], 58: [0, 'death'] };
    /** The squares a throw passes through, stage by stage, as GooseRules.Journey does. */
    const journey = (start, d1, d2) => {
        const total = d1 + d2;
        if (start === 0 && total === 9) return [{ to: Math.max(d1, d2) === 6 ? 26 : 53, jump: true }];
        const stages = [];
        let at = start, dir = 1;
        for (let guard = 0; guard < 20; guard++) {
            const walk = [];
            for (let k = 0; k < total; k++) { if (at === 63) dir = -1; at += dir; walk.push(at); }
            stages.push({ walk, to: at });
            if (geese.has(at)) continue;
            if (jumps[at]) { stages.push({ to: jumps[at][0], jump: jumps[at][1] }); at = jumps[at][0]; }
            break;
        }
        return stages;
    };
    const cellOf = s => spiral[Math.max(0, Math.min(63, s))];
    const squareAt = i => spiral.indexOf(i);
    const xz = i => ({ x: (i % N) - 3.5, z: 3.5 - Math.floor(i / N) });
    return { N, spiral, geese, journey, cellOf, squareAt, xz, dice: 72 };
})();

function drawGoose(ctx, x, y, s, gold = false) {
    ctx.save(); ctx.translate(x, y); ctx.scale(s, s);
    ctx.fillStyle = gold ? '#f2c230' : '#ffffff'; ctx.strokeStyle = '#3b3b3b'; ctx.lineWidth = 0.05;
    ctx.beginPath(); ctx.ellipse(0, 0.18, 0.42, 0.24, -0.15, 0, Math.PI * 2); ctx.fill(); ctx.stroke();      // body
    ctx.beginPath(); ctx.moveTo(0.22, 0.05); ctx.quadraticCurveTo(0.42, -0.2, 0.3, -0.42);
    ctx.lineTo(0.18, -0.38); ctx.quadraticCurveTo(0.26, -0.18, 0.1, 0.02); ctx.closePath(); ctx.fill(); ctx.stroke(); // neck
    ctx.beginPath(); ctx.arc(0.27, -0.45, 0.1, 0, Math.PI * 2); ctx.fill(); ctx.stroke();                     // head
    ctx.fillStyle = '#f08a24'; ctx.beginPath(); ctx.moveTo(0.35, -0.48); ctx.lineTo(0.52, -0.42); ctx.lineTo(0.35, -0.4); ctx.fill(); // beak
    ctx.fillStyle = '#222'; ctx.beginPath(); ctx.arc(0.29, -0.48, 0.022, 0, Math.PI * 2); ctx.fill();
    ctx.strokeStyle = 'rgba(0,0,0,0.35)'; ctx.beginPath(); ctx.moveTo(-0.25, 0.12); ctx.quadraticCurveTo(0, 0.05, 0.15, 0.2); ctx.stroke(); // wing
    ctx.restore();
}

function drawGoosePicture(ctx, square, cx, cy, c) {
    const s = c * 0.36;
    ctx.save(); ctx.translate(cx, cy + c * 0.08);
    ctx.lineWidth = c * 0.035; ctx.lineCap = 'round'; ctx.lineJoin = 'round';
    switch (square) {
        case 6: // bridge
            ctx.strokeStyle = '#7a5a3a'; ctx.beginPath(); ctx.arc(0, s * 0.4, s * 0.8, Math.PI * 1.1, Math.PI * 1.9); ctx.stroke();
            ctx.strokeStyle = '#3d7fbf'; ctx.beginPath(); ctx.moveTo(-s, s * 0.55); ctx.quadraticCurveTo(-s / 2, s * 0.4, 0, s * 0.55); ctx.quadraticCurveTo(s / 2, s * 0.7, s, s * 0.55); ctx.stroke();
            break;
        case 19: // inn: a house with a sign
            ctx.fillStyle = '#c0583a'; ctx.beginPath(); ctx.moveTo(-s * 0.7, -s * 0.05); ctx.lineTo(0, -s * 0.7); ctx.lineTo(s * 0.7, -s * 0.05); ctx.fill();
            ctx.fillStyle = '#f3e1b8'; ctx.fillRect(-s * 0.55, -s * 0.05, s * 1.1, s * 0.7);
            ctx.fillStyle = '#6b4423'; ctx.fillRect(-s * 0.15, s * 0.25, s * 0.3, s * 0.4);
            break;
        case 31: // well
            ctx.fillStyle = '#9aa0a6'; ctx.fillRect(-s * 0.5, s * 0.05, s, s * 0.55);
            ctx.strokeStyle = '#6b4423'; ctx.beginPath(); ctx.moveTo(-s * 0.45, s * 0.05); ctx.lineTo(-s * 0.45, -s * 0.55); ctx.moveTo(s * 0.45, s * 0.05); ctx.lineTo(s * 0.45, -s * 0.55); ctx.stroke();
            ctx.fillStyle = '#a0522d'; ctx.beginPath(); ctx.moveTo(-s * 0.65, -s * 0.5); ctx.lineTo(0, -s * 0.85); ctx.lineTo(s * 0.65, -s * 0.5); ctx.fill();
            break;
        case 42: // maze
            ctx.strokeStyle = '#2f6b3a';
            for (let k = 1; k <= 3; k++) ctx.strokeRect(-s * k / 3, -s * k / 3, s * 2 * k / 3, s * 2 * k / 3);
            break;
        case 52: // prison bars
            ctx.fillStyle = '#7d7f86'; ctx.fillRect(-s * 0.7, -s * 0.6, s * 1.4, s * 1.2);
            ctx.strokeStyle = '#2b2d33';
            for (let k = -2; k <= 2; k++) { ctx.beginPath(); ctx.moveTo(k * s * 0.28, -s * 0.6); ctx.lineTo(k * s * 0.28, s * 0.6); ctx.stroke(); }
            break;
        case 58: // death: a skull
            ctx.fillStyle = '#f5f1e6'; ctx.strokeStyle = '#333';
            ctx.beginPath(); ctx.arc(0, -s * 0.1, s * 0.55, 0, Math.PI * 2); ctx.fill(); ctx.stroke();
            ctx.fillRect(-s * 0.3, s * 0.3, s * 0.6, s * 0.3);
            ctx.fillStyle = '#333';
            for (const x of [-0.22, 0.22]) { ctx.beginPath(); ctx.arc(x * s, -s * 0.12, s * 0.14, 0, Math.PI * 2); ctx.fill(); }
            break;
        case 63: drawGoose(ctx, -s * 0.15, 0, s * 1.6, true); break;
        default: if (GOOSE.geese.has(square)) drawGoose(ctx, -s * 0.1, 0, s * 1.3);
    }
    ctx.restore();
}

function drawGooseBoard(ctx, w) {
    const c = w / 8;
    ctx.fillStyle = '#e9dcb8'; ctx.fillRect(0, 0, w, w);
    const fills = ['#cfe3a8', '#f3e3b0', '#b9d8e8', '#f2c9a8'];
    GOOSE.spiral.forEach((cell, sq) => {
        const row = Math.floor(cell / GOOSE.N), col = cell % GOOSE.N, x = col * c, y = row * c;
        const special = [0, 6, 19, 31, 42, 52, 58, 63].includes(sq);
        ctx.fillStyle = sq === 63 ? '#f7e08a' : sq === 0 ? '#9be39b' : special ? '#f6efe0' : fills[sq % fills.length];
        ctx.fillRect(x + 2, y + 2, c - 4, c - 4);
        ctx.strokeStyle = 'rgba(90, 60, 30, 0.55)'; ctx.lineWidth = 3; ctx.strokeRect(x + 3, y + 3, c - 6, c - 6);
        drawGoosePicture(ctx, sq, x + c / 2, y + c / 2, c);
        ctx.fillStyle = 'rgba(60, 35, 20, 0.9)';
        ctx.font = `800 ${Math.round(c * (sq === 0 ? 0.2 : 0.24))}px Georgia, serif`;
        ctx.textAlign = 'left'; ctx.textBaseline = 'top';
        ctx.fillText(sq === 0 ? 'START' : String(sq), x + c * 0.08, y + c * 0.06);
    });
}

function buildGoose(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const margin = 0.45;
    const slab = B.MeshBuilder.CreateBox('goose-slab', { width: 8 + margin * 2, height: 0.25, depth: 8 + margin * 2 }, scene);
    slab.position.set(0, -TILE_H - 0.125, 0);
    slab.material = mats.wood('goose-frame', '#7a4b26', '#4a2a12', 231, 0.4);
    slab.receiveShadows = true; slab.isPickable = false; slab.parent = root;
    const surface = B.MeshBuilder.CreateGround('goose-surface', { width: 8, height: 8 }, scene);
    surface.position.y = 0.0005;
    surface.material = mats.canvas('goose-board', 1280, 1280, (ctx, w) => drawGooseBoard(ctx, w), { gloss: 0.2 });
    surface.receiveShadows = true; surface.isPickable = false; surface.parent = root;

    for (const cell of GOOSE.spiral) {
        const { x, z } = GOOSE.xz(cell);
        const pick = B.MeshBuilder.CreateBox(`tile-${cell}`, { width: 1, height: TILE_H, depth: 1 }, scene);
        pick.position.set(x, -TILE_H / 2, z);
        pick.isVisible = false; pick.metadata = { cell }; pick.parent = root;
        cells.set(cell, { pos: new B.Vector3(x, 0, z), pick });
    }
    // The dice land on the table to the right of the board.
    const dx = 5.6, dz = -2.5, dy = -TILE_H - 0.25;
    const pick = B.MeshBuilder.CreateBox(`tile-${GOOSE.dice}`, { width: 2, height: 0.4, depth: 1.4 }, scene);
    pick.position.set(dx, dy, dz);
    pick.isVisible = false; pick.metadata = { cell: GOOSE.dice }; pick.parent = root;
    cells.set(GOOSE.dice, { pos: new B.Vector3(dx, dy, dz), pick });
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.72 }, markerLift: 0.012 };
}

// ── Fox and Geese: the 33-point cross, cut into a board of pale ash ──

/** The same geometry as FoxAndGeeseRules: a 7×7 grid without its 2×2 corners; diagonals through points with row + column even. */
export const FOX = (() => {
    const isPoint = (r, c) => r >= 0 && r < 7 && c >= 0 && c < 7 && ((r >= 2 && r <= 4) || (c >= 2 && c <= 4));
    const points = [];
    for (let r = 0; r < 7; r++) for (let c = 0; c < 7; c++) if (isPoint(r, c)) points.push(r * 7 + c);
    const lines = [];
    for (const p of points) {
        const r = Math.floor(p / 7), c = p % 7;
        const dirs = [[0, 1], [1, 0]];
        if ((r + c) % 2 === 0) dirs.push([1, 1], [1, -1]);
        for (const [dr, dc] of dirs) if (isPoint(r + dr, c + dc)) lines.push([p, (r + dr) * 7 + c + dc]);
    }
    return { points, lines, xz: p => [(p % 7) - 3, 3 - Math.floor(p / 7)] };
})();

function buildFoxBoard(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const W = 7.8, res = 110;

    // The board is itself a cross, with rounded ends to each arm.
    const wood = mats.wood('fox-frame', '#6e4a2c', '#3c2614', 301, 0.4);
    for (const [w, d] of [[3 + 0.8, W], [W, 3 + 0.8]]) {
        const arm = B.MeshBuilder.CreateBox('fox-slab', { width: w, height: 0.3, depth: d }, scene);
        arm.position.y = -0.15;
        arm.material = wood; arm.receiveShadows = true; arm.isPickable = false; arm.parent = root;
    }
    const top = B.MeshBuilder.CreateGround('fox-top', { width: W, height: W }, scene);
    top.position.y = 0.001;
    const tex = mats.canvas('fox-top', W * res, W * res, (ctx, w) => {
        const at = v => (v + W / 2) * res;
        ctx.clearRect(0, 0, w, w);
        ctx.save();
        ctx.beginPath(); ctx.rect(at(-1.9), 0, 3.8 * res, w); ctx.rect(0, at(-1.9), w, 3.8 * res); ctx.clip();
        drawWoodGrain(ctx, w, '#d9bf93', '#a8875a', 307, 140);
        ctx.restore();
        ctx.strokeStyle = 'rgba(60, 35, 15, 0.9)'; ctx.lineWidth = res * 0.06; ctx.lineCap = 'round';
        for (const [a, b] of FOX.lines) {
            const [ax, az] = FOX.xz(a), [bx, bz] = FOX.xz(b);
            ctx.beginPath(); ctx.moveTo(at(ax), at(-az)); ctx.lineTo(at(bx), at(-bz)); ctx.stroke();
        }
        for (const p of FOX.points) {
            const [x, z] = FOX.xz(p);
            ctx.fillStyle = '#4a2c14';
            ctx.beginPath(); ctx.arc(at(x), at(-z), res * 0.13, 0, Math.PI * 2); ctx.fill();
            ctx.fillStyle = '#c9a06a';
            ctx.beginPath(); ctx.arc(at(x), at(-z), res * 0.07, 0, Math.PI * 2); ctx.fill();
        }
    }, { gloss: 0.35, alpha: true });
    top.material = tex;
    top.receiveShadows = true; top.isPickable = false; top.parent = root;

    for (const p of FOX.points) {
        const [x, z] = FOX.xz(p);
        const pos = new B.Vector3(x, 0, z);
        const pick = B.MeshBuilder.CreateBox(`pick-${p}`, { width: 0.9, height: 0.1, depth: 0.9 }, scene);
        pick.position.copyFrom(pos);
        pick.isVisible = false; pick.metadata = { cell: p }; pick.parent = root;
        cells.set(p, { pos, pick });
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.8 }, markerLift: 0.012 };
}

// ── Bagh Chal: an engraved brass board on a carved wooden stand ──────

/**
 * The alquerque pattern, as AlquerqueGrid: n×n points joined along rows and columns, and diagonally
 * through points whose row + column (counted from the board's own first row) is even.
 */
export function alquerque(size, stride, firstRow, columns = size) {
    const points = [], lines = [];
    for (let r = 0; r < size; r++) for (let c = 0; c < columns; c++) points.push((r + firstRow) * stride + c);
    const at = (r, c) => (r + firstRow) * stride + c;
    for (let r = 0; r < size; r++) for (let c = 0; c < columns; c++) {
        const dirs = [[0, 1], [1, 0]];
        if ((r + c) % 2 === 0) dirs.push([1, 1], [1, -1]);
        for (const [dr, dc] of dirs) {
            const rr = r + dr, cc = c + dc;
            if (rr < size && cc >= 0 && cc < columns) lines.push([at(r, c), at(rr, cc)]);
        }
    }
    return { points, lines };
}

/** Bagh Chal's 5×5 board in a 6-wide grid whose top row keeps count; same as BaghChalRules. */
export const BAGH = { ...alquerque(5, 6, 1), xz: p => [(p % 6) - 2, 3 - Math.floor(p / 6)], placed: 0, taken: 1, goats: 20 };

function buildBaghChal(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const W = 5.6, res = 150;
    const stand = B.MeshBuilder.CreateBox('bagh-stand', { width: W + 0.5, height: 0.36, depth: W + 0.5 }, scene);
    stand.position.y = -0.2;
    stand.material = mats.wood('bagh-stand', '#5b2e17', '#2c1409', 401, 0.45);
    stand.receiveShadows = true; stand.isPickable = false; stand.parent = root;

    const top = B.MeshBuilder.CreateGround('bagh-top', { width: W, height: W }, scene);
    top.position.y = 0.001;
    top.material = mats.canvas('bagh-top', W * res, W * res, (ctx, w) => {
        const g = ctx.createRadialGradient(w * 0.4, w * 0.35, w * 0.05, w / 2, w / 2, w * 0.75);
        g.addColorStop(0, '#f1d27a'); g.addColorStop(0.6, '#c99a3c'); g.addColorStop(1, '#8a6420');
        ctx.fillStyle = g; ctx.fillRect(0, 0, w, w);
        // Hammered brass: faint dimples.
        for (let i = 0; i < 900; i++) {
            const x = (Math.sin(i * 12.9898) * 43758.5453 % 1 + 1) % 1 * w, y = (Math.sin(i * 78.233) * 12345.6789 % 1 + 1) % 1 * w;
            ctx.fillStyle = i % 2 ? 'rgba(255,240,190,0.08)' : 'rgba(90,60,10,0.07)';
            ctx.beginPath(); ctx.arc(x, y, 6 + (i % 7), 0, Math.PI * 2); ctx.fill();
        }
        const at = v => (v + W / 2) * res;
        // A border of engraved petals.
        ctx.strokeStyle = 'rgba(70, 40, 5, 0.75)'; ctx.lineWidth = res * 0.03;
        ctx.strokeRect(at(-2.6), at(-2.6), 5.2 * res, 5.2 * res);
        for (let k = 0; k < 40; k++) {
            const t = (k + 0.5) / 10, side = Math.floor(k / 10), u = -2.5 + (t % 1) * 5;
            const [x, y] = [[u, -2.48], [2.48, u], [-u, 2.48], [-2.48, -u]][side];
            ctx.beginPath(); ctx.ellipse(at(x), at(y), res * 0.07, res * 0.03, side % 2 ? Math.PI / 2 : 0, 0, Math.PI * 2); ctx.stroke();
        }
        ctx.strokeStyle = 'rgba(55, 30, 5, 0.95)'; ctx.lineWidth = res * 0.06; ctx.lineCap = 'round';
        for (const [a, b] of BAGH.lines) {
            const [ax, az] = BAGH.xz(a), [bx, bz] = BAGH.xz(b);
            ctx.beginPath(); ctx.moveTo(at(ax), at(-az)); ctx.lineTo(at(bx), at(-bz)); ctx.stroke();
        }
        for (const p of BAGH.points) {
            const [x, z] = BAGH.xz(p);
            ctx.fillStyle = '#5a3608'; ctx.beginPath(); ctx.arc(at(x), at(-z), res * 0.12, 0, Math.PI * 2); ctx.fill();
            ctx.fillStyle = '#e8c35e'; ctx.beginPath(); ctx.arc(at(x), at(-z), res * 0.06, 0, Math.PI * 2); ctx.fill();
        }
    }, { gloss: 0.7 });
    top.receiveShadows = true; top.isPickable = false; top.parent = root;

    for (const p of BAGH.points) {
        const [x, z] = BAGH.xz(p);
        const pos = new B.Vector3(x, 0, z);
        const pick = B.MeshBuilder.CreateBox(`pick-${p}`, { width: 0.9, height: 0.1, depth: 0.9 }, scene);
        pick.position.copyFrom(pos);
        pick.isVisible = false; pick.metadata = { cell: p }; pick.parent = root;
        cells.set(p, { pos, pick });
    }
    // Goats waiting to be placed stand on the table to the left; taken goats to the right.
    const hand = { goats: new B.Vector3(-W / 2 - 1.1, -0.38, 0), taken: new B.Vector3(W / 2 + 1.1, -0.38, 0) };
    for (const at of [hand.goats, hand.taken]) {
        const extent = B.MeshBuilder.CreateBox('hand-extent', { width: 1.6, height: 0.3, depth: 5 }, scene);
        extent.position.copyFrom(at);
        extent.isVisible = false; extent.isPickable = false; extent.parent = root;
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.8 }, markerLift: 0.012, hand };
}

// ── Aadu Puli Aattam: the triangle board, cut into a granite slab ────

/**
 * Same layout as AaduPuliRules (a 6×6 grid; the top row keeps count): the apex is cell 8, rows 2–4
 * hold six points each (the fan lines at columns 1–4, the rectangle's sides at 0 and 5), row 5 the
 * base's four. World positions follow the printed board: the fan lines spread out from the apex.
 */
export const AADU = (() => {
    const at = (r, c) => r * 6 + c, apex = 8;
    const lines = [
        ...[1, 2, 3, 4].map(k => [apex, at(2, k), at(3, k), at(4, k), at(5, k)]),
        ...[2, 3, 4].map(r => [0, 1, 2, 3, 4, 5].map(c => at(r, c))),
        [1, 2, 3, 4].map(c => at(5, c)),
        [at(2, 0), at(3, 0), at(4, 0)], [at(2, 5), at(3, 5), at(4, 5)],
    ];
    const points = [...new Set(lines.flat())];
    const rowZ = { 1: 3.3, 2: 1.4, 3: 0.2, 4: -1.0, 5: -2.8 };
    const slope = { 1: -0.62, 2: -0.2, 3: 0.2, 4: 0.62 };
    const xz = p => {
        const r = Math.floor(p / 6), c = p % 6;
        if (p === apex) return [0, rowZ[1]];
        const z = rowZ[r];
        if (c === 0 || c === 5) return [c === 0 ? -3.7 : 3.7, z];
        return [slope[c] * (rowZ[1] - z), z];
    };
    return { lines, points, xz, apex, goats: 15 };
})();

function buildAaduPuli(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const W = 9.2, D = 7.6, res = 120;
    const slab = B.MeshBuilder.CreateBox('aadu-slab', { width: W + 0.3, height: 0.4, depth: D + 0.3 }, scene);
    slab.position.set(0, -0.2, 0.25);
    slab.material = mats.canvas('aadu-granite-side', 256, 256, (ctx, w) => drawNoise(ctx, w, '#7d7670', '#3e3a36', 71, 6000, 0.5), { gloss: 0.3 });
    slab.receiveShadows = true; slab.isPickable = false; slab.parent = root;
    const top = B.MeshBuilder.CreateGround('aadu-top', { width: W, height: D }, scene);
    top.position.set(0, 0.001, 0.25);
    top.material = mats.canvas('aadu-top', W * res, D * res, (ctx, w, h) => {
        drawNoise(ctx, Math.max(w, h), '#9a928a', '#5c5650', 73, 26000, 0.45);
        const px = x => (x + W / 2) * res, pz = z => (D / 2 - (z - 0.25)) * res;
        // Carved grooves: a dark cut with a pale worn lip.
        for (const [width, colour] of [[res * 0.11, 'rgba(225, 218, 205, 0.55)'], [res * 0.07, 'rgba(40, 34, 30, 0.95)']]) {
            ctx.strokeStyle = colour; ctx.lineWidth = width; ctx.lineCap = 'round'; ctx.lineJoin = 'round';
            for (const line of AADU.lines) {
                ctx.beginPath();
                line.forEach((p, k) => { const [x, z] = AADU.xz(p); k ? ctx.lineTo(px(x), pz(z)) : ctx.moveTo(px(x), pz(z)); });
                ctx.stroke();
            }
        }
        for (const p of AADU.points) {
            const [x, z] = AADU.xz(p);
            ctx.fillStyle = 'rgba(30, 26, 22, 0.95)'; ctx.beginPath(); ctx.arc(px(x), pz(z), res * 0.15, 0, Math.PI * 2); ctx.fill();
            ctx.fillStyle = 'rgba(225, 218, 205, 0.5)'; ctx.beginPath(); ctx.arc(px(x) - 2, pz(z) - 2, res * 0.07, 0, Math.PI * 2); ctx.fill();
        }
    }, { gloss: 0.25 });
    top.receiveShadows = true; top.isPickable = false; top.parent = root;

    for (const p of AADU.points) {
        const [x, z] = AADU.xz(p);
        const pos = new B.Vector3(x, 0, z);
        const pick = B.MeshBuilder.CreateBox(`pick-${p}`, { width: 0.9, height: 0.1, depth: 0.9 }, scene);
        pick.position.copyFrom(pos);
        pick.isVisible = false; pick.metadata = { cell: p }; pick.parent = root;
        cells.set(p, { pos, pick });
    }
    const hand = { goats: new B.Vector3(-W / 2 - 1.1, -0.42, 0.25), taken: new B.Vector3(W / 2 + 1.1, -0.42, 0.25) };
    for (const at of [hand.goats, hand.taken]) {
        const extent = B.MeshBuilder.CreateBox('hand-extent', { width: 1.6, height: 0.3, depth: 4 }, scene);
        extent.position.copyFrom(at);
        extent.isVisible = false; extent.isPickable = false; extent.parent = root;
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.82 }, markerLift: 0.012, hand };
}

// ── Hare and Hounds: the 11-point board, inked on an oak panel ───────

/** Same layout as HareAndHoundsRules: a 5×5 grid with the board in its bottom three rows (a–e, ranks 1–3). */
export const HARE = (() => {
    const at = (r, c) => (r + 2) * 5 + c;
    const lines = [
        [at(0, 1), at(0, 2), at(0, 3)], [0, 1, 2, 3, 4].map(c => at(1, c)), [at(2, 1), at(2, 2), at(2, 3)],
        ...[1, 2, 3].map(c => [at(0, c), at(1, c), at(2, c)]),
        [at(1, 0), at(0, 1)], [at(1, 0), at(2, 1)], [at(0, 1), at(1, 2), at(2, 3)], [at(2, 1), at(1, 2), at(0, 3)],
        [at(0, 3), at(1, 4)], [at(2, 3), at(1, 4)],
    ];
    const points = [...new Set(lines.flat())];
    return { lines, points, xz: p => [((p % 5) - 2) * 1.8, (3 - Math.floor(p / 5)) * 1.8] };
})();

function buildHareAndHounds(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const W = 9.2, D = 5.4, res = 110;
    const frame = B.MeshBuilder.CreateBox('hare-frame', { width: W + 0.5, height: 0.32, depth: D + 0.5 }, scene);
    frame.position.y = -0.16;
    frame.material = mats.wood('hare-frame', '#5a3a1e', '#2e1c0c', 401, 0.4);
    frame.receiveShadows = true; frame.isPickable = false; frame.parent = root;
    const top = B.MeshBuilder.CreateGround('hare-top', { width: W, height: D }, scene);
    top.position.y = 0.001;
    top.material = mats.canvas('hare-top', W * res, D * res, (ctx, w, h) => {
        drawWoodGrain(ctx, Math.max(w, h), '#c9a46c', '#946c3c', 409, 120);
        const px = x => (x + W / 2) * res, pz = z => (D / 2 - z) * res;
        ctx.strokeStyle = 'rgba(40, 22, 10, 0.9)'; ctx.lineWidth = res * 0.06; ctx.lineCap = 'round'; ctx.lineJoin = 'round';
        for (const line of HARE.lines) {
            ctx.beginPath();
            line.forEach((p, k) => { const [x, z] = HARE.xz(p); k ? ctx.lineTo(px(x), pz(z)) : ctx.moveTo(px(x), pz(z)); });
            ctx.stroke();
        }
        for (const p of HARE.points) {
            const [x, z] = HARE.xz(p);
            ctx.fillStyle = '#2c1a0c'; ctx.beginPath(); ctx.arc(px(x), pz(z), res * 0.16, 0, Math.PI * 2); ctx.fill();
            ctx.fillStyle = '#d8b884'; ctx.beginPath(); ctx.arc(px(x), pz(z), res * 0.09, 0, Math.PI * 2); ctx.fill();
        }
        // The hounds' end and the hare's, burnt in.
        ctx.fillStyle = 'rgba(50, 28, 12, 0.75)'; ctx.font = `italic ${res * 0.3}px Georgia, serif`; ctx.textAlign = 'center';
        ctx.fillText('les chiens', px(-3.6), pz(-2.2)); ctx.fillText('le lièvre', px(3.6), pz(-2.2));
    }, { gloss: 0.4 });
    top.receiveShadows = true; top.isPickable = false; top.parent = root;

    for (const p of HARE.points) {
        const [x, z] = HARE.xz(p);
        const pos = new B.Vector3(x, 0, z);
        const pick = B.MeshBuilder.CreateBox(`pick-${p}`, { width: 1.2, height: 0.1, depth: 1.2 }, scene);
        pick.position.copyFrom(pos);
        pick.isVisible = false; pick.metadata = { cell: p }; pick.parent = root;
        cells.set(p, { pos, pick });
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.85 }, markerLift: 0.012 };
}

// ── Alquerque: the grid inlaid in a walnut board with a tiled border ─

/** Same layout as AlquerqueRules: Bagh Chal's 6×6 grid, the 5×5 board below a counting row (centred on c3), a little wider apart for draughts-sized men. */
export const ALQ = { ...alquerque(5, 6, 1), xz: p => [((p % 6) - 2) * 1.25, (3 - Math.floor(p / 6)) * 1.25] };

function buildAlquerque(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const W = 6.4, res = 130;
    const frame = B.MeshBuilder.CreateBox('alq-frame', { width: W + 0.5, height: 0.34, depth: W + 0.5 }, scene);
    frame.position.y = -0.17;
    frame.material = mats.wood('alq-frame', '#4a2c18', '#24140a', 503, 0.45);
    frame.receiveShadows = true; frame.isPickable = false; frame.parent = root;
    const top = B.MeshBuilder.CreateGround('alq-top', { width: W, height: W }, scene);
    top.position.y = 0.001;
    top.material = mats.canvas('alq-top', W * res, W * res, (ctx, w) => {
        drawWoodGrain(ctx, w, '#6b4426', '#3c2312', 509, 130);
        const at = v => (v + W / 2) * res;
        // A border of little tiles, in the colours of the zellige on Andalusian walls.
        const tile = w / Math.round(w / (res * 0.3)), colours = ['#1f6f8b', '#e9e1cf', '#c2562f', '#e9e1cf', '#2f7a4c', '#e9e1cf'];
        const n = Math.round(w / tile);
        for (let i = 0; i < n; i++) for (let j = 0; j < n; j++) {
            if (i > 0 && i < n - 1 && j > 0 && j < n - 1) continue;
            ctx.fillStyle = colours[(i + j) % 6]; ctx.fillRect(i * tile + 1, j * tile + 1, tile - 2, tile - 2);
        }
        // The lines, inlaid in pale boxwood.
        ctx.strokeStyle = '#e8d4a6'; ctx.lineWidth = res * 0.07; ctx.lineCap = 'round';
        for (const [a, b] of ALQ.lines) {
            const [ax, az] = ALQ.xz(a), [bx, bz] = ALQ.xz(b);
            ctx.beginPath(); ctx.moveTo(at(ax), at(-az)); ctx.lineTo(at(bx), at(-bz)); ctx.stroke();
        }
        for (const p of ALQ.points) {
            const [x, z] = ALQ.xz(p);
            ctx.fillStyle = '#e8d4a6'; ctx.beginPath(); ctx.arc(at(x), at(-z), res * 0.12, 0, Math.PI * 2); ctx.fill();
        }
    }, { gloss: 0.45 });
    top.receiveShadows = true; top.isPickable = false; top.parent = root;

    for (const p of ALQ.points) {
        const [x, z] = ALQ.xz(p);
        const pos = new B.Vector3(x, 0, z);
        const pick = B.MeshBuilder.CreateBox(`pick-${p}`, { width: 1.1, height: 0.1, depth: 1.1 }, scene);
        pick.position.copyFrom(pos);
        pick.isVisible = false; pick.metadata = { cell: p }; pick.parent = root;
        cells.set(p, { pos, pick });
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.8 }, markerLift: 0.012 };
}

// ── Kōnane: a papamū, a slab of lava rock pecked with rows of cups ───

/** Same layout as KonaneRules: an (N+1)-wide grid, the N×N board below a counting row. */
function buildKonane(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const size = state.size, n = size - 1, gap = 1.0, W = n * gap + 0.9, res = 90;
    const xz = p => [((p % size) - (n - 1) / 2) * gap, ((n - 1) / 2 - (Math.floor(p / size) - 1)) * gap];
    const points = [];
    for (let r = 1; r <= n; r++) for (let c = 0; c < n; c++) points.push(r * size + c);

    const slab = B.MeshBuilder.CreateBox('konane-slab', { width: W + 0.4, height: 0.5, depth: W + 0.4 }, scene);
    slab.position.y = -0.25;
    slab.material = mats.canvas('konane-side', 256, 256, (ctx, w) => drawNoise(ctx, w, '#3b3532', '#141110', 607, 7000, 0.6), { gloss: 0.2 });
    slab.receiveShadows = true; slab.isPickable = false; slab.parent = root;
    const top = B.MeshBuilder.CreateGround('konane-top', { width: W, height: W }, scene);
    top.position.y = 0.001;
    top.material = mats.canvas(`konane-top-${n}`, W * res, W * res, (ctx, w) => {
        drawNoise(ctx, w, '#5a524c', '#24201d', 613, w * 30, 0.55);
        // Vesicles in the lava.
        for (let i = 0; i < w * 0.4; i++) {
            const x = Math.random() * w, y = Math.random() * w, r = 1 + Math.random() * 3;
            ctx.fillStyle = 'rgba(10, 8, 6, 0.5)'; ctx.beginPath(); ctx.arc(x, y, r, 0, Math.PI * 2); ctx.fill();
        }
        // The cups, pecked into the stone: dark hollows with a lit lower rim.
        for (const p of points) {
            const [x, z] = xz(p), cx = (x + W / 2) * res, cy = (W / 2 - z) * res, r = res * 0.3;
            const g = ctx.createRadialGradient(cx, cy - r * 0.3, r * 0.1, cx, cy, r);
            g.addColorStop(0, '#0d0b0a'); g.addColorStop(0.8, '#2a2522'); g.addColorStop(1, 'rgba(140, 128, 118, 0.7)');
            ctx.fillStyle = g; ctx.beginPath(); ctx.arc(cx, cy, r, 0, Math.PI * 2); ctx.fill();
        }
    }, { gloss: 0.25 });
    top.receiveShadows = true; top.isPickable = false; top.parent = root;

    for (const p of points) {
        const [x, z] = xz(p);
        const pos = new B.Vector3(x, 0, z);
        const pick = B.MeshBuilder.CreateBox(`pick-${p}`, { width: gap * 0.95, height: 0.1, depth: gap * 0.95 }, scene);
        pick.position.copyFrom(pos);
        pick.isVisible = false; pick.metadata = { cell: p }; pick.parent = root;
        cells.set(p, { pos, pick });
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.75 }, markerLift: 0.012 };
}

// ── Fanorona: the 9×5 grid carved into a board of dark rosewood ─────

/** Same layout as FanoronaRules: a 9×9 grid, the 5 rows of 9 points at the bottom (rows 4–8). */
export const FANO = { ...alquerque(5, 9, 4, 9), xz: p => [((p % 9) - 4) * 1.05, (6 - Math.floor(p / 9)) * 1.05] };

function buildFanorona(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const W = 9.4, D = 5.2, res = 110;
    const frame = B.MeshBuilder.CreateBox('fano-frame', { width: W + 0.5, height: 0.34, depth: D + 0.5 }, scene);
    frame.position.y = -0.17;
    frame.material = mats.wood('fano-frame', '#4a1e12', '#220c06', 701, 0.45);
    frame.receiveShadows = true; frame.isPickable = false; frame.parent = root;
    const top = B.MeshBuilder.CreateGround('fano-top', { width: W, height: D }, scene);
    top.position.y = 0.001;
    top.material = mats.canvas('fano-top', W * res, D * res, (ctx, w, h) => {
        drawWoodGrain(ctx, Math.max(w, h), '#7a3420', '#3e140a', 709, 120);
        const px = x => (x + W / 2) * res, pz = z => (D / 2 - z) * res;
        // Carved grooves: a dark cut with a lighter worn edge.
        for (const [width, colour] of [[res * 0.1, 'rgba(230, 180, 130, 0.45)'], [res * 0.06, 'rgba(25, 8, 4, 0.95)']]) {
            ctx.strokeStyle = colour; ctx.lineWidth = width; ctx.lineCap = 'round';
            for (const [a, b] of FANO.lines) {
                const [ax, az] = FANO.xz(a), [bx, bz] = FANO.xz(b);
                ctx.beginPath(); ctx.moveTo(px(ax), pz(az)); ctx.lineTo(px(bx), pz(bz)); ctx.stroke();
            }
        }
        for (const p of FANO.points) {
            const [x, z] = FANO.xz(p);
            ctx.fillStyle = '#1a0804'; ctx.beginPath(); ctx.arc(px(x), pz(z), res * 0.11, 0, Math.PI * 2); ctx.fill();
        }
    }, { gloss: 0.5 });
    top.receiveShadows = true; top.isPickable = false; top.parent = root;

    for (const p of FANO.points) {
        const [x, z] = FANO.xz(p);
        const pos = new B.Vector3(x, 0, z);
        const pick = B.MeshBuilder.CreateBox(`pick-${p}`, { width: 1.0, height: 0.1, depth: 1.0 }, scene);
        pick.position.copyFrom(pos);
        pick.isVisible = false; pick.metadata = { cell: p }; pick.parent = root;
        cells.set(p, { pos, pick });
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.82 }, markerLift: 0.012 };
}

// ── Lines of Action: a 1960s teak board with maple and walnut squares ─

/** Same layout as LinesOfActionRules: a 9×9 grid, the 8×8 board below a counting row (rows 1–8, columns 0–7). */
function buildLinesOfAction(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const n = 8, W = n + 0.7, res = 120;
    const xz = p => [(p % 9) - 3.5, 4.5 - Math.floor(p / 9)];
    const frame = B.MeshBuilder.CreateBox('loa-frame', { width: W, height: 0.3, depth: W }, scene);
    frame.position.y = -0.15;
    frame.material = mats.wood('loa-frame', '#8a5a2e', '#4e2e14', 801, 0.5);
    frame.receiveShadows = true; frame.isPickable = false; frame.parent = root;
    const top = B.MeshBuilder.CreateGround('loa-top', { width: n, height: n }, scene);
    top.position.y = 0.001;
    top.material = mats.canvas('loa-top', n * res, n * res, (ctx, w) => {
        const maple = document.createElement('canvas'), walnut = document.createElement('canvas');
        maple.width = maple.height = walnut.width = walnut.height = w;
        drawWoodGrain(maple.getContext('2d'), w, '#e2c48e', '#b8955c', 803, 160);
        drawWoodGrain(walnut.getContext('2d'), w, '#6a4024', '#3a2010', 807, 160);
        for (let r = 0; r < n; r++) for (let c = 0; c < n; c++) {
            const src = (r + c) % 2 === 0 ? maple : walnut;
            ctx.drawImage(src, c * res, r * res, res, res, c * res, r * res, res, res);
        }
        ctx.strokeStyle = 'rgba(30, 15, 5, 0.5)'; ctx.lineWidth = 2;
        for (let k = 0; k <= n; k++) {
            ctx.beginPath(); ctx.moveTo(k * res, 0); ctx.lineTo(k * res, w); ctx.stroke();
            ctx.beginPath(); ctx.moveTo(0, k * res); ctx.lineTo(w, k * res); ctx.stroke();
        }
    }, { gloss: 0.55 });
    top.receiveShadows = true; top.isPickable = false; top.parent = root;

    for (let r = 1; r <= n; r++) for (let c = 0; c < n; c++) {
        const p = r * 9 + c, [x, z] = xz(p);
        const pos = new B.Vector3(x, 0, z);
        const pick = B.MeshBuilder.CreateBox(`pick-${p}`, { width: 0.98, height: 0.1, depth: 0.98 }, scene);
        pick.position.copyFrom(pos);
        pick.isVisible = false; pick.metadata = { cell: p }; pick.parent = root;
        cells.set(p, { pos, pick });
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.8 }, markerLift: 0.012 };
}

// ── Shogi: a kaya board on its own, and a komadai (piece stand) beside each player ─

/** Same layout as ShogiRules: an 11×11 grid, the 9×9 board in rows and columns 1–9; hands in rows 0 and 10. */
export const SHOGI = {
    handX: [112, 113, 114, 115, 116, 117, 118], // Black's stand, rook … pawn
    handO: [8, 7, 6, 5, 4, 3, 2],               // White's stand, rook … pawn
    isHand: i => (i >= 112 && i <= 118) || (i >= 2 && i <= 8),
};

function buildShogi(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const n = 9, sqW = 1, sqD = 1.1; // shogi squares are a little longer than wide
    const W = n * sqW + 0.5, D = n * sqD + 0.5, res = 96;
    const kaya = mats.wood('shogi-kaya', '#e2b46a', '#b9853e', 907, 0.35);
    const slab = B.MeshBuilder.CreateBox('shogi-slab', { width: W, height: 0.6, depth: D }, scene);
    slab.position.y = -0.3;
    slab.material = kaya; slab.receiveShadows = true; slab.isPickable = false; slab.parent = root;
    const top = B.MeshBuilder.CreateGround('shogi-top', { width: W, height: D }, scene);
    top.position.y = 0.001;
    top.material = mats.canvas('shogi-top', Math.round(W * res), Math.round(D * res), (ctx, w, h) => {
        drawWoodGrain(ctx, Math.max(w, h), '#e8bd74', '#c08d48', 911, 140);
        const ox = 0.25 * res, oz = 0.25 * res, cw = sqW * res, ch = sqD * res;
        ctx.strokeStyle = 'rgba(25, 15, 5, 0.85)'; ctx.lineWidth = 3;
        for (let k = 0; k <= n; k++) {
            ctx.beginPath(); ctx.moveTo(ox + k * cw, oz); ctx.lineTo(ox + k * cw, oz + n * ch); ctx.stroke();
            ctx.beginPath(); ctx.moveTo(ox, oz + k * ch); ctx.lineTo(ox + n * cw, oz + k * ch); ctx.stroke();
        }
        ctx.fillStyle = 'rgba(25, 15, 5, 0.9)'; // the four hoshi marking the camps
        for (const [a, b] of [[3, 3], [3, 6], [6, 3], [6, 6]]) { ctx.beginPath(); ctx.arc(ox + a * cw, oz + b * ch, 7, 0, Math.PI * 2); ctx.fill(); }
    }, { gloss: 0.3 });
    top.receiveShadows = true; top.isPickable = false; top.parent = root;
    // Four carved legs (kuchinashi, the gardenia fruit: "no mouth", so onlookers keep quiet).
    for (const [x, z] of [[-1, -1], [1, -1], [-1, 1], [1, 1]]) {
        const leg = B.MeshBuilder.CreateSphere('shogi-leg', { diameter: 0.7, segments: 12 }, scene);
        leg.scaling.y = 0.8;
        leg.position.set(x * (W / 2 - 0.7), -0.75, z * (D / 2 - 0.7));
        leg.material = mats.wood('shogi-leg', '#8a5a2a', '#5a3614', 913, 0.4);
        leg.isPickable = false; leg.parent = root;
    }

    const pick = (p, pos, w, d) => {
        const box = B.MeshBuilder.CreateBox(`pick-${p}`, { width: w, height: 0.1, depth: d }, scene);
        box.position.copyFrom(pos);
        box.isVisible = false; box.metadata = { cell: p }; box.parent = root;
        cells.set(p, { pos, pick: box });
    };
    for (let r = 0; r < n; r++) for (let c = 0; c < n; c++) {
        pick((r + 1) * 11 + c + 1, new B.Vector3((c - 4) * sqW, 0, (4 - r) * sqD), sqW * 0.98, sqD * 0.98);
    }

    // The komadai: Black's beside its right hand, White's mirrored across the board. Two columns of slots.
    const standMat = mats.wood('shogi-stand', '#c8964f', '#8f6128', 917, 0.4);
    for (const [hand, sx, sz] of [[SHOGI.handX, 1, -1], [SHOGI.handO, -1, 1]]) {
        // On a phone they lie along each player's edge instead, one row of slots, so the board fills the width.
        const compact = state.compact;
        const cx = compact ? 0 : sx * (W / 2 + 1.55), cz = compact ? sz * (D / 2 + 0.85) : sz * (D / 2 - 2.1);
        const sw = compact ? 7.7 : 2.3, sd = compact ? 1.3 : 4.4;
        const stand = B.MeshBuilder.CreateBox('komadai', { width: sw, height: 0.12, depth: sd }, scene);
        stand.position.set(cx, -0.06, cz);
        stand.material = standMat; stand.receiveShadows = true; stand.isPickable = false; stand.parent = root;
        const lip = B.MeshBuilder.CreateBox('komadai-leg', { width: sw - 0.7, height: 0.6, depth: compact ? 0.8 : 3.6 }, scene);
        lip.position.set(cx, -0.42, cz);
        lip.material = standMat; lip.isPickable = false; lip.parent = root;
        hand.forEach((p, k) => {
            const col = k === 0 ? 0.5 : (k + 1) % 2, row = Math.ceil(k / 2); // the rook alone at the back, then pairs
            const x = compact ? sx * (k - 3) * 1.06 : cx + sx * (col - 0.5) * 1.05 * (k === 0 ? 0 : 1);
            const z = compact ? cz : cz - sz * (row - 1.5) * 1.0;
            pick(p, new B.Vector3(x, 0, z), 1.0, 0.95);
        });
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.72 }, markerLift: 0.012 };
}

// ── Bao: a carved Zanzibari board of four rows of eight, the nyumba squared off ─

/** Same layout as BaoRules: rows 0–3 of an 8×8 grid are North's outer and inner rows, then South's inner and outer; 32 and 33 are the seeds in hand. */
export const BAO = { handX: 32, handO: 33, nyumbaX: 2 * 8 + 4, nyumbaO: 1 * 8 + 3 };

/** Pits a row by variant, as OmwesoRules.Games; the boards not named here have 8. */
const OMWESO_PITS = { 8: 16, 9: 4, 10: 7, 11: 12, 13: 24, 14: 40, 16: 12, 18: 36 };

function buildBao(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const cols = (state.game === 'Omweso' && OMWESO_PITS[state.variant]) || 8, size = state.game === 'Omweso' ? state.size : 8;
    const gap = 1.1, W = cols * gap + 0.6, D = 4 * gap + 0.9, depth = 0.34, res = 100;
    const xz = (r, c) => [(c - (cols - 1) / 2) * gap, (1.5 - r) * gap + (r <= 1 ? 0.15 : -0.15)];
    const wood = mats.wood('bao-body', '#7a4a24', '#4a2a10', 931, 0.45);
    const bowlWood = mats.wood('bao-bowl', '#5a3416', '#301a08', 937, 0.35);

    const top = B.MeshBuilder.CreateGround('bao-top', { width: W, height: D }, scene);
    top.material = mats.canvas(`bao-top-${cols}`, Math.round(W * res), Math.round(D * res), (ctx, w, h) => {
        drawWoodGrain(ctx, Math.max(w, h), '#8a5630', '#4e2c12', 941, 150);
        // A carved border and the line between the two halves.
        ctx.strokeStyle = 'rgba(30, 14, 4, 0.7)'; ctx.lineWidth = 8;
        ctx.strokeRect(14, 14, w - 28, h - 28);
        ctx.beginPath(); ctx.moveTo(30, h / 2); ctx.lineTo(w - 30, h / 2); ctx.stroke();
        for (let r = 0; r < 4; r++) for (let c = 0; c < cols; c++) {
            const [x, z] = xz(r, c);
            const cx = (x + W / 2) * res, cy = (D / 2 - z) * res, rad = 0.45 * res;
            const square = state.game === 'Bao' && ((r === 2 && c === 4) || (r === 1 && c === 3)); // the nyumbas
            ctx.strokeStyle = 'rgba(25, 10, 2, 0.8)'; ctx.lineWidth = 9;
            ctx.beginPath();
            if (square) ctx.rect(cx - rad - 4, cy - rad - 4, 2 * rad + 8, 2 * rad + 8); else ctx.arc(cx, cy, rad + 4, 0, Math.PI * 2);
            ctx.stroke();
            ctx.globalCompositeOperation = 'destination-out';
            ctx.beginPath();
            if (square) ctx.rect(cx - rad, cy - rad, 2 * rad, 2 * rad); else ctx.arc(cx, cy, rad, 0, Math.PI * 2);
            ctx.fill();
            ctx.globalCompositeOperation = 'source-over';
        }
    }, { alpha: true, gloss: 0.35 });
    top.material.transparencyMode = B.Material.MATERIAL_ALPHATEST;
    top.material.alphaCutOff = 0.5;
    top.receiveShadows = true; top.isPickable = false; top.parent = root;

    // The body sits just under the bowls, so the top's cut-outs look down into them.
    const body = B.MeshBuilder.CreateBox('bao-body', { width: W, height: 0.5, depth: D }, scene);
    body.position.y = -depth - 0.25;
    body.material = wood; body.isPickable = false; body.parent = root;

    const pickAt = (i, x, z, store) => {
        const pick = B.MeshBuilder.CreateBox(`pick-${i}`, { width: store ? 1.3 : 1.0, height: 0.5, depth: store ? 2.4 : 1.0 }, scene);
        pick.position.set(x, -0.1, z);
        pick.isVisible = false; pick.metadata = { cell: i }; pick.parent = root;
        return pick;
    };
    for (let r = 0; r < 4; r++) for (let c = 0; c < cols; c++) {
        const i = r * size + c, [x, z] = xz(r, c);
        const square = state.game === 'Bao' && (i === BAO.nyumbaX || i === BAO.nyumbaO);
        // Round bowls; the nyumba's is square (a four-sided lathe, turned to line up with the rows).
        const k = square ? Math.SQRT2 : 1;
        const bowl = B.MeshBuilder.CreateLathe(square ? 'nyumba' : 'bowl', {
            shape: [[0, -depth], [0.22 * k, -depth + 0.02], [0.36 * k, -depth + 0.08], [0.44 * k, -0.12], [0.46 * k, 0]].map(([rr, y]) => new B.Vector3(rr, y, 0)),
            tessellation: square ? 4 : 36, sideOrientation: B.Mesh.DOUBLESIDE,
        }, scene);
        if (square) bowl.rotation.y = Math.PI / 4;
        bowl.position.set(x, 0.001, z);
        bowl.material = bowlWood; bowl.receiveShadows = true; bowl.isPickable = false; bowl.parent = root;
        cells.set(i, { pos: new B.Vector3(x, -depth + 0.02, z), pick: pickAt(i, x, z, false), labelPos: new B.Vector3(x, 0.008, z - 0.42) });
    }

    // The seeds in hand: a woven dish at each player's right.
    for (const [i, sx, sz] of state.game === 'Bao' ? [[BAO.handX, 1, -1], [BAO.handO, -1, 1]] : []) {
        const x = sx * (W / 2 + 1.0), z = sz * 0.9;
        const dish = B.MeshBuilder.CreateLathe('bao-hand', {
            shape: [[0, -0.12], [0.4, -0.1], [0.55, 0.02], [0.58, 0.06]].map(([rr, y]) => new B.Vector3(rr, y, 0)), tessellation: 36, sideOrientation: B.Mesh.DOUBLESIDE,
        }, scene);
        dish.scaling.z = 2.2;
        dish.position.set(x, 0, z);
        dish.material = mats.wood('bao-dish', '#c9a46a', '#8a6a3a', 947, 0.2);
        dish.isPickable = false; dish.parent = root;
        cells.set(i, { pos: new B.Vector3(x, -0.08, z), pick: pickAt(i, x, z, true), store: true, labelPos: new B.Vector3(x, 0.01, z + sz * 1.55) });
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.8 }, markerLift: depth - 0.01 };
}

// ── Patolli: a cross of 52 squares painted on a woven petate mat ─────────

/** Same layout as PatolliRules: a 14×14 grid; the cross is two squares wide. */
export const PATOLLI = { size: 14, beans: 10 * 14 + 10, waitX: 10 * 14 + 3, homeX: 12 * 14 + 3, waitO: 3 * 14 + 10, homeO: 1 * 14 + 10 };

/** Whether grid square (r, c) is on the cross: two rows and two columns through the middle. */
function patolliSquare(r, c) {
    return r >= 0 && r < 14 && c >= 0 && c < 14 && (r === 6 || r === 7 || c === 6 || c === 7);
}

function buildPatolli(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const n = PATOLLI.size, gap = 0.62, W = n * gap + 0.9, res = 110;
    const xz = i => [((i % n) - (n - 1) / 2) * gap, ((n - 1) / 2 - Math.floor(i / n)) * gap];
    const centre = i => [6 * n + 6, 6 * n + 7, 7 * n + 6, 7 * n + 7].includes(i);
    const armEnd = (r, c) => r === 0 || r === 13 || c === 0 || c === 13;
    const triangle = (r, c) => r === 2 || r === 11 || c === 2 || c === 11;

    // The mat: woven reed, with the cross painted on in black and red, as in the Codex Magliabechiano.
    const mat = B.MeshBuilder.CreateBox('patolli-mat', { width: W, height: 0.06, depth: W }, scene);
    mat.position.y = -0.03;
    mat.material = mats.canvas('patolli-mat', Math.round(W * res), Math.round(W * res), (ctx, w, h) => {
        ctx.fillStyle = '#c9a866'; ctx.fillRect(0, 0, w, h);
        const strip = 18;
        for (let y = 0; y < h; y += strip) for (let x = 0; x < w; x += strip) {
            const across = ((x / strip) + (y / strip)) % 2 === 0;
            ctx.fillStyle = across ? 'rgba(120, 84, 30, 0.22)' : 'rgba(255, 240, 200, 0.18)';
            ctx.fillRect(x + 1, y + 1, strip - 2, strip - 2);
        }
        ctx.strokeStyle = 'rgba(90, 60, 20, 0.6)'; ctx.lineWidth = 10; ctx.strokeRect(10, 10, w - 20, h - 20);
        const px = x => (x + W / 2) * res, pz = z => (W / 2 - z) * res, s = gap * res;
        for (let r = 0; r < n; r++) for (let c = 0; c < n; c++) {
            if (!patolliSquare(r, c)) continue;
            const [x, z] = xz(r * n + c), cx = px(x), cy = pz(z);
            ctx.fillStyle = centre(r * n + c) ? '#e8d2a0' : armEnd(r, c) ? '#b8402a' : '#efe0b8';
            ctx.fillRect(cx - s / 2, cy - s / 2, s, s);
            if (triangle(r, c)) {
                ctx.fillStyle = '#2a1a10';
                ctx.beginPath(); ctx.moveTo(cx - s * 0.36, cy + s * 0.32); ctx.lineTo(cx + s * 0.36, cy + s * 0.32); ctx.lineTo(cx, cy - s * 0.34); ctx.fill();
            }
            ctx.strokeStyle = '#1e140c'; ctx.lineWidth = 5; ctx.strokeRect(cx - s / 2, cy - s / 2, s, s);
        }
        // Painted dishes for the stones waiting and home, and a ring where the beans are thrown.
        for (const i of [PATOLLI.waitX, PATOLLI.homeX, PATOLLI.waitO, PATOLLI.homeO, PATOLLI.beans]) {
            const [x, z] = xz(i);
            ctx.strokeStyle = i === PATOLLI.beans ? 'rgba(40, 24, 10, 0.55)' : 'rgba(150, 50, 30, 0.6)';
            ctx.lineWidth = 7;
            ctx.beginPath(); ctx.arc(px(x), pz(z), (i === PATOLLI.beans ? 1.5 : 0.75) * s, 0, Math.PI * 2); ctx.stroke();
        }
    }, { gloss: 0.15 });
    mat.receiveShadows = true; mat.isPickable = false; mat.parent = root;

    for (let i = 0; i < n * n; i++) {
        const r = Math.floor(i / n), c = i % n;
        const special = [PATOLLI.beans, PATOLLI.waitX, PATOLLI.homeX, PATOLLI.waitO, PATOLLI.homeO].includes(i);
        const [x, z] = xz(i);
        const pos = new B.Vector3(x, 0.001, z);
        let pick = null;
        if (patolliSquare(r, c) || special) {
            const span = i === PATOLLI.beans ? gap * 3 : special ? gap * 1.5 : gap * 0.95;
            pick = B.MeshBuilder.CreateBox(`pick-${i}`, { width: span, height: 0.3, depth: span }, scene);
            pick.position.set(x, 0.1, z);
            pick.isVisible = false; pick.metadata = { cell: i }; pick.parent = root;
        }
        cells.set(i, { pos, pick });
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.78 } };
}

// ── Puluc: a row of nine spaces between sticks laid on swept earth ─────────

/** Same layout as PulucRules: cells 0–8 the row, 9 and 10 the two ends, 12 the kernels. */
export const PULUC = { track: 9, xHome: 9, oHome: 10, kernels: 12 };

function buildPuluc(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const gap = 1.0, W = 12.6, D = 4.2, res = 80;
    const trackX = i => (i - 4) * gap;

    // Swept, packed earth with the ten dividing sticks laid across it.
    const slab = B.MeshBuilder.CreateBox('puluc-slab', { width: W, height: 0.06, depth: D }, scene);
    slab.position.y = -0.031;
    slab.material = mats.plastic('#7a5a3a', { gloss: 0.05 });
    slab.isPickable = false; slab.parent = root;
    const ground = B.MeshBuilder.CreateGround('puluc-ground', { width: W, height: D }, scene);
    ground.position.y = 0.0;
    ground.material = mats.canvas('puluc-ground', Math.round(W * res), Math.round(D * res), (ctx, w, h) => {
        ctx.fillStyle = '#9c7650'; ctx.fillRect(0, 0, w, h);
        for (let k = 0; k < 5000; k++) { ctx.fillStyle = `rgba(${90 + Math.random() * 70}, ${60 + Math.random() * 40}, 30, 0.22)`; ctx.fillRect(Math.random() * w, Math.random() * h, 2, 2); }
        for (let k = 0; k < 40; k++) { ctx.strokeStyle = 'rgba(70, 48, 24, 0.12)'; ctx.lineWidth = 3; ctx.beginPath(); const y = Math.random() * h; ctx.moveTo(0, y); ctx.bezierCurveTo(w / 3, y + 30, w * 2 / 3, y - 30, w, y + 10); ctx.stroke(); } // broom marks
        // Each end: a ring scratched in the earth.
        for (const x of [-5.4, 5.4]) { ctx.strokeStyle = 'rgba(60, 38, 18, 0.6)'; ctx.lineWidth = 6; ctx.beginPath(); ctx.arc((x + W / 2) * res, D / 2 * res, 0.75 * res, 0, Math.PI * 2); ctx.stroke(); }
    }, { gloss: 0.05 });
    ground.receiveShadows = true; ground.isPickable = false; ground.parent = root;

    const stick = mats.wood('puluc-stick', '#7a5634', '#4a321c', 5, 0.3);
    for (let k = 0; k <= 9; k++) {
        const s = B.MeshBuilder.CreateCylinder('puluc-stick', { diameter: 0.09, height: 1.5, tessellation: 10 }, scene);
        s.rotation.x = Math.PI / 2; s.rotation.y = (k % 3 - 1) * 0.05;
        s.position.set((k - 4.5) * gap, 0.045, 0);
        s.material = stick; s.isPickable = false; s.receiveShadows = true; s.parent = root;
    }

    const place = (i, x, z, span) => {
        const pos = new B.Vector3(x, 0.001, z);
        const pick = B.MeshBuilder.CreateBox(`pick-${i}`, { width: span, height: 0.3, depth: span }, scene);
        pick.position.set(x, 0.1, z);
        pick.isVisible = false; pick.metadata = { cell: i }; pick.parent = root;
        cells.set(i, { pos, pick });
    };
    for (let i = 0; i < PULUC.track; i++) place(i, trackX(i), 0, gap * 0.92);
    place(PULUC.xHome, -5.4, 0, 1.4);
    place(PULUC.oHome, 5.4, 0, 1.4);
    place(PULUC.kernels, 0, -1.45, 1.6);
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.9 } };
}

// ── Surakarta: a teak board with the two circuits inlaid, terracotta inside, indigo outside ─

/**
 * Same layout as SurakartaRules: a 7×7 grid, the 6×6 points below a counting row (rows 1–6, columns 0–5).
 * <circuits> are the 24 points met going round each circuit (inner, then outer), with a corner loop after
 * every sixth; <route> finds the way a capture went, for the renderer to fly the piece round the loops.
 */
export const SURA = (() => {
    const N = 6, size = 7;
    const cell = (r, c) => (r + 1) * size + c;
    const circuit = k => {
        const pts = [];
        for (let c = 0; c < N; c++) pts.push(cell(k, c));
        for (let r = 0; r < N; r++) pts.push(cell(r, N - 1 - k));
        for (let c = N - 1; c >= 0; c--) pts.push(cell(N - 1 - k, c));
        for (let r = N - 1; r >= 0; r--) pts.push(cell(r, k));
        return pts;
    };
    const circuits = [circuit(1), circuit(2)];
    // The corner each loop goes round: after side 0 (top-right), 1 (bottom-right), 2 (bottom-left), 3 (top-left).
    const corners = [cell(0, N - 1), cell(N - 1, N - 1), cell(N - 1, 0), cell(0, 0)];
    const xz = p => [(p % size) - 2.5, 2.5 - (Math.floor(p / size) - 1)];
    const points = [];
    for (let r = 0; r < N; r++) for (let c = 0; c < N; c++) points.push(cell(r, c));

    /**
     * The way a piece on <from> captured on <to>, given who stood where before (<owner>: cell → owner):
     * a list of steps { p } and loops { loop: corner, radius }, or null if no circuit route fits.
     */
    function route(owner, from, to) {
        const mover = owner(from);
        let best = null;
        circuits.forEach((seq, ci) => seq.forEach((start, i) => {
            if (start !== from) return;
            for (const dir of [1, -1]) {
                const steps = [];
                let loops = 0;
                for (let s = 0, j = i; s < seq.length; s++) {
                    const side = Math.floor(j / N);
                    if (dir === 1 ? j % N === N - 1 : j % N === 0) {
                        loops++;
                        steps.push({ loop: corners[dir === 1 ? side : (side + 3) % 4], radius: ci + 1 });
                    }
                    j = (j + dir + seq.length) % seq.length;
                    const p = seq[j];
                    steps.push({ p });
                    if (p === from || !owner(p)) continue;
                    if (p === to && owner(p) !== mover && loops > 0 && (!best || steps.length < best.length)) best = steps.slice();
                    break;
                }
            }
        }));
        return best;
    }
    return { N, size, cell, circuits, corners, xz, points, route };
})();

function buildSurakarta(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const W = 5 + 2 * 2 + 1.1, res = 110, px = v => (W / 2 + v) * res;
    const frame = B.MeshBuilder.CreateBox('sura-frame', { width: W + 0.3, height: 0.32, depth: W + 0.3 }, scene);
    frame.position.y = -0.16;
    frame.material = mats.wood('sura-frame', '#5a3418', '#2a160a', 901, 0.45);
    frame.receiveShadows = true; frame.isPickable = false; frame.parent = root;
    const top = B.MeshBuilder.CreateGround('sura-top', { width: W, height: W }, scene);
    top.position.y = 0.001;
    top.material = mats.canvas('sura-top', W * res, W * res, (ctx, w) => {
        drawWoodGrain(ctx, w, '#c8955a', '#9a6a38', 903, 220);
        // A batik border: a band of small diamonds just inside the edge.
        ctx.strokeStyle = 'rgba(70, 35, 15, 0.55)'; ctx.lineWidth = 3;
        ctx.strokeRect(0.18 * res, 0.18 * res, w - 0.36 * res, w - 0.36 * res);
        ctx.fillStyle = 'rgba(70, 35, 15, 0.35)';
        for (let t = 0.5 * res; t < w - 0.4 * res; t += 0.32 * res) for (const [x, y] of [[t, 0.3 * res], [t, w - 0.3 * res], [0.3 * res, t], [w - 0.3 * res, t]]) {
            ctx.beginPath(); ctx.moveTo(x, y - 7); ctx.lineTo(x + 7, y); ctx.lineTo(x, y + 7); ctx.lineTo(x - 7, y); ctx.fill();
        }
        // Every row and column is a line to step along.
        ctx.strokeStyle = 'rgba(45, 22, 8, 0.75)'; ctx.lineWidth = 3;
        for (let k = 0; k < 6; k++) {
            ctx.beginPath(); ctx.moveTo(px(-2.5), px(k - 2.5)); ctx.lineTo(px(2.5), px(k - 2.5)); ctx.stroke();
            ctx.beginPath(); ctx.moveTo(px(k - 2.5), px(-2.5)); ctx.lineTo(px(k - 2.5), px(2.5)); ctx.stroke();
        }
        // The circuits: their lines and the loops round the corners, inlaid in colour.
        for (const [k, colour] of [[1, '#a8402a'], [2, '#2c4f7a']]) {
            ctx.strokeStyle = colour; ctx.lineWidth = 10; ctx.lineCap = 'round';
            for (const v of [k, 5 - k]) {
                ctx.beginPath(); ctx.moveTo(px(-2.5), px(v - 2.5)); ctx.lineTo(px(2.5), px(v - 2.5)); ctx.stroke();
                ctx.beginPath(); ctx.moveTo(px(v - 2.5), px(-2.5)); ctx.lineTo(px(v - 2.5), px(2.5)); ctx.stroke();
            }
            // Each loop is three quarters of a circle round a corner point, outside the board's quadrant.
            for (const [cx, cy, q0] of [[-2.5, -2.5, 0], [2.5, -2.5, Math.PI / 2], [2.5, 2.5, Math.PI], [-2.5, 2.5, Math.PI * 1.5]]) {
                ctx.beginPath(); ctx.arc(px(cx), px(cy), k * res, q0 + Math.PI / 2, q0 + Math.PI * 2); ctx.stroke();
            }
        }
        // The points.
        ctx.fillStyle = '#2d1608';
        for (let r = 0; r < 6; r++) for (let c = 0; c < 6; c++) { ctx.beginPath(); ctx.arc(px(c - 2.5), px(r - 2.5), 9, 0, Math.PI * 2); ctx.fill(); }
    }, { gloss: 0.5 });
    top.receiveShadows = true; top.isPickable = false; top.parent = root;

    for (const p of SURA.points) {
        const [x, z] = SURA.xz(p);
        const pos = new B.Vector3(x, 0, z);
        const pick = B.MeshBuilder.CreateBox(`pick-${p}`, { width: 0.96, height: 0.1, depth: 0.96 }, scene);
        pick.position.copyFrom(pos);
        pick.isVisible = false; pick.metadata = { cell: p }; pick.parent = root;
        cells.set(p, { pos, pick });
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.78 }, markerLift: 0.012 };
}

// ── Game of the Amazons: a 10×10 board of pale lapacho and dark green-stained squares ─

/** Same layout as AmazonsRules: an 11×11 grid, the 10×10 board below a counting row (rows 1–10, columns 0–9). */
function buildAmazons(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const n = 10, W = n + 0.8, res = 100;
    const xz = p => [(p % 11) - 4.5, 5.5 - Math.floor(p / 11)];
    const frame = B.MeshBuilder.CreateBox('amz-frame', { width: W, height: 0.3, depth: W }, scene);
    frame.position.y = -0.15;
    frame.material = mats.wood('amz-frame', '#5c3a22', '#2e1a0c', 911, 0.45);
    frame.receiveShadows = true; frame.isPickable = false; frame.parent = root;
    const top = B.MeshBuilder.CreateGround('amz-top', { width: n, height: n }, scene);
    top.position.y = 0.001;
    top.material = mats.canvas('amz-top', n * res, n * res, (ctx, w) => {
        const light = document.createElement('canvas'), dark = document.createElement('canvas');
        light.width = light.height = dark.width = dark.height = w;
        drawWoodGrain(light.getContext('2d'), w, '#dcc89a', '#b49a66', 913, 180);
        drawWoodGrain(dark.getContext('2d'), w, '#56603e', '#323a22', 917, 180);
        for (let r = 0; r < n; r++) for (let c = 0; c < n; c++) {
            const src = (r + c) % 2 === 0 ? light : dark;
            ctx.drawImage(src, c * res, r * res, res, res, c * res, r * res, res, res);
        }
        ctx.strokeStyle = 'rgba(30, 20, 8, 0.45)'; ctx.lineWidth = 2;
        for (let k = 0; k <= n; k++) {
            ctx.beginPath(); ctx.moveTo(k * res, 0); ctx.lineTo(k * res, w); ctx.stroke();
            ctx.beginPath(); ctx.moveTo(0, k * res); ctx.lineTo(w, k * res); ctx.stroke();
        }
    }, { gloss: 0.5 });
    top.receiveShadows = true; top.isPickable = false; top.parent = root;

    for (let r = 1; r <= n; r++) for (let c = 0; c < n; c++) {
        const p = r * 11 + c, [x, z] = xz(p);
        const pos = new B.Vector3(x, 0, z);
        const pick = B.MeshBuilder.CreateBox(`pick-${p}`, { width: 0.98, height: 0.1, depth: 0.98 }, scene);
        pick.position.copyFrom(pos);
        pick.isVisible = false; pick.metadata = { cell: p }; pick.parent = root;
        cells.set(p, { pos, pick });
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.8 }, markerLift: 0.012 };
}

// ── Mū Tōrere: a tōtara board with the eight-pointed star in red ochre and a pāua-shell pūtahi ─

/**
 * Same layout as MuTorereRules: a 3×3 grid whose outer cells are the eight points (kewai) in their compass
 * directions and whose middle cell is the centre (pūtahi). Points sit on a circle, so the diagonals reach
 * as far as the others and the grid reads as a star.
 */
export const MUTORERE = (() => {
    const R = 1.9;
    const xz = p => {
        if (p === 4) return [0, 0];
        const dx = (p % 3) - 1, dz = 1 - Math.floor(p / 3), a = Math.atan2(dz, dx);
        return [Math.cos(a) * R, Math.sin(a) * R];
    };
    return { R, xz, cells: [0, 1, 2, 3, 4, 5, 6, 7, 8] };
})();

function buildMuTorere(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const W = 5.6, res = 120, px = (x, z) => [(W / 2 + x) * res, (W / 2 - z) * res];
    const frame = B.MeshBuilder.CreateBox('mt-frame', { width: W + 0.3, height: 0.34, depth: W + 0.3 }, scene);
    frame.position.y = -0.17;
    frame.material = mats.wood('mt-frame', '#4a2614', '#22100a', 931, 0.45);
    frame.receiveShadows = true; frame.isPickable = false; frame.parent = root;
    const top = B.MeshBuilder.CreateGround('mt-top', { width: W, height: W }, scene);
    top.position.y = 0.001;
    top.material = mats.canvas('mt-top', W * res, W * res, (ctx, w) => {
        drawWoodGrain(ctx, w, '#a8683a', '#7a4422', 933, 200); // tōtara, warm and reddish
        // A carved border: a running line of small koru (unfolding fern fronds).
        ctx.strokeStyle = 'rgba(40, 18, 6, 0.6)'; ctx.lineWidth = 4;
        ctx.strokeRect(0.16 * res, 0.16 * res, w - 0.32 * res, w - 0.32 * res);
        ctx.lineWidth = 3;
        for (let t = 0.45 * res; t < w - 0.35 * res; t += 0.42 * res) for (const [x, y, a] of [[t, 0.3 * res, 0], [t, w - 0.3 * res, Math.PI], [0.3 * res, t, -Math.PI / 2], [w - 0.3 * res, t, Math.PI / 2]]) {
            ctx.beginPath(); ctx.arc(x, y, 0.09 * res, a, a + Math.PI * 1.6); ctx.stroke();
            ctx.beginPath(); ctx.arc(x + Math.cos(a) * 0.04 * res, y + Math.sin(a) * 0.04 * res, 0.04 * res, a + Math.PI, a + Math.PI * 2.4); ctx.stroke();
        }
        // The star: eight arms in kōkōwai (red ochre) edged in white clay, each ending at a point.
        const pts = MUTORERE.cells.filter(c => c !== 4).map(c => MUTORERE.xz(c));
        pts.forEach(([x, z]) => {
            const a = Math.atan2(z, x), side = 0.55, inner = 0.55;
            const tip = px(x * 1.12, z * 1.12);
            const l = px(Math.cos(a + Math.PI / 2) * side * 0.5 + Math.cos(a) * inner, Math.sin(a + Math.PI / 2) * side * 0.5 + Math.sin(a) * inner);
            const r = px(Math.cos(a - Math.PI / 2) * side * 0.5 + Math.cos(a) * inner, Math.sin(a - Math.PI / 2) * side * 0.5 + Math.sin(a) * inner);
            const base = px(0, 0);
            ctx.fillStyle = '#9a2a18'; ctx.strokeStyle = '#efe6d4'; ctx.lineWidth = 6;
            ctx.beginPath(); ctx.moveTo(...base); ctx.lineTo(...l); ctx.lineTo(...tip); ctx.lineTo(...r); ctx.closePath(); ctx.fill(); ctx.stroke();
        });
        // Lines from every point to the centre, and the pūtahi: a disc of pāua shell.
        ctx.strokeStyle = 'rgba(30, 12, 4, 0.7)'; ctx.lineWidth = 4;
        pts.forEach(([x, z]) => { ctx.beginPath(); ctx.moveTo(...px(0, 0)); ctx.lineTo(...px(x, z)); ctx.stroke(); });
        const [cx, cy] = px(0, 0);
        const g = ctx.createRadialGradient(cx - 12, cy - 12, 4, cx, cy, 0.5 * res);
        g.addColorStop(0, '#9fe0d0'); g.addColorStop(0.35, '#3a8aa8'); g.addColorStop(0.7, '#5a3a8a'); g.addColorStop(1, '#1e4a5a');
        ctx.fillStyle = g; ctx.beginPath(); ctx.arc(cx, cy, 0.48 * res, 0, Math.PI * 2); ctx.fill();
        ctx.strokeStyle = '#efe6d4'; ctx.lineWidth = 6; ctx.stroke();
        // The points themselves: small pāua discs at the tips.
        pts.forEach(([x, z]) => {
            const [qx, qy] = px(x, z);
            const pg = ctx.createRadialGradient(qx - 5, qy - 5, 2, qx, qy, 0.24 * res);
            pg.addColorStop(0, '#9fe0d0'); pg.addColorStop(0.5, '#3a7a9a'); pg.addColorStop(1, '#2a3a6a');
            ctx.fillStyle = pg; ctx.beginPath(); ctx.arc(qx, qy, 0.22 * res, 0, Math.PI * 2); ctx.fill();
            ctx.strokeStyle = '#efe6d4'; ctx.lineWidth = 4; ctx.stroke();
        });
    }, { gloss: 0.5 });
    top.receiveShadows = true; top.isPickable = false; top.parent = root;

    for (const p of MUTORERE.cells) {
        const [x, z] = MUTORERE.xz(p);
        const pos = new B.Vector3(x, 0, z);
        const pick = B.MeshBuilder.CreateCylinder(`pick-${p}`, { diameter: p === 4 ? 1.1 : 0.95, height: 0.1 }, scene);
        pick.position.copyFrom(pos);
        pick.isVisible = false; pick.metadata = { cell: p }; pick.parent = root;
        cells.set(p, { pos, pick });
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.82 }, markerLift: 0.012 };
}

// ── Hasami Shogi: a low kaya board on a tatami floor, no komadai (captured pieces never come back) ─

function buildHasamiShogi(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const n = 9, sqW = 1, sqD = 1.1;
    const W = n * sqW + 0.5, D = n * sqD + 0.5, res = 96;
    const slab = B.MeshBuilder.CreateBox('hasami-slab', { width: W, height: 0.4, depth: D }, scene);
    slab.position.y = -0.2;
    slab.material = mats.wood('hasami-kaya', '#ddb06a', '#b4823e', 941, 0.35);
    slab.receiveShadows = true; slab.isPickable = false; slab.parent = root;
    const top = B.MeshBuilder.CreateGround('hasami-top', { width: W, height: D }, scene);
    top.position.y = 0.001;
    top.material = mats.canvas('hasami-top', Math.round(W * res), Math.round(D * res), (ctx, w, h) => {
        drawWoodGrain(ctx, Math.max(w, h), '#e6bb72', '#bc8a46', 943, 140);
        const ox = 0.25 * res, oz = 0.25 * res, cw = sqW * res, ch = sqD * res;
        ctx.strokeStyle = 'rgba(25, 15, 5, 0.85)'; ctx.lineWidth = 3;
        for (let k = 0; k <= n; k++) {
            ctx.beginPath(); ctx.moveTo(ox + k * cw, oz); ctx.lineTo(ox + k * cw, oz + n * ch); ctx.stroke();
            ctx.beginPath(); ctx.moveTo(ox, oz + k * ch); ctx.lineTo(ox + n * cw, oz + k * ch); ctx.stroke();
        }
        ctx.fillStyle = 'rgba(25, 15, 5, 0.9)';
        for (const [a, b] of [[3, 3], [3, 6], [6, 3], [6, 6]]) { ctx.beginPath(); ctx.arc(ox + a * cw, oz + b * ch, 7, 0, Math.PI * 2); ctx.fill(); }
    }, { gloss: 0.3 });
    top.receiveShadows = true; top.isPickable = false; top.parent = root;

    for (let r = 0; r < n; r++) for (let c = 0; c < n; c++) {
        const p = (r + 1) * 10 + c;
        const pos = new B.Vector3((c - 4) * sqW, 0, (4 - r) * sqD);
        const pick = B.MeshBuilder.CreateBox(`pick-${p}`, { width: sqW * 0.98, height: 0.1, depth: sqD * 0.98 }, scene);
        pick.position.copyFrom(pos);
        pick.isVisible = false; pick.metadata = { cell: p }; pick.parent = root;
        cells.set(p, { pos, pick });
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.78 }, markerLift: 0.012 };
}

// ── Mak-yek: a makruk board, plain squares on dark teak, no chequering ─

function buildMakYek(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const n = 8, size = n + 1, sq = 1;
    const W = n * sq + 0.7, res = 100;
    const slab = B.MeshBuilder.CreateBox('makyek-slab', { width: W, height: 0.34, depth: W }, scene);
    slab.position.y = -0.17;
    slab.material = mats.wood('makyek-teak', '#7a4a26', '#4a2a12', 977, 0.4);
    slab.receiveShadows = true; slab.isPickable = false; slab.parent = root;
    const top = B.MeshBuilder.CreateGround('makyek-top', { width: W, height: W }, scene);
    top.position.y = 0.001;
    top.material = mats.canvas('makyek-top', Math.round(W * res), Math.round(W * res), (ctx, w, h) => {
        drawWoodGrain(ctx, Math.max(w, h), '#8a5630', '#5a3418', 979, 140);
        const o = 0.35 * res, c = sq * res;
        ctx.strokeStyle = 'rgba(240, 214, 160, 0.85)'; ctx.lineWidth = 4;
        for (let k = 0; k <= n; k++) {
            ctx.beginPath(); ctx.moveTo(o + k * c, o); ctx.lineTo(o + k * c, o + n * c); ctx.stroke();
            ctx.beginPath(); ctx.moveTo(o, o + k * c); ctx.lineTo(o + n * c, o + k * c); ctx.stroke();
        }
        ctx.lineWidth = 7; ctx.strokeRect(o - 8, o - 8, n * c + 16, n * c + 16);
    }, { gloss: 0.35 });
    top.receiveShadows = true; top.isPickable = false; top.parent = root;

    for (let r = 0; r < n; r++) for (let c = 0; c < n; c++) {
        const p = (r + 1) * size + c;
        const pos = new B.Vector3((c - (n - 1) / 2) * sq, 0, ((n - 1) / 2 - r) * sq);
        const pick = B.MeshBuilder.CreateBox(`pick-${p}`, { width: sq * 0.98, height: 0.1, depth: sq * 0.98 }, scene);
        pick.position.copyFrom(pos);
        pick.isVisible = false; pick.metadata = { cell: p }; pick.parent = root;
        cells.set(p, { pos, pick });
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.8 }, markerLift: 0.012 };
}

// ── Overboard: a hexagonal tray of 61 dimpled holes, with a gutter round it ─

/** As OverboardRules: a 10×10 grid, row 0 keeps count; the tray is rows 1–9, columns 0–8, axial (column − 4, row − 5). */
export const OVERBOARD = {
    isHole(g, c) { const q = c - 4, r = g - 4; return Math.abs(q) <= 4 && Math.abs(r) <= 4 && Math.abs(q + r) <= 4; },
    /** Where a hole sits: hex rows shifted by half a hole. */
    xz(g, c) { return [(c - 4) + (g - 4) / 2, -(g - 4) * Math.sqrt(3) / 2]; },
};

/** A torus's six sides start 30° round from a cylinder's. */
const OVERBOARD_RIM_TURN = Math.PI / 6;

function buildOverboard(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const oak = mats.wood('overboard-tray', '#8a5a30', '#4e3018', 1401, 0.45);
    // The tray: a hexagonal slab, a raised rim, and a gutter where pushed-off marbles roll.
    const slab = B.MeshBuilder.CreateCylinder('overboard-slab', { diameter: 11.4, height: 0.3, tessellation: 6 }, scene);
    slab.position.y = -0.15; // a cylinder's 6 sides put corners left and right, like the rows of holes
    slab.material = oak; slab.receiveShadows = true; slab.isPickable = false; slab.parent = root;
    const rim = B.MeshBuilder.CreateTorus('overboard-rim', { diameter: 10.8, thickness: 0.28, tessellation: 6 }, scene);
    rim.rotation.y = OVERBOARD_RIM_TURN; rim.position.y = 0.06; rim.scaling.y = 0.6;
    rim.material = oak; rim.isPickable = false; rim.parent = root;
    const felt = B.MeshBuilder.CreateCylinder('overboard-felt', { diameter: 10.2, height: 0.02, tessellation: 6 }, scene);
    felt.position.y = 0.005;
    felt.material = mats.plastic('#1f4a5a', { gloss: 0.2 }); felt.receiveShadows = true; felt.isPickable = false; felt.parent = root;
    const dimple = mats.plastic('#16343f', { gloss: 0.3 });
    for (let g = 0; g < 9; g++) for (let c = 0; c < 9; c++) {
        if (!OVERBOARD.isHole(g, c)) continue;
        const cell = (g + 1) * 10 + c;
        const [x, z] = OVERBOARD.xz(g, c);
        const hole = B.MeshBuilder.CreateDisc(`hole-${cell}`, { radius: 0.4, tessellation: 28 }, scene);
        hole.rotation.x = Math.PI / 2; hole.position.set(x, 0.018, z);
        hole.material = dimple; hole.isPickable = false; hole.parent = root;
        const pos = new B.Vector3(x, 0.02, z);
        const pick = B.MeshBuilder.CreateCylinder(`pick-${cell}`, { diameter: 0.95, height: 0.1, tessellation: 12 }, scene);
        pick.position.copyFrom(pos);
        pick.isVisible = false; pick.metadata = { cell }; pick.parent = root;
        cells.set(cell, { pos, pick });
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.8 }, markerLift: 0.03 };
}

// ── L'Attaque: a printed battlefield, 9 squares by 10, with three lakes ─

/** As LAttaqueRules: a 10×10 grid, row 0 = rank 10, files a–i in columns 0–8 (column 9 keeps the state). */
export const LATTAQUE = { isLake: (row, col) => (row === 4 || row === 5) && (col === 1 || col === 4 || col === 7) };

function buildLAttaque(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const cols = 9, rows = 10, res = 96, pad = 0.4;
    const W = cols + pad * 2, D = rows + pad * 2;
    const slab = B.MeshBuilder.CreateBox('lattaque-slab', { width: W, height: 0.22, depth: D }, scene);
    slab.position.y = -0.11;
    slab.material = mats.wood('lattaque-board', '#3a2a1a', '#1e140a', 1301, 0.35);
    slab.receiveShadows = true; slab.isPickable = false; slab.parent = root;
    const top = B.MeshBuilder.CreateGround('lattaque-top', { width: W, height: D }, scene);
    top.position.y = 0.001;
    top.material = mats.canvas('lattaque-top', Math.round(W * res), Math.round(D * res), (ctx, w, h) => {
        ctx.fillStyle = '#e8dcb8'; ctx.fillRect(0, 0, w, h); // the printed card
        const o = pad * res;
        const rnd = (s => () => (s = (s * 16807) % 2147483647) / 2147483647)(1303);
        for (let r = 0; r < rows; r++) for (let c = 0; c < cols; c++) {
            const x = o + c * res, y = o + r * res;
            if (LATTAQUE.isLake(r, c)) continue;
            ctx.fillStyle = r < 4 ? '#b9c48e' : r > 5 ? '#c2c08a' : '#cfc595'; // fields either side, no man's land between
            ctx.fillRect(x + 2, y + 2, res - 4, res - 4);
            for (let k = 0; k < 6; k++) { // a little texture: tufts of grass
                ctx.fillStyle = `rgba(80, 100, 40, ${0.12 + rnd() * 0.12})`;
                ctx.fillRect(x + 8 + rnd() * (res - 20), y + 8 + rnd() * (res - 20), 4, 2);
            }
        }
        for (const c of [1, 4, 7]) { // the lakes, each two squares long
            const x = o + c * res, y = o + 4 * res;
            const g = ctx.createLinearGradient(x, y, x + res, y + 2 * res);
            g.addColorStop(0, '#5f8fb8'); g.addColorStop(1, '#3d6a94');
            ctx.fillStyle = g;
            ctx.beginPath(); ctx.roundRect(x + 4, y + 4, res - 8, 2 * res - 8, 18); ctx.fill();
            ctx.strokeStyle = 'rgba(230, 240, 255, 0.45)'; ctx.lineWidth = 2;
            for (let k = 0; k < 5; k++) { ctx.beginPath(); ctx.moveTo(x + 18, y + 30 + k * 30); ctx.quadraticCurveTo(x + res / 2, y + 22 + k * 30, x + res - 18, y + 30 + k * 30); ctx.stroke(); }
        }
        ctx.strokeStyle = '#5a4630'; ctx.lineWidth = 2;
        for (let r = 0; r < rows; r++) for (let c = 0; c < cols; c++)
            if (!LATTAQUE.isLake(r, c)) ctx.strokeRect(o + c * res + 1, o + r * res + 1, res - 2, res - 2);
        ctx.lineWidth = 6; ctx.strokeRect(o - 8, o - 8, cols * res + 16, rows * res + 16);
        ctx.fillStyle = '#5a4630';
        ctx.font = `600 ${Math.round(res * 0.22)}px Georgia, serif`;
        ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
        for (let c = 0; c < cols; c++) ctx.fillText('abcdefghi'[c], o + (c + 0.5) * res, h - o / 2 + 4);
        for (let r = 0; r < rows; r++) ctx.fillText(String(10 - r), o / 2 - 4, o + (r + 0.5) * res);
    }, { gloss: 0.15 });
    top.receiveShadows = true; top.isPickable = false; top.parent = root;

    for (let r = 0; r < rows; r++) for (let c = 0; c < cols; c++) {
        if (LATTAQUE.isLake(r, c)) continue;
        const cell = r * 10 + c;
        const pos = new B.Vector3(c - (cols - 1) / 2, 0, (rows - 1) / 2 - r);
        const pick = B.MeshBuilder.CreateBox(`pick-${cell}`, { width: 0.98, height: 0.1, depth: 0.98 }, scene);
        pick.position.copyFrom(pos);
        pick.isVisible = false; pick.metadata = { cell }; pick.parent = root;
        cells.set(cell, { pos, pick });
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.82 }, markerLift: 0.012 };
}

// ── Outbreak: a 7×7 grid of agar in a glass dish on a lab bench ─

/** As OutbreakRules: an 8×8 grid, row 0 keeps count; the dish is rows 1–7, columns 0–6. */
function buildOutbreak(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const n = 7, D = 10.2, res = 100;
    const bench = B.MeshBuilder.CreateBox('outbreak-bench', { width: D + 1.4, height: 0.3, depth: D + 1.4 }, scene);
    bench.position.y = -0.27;
    bench.material = mats.plastic('#e4e8ea', { gloss: 0.35 });
    bench.receiveShadows = true; bench.isPickable = false; bench.parent = root;
    const top = B.MeshBuilder.CreateGround('outbreak-agar', { width: D, height: D }, scene);
    top.position.y = -0.11;
    top.material = mats.canvas('outbreak-agar', Math.round(D * res), Math.round(D * res), (ctx, w) => {
        ctx.fillStyle = '#e4e8ea'; ctx.fillRect(0, 0, w, w); // the bench round the dish
        const c = w / 2, r = w / 2 - 6;
        const g = ctx.createRadialGradient(c, c, r * 0.2, c, c, r);
        g.addColorStop(0, '#f3dc9a'); g.addColorStop(0.85, '#e6c374'); g.addColorStop(1, '#c9a253');
        ctx.fillStyle = g; ctx.beginPath(); ctx.arc(c, c, r, 0, Math.PI * 2); ctx.fill();
        const rnd = (s => () => (s = (s * 16807) % 2147483647) / 2147483647)(1201);
        for (let k = 0; k < 900; k++) { // speckles in the agar
            const a = rnd() * Math.PI * 2, d = Math.sqrt(rnd()) * r * 0.97;
            ctx.fillStyle = `rgba(150, 110, 40, ${0.05 + rnd() * 0.08})`;
            ctx.fillRect(c + Math.cos(a) * d, c + Math.sin(a) * d, 2 + rnd() * 3, 2 + rnd() * 3);
        }
        const o = c - (n / 2) * res;
        ctx.strokeStyle = 'rgba(90, 60, 20, 0.55)'; ctx.lineWidth = 3;
        for (let k = 0; k <= n; k++) {
            ctx.beginPath(); ctx.moveTo(o + k * res, o); ctx.lineTo(o + k * res, o + n * res); ctx.stroke();
            ctx.beginPath(); ctx.moveTo(o, o + k * res); ctx.lineTo(o + n * res, o + k * res); ctx.stroke();
        }
        ctx.fillStyle = 'rgba(90, 60, 20, 0.7)';
        ctx.font = `600 ${Math.round(res * 0.24)}px system-ui, sans-serif`;
        ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
        for (let k = 0; k < n; k++) {
            ctx.fillText('abcdefg'[k], o + (k + 0.5) * res, o + n * res + res * 0.28);
            ctx.fillText(String(n - k), o - res * 0.28, o + (k + 0.5) * res);
        }
    }, { gloss: 0.6 });
    top.receiveShadows = true; top.isPickable = false; top.parent = root;
    const glass = mats.glass('#cfe6ee');
    const rim = B.MeshBuilder.CreateCylinder('outbreak-rim', { diameter: D - 0.1, height: 0.34, tessellation: 96, sideOrientation: B.Mesh.DOUBLESIDE, cap: B.Mesh.NO_CAP }, scene);
    rim.position.y = 0.04; rim.material = glass; rim.isPickable = false; rim.parent = root;
    const lip = B.MeshBuilder.CreateTorus('outbreak-lip', { diameter: D - 0.1, thickness: 0.07, tessellation: 96 }, scene);
    lip.position.y = 0.21; lip.material = glass; lip.isPickable = false; lip.parent = root;

    for (let r = 1; r <= n; r++) for (let c = 0; c < n; c++) {
        const p = r * 8 + c;
        const pos = new B.Vector3(c - 3, -0.11, 4 - r);
        const pick = B.MeshBuilder.CreateBox(`pick-${p}`, { width: 0.98, height: 0.1, depth: 0.98 }, scene);
        pick.position.copyFrom(pos);
        pick.isVisible = false; pick.metadata = { cell: p }; pick.parent = root;
        cells.set(p, { pos, pick });
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.78 }, markerLift: 0.012 };
}

// ── Camelot: 160 squares in a stepped outline, a castle at each end ─

/** As CamelotRules: a 16×16 grid, row 0 = rank 16, files A–L in columns 0–11. */
export const CAMELOT = {
    size: 16,
    /** The files a rank's squares span. */
    span(rank) { const e = Math.min(rank, 17 - rank); return e === 1 ? [5, 6] : e === 2 ? [2, 9] : e === 3 ? [1, 10] : [0, 11]; },
    isSquare(row, col) { const [lo, hi] = this.span(16 - row); return col >= lo && col <= hi; },
};

function buildCamelot(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const rows = 16, cols = 12, res = 80, pad = 0.45;
    const W = cols + pad * 2, D = rows + pad * 2;
    const slab = B.MeshBuilder.CreateBox('camelot-slab', { width: W, height: 0.34, depth: D }, scene);
    slab.position.y = -0.17;
    slab.material = mats.wood('camelot-oak', '#5a3a1e', '#2e1a0a', 1013, 0.4);
    slab.receiveShadows = true; slab.isPickable = false; slab.parent = root;
    const top = B.MeshBuilder.CreateGround('camelot-top', { width: W, height: D }, scene);
    top.position.y = 0.001;
    top.material = mats.canvas('camelot-top', Math.round(W * res), Math.round(D * res), (ctx, w, h) => {
        drawWoodGrain(ctx, Math.max(w, h), '#5e3c1e', '#341e0c', 1015, 160);
        const o = pad * res;
        for (let r = 0; r < rows; r++) for (let c = 0; c < cols; c++) {
            if (!CAMELOT.isSquare(r, c)) continue;
            const x = o + c * res, y = o + r * res, castle = r === 0 || r === rows - 1;
            ctx.fillStyle = castle ? '#8a2a22' : (r + c) % 2 ? '#2f5a3a' : '#e6d6a8';
            ctx.fillRect(x + 1, y + 1, res - 2, res - 2);
            if (castle) { // crenellations along the castle's outer edge
                ctx.fillStyle = '#d8b25a';
                const edge = r === 0 ? y + 4 : y + res - 14;
                for (let k = 0; k < 4; k++) ctx.fillRect(x + 6 + k * 18, edge, 10, 10);
            }
        }
        ctx.strokeStyle = 'rgba(216, 178, 90, 0.9)'; ctx.lineWidth = 4;
        for (let r = 0; r < rows; r++) { // gilt outline round the stepped edge
            const [lo, hi] = CAMELOT.span(16 - r);
            ctx.strokeRect(o + lo * res, o + r * res, (hi - lo + 1) * res, res);
        }
    }, { gloss: 0.3 });
    top.receiveShadows = true; top.isPickable = false; top.parent = root;

    for (let r = 0; r < rows; r++) for (let c = 0; c < cols; c++) {
        if (!CAMELOT.isSquare(r, c)) continue;
        const cell = r * CAMELOT.size + c;
        const pos = new B.Vector3(c - (cols - 1) / 2, 0, (rows - 1) / 2 - r);
        const pick = B.MeshBuilder.CreateBox(`pick-${cell}`, { width: 0.98, height: 0.1, depth: 0.98 }, scene);
        pick.position.copyFrom(pos);
        pick.isVisible = false; pick.metadata = { cell }; pick.parent = root;
        cells.set(cell, { pos, pick });
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.72 }, markerLift: 0.012 };
}

// ── Kolowis Awithlaknannai: a strip of triangles painted on a sandstone slab ─

/** As KolowisGrid: 16 points on the outer rows, 15 between them on the middle row, from cell 8. */
export const KOLOWIS = { outer: 16, firstCell: 8 };

/** A point's row (0 top, 1 middle, 2 bottom) and x in half-steps (outer rows even, middle odd). */
export function kolowisPlace(cell) {
    const { outer, firstCell } = KOLOWIS, k = cell - firstCell, middle = outer - 1;
    if (k < outer) return [0, 2 * k];
    if (k < outer + middle) return [1, 2 * (k - outer) + 1];
    return [2, 2 * (k - outer - middle)];
}

function buildKolowis(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const { outer, firstCell } = KOLOWIS, count = 3 * outer - 1;
    const half = 0.55, rowGap = 1.0;                      // a half-step across, and the gap between rows
    const W = (2 * (outer - 1)) * half + 1.6, D = 2 * rowGap + 1.6, res = 90;
    const xz = cell => { const [r, x] = kolowisPlace(cell); return [(x - (outer - 1)) * half, (1 - r) * rowGap]; };

    const slab = B.MeshBuilder.CreateBox('kolowis-slab', { width: W, height: 0.3, depth: D }, scene);
    slab.position.y = -0.15;
    slab.material = mats.canvas('kolowis-side', 256, 64, (ctx, w, h) => {
        ctx.fillStyle = '#b9825a'; ctx.fillRect(0, 0, w, h);
        for (let k = 0; k < 700; k++) { ctx.fillStyle = `rgba(${120 + Math.random() * 60}, ${70 + Math.random() * 30}, 40, 0.3)`; ctx.fillRect(Math.random() * w, Math.random() * h, 2, 1); }
    }, { gloss: 0.08 });
    slab.receiveShadows = true; slab.isPickable = false; slab.parent = root;

    const top = B.MeshBuilder.CreateGround('kolowis-top', { width: W, height: D }, scene);
    top.position.y = 0.001;
    top.material = mats.canvas('kolowis-top', Math.round(W * res), Math.round(D * res), (ctx, w, h) => {
        ctx.fillStyle = '#d4a77c'; ctx.fillRect(0, 0, w, h);
        for (let k = 0; k < 2500; k++) { ctx.fillStyle = `rgba(${140 + Math.random() * 60}, ${90 + Math.random() * 40}, 50, 0.18)`; ctx.fillRect(Math.random() * w, Math.random() * h, 2, 2); }
        const px = ([x, z]) => [(x + W / 2) * res, (D / 2 - z) * res];
        ctx.strokeStyle = 'rgba(60, 28, 14, 0.85)'; ctx.lineWidth = 5; ctx.lineCap = 'round';
        for (let a = firstCell; a < firstCell + count; a++) {
            const [ra, xa] = kolowisPlace(a);
            for (let b = a + 1; b < firstCell + count; b++) {
                const [rb, xb] = kolowisPlace(b);
                const joined = (ra === rb && Math.abs(xa - xb) === 2) || (Math.abs(ra - rb) === 1 && Math.abs(xa - xb) === 1);
                if (!joined) continue;
                const [x1, y1] = px(xz(a)), [x2, y2] = px(xz(b));
                ctx.beginPath(); ctx.moveTo(x1, y1); ctx.lineTo(x2, y2); ctx.stroke();
            }
        }
        ctx.fillStyle = 'rgba(60, 28, 14, 0.9)';
        for (let c = firstCell; c < firstCell + count; c++) { const [x, y] = px(xz(c)); ctx.beginPath(); ctx.arc(x, y, 7, 0, Math.PI * 2); ctx.fill(); }
    }, { gloss: 0.1 });
    top.receiveShadows = true; top.isPickable = false; top.parent = root;

    for (let c = firstCell; c < firstCell + count; c++) {
        const [x, z] = xz(c);
        const pos = new B.Vector3(x, 0, z);
        const pick = B.MeshBuilder.CreateCylinder(`pick-${c}`, { diameter: 0.9, height: 0.1 }, scene);
        pick.position.copyFrom(pos);
        pick.isVisible = false; pick.metadata = { cell: c }; pick.parent = root;
        cells.set(c, { pos, pick });
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.95 }, markerLift: 0.012 };
}

// ── Yoté: five rows of six holes scooped in packed sand, each hand a heap beside the board ─

export const YOTE = { size: 6, handX: 3, handO: 4 };

export function buildYote(B, scene, mats, state, cols = 6) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const rows = state.size - 1, sq = 1.05; // Yoté and Dara have five rows, Dala six, Kharbga seven
    const W = cols * sq + 0.9, D = rows * sq + 0.9, res = 110;
    const slab = B.MeshBuilder.CreateBox('yote-slab', { width: W, height: 0.24, depth: D }, scene);
    slab.position.y = -0.12;
    slab.material = mats.canvas('yote-side', 256, 64, (ctx, w, h) => {
        ctx.fillStyle = '#c9a26a'; ctx.fillRect(0, 0, w, h);
        for (let k = 0; k < 900; k++) { ctx.fillStyle = `rgba(${90 + Math.random() * 60}, ${60 + Math.random() * 40}, 30, 0.25)`; ctx.fillRect(Math.random() * w, Math.random() * h, 1.5, 1.5); }
    }, { gloss: 0.05 });
    slab.receiveShadows = true; slab.isPickable = false; slab.parent = root;
    const top = B.MeshBuilder.CreateGround('yote-top', { width: W, height: D }, scene);
    top.position.y = 0.001;
    top.material = mats.canvas(`yote-top-${rows}-${cols}`, Math.round(W * res), Math.round(D * res), (ctx, w, h) => {
        ctx.fillStyle = '#d8b47a'; ctx.fillRect(0, 0, w, h);
        let seed = 977;
        const rnd = () => (seed = (seed * 16807) % 2147483647) / 2147483647;
        for (let k = 0; k < 9000; k++) {
            const s = rnd();
            ctx.fillStyle = s < 0.5 ? 'rgba(150, 110, 60, 0.18)' : s < 0.85 ? 'rgba(250, 225, 175, 0.22)' : 'rgba(90, 60, 30, 0.2)';
            ctx.fillRect(rnd() * w, rnd() * h, 2, 2);
        }
        // Wind ripples in the sand.
        ctx.strokeStyle = 'rgba(160, 120, 70, 0.12)'; ctx.lineWidth = 3;
        for (let y = 20; y < h; y += 26) { ctx.beginPath(); ctx.moveTo(0, y); for (let x = 0; x <= w; x += 30) ctx.lineTo(x, y + Math.sin(x / 70 + y) * 5); ctx.stroke(); }
        // The holes: shadowed hollows.
        for (let r = 0; r < rows; r++) for (let c = 0; c < cols; c++) {
            const x = (0.45 + (c + 0.5) * sq) * res, y = (0.45 + (r + 0.5) * sq) * res;
            const g = ctx.createRadialGradient(x - 6, y - 8, 4, x, y, 0.42 * res);
            g.addColorStop(0, 'rgba(110, 72, 34, 0.75)'); g.addColorStop(0.7, 'rgba(150, 105, 55, 0.45)'); g.addColorStop(1, 'rgba(240, 210, 160, 0)');
            ctx.fillStyle = g; ctx.beginPath(); ctx.arc(x, y, 0.42 * res, 0, Math.PI * 2); ctx.fill();
        }
    }, { gloss: 0.04 });
    top.receiveShadows = true; top.isPickable = false; top.parent = root;

    const add = (p, x, z, w, d) => {
        const pos = new B.Vector3(x, 0, z);
        const pick = B.MeshBuilder.CreateBox(`pick-${p}`, { width: w, height: 0.1, depth: d }, scene);
        pick.position.copyFrom(pos);
        pick.isVisible = false; pick.metadata = { cell: p }; pick.parent = root;
        cells.set(p, { pos, pick });
    };
    for (let r = 0; r < rows; r++) for (let c = 0; c < cols; c++) {
        add((r + 1) * state.size + c, (c - (cols - 1) / 2) * sq, ((rows - 1) / 2 - r) * sq, sq * 0.96, sq * 0.96);
    }
    // The hands: the pebbles' heap off the near right corner, the sticks' bundle off the far left.
    add(YOTE.handX, W / 2 + 1.0, -D / 2 + 0.9, 1.6, 1.6);
    add(YOTE.handO, -W / 2 - 1.0, D / 2 - 0.9, 1.6, 1.6);
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.8 }, markerLift: 0.012 };
}

// ── Dominoes: a café table; the line snakes across it, each seat's hand along its edge ─

/**
 * Layout shared with pieceVariants.js. Cells follow DominoesRules: the boneyard pile, the line of play
 * (55 slots, the lead in the middle, snaking out both ways), and 21 hand slots for each of four seats.
 */
export const DOMINOES = (() => {
    const boneyard = 5, chainStart = 42, centre = 69, handStart = 98, handSlots = 21, step = 1.35;
    // Each arm of the line runs out along the middle, turns at the edge, and comes back a row further out.
    const arm = sign => {
        const pts = [];
        let x = 0, z = 0, dx = sign, dz = 0, vertical = 0, rowDir = sign;
        for (let n = 0; n < 27; n++) {
            if (vertical > 0) { vertical--; if (vertical === 0) { rowDir = -rowDir; dx = rowDir; dz = 0; } }
            else if (Math.abs(x + dx * step) > 5.0) { dx = 0; dz = sign; vertical = 2; }
            x += dx * step; z += dz * step;
            pts.push([x, z]);
        }
        return pts;
    };
    const right = arm(1), left = arm(-1);
    const chainPos = i => {
        const k = i - centre;
        return k === 0 ? [0, 0] : k > 0 ? right[k - 1] : left[-k - 1];
    };
    /**
     * The tile's yaw, so its left half points towards slot i - 1. The direction comes from the step
     * between this slot and its neighbour on the centre side, so tiles at a turn lie square, not at 45°.
     */
    const chainYaw = i => {
        if (i === centre) return 0;
        const [lo, hi] = i > centre ? [i - 1, i] : [i, i + 1];
        const [ax, az] = chainPos(lo), [bx, bz] = chainPos(hi);
        return Math.atan2(-(bz - az), bx - ax);
    };
    /**
     * Where a seat sits: 0 near, 1 left, 2 far, 3 right. The viewer sits nearest the camera and the others
     * follow round the table clockwise, in turn order (with two players, opposite).
     */
    const place = (seat, state) => {
        const players = state.players ?? 2, viewer = (state.viewer ?? 1) - 1;
        const r = (seat - viewer + players) % players;
        return players === 2 ? r * 2 : r;
    };
    // Two rows of tiles along each edge.
    const handPos = (seat, slot, state) => {
        const row = Math.floor(slot / 11), k = slot % 11, along = (k - 5) * 0.76;
        switch (place(seat, state)) {
            case 0: return [along, -4.5 - row * 1.35];
            case 2: return [-along, 4.5 + row * 1.35];
            case 1: return [-7.6 - row * 1.35, along];
            default: return [7.6 + row * 1.35, -along];
        }
    };
    const handYaw = (seat, state) => [Math.PI / 2, 0, -Math.PI / 2, Math.PI][place(seat, state)] ?? 0; // long side pointing at the player
    return { boneyard, chainStart, centre, handStart, handSlots, chainPos, chainYaw, handPos, handYaw, pilePos: [5.9, -4.6] };
})();

function buildDominoes(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const W = 18.5, D = 13.2;
    const frame = B.MeshBuilder.CreateBox('dom-frame', { width: W + 0.5, height: 0.3, depth: D + 0.5 }, scene);
    frame.position.y = -0.16;
    frame.material = mats.wood('dom-frame', '#6a3a1e', '#341a0c', 961, 0.5);
    frame.receiveShadows = true; frame.isPickable = false; frame.parent = root;
    const top = B.MeshBuilder.CreateGround('dom-top', { width: W, height: D }, scene);
    top.position.y = 0.001;
    top.material = mats.canvas('dom-top', 1400, 1008, (ctx, w, h) => {
        // Worn green baize, as on a café table in Havana.
        ctx.fillStyle = '#1f5a3a'; ctx.fillRect(0, 0, w, h);
        for (let k = 0; k < 14000; k++) { ctx.fillStyle = Math.random() < 0.5 ? 'rgba(0, 0, 0, 0.07)' : 'rgba(255, 255, 255, 0.04)'; ctx.fillRect(Math.random() * w, Math.random() * h, 2, 2); }
        const g = ctx.createRadialGradient(w / 2, h / 2, h * 0.2, w / 2, h / 2, w * 0.62);
        g.addColorStop(0, 'rgba(255, 255, 220, 0.06)'); g.addColorStop(1, 'rgba(0, 0, 0, 0.35)');
        ctx.fillStyle = g; ctx.fillRect(0, 0, w, h);
    }, { gloss: 0.05 });
    top.receiveShadows = true; top.isPickable = false; top.parent = root;

    const add = (p, [x, z], w, d) => {
        const pos = new B.Vector3(x, 0, z);
        const pick = B.MeshBuilder.CreateBox(`pick-${p}`, { width: w, height: 0.1, depth: d }, scene);
        pick.position.copyFrom(pos);
        pick.isVisible = false; pick.metadata = { cell: p }; pick.parent = root;
        cells.set(p, { pos, pick });
    };
    add(DOMINOES.boneyard, DOMINOES.pilePos, 2.4, 1.8);
    for (let i = DOMINOES.chainStart; i <= DOMINOES.chainStart + 54; i++) add(i, DOMINOES.chainPos(i), 1.3, 1.3);
    const players = state.players ?? 2;
    for (let seat = 0; seat < players; seat++)
        for (let j = 0; j < DOMINOES.handSlots; j++) add(DOMINOES.handStart + seat * DOMINOES.handSlots + j, DOMINOES.handPos(seat, j, state), 0.74, 0.74);
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.42 }, markerLift: 0.2 };
}

// ── Crazy Eights: a kitchen table; the stock and discards in the middle, each seat's hand along its edge ─

/**
 * Layout shared with pieceVariants.js. Cells follow CrazyEightsRules: the stock, the top discard and the
 * suit called in the middle, the four suits to call below them, and 50 hand slots for each of four seats.
 * The viewer sits nearest the camera, the others round the table in turn order, as at Dominoes.
 */
export const CRAZY = handsLayout({ stock: 145, discard: 147, handStart: 200, handSlots: 50, perRow: 13, extra: { called: 149, suitStart: 160 } });

/** Gin Rummy: the stock, the discards and the knock spot in the middle, ten or eleven cards in each hand. */
export const GIN = handsLayout({ stock: 145, discard: 147, handStart: 200, handSlots: 11, perRow: 11, extra: { knock: 149 } });

/**
 * Hearts: four hands of thirteen, the trick in the middle with each card in front of the player who laid it,
 * the spot to pass cards on, and each player's tricks won in their left-hand corner of the table.
 * Cells follow HeartsRules.
 */
export const HEARTS = (() => {
    const L = handsLayout({ stock: 158, discard: 159, handStart: 200, handSlots: 13, perRow: 13, extra: { trickStart: 140, wonStart: 150 } });
    const place = (seat, state) => [0, 1, 2, 3].find(p => L.handYaw(seat, state) === [0, Math.PI / 2, Math.PI, -Math.PI / 2][p]);
    L.place = place;
    L.trickPos = (seat, state) => [[0.6, -1.55], [-0.75, -0.4], [0.6, 0.75], [1.95, -0.4]][place(seat, state)];
    L.wonPos = (seat, state) => [[-7.3, -5.5], [-7.3, 5.5], [7.3, 5.5], [7.3, -5.5]][place(seat, state)];
    L.stockPos = [-2.35, 0.35]; // the pass spot
    L.discardPos = [-2.35, 0.35];
    return L;
})();

/**
 * Mahjong: a square table, the wall a ring of stacks in the middle, each seat's discards in rows in front of
 * the wall, its claimed sets and flowers in front of its hand, and its hand along its edge. The viewer sits
 * nearest the camera, the next player in turn (play goes anticlockwise) on the right. Cells follow MahjongRules.
 */
export const MAHJONG = (() => {
    const L = {
        discardStart: 200, discardSlots: 30, handStart: 320, handSlots: 14, meldStart: 380, meldSlots: 16,
        flowerStart: 450, flowerSlots: 8, spot: 490, wall: 491, dealerCell: 2, roundCell: 3, concealedStart: 36,
        half: 11.8,
    };
    L.place = (seat, state) => (seat - ((state.viewer ?? 1) - 1) + 4) % 4;
    /** The way a tile lies for its holder: its top away from them (and a standing tile's face towards them). */
    L.yaw = place => [0, -Math.PI / 2, Math.PI, Math.PI / 2][place];
    /** A point `along` to the holder's right and `out` from the middle towards them, on the table. */
    L.at = (place, along, out) => [[along, -out], [out, along], [-along, out], [-out, -along]][place];
    L.isHand = i => i >= L.handStart && i < L.handStart + 4 * L.handSlots;
    L.isDiscard = i => i >= L.discardStart && i < L.discardStart + 4 * L.discardSlots;
    L.isMeld = i => i >= L.meldStart && i < L.meldStart + 4 * L.meldSlots;
    L.isFlower = i => i >= L.flowerStart && i < L.flowerStart + 4 * L.flowerSlots;
    L.seatOf = i => L.isHand(i) ? Math.floor((i - L.handStart) / L.handSlots)
        : L.isDiscard(i) ? Math.floor((i - L.discardStart) / L.discardSlots)
        : L.isMeld(i) ? Math.floor((i - L.meldStart) / L.meldSlots)
        : L.isFlower(i) ? Math.floor((i - L.flowerStart) / L.flowerSlots) : -1;
    // Tiles are 0.8 wide and 1.08 deep; the corners are kept clear of the next seat's sets and flowers.
    L.handPos = (place, slot) => L.at(place, (slot - 6.5) * 0.86, 10.3);
    L.discardPos = (place, k) => L.at(place, ((k % 7) - 3) * 0.84, 4.02 + Math.floor(k / 7) * 1.12);
    L.meldPos = (place, slot) => L.at(place, 7.4 - Math.floor(slot / 4) * (3 * 0.82 + 0.32) - (slot % 4) * 0.82, 8.8);
    L.flowerPos = (place, j) => L.at(place, -9.8 + j * 0.82, 8.8);
    return L;
})();

/**
 * Whist: as Hearts, with the turned-up trump card on the mat where the pass spot is (and no discard pile).
 * Cells follow WhistRules: the trick from 140, tricks won from 150, the trump card at 158.
 */
export const WHIST = (() => {
    const L = handsLayout({ stock: 158, discard: 159, handStart: 200, handSlots: 13, perRow: 13, extra: { trickStart: 140, wonStart: 150 } });
    L.trickPos = HEARTS.trickPos;
    L.wonPos = HEARTS.wonPos;
    L.stockPos = [-2.35, 0.35]; // the trump card
    L.discardPos = [-2.35, 0.35];
    return L;
})();

/**
 * Cribbage: the stock, the starter and the crib on the mat, a spot to play on, each player's played cards
 * between their hand and the mat, the crib once shown, and a pegboard down the right of the table.
 */
export const CRIB = (() => {
    const L = handsLayout({ stock: 145, discard: 147, handStart: 200, handSlots: 6, perRow: 6, extra: { crib: 149, play: 151, cribShow: 160, pegStart: 170, playedStart: 220 } });
    // Played cards lie face up in a row in front of their player, spread so each shows whole.
    L.playedPos = (seat, slot, state) => {
        const near = L.handYaw(seat, state) === 0, x = (slot - 1.5) * 1.18;
        return near ? [x, -1.95, 0] : [-x, 2.3, 0];
    };
    L.cribShowPos = slot => [3.3 + (slot % 2) * 1.18, slot < 2 ? 0.35 : -1.3];
    L.playPos = [-2.6, 0.35];
    L.cribPos = [2.6, 0.35];
    L.pegboard = [7.35, 0];
    // A hole on the pegboard for a score, relative to the board's centre: each player has three lanes of
    // 40 (up, down, up), and 121 is the game hole at the far end.
    L.hole = (seat, score) => {
        if (score <= 0) return [seat === 0 ? -0.36 : 0.36, -5.35];
        if (score >= 121) return [0, 5.45];
        const lane = Math.floor((score - 1) / 40), k = (score - 1) % 40;
        const z = -4.68 + (lane % 2 === 0 ? k : 39 - k) * 0.24;
        const x = (seat === 0 ? -0.54 : 0.18) + lane * 0.18;
        return [x, z];
    };
    return L;
})();

/**
 * A layout for card games played from the hand: each seat's hand along its own edge in rows of `perRow`,
 * the viewer nearest the camera and the others round the table in turn order, as at Dominoes.
 */
function handsLayout({ stock, discard, handStart, handSlots, perRow, extra }) {
    const place = (seat, state) => {
        const players = state.players ?? 2, viewer = (state.viewer ?? 1) - 1;
        const r = (seat - viewer + players) % players;
        return players === 2 ? r * 2 : r;
    };
    // Each card overlaps the one before so its corner index shows.
    const handPos = (seat, slot, state) => {
        const row = Math.floor(slot / perRow), k = slot % perRow, along = (k - (perRow - 1) / 2) * 0.74, lift = k * 0.004;
        switch (place(seat, state)) {
            case 0: return [along, -4.0 - row * 1.7, lift];
            case 2: return [-along, 4.0 + row * 1.7, lift];
            case 1: return [-6.2 - row * 1.7, along, lift];
            default: return [6.2 + row * 1.7, -along, lift];
        }
    };
    const handYaw = (seat, state) => [0, Math.PI / 2, Math.PI, -Math.PI / 2][place(seat, state)] ?? 0; // the card's top away from its holder
    const seatOf = i => Math.floor((i - handStart) / handSlots);
    const isHand = i => i >= handStart && i < handStart + 4 * handSlots;
    return { stock, discard, handStart, handSlots, handPos, handYaw, seatOf, isHand, ...extra, suitPos: s => [(s - 1.5) * 1.05, -1.75], stockPos: [-0.9, 0.35], discardPos: [0.9, 0.35], spotPos: [2.5, 0.35] };
}

/** A card table with a mat in the middle for the piles, and each seat's hand along its edge (see `handsLayout`). */
function handsTable(B, scene, mats, state, L, { name, wood, cloth, mat, spots }) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const W = 16.4, D = 12.6, res = 90;
    const frame = B.MeshBuilder.CreateBox(`${name}-frame`, { width: W + 0.5, height: 0.3, depth: D + 0.5 }, scene);
    frame.position.y = -0.16;
    frame.material = mats.wood(`${name}-frame`, wood[0], wood[1], 1930, 0.5);
    frame.receiveShadows = true; frame.isPickable = false; frame.parent = root;
    const top = B.MeshBuilder.CreateGround(`${name}-top`, { width: W, height: D }, scene);
    top.position.y = 0.001;
    const px = (x, z) => [(x + W / 2) * res, (D / 2 - z) * res];
    top.material = mats.canvas(`${name}-top`, Math.round(W * res), Math.round(D * res), (ctx, w, h) => {
        cloth(ctx, w, h);
        // A cream mat in the middle for the piles.
        const [mx, my] = px(-3.2, 1.6);
        ctx.fillStyle = 'rgba(250, 244, 228, 0.92)'; ctx.beginPath(); ctx.roundRect(mx, my, 7.6 * res, 4.2 * res, 30); ctx.fill();
        ctx.strokeStyle = 'rgba(120, 60, 30, 0.5)'; ctx.lineWidth = 5; ctx.stroke();
        for (const [x, z] of [L.stockPos, L.discardPos]) {
            const [sx, sy] = px(x - 0.55, z + 0.75);
            ctx.strokeStyle = 'rgba(120, 60, 30, 0.4)'; ctx.lineWidth = 4; ctx.beginPath(); ctx.roundRect(sx, sy, 1.1 * res, 1.5 * res, 10); ctx.stroke();
        }
        mat(ctx, px, res);
    }, { gloss: 0.12 });
    top.receiveShadows = true; top.isPickable = false; top.parent = root;

    const add = (p, [x, z, y = 0], w, d) => {
        const pos = new B.Vector3(x, y, z);
        const pick = B.MeshBuilder.CreateBox(`pick-${p}`, { width: w, height: 0.02, depth: d }, scene);
        pick.position.set(x, 0.005, z);
        pick.isVisible = false; pick.metadata = { cell: p }; pick.parent = root;
        cells.set(p, { pos, pick });
    };
    add(L.stock, L.stockPos, 1.1, 1.5);
    add(L.discard, L.discardPos, 1.1, 1.5);
    for (const [cell, pos, w, d] of spots) add(cell, pos, w, d);
    const players = state.players ?? 2;
    for (let seat = 0; seat < players; seat++)
        for (let j = 0; j < L.handSlots; j++) {
            const side = L.handYaw(seat, state) % Math.PI !== 0;
            add(L.handStart + seat * L.handSlots + j, L.handPos(seat, j, state), side ? 1.5 : 0.74, side ? 0.74 : 1.5);
        }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.55 }, markerLift: 0.05 };
}

/** A big suit or word in a ring on the mat, for a spot to click. */
function matRing(ctx, cx, cy, r, text, colour, size) {
    ctx.strokeStyle = 'rgba(120, 60, 30, 0.45)'; ctx.lineWidth = 4;
    ctx.beginPath(); ctx.arc(cx, cy, r, 0, Math.PI * 2); ctx.stroke();
    ctx.fillStyle = colour;
    ctx.font = `600 ${Math.round(size)}px "Segoe UI Symbol", "Segoe UI", system-ui, sans-serif`;
    ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.fillText(text, cx, cy + 2);
}

// ── Crazy Eights: a red-and-cream oilcloth kitchen table, with the four suits to call on the mat ─

function buildCrazyEights(B, scene, mats, state) {
    const L = CRAZY;
    return handsTable(B, scene, mats, state, L, {
        name: 'c8', wood: ['#7a5230', '#3e2614'],
        cloth: (ctx, w, h) => {
            // A red-and-cream oilcloth, as on a 1940s kitchen table.
            ctx.fillStyle = '#f1e6cf'; ctx.fillRect(0, 0, w, h);
            const sq = 60;
            for (let y = 0; y < h; y += sq) for (let x = 0; x < w; x += sq) {
                if (((x + y) / sq) % 2 === 0) { ctx.fillStyle = 'rgba(178, 40, 40, 0.55)'; ctx.fillRect(x, y, sq, sq); }
            }
            ctx.fillStyle = 'rgba(178, 40, 40, 0.18)';
            for (let y = 0; y < h; y += sq) ctx.fillRect(0, y + sq / 2 - 6, w, 12);
            for (let x = 0; x < w; x += sq) ctx.fillRect(x + sq / 2 - 6, 0, 12, h);
            const g = ctx.createRadialGradient(w / 2, h / 2, h * 0.2, w / 2, h / 2, w * 0.62);
            g.addColorStop(0, 'rgba(255, 250, 230, 0.12)'); g.addColorStop(1, 'rgba(60, 30, 10, 0.35)');
            ctx.fillStyle = g; ctx.fillRect(0, 0, w, h);
        },
        mat: (ctx, px, res) => ['♠', '♥', '♦', '♣'].forEach((suit, s) => {
            const [cx, cy] = px(...L.suitPos(s));
            matRing(ctx, cx, cy, 0.4 * res, suit, s === 1 || s === 2 ? '#b8282e' : '#1e1e1e', 0.5 * res);
        }),
        spots: [[L.called, L.spotPos, 0.9, 0.9], ...[0, 1, 2, 3].map(s => [L.suitStart + s, L.suitPos(s), 0.85, 0.85])],
    });
}

// ── Hearts: a walnut card table with a burgundy felt top, for a four-handed game ─

function buildHearts(B, scene, mats, state) {
    const L = HEARTS;
    const spots = [];
    for (let seat = 0; seat < 4; seat++) {
        spots.push([L.trickStart + seat, L.trickPos(seat, state), 1.1, 1.5]);
        spots.push([L.wonStart + seat, L.wonPos(seat, state), 1.1, 1.5]);
    }
    return handsTable(B, scene, mats, state, L, {
        name: 'hearts', wood: ['#5a3420', '#2a160c'],
        cloth: (ctx, w, h) => {
            // Burgundy felt, as on a card table in a Gilded Age parlour.
            ctx.fillStyle = '#6a1a26'; ctx.fillRect(0, 0, w, h);
            for (let k = 0; k < 16000; k++) { ctx.fillStyle = k % 2 ? 'rgba(0, 0, 0, 0.07)' : 'rgba(255, 220, 220, 0.04)'; ctx.fillRect((k * 7919) % w, (k * 104729) % h, 2, 2); }
            const g = ctx.createRadialGradient(w / 2, h / 2, h * 0.2, w / 2, h / 2, w * 0.62);
            g.addColorStop(0, 'rgba(255, 230, 200, 0.08)'); g.addColorStop(1, 'rgba(0, 0, 0, 0.4)');
            ctx.fillStyle = g; ctx.fillRect(0, 0, w, h);
        },
        mat: (ctx, px, res) => {
            // The pass spot, and a faint heart where the trick is played.
            const [cx, cy] = px(...L.stockPos);
            ctx.fillStyle = '#7a4a2a'; ctx.font = `600 ${Math.round(0.26 * res)}px "Segoe UI", system-ui, sans-serif`;
            ctx.textAlign = 'center'; ctx.fillText('PASS', cx, cy - 0.95 * res);
            const [hx, hy] = px(0.6, -0.4);
            ctx.fillStyle = 'rgba(184, 40, 46, 0.12)'; ctx.font = `${Math.round(2.4 * res)}px "Segoe UI Symbol", serif`;
            ctx.textBaseline = 'middle'; ctx.fillText('♥', hx, hy);
        },
        spots,
    });
}

// ── Mahjong: a square table with a green cloth, in a 1920s Shanghai salon ─

function buildMahjong(B, scene, mats, state) {
    const L = MAHJONG;
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const S = 2 * L.half, res = 64;
    const frame = B.MeshBuilder.CreateBox('mj-frame', { width: S + 0.9, height: 0.34, depth: S + 0.9 }, scene);
    frame.position.y = -0.18;
    frame.material = mats.wood('mj-frame', '#5a2216', '#2a0e08', 1930, 0.55);
    frame.receiveShadows = true; frame.isPickable = false; frame.parent = root;
    // A raised lip round the edge, as on a mahjong table, so tiles don't slide off.
    for (const [w, d, x, z] of [[S + 0.9, 0.3, 0, S / 2 + 0.3], [S + 0.9, 0.3, 0, -S / 2 - 0.3], [0.3, S + 0.9, S / 2 + 0.3, 0], [0.3, S + 0.9, -S / 2 - 0.3, 0]]) {
        const lip = B.MeshBuilder.CreateBox('mj-lip', { width: w, height: 0.22, depth: d }, scene);
        lip.position.set(x, 0.09, z);
        lip.material = frame.material; lip.isPickable = false; lip.parent = root;
    }
    const top = B.MeshBuilder.CreateGround('mj-top', { width: S, height: S }, scene);
    top.position.y = 0.001;
    const px = (x, z) => [(x + S / 2) * res, (S / 2 - z) * res];
    top.material = mats.canvas('mj-top', S * res, S * res, (ctx, w, h) => {
        // Green wool cloth with a faint weave, darker towards the edges.
        ctx.fillStyle = '#1f5a40'; ctx.fillRect(0, 0, w, h);
        for (let k = 0; k < 22000; k++) { ctx.fillStyle = k % 2 ? 'rgba(0, 0, 0, 0.07)' : 'rgba(220, 255, 230, 0.035)'; ctx.fillRect((k * 7919) % w, (k * 104729) % h, 2, 2); }
        const g = ctx.createRadialGradient(w / 2, h / 2, h * 0.15, w / 2, h / 2, w * 0.7);
        g.addColorStop(0, 'rgba(255, 245, 210, 0.08)'); g.addColorStop(1, 'rgba(0, 0, 0, 0.45)');
        ctx.fillStyle = g; ctx.fillRect(0, 0, w, h);
        // A gold key-fret border, and a square marked out for the wall.
        ctx.strokeStyle = 'rgba(214, 178, 96, 0.5)'; ctx.lineWidth = 5;
        ctx.strokeRect(30, 30, w - 60, h - 60);
        ctx.strokeRect(44, 44, w - 88, h - 88);
        const [wx, wy] = px(-3.45, 3.45);
        ctx.strokeStyle = 'rgba(214, 178, 96, 0.35)'; ctx.lineWidth = 4; ctx.strokeRect(wx, wy, 6.9 * res, 6.9 * res);
        const [cx, cy] = px(0, 0);
        ctx.fillStyle = 'rgba(240, 220, 170, 0.75)'; ctx.font = `600 ${Math.round(0.3 * res)}px "Segoe UI", system-ui, sans-serif`;
        ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.fillText('DISCARD', cx, cy + 1.3 * res);
    }, { gloss: 0.08 });
    top.receiveShadows = true; top.isPickable = false; top.parent = root;

    const add = (p, [x, z], w, d, y = 0) => {
        const pick = B.MeshBuilder.CreateBox(`pick-${p}`, { width: w, height: 0.02, depth: d }, scene);
        pick.position.set(x, 0.005, z);
        pick.isVisible = false; pick.metadata = { cell: p }; pick.parent = root;
        cells.set(p, { pos: new B.Vector3(x, y, z), pick });
    };
    add(L.spot, [0, 0], 2.6, 2.6);
    add(L.wall, [0, 0], 0.1, 0.1);
    for (let seat = 0; seat < 4; seat++) {
        const place = L.place(seat, state), side = place % 2 === 1;
        const box = (w, d) => side ? [d, w] : [w, d];
        for (let j = 0; j < L.handSlots; j++) add(L.handStart + seat * L.handSlots + j, L.handPos(place, j), ...box(0.84, 1.1));
        for (let k = 0; k < L.discardSlots; k++) add(L.discardStart + seat * L.discardSlots + k, L.discardPos(place, k), ...box(0.82, 1.1));
        for (let k = 0; k < L.meldSlots; k++) add(L.meldStart + seat * L.meldSlots + k, L.meldPos(place, k), ...box(0.8, 1.1));
        for (let j = 0; j < L.flowerSlots; j++) add(L.flowerStart + seat * L.flowerSlots + j, L.flowerPos(place, j), ...box(0.8, 1.1));
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.6 }, markerLift: 0.58 };
}

// ── Whist: a mahogany card table with green baize, in a Regency gentlemen's club ─

function buildWhist(B, scene, mats, state) {
    const L = WHIST;
    const spots = [];
    for (let seat = 0; seat < 4; seat++) {
        spots.push([L.trickStart + seat, L.trickPos(seat, state), 1.1, 1.5]);
        spots.push([L.wonStart + seat, L.wonPos(seat, state), 1.1, 1.5]);
    }
    return handsTable(B, scene, mats, state, L, {
        name: 'whist', wood: ['#6a2a18', '#32120a'],
        cloth: (ctx, w, h) => {
            ctx.fillStyle = '#245a34'; ctx.fillRect(0, 0, w, h);
            for (let k = 0; k < 16000; k++) { ctx.fillStyle = k % 2 ? 'rgba(0, 0, 0, 0.07)' : 'rgba(255, 255, 220, 0.04)'; ctx.fillRect((k * 7919) % w, (k * 104729) % h, 2, 2); }
            // A tooled gilt border, as on a Georgian card table.
            ctx.strokeStyle = 'rgba(214, 178, 96, 0.55)'; ctx.lineWidth = 6; ctx.strokeRect(40, 40, w - 80, h - 80);
            const g = ctx.createRadialGradient(w / 2, h / 2, h * 0.2, w / 2, h / 2, w * 0.62);
            g.addColorStop(0, 'rgba(255, 240, 200, 0.08)'); g.addColorStop(1, 'rgba(0, 0, 0, 0.4)');
            ctx.fillStyle = g; ctx.fillRect(0, 0, w, h);
        },
        mat: (ctx, px, res) => {
            const [cx, cy] = px(...L.stockPos);
            ctx.fillStyle = '#7a4a2a'; ctx.font = `600 ${Math.round(0.26 * res)}px "Segoe UI", system-ui, sans-serif`;
            ctx.textAlign = 'center'; ctx.fillText('TRUMPS', cx, cy - 0.95 * res);
        },
        spots,
    });
}

// ── Belot: Whist's layout on a green cloth with an embroidered red border, each player's call by their tricks ─

function buildBelot(B, scene, mats, state) {
    const L = WHIST;
    const spots = [];
    for (let seat = 0; seat < 4; seat++) {
        spots.push([L.trickStart + seat, L.trickPos(seat, state), 1.1, 1.5]);
        spots.push([L.wonStart + seat, L.wonPos(seat, state), 1.1, 1.5]);
        const [x, z] = L.wonPos(seat, state);
        spots.push([160 + seat, [x * 0.76, z], 1.5, 0.82]); // the call
    }
    return handsTable(B, scene, mats, state, L, {
        name: 'belot', wood: ['#4a2e1a', '#22140a'],
        cloth: (ctx, w, h) => {
            ctx.fillStyle = '#1f5a3a'; ctx.fillRect(0, 0, w, h);
            for (let k = 0; k < 16000; k++) { ctx.fillStyle = k % 2 ? 'rgba(0, 0, 0, 0.07)' : 'rgba(220, 255, 230, 0.04)'; ctx.fillRect((k * 7919) % w, (k * 104729) % h, 2, 2); }
            // An embroidered border of red and black cross-stitch, as on Balkan folk cloths.
            const m = Math.round(h * 0.04), step = Math.round(h * 0.03);
            for (const y0 of [m, h - m - step]) for (let x = m; x < w - m; x += step) {
                ctx.fillStyle = (x / step) % 3 < 1 ? '#1a1a1a' : '#b3202a';
                ctx.beginPath(); ctx.moveTo(x + step / 2, y0); ctx.lineTo(x + step, y0 + step / 2); ctx.lineTo(x + step / 2, y0 + step); ctx.lineTo(x, y0 + step / 2); ctx.closePath(); ctx.fill();
            }
            const g = ctx.createRadialGradient(w / 2, h / 2, h * 0.2, w / 2, h / 2, w * 0.62);
            g.addColorStop(0, 'rgba(230, 255, 240, 0.06)'); g.addColorStop(1, 'rgba(0, 0, 0, 0.4)');
            ctx.fillStyle = g; ctx.fillRect(0, 0, w, h);
        },
        mat: () => {},
        spots,
    });
}

// ── Baloot: Whist's layout on a carpet-red cloth with a Sadu border, each player's call by their tricks ─

function buildBaloot(B, scene, mats, state) {
    const L = WHIST;
    const spots = [];
    for (let seat = 0; seat < 4; seat++) {
        spots.push([L.trickStart + seat, L.trickPos(seat, state), 1.1, 1.5]);
        spots.push([L.wonStart + seat, L.wonPos(seat, state), 1.1, 1.5]);
        const [x, z] = L.wonPos(seat, state);
        spots.push([160 + seat, [x * 0.76, z], 1.5, 0.82]); // the call
    }
    return handsTable(B, scene, mats, state, L, {
        name: 'baloot', wood: ['#5a3418', '#2a160a'],
        cloth: (ctx, w, h) => {
            ctx.fillStyle = '#7d1f1a'; ctx.fillRect(0, 0, w, h);
            for (let k = 0; k < 16000; k++) { ctx.fillStyle = k % 2 ? 'rgba(0, 0, 0, 0.08)' : 'rgba(255, 220, 190, 0.04)'; ctx.fillRect((k * 7919) % w, (k * 104729) % h, 2, 2); }
            // A woven Sadu border: bands of black, white and red with a row of diamonds.
            const band = Math.round(h * 0.055);
            for (const [y0, flip] of [[Math.round(h * 0.03), 1], [h - Math.round(h * 0.03) - band, -1]]) {
                ctx.fillStyle = '#1b1210'; ctx.fillRect(0, y0, w, band);
                ctx.fillStyle = '#efe4cf';
                for (let x = 0; x < w; x += band) {
                    ctx.beginPath(); ctx.moveTo(x + band / 2, y0 + 4); ctx.lineTo(x + band - 4, y0 + band / 2); ctx.lineTo(x + band / 2, y0 + band - 4); ctx.lineTo(x + 4, y0 + band / 2); ctx.closePath(); ctx.fill();
                }
                ctx.fillStyle = '#c98a2b'; ctx.fillRect(0, flip > 0 ? y0 + band : y0 - 6, w, 6);
            }
            const g = ctx.createRadialGradient(w / 2, h / 2, h * 0.2, w / 2, h / 2, w * 0.62);
            g.addColorStop(0, 'rgba(255, 230, 200, 0.06)'); g.addColorStop(1, 'rgba(0, 0, 0, 0.42)');
            ctx.fillStyle = g; ctx.fillRect(0, 0, w, h);
        },
        mat: (ctx, px, res) => {
            const [cx, cy] = px(...L.stockPos);
            ctx.fillStyle = '#7a4a2a'; ctx.font = `600 ${Math.round(0.22 * res)}px "Segoe UI", system-ui, sans-serif`;
            ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
            ctx.fillText('BUY', cx, cy - 0.95 * res);
        },
        spots,
    });
}

// ── Spades: Whist's layout on a blue card-table top in a family den, with each player's bid by their tricks ─

function buildSpades(B, scene, mats, state) {
    const L = WHIST;
    const spots = [];
    for (let seat = 0; seat < 4; seat++) {
        spots.push([L.trickStart + seat, L.trickPos(seat, state), 1.1, 1.5]);
        spots.push([L.wonStart + seat, L.wonPos(seat, state), 1.1, 1.5]);
        const [x, z] = L.wonPos(seat, state);
        spots.push([160 + seat, [x * 0.76, z], 1.5, 0.82]); // the bid
    }
    return handsTable(B, scene, mats, state, L, {
        name: 'spades', wood: ['#3c2a1e', '#1c120a'],
        cloth: (ctx, w, h) => {
            ctx.fillStyle = '#1f3f66'; ctx.fillRect(0, 0, w, h);
            for (let k = 0; k < 16000; k++) { ctx.fillStyle = k % 2 ? 'rgba(0, 0, 0, 0.07)' : 'rgba(220, 235, 255, 0.04)'; ctx.fillRect((k * 7919) % w, (k * 104729) % h, 2, 2); }
            const g = ctx.createRadialGradient(w / 2, h / 2, h * 0.2, w / 2, h / 2, w * 0.62);
            g.addColorStop(0, 'rgba(230, 240, 255, 0.08)'); g.addColorStop(1, 'rgba(0, 0, 0, 0.4)');
            ctx.fillStyle = g; ctx.fillRect(0, 0, w, h);
        },
        mat: (ctx, px, res) => {
            const [cx, cy] = px(...L.stockPos);
            ctx.fillStyle = '#1d1d1d'; ctx.font = `${Math.round(0.9 * res)}px "Segoe UI Symbol", "Segoe UI", system-ui, sans-serif`;
            ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.fillText('♠', cx, cy);
            ctx.fillStyle = '#7a4a2a'; ctx.font = `600 ${Math.round(0.22 * res)}px "Segoe UI", system-ui, sans-serif`;
            ctx.fillText('TRUMPS', cx, cy - 0.95 * res);
        },
        spots,
    });
}

// ── Cribbage: an oak pub table, with a long pegboard ─

function buildCribbage(B, scene, mats, state) {
    const L = CRIB;
    const spots = [[L.play, L.playPos, 1.2, 1.2], [L.crib, L.cribPos, 1.1, 1.5]];
    for (let s = 0; s < 4; s++) spots.push([L.cribShow + s, L.cribShowPos(s), 1.1, 1.5]);
    for (let seat = 0; seat < 2; seat++)
        for (let j = 0; j < 4; j++) spots.push([L.playedStart + seat * 4 + j, L.playedPos(seat, j, state), 1.1, 1.5]);
    for (let p = 0; p < 4; p++) spots.push([L.pegStart + p, [L.pegboard[0], L.pegboard[1], 0], 0.1, 0.1]);
    const table = handsTable(B, scene, mats, state, L, {
        name: 'crib', wood: ['#6a4426', '#33200f'],
        cloth: (ctx, w, h) => {
            // Scrubbed oak boards.
            ctx.fillStyle = '#a77a4a'; ctx.fillRect(0, 0, w, h);
            for (let y = 0; y < h; y += 120) {
                ctx.fillStyle = `rgba(${90 + (y / 120 % 3) * 10}, 60, 30, 0.18)`; ctx.fillRect(0, y, w, 120);
                ctx.strokeStyle = 'rgba(50, 30, 12, 0.45)'; ctx.lineWidth = 3; ctx.beginPath(); ctx.moveTo(0, y); ctx.lineTo(w, y); ctx.stroke();
                for (let k = 0; k < 14; k++) {
                    ctx.strokeStyle = 'rgba(70, 44, 20, 0.15)'; ctx.lineWidth = 1.5;
                    const yy = y + 8 + k * 8; ctx.beginPath(); ctx.moveTo(0, yy);
                    for (let x = 0; x < w; x += 60) ctx.lineTo(x, yy + Math.sin((x + y * 7) / 210) * 3);
                    ctx.stroke();
                }
            }
            const g = ctx.createRadialGradient(w / 2, h / 2, h * 0.2, w / 2, h / 2, w * 0.62);
            g.addColorStop(0, 'rgba(255, 236, 200, 0.12)'); g.addColorStop(1, 'rgba(30, 16, 6, 0.4)');
            ctx.fillStyle = g; ctx.fillRect(0, 0, w, h);
        },
        mat: (ctx, px, res) => {
            const [cx, cy] = px(...L.playPos);
            matRing(ctx, cx, cy, 0.55 * res, 'PLAY', '#5a3a1a', 0.26 * res);
            const [kx, ky] = px(L.cribPos[0] - 0.55, L.cribPos[1] + 0.75);
            ctx.strokeStyle = 'rgba(120, 60, 30, 0.4)'; ctx.lineWidth = 4; ctx.beginPath(); ctx.roundRect(kx, ky, 1.1 * res, 1.5 * res, 10); ctx.stroke();
            ctx.fillStyle = '#5a3a1a'; ctx.font = `600 ${Math.round(0.2 * res)}px system-ui, sans-serif`; ctx.textAlign = 'center';
            ctx.fillText('CRIB', kx + 0.55 * res, ky - 0.1 * res);
        },
        spots,
    });
    // The pegboard: a long board of light wood, two tracks of three lanes, red for X and blue for O.
    const [bx, bz] = L.pegboard, BW = 1.5, BD = 11.4, bres = 120;
    const block = B.MeshBuilder.CreateBox('crib-pegboard', { width: BW, height: 0.16, depth: BD }, scene);
    block.position.set(bx, 0.08, bz);
    block.material = mats.wood('crib-pegboard', '#c89a62', '#8a5a2a', 1121, 0.35);
    block.receiveShadows = true; block.isPickable = false; block.parent = table.root;
    const board = B.MeshBuilder.CreateGround('crib-pegboard-top', { width: BW, height: BD }, scene);
    board.position.set(bx, 0.162, bz);
    board.material = mats.canvas('crib-pegboard-top', Math.round(BW * bres), Math.round(BD * bres), (ctx, w, h) => {
        ctx.fillStyle = '#d8b27a'; ctx.fillRect(0, 0, w, h);
        for (let i = 0; i < 30; i++) {
            const x = (i / 30) * w + Math.sin(i * 7.3) * 4;
            ctx.strokeStyle = 'rgba(120, 80, 40, 0.14)'; ctx.lineWidth = 2; ctx.beginPath(); ctx.moveTo(x, 0); ctx.lineTo(x + Math.sin(i) * 6, h); ctx.stroke();
        }
        const hx = (x, z) => [(x + BW / 2) * bres, (BD / 2 - z) * bres];
        for (const seat of [0, 1]) {
            ctx.fillStyle = seat === 0 ? 'rgba(180, 40, 40, 0.25)' : 'rgba(40, 70, 170, 0.25)';
            const [x0] = hx(seat === 0 ? -0.64 : 0.08, 0);
            ctx.fillRect(x0, hx(0, 5.0)[1], 0.56 * bres, (4.68 + 5.0) * bres);
            for (let s = 0; s <= 121; s++) {
                if (s === 121 && seat === 1) continue;
                const [x, y] = hx(...L.hole(seat, s));
                ctx.fillStyle = '#2a1a0c'; ctx.beginPath(); ctx.arc(x, y, s === 121 ? 7 : 4.5, 0, Math.PI * 2); ctx.fill();
            }
        }
        ctx.fillStyle = '#5a3a1a'; ctx.font = '600 22px system-ui, sans-serif'; ctx.textAlign = 'center';
        for (const [s, label] of [[30, '30'], [60, '60'], [90, '90'], [120, '120']]) {
            const [x, y] = hx(0, L.hole(0, s)[1]);
            ctx.fillText(label, x, y + 8);
        }
    }, { gloss: 0.3 });
    board.receiveShadows = true; board.isPickable = false; board.parent = table.root;
    return table;
}

// ── Gin Rummy: green baize in a 1930s railway club car, with a spot on the mat to knock on ─

function buildGinRummy(B, scene, mats, state) {
    const L = GIN;
    return handsTable(B, scene, mats, state, L, {
        name: 'gin', wood: ['#5a2e1a', '#2a140a'],
        cloth: (ctx, w, h) => {
            ctx.fillStyle = '#1f5a3c'; ctx.fillRect(0, 0, w, h);
            for (let i = 0; i < 9000; i++) {
                ctx.fillStyle = Math.random() < 0.5 ? 'rgba(255, 255, 255, 0.035)' : 'rgba(0, 0, 0, 0.05)';
                ctx.fillRect(Math.random() * w, Math.random() * h, 2, 2);
            }
            ctx.strokeStyle = 'rgba(214, 180, 96, 0.55)'; ctx.lineWidth = 6; ctx.strokeRect(30, 30, w - 60, h - 60);
            const g = ctx.createRadialGradient(w / 2, h / 2, h * 0.2, w / 2, h / 2, w * 0.62);
            g.addColorStop(0, 'rgba(255, 250, 230, 0.10)'); g.addColorStop(1, 'rgba(0, 0, 0, 0.35)');
            ctx.fillStyle = g; ctx.fillRect(0, 0, w, h);
        },
        mat: (ctx, px, res) => {
            const [cx, cy] = px(...L.spotPos);
            matRing(ctx, cx, cy, 0.55 * res, 'KNOCK', '#7a3a1a', 0.24 * res);
        },
        spots: [[L.knock, L.spotPos, 1.2, 1.2]],
    });
}

// ── Mahjong Solitaire: the Turtle on a lacquered table in a 1920s Shanghai salon ─

/**
 * The same geometry as MahjongSolitaireRules: a 24×24 grid (cell = row × 24 + column). The bottom layer is
 * rows 0–7, a cell per tile; the 6×6, 4×4 and 2×2 layers sit in blocks from row 9, and the top tile at row 9,
 * column 15. Each place is [x, y, z] in half-tiles across, half-tiles down the table and layers.
 */
export const MJ_SOLITAIRE = (() => {
    const N = 24, slots = new Map();
    [[2, 24], [6, 20], [4, 22], [2, 24], [2, 24], [4, 22], [6, 20], [2, 24]].forEach(([a, b], r) => {
        for (let x = a; x <= b; x += 2) slots.set(r * N + x / 2, [x, 2 * r, 0]);
    });
    slots.set(3 * N, [0, 7, 0]); slots.set(3 * N + 13, [26, 7, 0]); slots.set(3 * N + 14, [28, 7, 0]);
    [[6, 8, 2, 0], [4, 10, 4, 7], [2, 12, 6, 12]].forEach(([side, x0, y0, c0], k) => {
        for (let r = 0; r < side; r++) for (let c = 0; c < side; c++) slots.set((9 + r) * N + c0 + c, [x0 + 2 * c, y0 + 2 * r, k + 1]);
    });
    slots.set(9 * N + 15, [13, 7, 4]);
    const L = {
        N, slots, tileW: 0.8, tileD: 1.08, tileH: 0.54, gx: 0.41, gz: 0.555,
        /** [x, z, y] of the bottom of a place's tile; each layer up shifts a little up and left, as the tiles are drawn in print. */
        place(i) {
            const [x, y, z] = slots.get(i);
            return [(x + 1 - 15) * L.gx - z * 0.05, -(y + 1 - 8) * L.gz + z * 0.06, z * L.tileH];
        },
    };
    return L;
})();

function buildMahjongSolitaire(B, scene, mats) {
    const L = MJ_SOLITAIRE;
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const W = 30 * L.gx + 1.6, D = 16 * L.gz + 1.6, res = 64;
    const frame = B.MeshBuilder.CreateBox('mjs-frame', { width: W + 0.6, height: 0.34, depth: D + 0.6 }, scene);
    frame.position.y = -0.18;
    frame.material = mats.wood('mjs-frame', '#5a1a12', '#260a06', 1981, 0.6);
    frame.receiveShadows = true; frame.isPickable = false; frame.parent = root;
    const top = B.MeshBuilder.CreateGround('mjs-top', { width: W, height: D }, scene);
    top.position.y = 0.001;
    top.material = mats.canvas('mjs-top', Math.round(W * res), Math.round(D * res), (ctx, w, h) => {
        // Dark green cloth, lit in the middle, with a double gold border.
        ctx.fillStyle = '#1c4f3a'; ctx.fillRect(0, 0, w, h);
        for (let k = 0; k < 20000; k++) { ctx.fillStyle = k % 2 ? 'rgba(0, 0, 0, 0.07)' : 'rgba(220, 255, 230, 0.035)'; ctx.fillRect((k * 7919) % w, (k * 104729) % h, 2, 2); }
        const g = ctx.createRadialGradient(w / 2, h / 2, h * 0.15, w / 2, h / 2, w * 0.6);
        g.addColorStop(0, 'rgba(255, 245, 210, 0.1)'); g.addColorStop(1, 'rgba(0, 0, 0, 0.45)');
        ctx.fillStyle = g; ctx.fillRect(0, 0, w, h);
        ctx.strokeStyle = 'rgba(214, 178, 96, 0.5)'; ctx.lineWidth = 5;
        ctx.strokeRect(24, 24, w - 48, h - 48);
        ctx.strokeRect(38, 38, w - 76, h - 76);
    }, { gloss: 0.08 });
    top.receiveShadows = true; top.isPickable = false; top.parent = root;

    // The tiles themselves take the clicks (a place taken empty must not hide the tile beneath it), so these are
    // only thin boxes under the bottom layer.
    for (const i of L.slots.keys()) {
        const [x, z, y] = L.place(i);
        const lift = new B.Vector3(x, y + L.tileH, z);
        const pick = B.MeshBuilder.CreateBox(`pick-${i}`, { width: L.tileW, height: 0.02, depth: L.tileD }, scene);
        pick.position.set(x, 0.005, z);
        pick.isVisible = false; pick.isPickable = false; pick.metadata = { cell: i }; pick.parent = root;
        cells.set(i, { pos: new B.Vector3(x, y, z), pick, marker: lift, hover: lift });
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.55 }, markerLift: 0.01 };
}

// ── Klondike: a card table of blue-green baize, the stock, waste and foundations along the top ─

/**
 * The same geometry as KlondikeRules: a 20×20 grid (cell = row × 20 + column) of which 7 columns show.
 * Row 0 is the stock (column 0), the waste (1) and the foundations (3–6, ♠ ♥ ♦ ♣); rows 1–19 are
 * the columns of cards, each card a little further down the table and a little higher than the last.
 */
function cardTable(cols, size = 20, gap = 1.32, step = 0.34, rows = 18) {
    const t = {
        size, cols, gap, step, rows, lift: 0.016, topZ: 3.95, tableauZ: 2.15, cardW: 1.1, cardD: 1.5,
        /** [x, z, y] of a cell's card. */
        place(i) {
            const r = Math.floor(i / size), c = i % size, x = (c - (cols - 1) / 2) * t.gap;
            return r === 0 ? [x, t.topZ, 0] : [x, t.tableauZ - (r - 1) * t.step, (r - 1) * t.lift];
        },
    };
    return t;
}

export const KLONDIKE = cardTable(7);
/** FreeCell: the same table with eight columns; the free cells and foundations share the top row. */
export const FREECELL = cardTable(8);
/** Spider: ten columns on a 30-wide grid, closer together and longer, since its columns grow long. */
export const SPIDER = cardTable(10, 30, 1.2, 0.27, 24);
/** Golf: seven columns of five. */
export const GOLF = cardTable(7, 20, 1.32, 0.34, 5);

/**
 * Pyramid: seven rows, each card half-way between the two it rests on, each row a little lower down the
 * table and a little higher than the one before, so it covers the row above's lower part. The stock,
 * waste and the cards taken lie in a row beneath.
 */
const PYRAMID_CELLS = Array.from({ length: 7 }, (_, r) => Array.from({ length: r + 1 }, (_, k) => r * 20 + 6 - r + 2 * k)).flat();
export const PYRAMID = {
    size: 20, cols: 13, cardW: 1.1, cardD: 1.5, step: 0.62, topZ: 3.7, half: 0.62,
    place(i) {
        const r = Math.floor(i / 20), c = i % 20;
        if (r < 7) return [(c - 6) * PYRAMID.half, PYRAMID.topZ - r * PYRAMID.step, r * 0.016];
        return [{ 0: -4.3, 2: -3.0, 12: 4.3 }[c] ?? 0, PYRAMID.topZ - 6 * PYRAMID.step - 2.15, 0];
    },
    picks: [...PYRAMID_CELLS, 140, 142, 152],
    outlines: [[140, '↻'], [142], [152], [6]],
    width: 10.6, top: 3.7 + 0.75 + 0.45, bottom: 3.7 - 6 * 0.62 - 2.15 - 0.75 - 0.4,
};

/**
 * A card table for patience: baize in a mahogany rim, with outlines where the cards go. slots: the top
 * row's places, as [column, mark?] (the mark a suit for a foundation, ↻ for a stock).
 */
function buildCardTable(B, scene, mats, K, slots) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const W = K.width ?? K.cols * K.gap + 1.0, top = K.top ?? K.topZ + K.cardD / 2 + 0.45, bottom = K.bottom ?? K.tableauZ - K.rows * K.step - K.cardD / 2 - 0.35;
    const D = top - bottom, cz = (top + bottom) / 2, res = 100;

    const rim = B.MeshBuilder.CreateBox('kl-rim', { width: W + 0.5, height: 0.3, depth: D + 0.5 }, scene);
    rim.position.set(0, -0.16, cz);
    rim.material = mats.wood('kl-rim', '#5a2e1a', '#2a120a', 1907, 0.5);
    rim.receiveShadows = true; rim.isPickable = false; rim.parent = root;

    const felt = B.MeshBuilder.CreateGround('kl-felt', { width: W, height: D }, scene);
    felt.position.set(0, 0.001, cz);
    felt.material = mats.canvas(`kl-felt-${K.cols}-${K.size}-${K.rows ?? 'p'}`, Math.round(W * res), Math.round(D * res), (ctx, w, h) => {
        ctx.fillStyle = '#1d4a52'; ctx.fillRect(0, 0, w, h);
        for (let k = 0; k < 16000; k++) { ctx.fillStyle = Math.random() < 0.5 ? 'rgba(0, 0, 0, 0.07)' : 'rgba(255, 255, 255, 0.035)'; ctx.fillRect(Math.random() * w, Math.random() * h, 2, 2); }
        const g = ctx.createRadialGradient(w / 2, h * 0.45, h * 0.15, w / 2, h / 2, h * 0.75);
        g.addColorStop(0, 'rgba(255, 255, 230, 0.07)'); g.addColorStop(1, 'rgba(0, 0, 0, 0.35)');
        ctx.fillStyle = g; ctx.fillRect(0, 0, w, h);
        // Where the cards go: soft outlines, the foundations marked with their suits, the stock with a turn-over arrow.
        const px = (x, z) => [(x + W / 2) * res, (cz + D / 2 - z) * res];
        const slot = (x, z, mark, colour) => {
            const [sx, sy] = px(x - K.cardW / 2, z + K.cardD / 2), sw = K.cardW * res, sh = K.cardD * res, r = 10;
            ctx.strokeStyle = 'rgba(230, 240, 225, 0.35)'; ctx.lineWidth = 4;
            ctx.beginPath(); ctx.roundRect(sx, sy, sw, sh, r); ctx.stroke();
            if (!mark) return;
            ctx.fillStyle = colour; ctx.font = '600 70px "Segoe UI Symbol", "Segoe UI", system-ui, sans-serif';
            ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.fillText(mark, sx + sw / 2, sy + sh / 2);
        };
        const red = m => m === '♥' || m === '♦';
        if (K.outlines) {
            for (const [i, mark] of K.outlines) { const [x, z] = K.place(i); slot(x, z, mark, 'rgba(230, 240, 225, 0.33)'); }
        } else {
            for (const [c, mark] of slots) slot(K.place(c)[0], K.topZ, mark, red(mark) ? 'rgba(240, 150, 150, 0.4)' : 'rgba(230, 240, 225, 0.33)');
            for (let c = 0; c < K.cols; c++) slot(K.place(K.size + c)[0], K.tableauZ);
        }
    }, { gloss: 0.03 });
    felt.receiveShadows = true; felt.isPickable = false; felt.parent = root;

    // Pick areas: a whole card for the top row and for a column's first card; a strip for the cards below,
    // whose lower part the next card covers. Cards themselves are pickable too, and lie above these.
    const add = (i, full) => {
        const [x, z, y] = K.place(i);
        const pos = new B.Vector3(x, y, z);
        const d = full ? K.cardD : K.step;
        const pick = B.MeshBuilder.CreateBox(`pick-${i}`, { width: K.cardW, height: 0.02, depth: d }, scene);
        pick.position.set(x, 0.005, full ? z : z + K.cardD / 2 - d / 2);
        pick.isVisible = false; pick.metadata = { cell: i }; pick.parent = root;
        cells.set(i, { pos, pick });
    };
    if (K.picks) for (const i of K.picks) add(i, true);
    else {
        for (const [c] of slots) add(c, true);
        for (let r = 1; r < K.size; r++) for (let c = 0; c < K.cols; c++) add(r * K.size + c, r === 1);
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.5 }, markerLift: 0.03 };
}

// ── The Landlord's Game: Lizzie Magie's 1904 board, a ring of 40 spaces round a printed centre ─

/**
 * The same geometry as LandlordsGameRules: an 11×11 grid (cell = row × 11 + column) whose outer
 * ring is the track, space 0 (Mother Earth) at the bottom-right and play going clockwise. Inside:
 * the dice, the public treasury and each player's purse.
 */
export const LANDLORD = (() => {
    const N = 11;
    const cellOf = s => {
        s = ((s % 40) + 40) % 40;
        if (s <= 10) return 10 * N + (10 - s);
        if (s <= 20) return (10 - (s - 10)) * N;
        if (s <= 30) return s - 20;
        return (s - 30) * N + 10;
    };
    const ring = Array.from({ length: 40 }, (_, s) => cellOf(s));
    const spaceAt = i => ring.indexOf(i);
    const special = {
        0: ['corner', 'MOTHER EARTH', 'Wages $100'], 2: ['need', 'BREAD', 'Pay $5'], 4: ['trespass', 'NO TRESPASSING', 'Go to jail'],
        5: ['rail', 'RAILROAD', 'Fare $5'], 8: ['luxury', 'LUXURY', '$50'], 10: ['corner', 'JAIL', ''], 12: ['need', 'SHELTER', 'Pay $5'],
        15: ['rail', 'RAILROAD', 'Fare $5'], 17: ['franchise', 'LIGHT', 'Franchise $5'], 20: ['corner', 'PUBLIC PARK', 'Poorhouse'],
        22: ['need', 'COAL', 'Pay $5'], 25: ['rail', 'RAILROAD', 'Fare $5'], 27: ['franchise', 'WATER', 'Franchise $5'],
        30: ['corner', 'NO TRESPASSING', 'Go to jail'], 32: ['need', 'CLOTHING', 'Pay $5'], 35: ['rail', 'RAILROAD', 'Fare $5'],
        37: ['legacy', 'LEGACY', 'Receive $100'], 39: ['luxury', 'LUXURY', '$50'],
    };
    const spaces = [];
    for (let s = 0, lot = 0; s < 40; s++) {
        if (special[s]) spaces.push({ kind: special[s][0], name: special[s][1], note: special[s][2] });
        else { lot++; spaces.push({ kind: 'lot', lot, name: `LOT ${lot}`, note: `$${lot * 10}` }); }
    }
    const xz = i => ({ x: (i % N) - 5, z: 5 - Math.floor(i / N) });
    /** Seats' purses: X bottom-left, O top-left, then top-right and bottom-right (as PurseCell). */
    const purses = [7 * N + 3, 3 * N + 3, 3 * N + 7, 7 * N + 7];
    return { N, cellOf, ring, spaceAt, spaces, xz, purses, dice: 5 * N + 5, turn: 5 * N + 4, treasury: 5 * N + 6, jail: 10, park: 20 };
})();

const LANDLORD_FILLS = { lot: '#a9cf8f', need: '#a8c4e6', luxury: '#c6a8dc', franchise: '#f1dc82', rail: '#d6d0c4', trespass: '#e9b0a0', legacy: '#f2cf86', corner: '#efe6cf' };

function drawLandlordBoard(ctx, w) {
    const c = w / LANDLORD.N;
    ctx.fillStyle = '#f3ead2'; ctx.fillRect(0, 0, w, w);
    LANDLORD.spaces.forEach((sp, s) => {
        const cell = LANDLORD.cellOf(s), row = Math.floor(cell / LANDLORD.N), col = cell % LANDLORD.N, x = col * c, y = row * c;
        ctx.fillStyle = LANDLORD_FILLS[sp.kind];
        ctx.fillRect(x + 2, y + 2, c - 4, c - 4);
        ctx.strokeStyle = 'rgba(60, 40, 20, 0.7)'; ctx.lineWidth = 3; ctx.strokeRect(x + 2, y + 2, c - 4, c - 4);
        ctx.fillStyle = '#2b2116'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
        const words = sp.name.split(' ');
        ctx.font = `800 ${Math.round(c * (sp.kind === 'corner' ? 0.15 : 0.16))}px Georgia, "Times New Roman", serif`;
        words.forEach((word, k) => ctx.fillText(word, x + c / 2, y + c * (0.3 + (k - (words.length - 1) / 2) * 0.17)));
        if (sp.kind === 'lot') {
            // A deed's little house outline, then price and rent.
            ctx.strokeStyle = 'rgba(40, 70, 30, 0.55)'; ctx.lineWidth = 3;
            ctx.beginPath(); ctx.moveTo(x + c * 0.38, y + c * 0.56); ctx.lineTo(x + c * 0.5, y + c * 0.46); ctx.lineTo(x + c * 0.62, y + c * 0.56);
            ctx.lineTo(x + c * 0.62, y + c * 0.66); ctx.lineTo(x + c * 0.38, y + c * 0.66); ctx.closePath(); ctx.stroke();
            ctx.font = `700 ${Math.round(c * 0.14)}px Georgia, serif`;
            ctx.fillText(`${sp.note} · rent $${sp.lot}`, x + c / 2, y + c * 0.82);
        } else if (sp.note) {
            ctx.font = `600 ${Math.round(c * 0.13)}px Georgia, serif`;
            ctx.fillText(sp.note, x + c / 2, y + c * 0.8);
        }
        if (sp.kind === 'rail') {
            ctx.fillStyle = '#4a4036';
            for (let k = 0; k < 5; k++) ctx.fillRect(x + c * (0.22 + k * 0.13), y + c * 0.52, c * 0.05, c * 0.12);
            ctx.fillRect(x + c * 0.18, y + c * 0.55, c * 0.64, c * 0.03);
            ctx.fillRect(x + c * 0.18, y + c * 0.6, c * 0.64, c * 0.03);
        }
        if (s === LANDLORD.jail) {
            ctx.strokeStyle = '#3a2d22'; ctx.lineWidth = 5;
            for (let k = 0; k < 5; k++) { ctx.beginPath(); ctx.moveTo(x + c * (0.25 + k * 0.125), y + c * 0.45); ctx.lineTo(x + c * (0.25 + k * 0.125), y + c * 0.85); ctx.stroke(); }
        }
    });
    // The centre: the title, and the four boxes of the patent (bank, wages, public treasury, railroad).
    ctx.fillStyle = '#1f3a2a'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
    ctx.font = `900 ${Math.round(c * 0.5)}px Georgia, serif`;
    ctx.fillText("THE LANDLORD'S GAME", w / 2, c * 1.6);
    ctx.font = `italic 600 ${Math.round(c * 0.2)}px Georgia, serif`;
    ctx.fillText('after Lizzie J. Magie\u2019s patent of 1904', w / 2, c * 2.15);
    const box = (cx, cy, bw, bh, label) => {
        ctx.strokeStyle = 'rgba(31, 58, 42, 0.8)'; ctx.lineWidth = 5;
        ctx.strokeRect((cx - bw / 2) * c, (cy - bh / 2) * c, bw * c, bh * c);
        ctx.fillStyle = 'rgba(31, 58, 42, 0.85)';
        ctx.font = `800 ${Math.round(c * 0.16)}px Georgia, serif`;
        ctx.fillText(label, cx * c, (cy - bh / 2) * c + c * 0.16);
    };
    box(5.5, 5.5, 1.3, 1.3, 'DICE');
    box(6.9, 5.5, 1.3, 1.3, 'PUBLIC TREASURY');
    box(4.1, 5.5, 1.3, 1.3, 'BANK');
    box(5.5, 8.2, 2.6, 1.1, 'WAGES');
    box(5.5, 3.0, 2.6, 0.9, 'RAILROAD');
    ctx.strokeStyle = 'rgba(31, 58, 42, 0.5)'; ctx.lineWidth = 4;
    ctx.strokeRect(c * 1.08, c * 1.08, w - c * 2.16, w - c * 2.16);
}

function buildLandlord(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const N = LANDLORD.N, margin = 0.35;
    const slab = B.MeshBuilder.CreateBox('landlord-slab', { width: N + margin * 2, height: 0.25, depth: N + margin * 2 }, scene);
    slab.position.set(0, -TILE_H - 0.125, 0);
    slab.material = mats.wood('landlord-frame', '#5a3a22', '#2e1d10', 1904, 0.35);
    slab.receiveShadows = true; slab.isPickable = false; slab.parent = root;
    const surface = B.MeshBuilder.CreateGround('landlord-surface', { width: N, height: N }, scene);
    surface.position.y = 0.0005;
    surface.material = mats.canvas('landlord-board', 1760, 1760, (ctx, w) => drawLandlordBoard(ctx, w), { gloss: 0.15 });
    surface.receiveShadows = true; surface.isPickable = false; surface.parent = root;

    const place = cell => {
        const { x, z } = LANDLORD.xz(cell);
        const pick = B.MeshBuilder.CreateBox(`tile-${cell}`, { width: 1, height: TILE_H, depth: 1 }, scene);
        pick.position.set(x, -TILE_H / 2, z);
        pick.isVisible = false; pick.metadata = { cell }; pick.parent = root;
        cells.set(cell, { pos: new B.Vector3(x, 0, z), pick });
    };
    LANDLORD.ring.forEach(place);
    [...LANDLORD.purses, LANDLORD.dice, LANDLORD.treasury].forEach(place);
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.7 }, markerLift: 0.012 };
}

// ── Yacht: a felt dice tray beside a paper score pad, on a wooden table ─────

/**
 * The same geometry as YachtRules: a grid of `size` (14 for the 1938 card, 17 for the modern one), cell =
 * row × size + column, six columns used. Row 0 holds the five dice (columns 0–4) and the cup (5); each
 * later row is a line of the score card, its name in column 0 and the players' boxes in columns 1–4.
 */
export const YACHT = {
    rowH: 0.62, colW: 1.3, labelW: 3.2, padLeft: -0.6,
    lines: {
        14: ['Ones', 'Twos', 'Threes', 'Fours', 'Fives', 'Sixes', 'Full House', 'Four of a Kind', 'Little Straight', 'Big Straight', 'Choice', 'Yacht', 'Total'],
        17: ['Ones', 'Twos', 'Threes', 'Fours', 'Fives', 'Sixes', 'Bonus', 'Three of a Kind', 'Four of a Kind', 'Full House', 'Small Straight', 'Large Straight', 'Yacht', 'Chance', 'Yacht Bonus', 'Total'],
    },
    dieX: k => -7.0 + k * 1.2, dieZ: 0.9, cup: { x: -4.6, z: 3.4 },
    /** The z of score-card row r (1 = the first line). */
    rowZ(size, r) { return ((size - 2) * YACHT.rowH) / 2 - (r - 1) * YACHT.rowH; },
    colX(c) { return c === 0 ? YACHT.padLeft + YACHT.labelW / 2 : YACHT.padLeft + YACHT.labelW + (c - 0.5) * YACHT.colW; },
    padWidth() { return YACHT.labelW + 4 * YACHT.colW; },
};

function buildYacht(B, scene, mats, state) {
    const size = state.size, lines = YACHT.lines[size] ?? YACHT.lines[14];
    const players = Math.max(2, Math.min(4, state.players ?? 2));
    const colours = state.colours?.length ? state.colours : [state.xColor, state.oColor];
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const padW = YACHT.padWidth(), padD = (lines.length + 1) * YACHT.rowH + 0.5;
    const tableW = padW + 8.6, tableD = Math.max(padD, 8.4) + 1.2;
    const midX = (YACHT.padLeft + padW - 7.9) / 2;

    const table = B.MeshBuilder.CreateBox('yacht-table', { width: tableW, height: 0.3, depth: tableD }, scene);
    table.position.set(midX, -0.16, 0.1);
    table.material = mats.wood('yacht-table', '#6e4526', '#3a2010', 1938, 0.4);
    table.receiveShadows = true; table.isPickable = false; table.parent = root;

    // The dice tray: green felt in a raised wooden rim.
    const trayW = 6.6, trayD = 7.6, trayX = -4.6, trayZ = 0.6;
    const felt = B.MeshBuilder.CreateGround('yacht-felt', { width: trayW, height: trayD }, scene);
    felt.position.set(trayX, 0.002, trayZ);
    felt.material = mats.canvas('yacht-felt', 512, 590, (ctx, w, h) => {
        ctx.fillStyle = '#1d5a3c'; ctx.fillRect(0, 0, w, h);
        for (let k = 0; k < 6000; k++) { ctx.fillStyle = k % 2 ? 'rgba(0, 0, 0, 0.08)' : 'rgba(220, 255, 230, 0.04)'; ctx.fillRect((k * 7919) % w, (k * 104729) % h, 2, 2); }
        ctx.strokeStyle = 'rgba(240, 220, 160, 0.35)'; ctx.lineWidth = 3; ctx.setLineDash([10, 8]);
        // The strip where kept dice stand.
        ctx.strokeRect(20, h * 0.62, w - 40, h * 0.2);
        ctx.setLineDash([]);
        ctx.fillStyle = 'rgba(240, 220, 160, 0.45)'; ctx.font = 'italic 600 26px Georgia, serif'; ctx.textAlign = 'center';
        ctx.fillText('kept', w / 2, h * 0.87);
    }, { gloss: 0.02 });
    felt.receiveShadows = true; felt.isPickable = false; felt.parent = root;
    const rimMat = mats.wood('yacht-rim', '#4a2c16', '#24140a', 56, 0.35);
    for (const [w, d, x, z] of [[trayW + 0.3, 0.15, 0, trayD / 2], [trayW + 0.3, 0.15, 0, -trayD / 2], [0.15, trayD, trayW / 2, 0], [0.15, trayD, -trayW / 2, 0]]) {
        const rim = B.MeshBuilder.CreateBox('yacht-rim', { width: w, height: 0.28, depth: d }, scene);
        rim.position.set(trayX + x, 0.13, trayZ + z);
        rim.material = rimMat; rim.isPickable = false; rim.receiveShadows = true; rim.parent = root;
    }

    // The score pad: cream paper with ruled lines, the line names, and a coloured head for each player.
    const pad = B.MeshBuilder.CreateGround('yacht-pad', { width: padW + 0.3, height: padD }, scene);
    const padTop = YACHT.rowZ(size, 1) + YACHT.rowH * 1.5 + 0.25, padBottom = YACHT.rowZ(size, lines.length) - YACHT.rowH / 2 - 0.25;
    const padX = YACHT.padLeft + padW / 2, padZ = (padTop + padBottom) / 2;
    pad.position.set(padX, 0.004, padZ);
    const res = 100;
    pad.material = mats.canvas(`yacht-pad-${size}-${players}-${colours.join(',')}`, Math.round((padW + 0.3) * res), Math.round(padD * res), (ctx, w, h) => {
        ctx.fillStyle = '#fbf6e6'; ctx.fillRect(0, 0, w, h);
        const x0 = 0.15 * res, top = (YACHT.rowH + 0.25) * res;
        const rowPx = YACHT.rowH * res, labelPx = YACHT.labelW * res, colPx = YACHT.colW * res;
        // Header: the title and each player's colour.
        ctx.fillStyle = '#2b2116'; ctx.textBaseline = 'middle';
        ctx.font = `900 ${Math.round(rowPx * 0.55)}px Georgia, serif`; ctx.textAlign = 'left';
        ctx.fillText('YACHT', x0 + 10, top - rowPx * 0.55);
        for (let c = 1; c <= 4; c++) {
            const x = x0 + labelPx + (c - 1) * colPx;
            if (c <= players) { ctx.fillStyle = colours[c - 1] ?? '#888'; ctx.fillRect(x + 8, top - rowPx * 0.85, colPx - 16, rowPx * 0.6); }
            else { ctx.fillStyle = 'rgba(120, 110, 90, 0.12)'; ctx.fillRect(x, top, colPx, rowPx * lines.length); }
        }
        lines.forEach((name, k) => {
            const y = top + k * rowPx;
            const special = name === 'Total' || name === 'Bonus' || name === 'Yacht Bonus';
            if (special) { ctx.fillStyle = 'rgba(200, 170, 90, 0.18)'; ctx.fillRect(x0, y, labelPx + 4 * colPx, rowPx); }
            ctx.fillStyle = '#2b2116'; ctx.textAlign = 'left';
            ctx.font = `${special ? 'italic 800' : '700'} ${Math.round(rowPx * 0.5)}px Georgia, serif`;
            ctx.fillText(name, x0 + 12, y + rowPx / 2);
            ctx.strokeStyle = name === 'Sixes' || (name === 'Bonus') || k === lines.length - 2 ? 'rgba(40, 30, 20, 0.7)' : 'rgba(60, 90, 140, 0.35)';
            ctx.lineWidth = name === 'Sixes' || k === lines.length - 2 ? 4 : 2;
            ctx.beginPath(); ctx.moveTo(x0, y + rowPx); ctx.lineTo(x0 + labelPx + 4 * colPx, y + rowPx); ctx.stroke();
        });
        ctx.strokeStyle = 'rgba(40, 30, 20, 0.6)'; ctx.lineWidth = 3;
        for (let c = 0; c <= 4; c++) {
            const x = x0 + labelPx + c * colPx;
            ctx.beginPath(); ctx.moveTo(x, top); ctx.lineTo(x, top + rowPx * lines.length); ctx.stroke();
        }
        ctx.strokeRect(x0, top, labelPx + 4 * colPx, rowPx * lines.length);
    }, { gloss: 0.05 });
    pad.receiveShadows = true; pad.isPickable = false; pad.parent = root;

    const place = (cell, x, z, w, d) => {
        const pick = B.MeshBuilder.CreateBox(`tile-${cell}`, { width: w, height: TILE_H, depth: d }, scene);
        pick.position.set(x, -TILE_H / 2 + 0.01, z);
        pick.isVisible = false; pick.metadata = { cell }; pick.parent = root;
        cells.set(cell, { pos: new B.Vector3(x, 0.006, z), pick });
    };
    for (let k = 0; k < 5; k++) place(k, YACHT.dieX(k), YACHT.dieZ, 1.1, 1.2);
    place(5, YACHT.cup.x, YACHT.cup.z, 1.6, 1.6);
    lines.forEach((_, k) => {
        for (let c = 1; c <= 4; c++) place((k + 1) * size + c, YACHT.colX(c), YACHT.rowZ(size, k + 1), YACHT.colW * 0.96, YACHT.rowH * 0.96);
    });
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.62 }, markerLift: 0.012 };
}

// ── Peg Solitaire: a round wooden board of holes with a groove round the edge, marble solitaire style ─

/** As PegSolitaireRules: a 7×7 grid, cell = row × 7 + column; the cross (English), plus four inner corners (European). */
export const PEG_SOLITAIRE = {
    step: 1.05, grooveR: 4.75,
    isHole(variant, i) {
        const r = Math.floor(i / 7), c = i % 7;
        return (r >= 2 && r <= 4) || (c >= 2 && c <= 4) || (variant === 1 && (r === 1 || r === 5) && (c === 1 || c === 5));
    },
    xz(i) { return { x: (i % 7 - 3) * PEG_SOLITAIRE.step, z: (3 - Math.floor(i / 7)) * PEG_SOLITAIRE.step }; },
};

function buildPegSolitaire(B, scene, mats, state) {
    const variant = state.variant === 1 ? 1 : 0;
    const P = PEG_SOLITAIRE;
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const D = 10.6;
    const base = B.MeshBuilder.CreateCylinder('peg-board', { diameter: D, height: 0.5, tessellation: 96 }, scene);
    base.position.y = -0.27;
    base.material = mats.wood('peg-board', '#8a5a2e', '#4a2c12', 1697, 0.45);
    base.receiveShadows = true; base.isPickable = false; base.parent = root;
    const top = B.MeshBuilder.CreateDisc('peg-top', { radius: D / 2 - 0.02, tessellation: 96 }, scene);
    top.rotation.x = Math.PI / 2; top.position.y = -0.019;
    const res = 120, W = Math.round(D * res);
    top.material = mats.canvas(`peg-top-${variant}`, W, W, (ctx, w) => {
        drawWoodGrain(ctx, w, '#9a6a3a', '#5a3818', 1697, 90);
        const g = ctx.createRadialGradient(w / 2, w / 2, w * 0.1, w / 2, w / 2, w / 2);
        g.addColorStop(0, 'rgba(255, 230, 180, 0.12)'); g.addColorStop(1, 'rgba(0, 0, 0, 0.35)');
        ctx.fillStyle = g; ctx.fillRect(0, 0, w, w);
        const px = v => w / 2 + v * res;
        // The groove that catches the marbles taken off.
        ctx.strokeStyle = 'rgba(30, 16, 6, 0.75)'; ctx.lineWidth = 0.42 * res;
        ctx.beginPath(); ctx.arc(w / 2, w / 2, P.grooveR * res, 0, Math.PI * 2); ctx.stroke();
        ctx.strokeStyle = 'rgba(255, 220, 160, 0.2)'; ctx.lineWidth = 3;
        ctx.beginPath(); ctx.arc(w / 2, w / 2, (P.grooveR + 0.22) * res, 0, Math.PI * 2); ctx.stroke();
        for (let i = 0; i < 49; i++) {
            if (!P.isHole(variant, i)) continue;
            const { x, z } = P.xz(i);
            const cx = px(x), cy = px(-z);
            const hole = ctx.createRadialGradient(cx - 4, cy - 4, 2, cx, cy, 0.27 * res);
            hole.addColorStop(0, '#120802'); hole.addColorStop(0.8, '#2a1606'); hole.addColorStop(1, 'rgba(255, 220, 170, 0.35)');
            ctx.fillStyle = hole;
            ctx.beginPath(); ctx.arc(cx, cy, 0.27 * res, 0, Math.PI * 2); ctx.fill();
        }
    }, { gloss: 0.35 });
    top.receiveShadows = true; top.isPickable = false; top.parent = root;

    for (let i = 0; i < 49; i++) {
        if (!P.isHole(variant, i)) continue;
        const { x, z } = P.xz(i);
        const pick = B.MeshBuilder.CreateBox(`tile-${i}`, { width: P.step, height: TILE_H, depth: P.step }, scene);
        pick.position.set(x, -TILE_H / 2, z);
        pick.isVisible = false; pick.metadata = { cell: i }; pick.parent = root;
        cells.set(i, { pos: new B.Vector3(x, 0, z), pick });
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.72 }, markerLift: 0.02, groove: P.grooveR };
}

// ── Shut the Box: a felt-lined wooden box with its row of hinged tiles, the dice cup beside it and a slate of scores ─

/** As ShutTheBoxRules: a grid of `size` (10 or 13); row 0 the tiles 1…size−1, row 1 two dice and the turn, row 2 the scores. */
export const SHUT_BOX = {
    tileW: 0.95,
    tiles: size => size - 1,
    width: size => (size - 1) * 0.95 + 1.6,
    tileX: (size, n) => (n - 1 - (size - 2) / 2) * 0.95,
    tileZ: 1.7,
};

function buildShutTheBox(B, scene, mats, state) {
    const size = state.size, N = SHUT_BOX.tiles(size), W = SHUT_BOX.width(size), D = 5.6;
    const players = Math.max(2, Math.min(4, state.players ?? 2));
    const colours = state.colours?.length ? state.colours : [state.xColor, state.oColor];
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const wood = mats.wood('stb-box', '#7a4a24', '#3e220e', 1976, 0.45);

    const table = B.MeshBuilder.CreateBox('stb-table', { width: W + 9, height: 0.3, depth: D + 2.4 }, scene);
    table.position.set(-0.6, -0.45, 0);
    table.material = mats.wood('stb-table', '#4a3020', '#22140a', 77, 0.3);
    table.receiveShadows = true; table.isPickable = false; table.parent = root;

    const floor = B.MeshBuilder.CreateBox('stb-floor', { width: W, height: 0.3, depth: D }, scene);
    floor.position.y = -0.15; floor.material = wood; floor.receiveShadows = true; floor.isPickable = false; floor.parent = root;
    const felt = B.MeshBuilder.CreateGround('stb-felt', { width: W - 0.4, height: D - 0.4 }, scene);
    felt.position.y = 0.002;
    felt.material = mats.canvas(`stb-felt-${size}`, Math.round((W - 0.4) * 90), Math.round((D - 0.4) * 90), (ctx, w, h) => {
        ctx.fillStyle = '#245c3a'; ctx.fillRect(0, 0, w, h);
        for (let k = 0; k < 8000; k++) { ctx.fillStyle = k % 2 ? 'rgba(0, 0, 0, 0.08)' : 'rgba(220, 255, 230, 0.04)'; ctx.fillRect((k * 7919) % w, (k * 104729) % h, 2, 2); }
        // The numbers printed along the tile rail.
        ctx.fillStyle = 'rgba(245, 225, 170, 0.85)'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
        ctx.font = '700 34px Georgia, serif';
        for (let n = 1; n <= N; n++) ctx.fillText(`${n}`, w / 2 + SHUT_BOX.tileX(size, n) * 90, h * 0.36);
        ctx.font = 'italic 600 40px Georgia, serif'; ctx.fillStyle = 'rgba(245, 225, 170, 0.35)';
        ctx.fillText('SHUT THE BOX', w / 2, h * 0.8);
    }, { gloss: 0.02 });
    felt.receiveShadows = true; felt.isPickable = false; felt.parent = root;
    for (const [w, d, x, z] of [[W, 0.2, 0, D / 2], [W, 0.2, 0, -D / 2], [0.2, D, W / 2, 0], [0.2, D, -W / 2, 0]]) {
        const side = B.MeshBuilder.CreateBox('stb-side', { width: w, height: 0.7, depth: d }, scene);
        side.position.set(x, 0.2, z); side.material = wood; side.isPickable = false; side.receiveShadows = true; side.parent = root;
    }
    // The rail the tiles are hinged on.
    const rail = B.MeshBuilder.CreateCylinder('stb-rail', { diameter: 0.12, height: W - 0.3, tessellation: 16 }, scene);
    rail.rotation.z = Math.PI / 2; rail.position.set(0, 0.08, SHUT_BOX.tileZ - 0.08);
    rail.material = mats.metal('#c8a050'); rail.isPickable = false; rail.parent = root;

    // The slate of scores, left of the box.
    const slateX = -W / 2 - 2.1;
    const slate = B.MeshBuilder.CreateBox('stb-slate', { width: 2.6, height: 0.08, depth: 4.6 }, scene);
    slate.position.set(slateX, -0.26, 0); slate.material = wood; slate.isPickable = false; slate.parent = root;
    const face = B.MeshBuilder.CreateGround('stb-slate-face', { width: 2.4, height: 4.4 }, scene);
    face.position.set(slateX, -0.215, 0);
    face.material = mats.canvas(`stb-slate-${players}-${colours.join(',')}`, 240, 440, (ctx, w, h) => {
        ctx.fillStyle = '#2b3236'; ctx.fillRect(0, 0, w, h);
        for (let k = 0; k < 3000; k++) { ctx.fillStyle = 'rgba(255, 255, 255, 0.03)'; ctx.fillRect((k * 7919) % w, (k * 104729) % h, 2, 2); }
        ctx.fillStyle = 'rgba(240, 240, 230, 0.8)'; ctx.font = 'italic 700 30px Georgia, serif'; ctx.textAlign = 'center';
        ctx.fillText('Scores', w / 2, 38);
        for (let p = 0; p < players; p++) {
            ctx.fillStyle = colours[p] ?? '#888';
            ctx.beginPath(); ctx.arc(34, 96 + p * 95, 16, 0, Math.PI * 2); ctx.fill();
        }
    }, { gloss: 0.05 });
    face.isPickable = false; face.parent = root;

    const place = (cell, x, z, w, d, y = 0) => {
        const pick = B.MeshBuilder.CreateBox(`tile-${cell}`, { width: w, height: TILE_H, depth: d }, scene);
        pick.position.set(x, y - TILE_H / 2, z);
        pick.isVisible = false; pick.metadata = { cell }; pick.parent = root;
        cells.set(cell, { pos: new B.Vector3(x, y, z), pick });
    };
    for (let n = 1; n <= N; n++) place(n - 1, SHUT_BOX.tileX(size, n), SHUT_BOX.tileZ, SHUT_BOX.tileW * 0.96, 1.4);
    place(size, -0.6, -0.9, 1.0, 1.0);
    place(size + 1, 0.6, -0.9, 1.0, 1.0);
    place(size + 2, W / 2 + 1.3, -0.6, 1.6, 1.6, -0.3);
    for (let p = 0; p < 4; p++) place(2 * size + p, slateX + 0.25, 1.7 - 0.95 * (p + 1) + 0.35, 1.6, 0.8, -0.21);
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.78 }, markerLift: 0.012 };
}

// ── Nim: heaps of matches laid in rows on a green baize card table ─

/** As NimRules: an 8×8 grid, heap h in row h, its matches in columns 0 onwards. */
export const NIM = { gap: 0.62, row: 1.35, xz: i => ({ x: (i % 8 - 3) * 0.62, z: 2.05 - Math.floor(i / 8) * 1.35 }) };

function buildNim(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const W = 5.4, D = 5.9;
    const top = B.MeshBuilder.CreateBox('nim-table', { width: W + 0.6, height: 0.3, depth: D + 0.6 }, scene);
    top.position.y = -0.16;
    top.material = mats.wood('nim-table', '#5a3a22', '#2a180c', 1901, 0.45);
    top.receiveShadows = true; top.isPickable = false; top.parent = root;
    const baize = B.MeshBuilder.CreateGround('nim-baize', { width: W, height: D }, scene);
    baize.position.y = 0.002;
    baize.material = mats.canvas('nim-baize', 640, 660, (ctx, w, h) => {
        ctx.fillStyle = '#1f4f3a'; ctx.fillRect(0, 0, w, h);
        for (let k = 0; k < 9000; k++) { ctx.fillStyle = k % 2 ? 'rgba(0, 0, 0, 0.08)' : 'rgba(220, 255, 230, 0.04)'; ctx.fillRect((k * 7919) % w, (k * 104729) % h, 2, 2); }
        ctx.strokeStyle = 'rgba(214, 178, 96, 0.55)'; ctx.lineWidth = 4; ctx.strokeRect(16, 16, w - 32, h - 32);
    }, { gloss: 0.04 });
    baize.receiveShadows = true; baize.isPickable = false; baize.parent = root;
    for (let r = 0; r < 4; r++) {
        for (let c = 0; c < 7; c++) {
            const i = r * 8 + c, { x, z } = NIM.xz(i);
            const pick = B.MeshBuilder.CreateBox(`tile-${i}`, { width: NIM.gap, height: TILE_H, depth: 1.2 }, scene);
            pick.position.set(x, -TILE_H / 2, z);
            pick.isVisible = false; pick.metadata = { cell: i }; pick.parent = root;
            cells.set(i, { pos: new B.Vector3(x, 0, z), pick });
        }
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.7 }, markerLift: 0.01 };
}

// ── Focus: an 8×8 board with three squares cut from each corner; reserves and captures in two of the corners ─

/** As FocusRules: the 52 squares, X's reserve and captures bottom left (56, 57), O's top right (7, 6). */
export const FOCUS = {
    isSquare: i => {
        const r = Math.floor(i / 8), c = i % 8;
        return !((r === 0 || r === 7) && (c <= 1 || c >= 6)) && !((c === 0 || c === 7) && (r === 1 || r === 6));
    },
    trays: [56, 57, 7, 6],
    xz: i => ({ x: (i % 8) - 3.5, z: 3.5 - Math.floor(i / 8) }),
};

function buildFocus(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const wood = mats.wood('focus-frame', '#6a4426', '#3a2210', 1963, 0.4);
    // A cross-shaped slab: the 6×8 and 8×6 bands, then the playing face drawn on top.
    for (const [w, d] of [[8.5, 6.5], [6.5, 8.5]]) {
        const slab = B.MeshBuilder.CreateBox('focus-slab', { width: w, height: 0.3, depth: d }, scene);
        slab.position.y = -0.17; slab.material = wood; slab.receiveShadows = true; slab.isPickable = false; slab.parent = root;
    }
    const res = 96, N = 8 * res;
    const face = B.MeshBuilder.CreateGround('focus-face', { width: 8, height: 8 }, scene);
    face.position.y = -0.018;
    face.material = mats.canvas('focus-face', N, N, (ctx, w) => {
        ctx.clearRect(0, 0, w, w);
        for (let i = 0; i < 64; i++) {
            if (!FOCUS.isSquare(i)) continue;
            const r = Math.floor(i / 8), c = i % 8;
            ctx.fillStyle = (r + c) % 2 ? '#d9c69a' : '#efe2bf';
            ctx.fillRect(c * res, r * res, res, res);
            ctx.strokeStyle = 'rgba(60, 36, 16, 0.55)'; ctx.lineWidth = 3;
            ctx.strokeRect(c * res + 1.5, r * res + 1.5, res - 3, res - 3);
        }
        // The middle 6×6 where the game starts, ruled a little heavier.
        ctx.strokeStyle = 'rgba(120, 40, 30, 0.5)'; ctx.lineWidth = 6;
        ctx.strokeRect(res, res, 6 * res, 6 * res);
    }, { alpha: true, gloss: 0.3 });
    const focusTex = face.material.albedoTexture ?? face.material.diffuseTexture;
    if (focusTex) focusTex.hasAlpha = true;
    face.receiveShadows = true; face.isPickable = false; face.parent = root;
    // Felt-lined trays in the two cut corners for the reserves and captures.
    for (const [i, hex] of [[56, '#5a1a16'], [57, '#1d3a26'], [7, '#1d3a26'], [6, '#5a1a16']]) {
        const { x, z } = FOCUS.xz(i);
        const block = B.MeshBuilder.CreateBox('focus-tray-block', { width: 1.0, height: 0.3, depth: 1.0 }, scene);
        block.position.set(x, -0.17, z); block.material = wood; block.receiveShadows = true; block.isPickable = false; block.parent = root;
        const tray = B.MeshBuilder.CreateBox('focus-tray', { width: 0.86, height: 0.04, depth: 0.86 }, scene);
        tray.position.set(x, -0.03, z); tray.material = mats.plastic(hex, { gloss: 0.05 }); tray.isPickable = false; tray.parent = root;
    }
    for (let i = 0; i < 64; i++) {
        if (!FOCUS.isSquare(i) && !FOCUS.trays.includes(i)) continue;
        const { x, z } = FOCUS.xz(i);
        const pick = B.MeshBuilder.CreateBox(`tile-${i}`, { width: 0.98, height: TILE_H, depth: 0.98 }, scene);
        pick.position.set(x, -TILE_H / 2, z);
        pick.isVisible = false; pick.metadata = { cell: i }; pick.parent = root;
        cells.set(i, { pos: new B.Vector3(x, 0, z), pick });
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.72 }, markerLift: 0.02 };
}

// ── Hedgerow: a 9×9 lawn of paving stones, with soil gaps between them where hedges are planted ─

/** As HedgerowRules: a 17×17 grid, squares at even rows and columns, gaps at odd ones; 0.56 a grid step. */
export const HEDGEROW = { step: 0.56, xz: i => ({ x: (i % 17 - 8) * 0.56, z: (8 - Math.floor(i / 17)) * 0.56 }) };

function buildHedgerow(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const S = HEDGEROW.step, W = 17 * S + 0.5;
    const bed = B.MeshBuilder.CreateBox('hedge-bed', { width: W + 0.4, height: 0.3, depth: W + 0.4 }, scene);
    bed.position.y = -0.18; bed.material = mats.wood('hedge-bed', '#6a4a2c', '#3a2614', 1997, 0.3);
    bed.receiveShadows = true; bed.isPickable = false; bed.parent = root;
    const res = 64, N = Math.round(W * res);
    const lawn = B.MeshBuilder.CreateGround('hedge-lawn', { width: W, height: W }, scene);
    lawn.position.y = -0.025;
    lawn.material = mats.canvas('hedge-lawn', N, N, (ctx, w) => {
        ctx.fillStyle = '#5a4030'; ctx.fillRect(0, 0, w, w); // the soil of the gaps
        for (let k = 0; k < 9000; k++) { ctx.fillStyle = k % 2 ? 'rgba(0, 0, 0, 0.12)' : 'rgba(255, 220, 180, 0.06)'; ctx.fillRect((k * 7919) % w, (k * 104729) % w, 3, 3); }
        const px = v => w / 2 + v * res;
        for (let r = 0; r < 17; r += 2) {
            for (let c = 0; c < 17; c += 2) {
                const { x, z } = HEDGEROW.xz(r * 17 + c);
                const half = 0.45 * res;
                // A paving stone: warm grey, a little light on top, edged in moss.
                const g = ctx.createLinearGradient(px(x) - half, px(-z) - half, px(x) + half, px(-z) + half);
                g.addColorStop(0, (r === 0 || r === 16) ? '#d9c79a' : '#c9c2b2'); g.addColorStop(1, (r === 0 || r === 16) ? '#b8a374' : '#a59d8c');
                ctx.fillStyle = g; ctx.fillRect(px(x) - half, px(-z) - half, 2 * half, 2 * half);
                ctx.strokeStyle = 'rgba(70, 110, 50, 0.7)'; ctx.lineWidth = 3; ctx.strokeRect(px(x) - half, px(-z) - half, 2 * half, 2 * half);
            }
        }
        // The goal edges, labelled by colour.
        ctx.fillStyle = 'rgba(200, 50, 46, 0.8)'; ctx.fillRect(px(-8 * S) - 0.25 * res, px(-8 * S) - 0.62 * res, 16 * S * res + 0.5 * res, 0.08 * res);
        ctx.fillStyle = 'rgba(47, 98, 200, 0.8)'; ctx.fillRect(px(-8 * S) - 0.25 * res, px(8 * S) + 0.54 * res, 16 * S * res + 0.5 * res, 0.08 * res);
    }, { gloss: 0.08 });
    lawn.receiveShadows = true; lawn.isPickable = false; lawn.parent = root;

    for (let i = 0; i < 17 * 17; i++) {
        const r = Math.floor(i / 17), c = i % 17;
        const { x, z } = HEDGEROW.xz(i);
        const square = r % 2 === 0 && c % 2 === 0, across = r % 2 === 1 && c % 2 === 0;
        const crossing = r % 2 === 1 && c % 2 === 1;
        const [w, d, y] = square ? [0.9, 0.9, 0] : crossing ? [0.2, 0.2, 0] : across ? [0.9, 0.34, 0.02] : [0.34, 0.9, 0.02];
        const pick = B.MeshBuilder.CreateBox(`tile-${i}`, { width: w, height: TILE_H, depth: d }, scene);
        pick.position.set(x, y - TILE_H / 2, z);
        pick.isVisible = false; pick.metadata = { cell: i }; pick.isPickable = !crossing; pick.parent = root;
        cells.set(i, { pos: new B.Vector3(x, 0, z), pick });
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.7 }, markerLift: 0.02 };
}

// ── Fourfold: a round wooden board of 4×4 hollows, the waiting pieces on a tray beside it ─

/** As FourfoldRules: an 8×5 grid; the board in columns 0–3 of rows 0–3, the pieces waiting in columns 4–7, cell 32 the piece in hand. */
export const FOURFOLD = {
    boardX: -1.5, step: 1.05, trayX: 3.5, trayStep: 0.86,
    xz: i => {
        const r = Math.floor(i / 8), c = i % 8;
        if (i === 32) return { x: -1.5, z: -3.05 };
        if (i === 33) return { x: 0.6, z: -3.05 };
        if (c < 4) return { x: -1.5 + (c - 1.5) * 1.05, z: (1.5 - r) * 1.05 };
        return { x: 3.5 + (c - 5.5) * 0.86, z: (1.5 - r) * 0.86 };
    },
};

function buildFourfold(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const F = FOURFOLD;
    const wood = mats.wood('ff-board', '#9a6a3a', '#5a3818', 1991, 0.4);
    const disc = B.MeshBuilder.CreateCylinder('ff-board', { diameter: 6.0, height: 0.3, tessellation: 96 }, scene);
    disc.position.set(F.boardX, -0.17, 0); disc.material = wood; disc.receiveShadows = true; disc.isPickable = false; disc.parent = root;
    const res = 100, N = 6 * res;
    const top = B.MeshBuilder.CreateDisc('ff-top', { radius: 2.98, tessellation: 96 }, scene);
    top.rotation.x = Math.PI / 2; top.position.set(F.boardX, -0.019, 0);
    top.material = mats.canvas('ff-top', N, N, (ctx, w) => {
        drawWoodGrain(ctx, w, '#b07a44', '#6a4422', 1991, 80);
        ctx.strokeStyle = 'rgba(50, 26, 10, 0.5)'; ctx.lineWidth = 6;
        ctx.beginPath(); ctx.arc(w / 2, w / 2, w / 2 - 22, 0, Math.PI * 2); ctx.stroke();
        for (let k = 0; k < 16; k++) {
            const { x, z } = F.xz(Math.floor(k / 4) * 8 + k % 4);
            const cx = w / 2 + (x - F.boardX) * res, cy = w / 2 - z * res;
            const g = ctx.createRadialGradient(cx, cy, 4, cx, cy, 0.44 * res);
            g.addColorStop(0, '#5a3a1c'); g.addColorStop(0.85, '#7a5028'); g.addColorStop(1, 'rgba(255, 230, 190, 0.4)');
            ctx.fillStyle = g; ctx.beginPath(); ctx.arc(cx, cy, 0.44 * res, 0, Math.PI * 2); ctx.fill();
        }
    }, { gloss: 0.35 });
    top.receiveShadows = true; top.isPickable = false; top.parent = root;
    // The tray for the pieces waiting, and a small dish in front for the piece in hand.
    const tray = B.MeshBuilder.CreateBox('ff-tray', { width: 3.7, height: 0.16, depth: 3.7 }, scene);
    tray.position.set(F.trayX, -0.1, 0); tray.material = mats.wood('ff-tray', '#6a4426', '#3a2210', 1993, 0.35);
    tray.receiveShadows = true; tray.isPickable = false; tray.parent = root;
    const felt = B.MeshBuilder.CreateGround('ff-felt', { width: 3.5, height: 3.5 }, scene);
    felt.position.set(F.trayX, -0.015, 0); felt.material = mats.plastic('#24402e', { gloss: 0.04 }); felt.isPickable = false; felt.parent = root;
    const dish = B.MeshBuilder.CreateCylinder('ff-dish', { diameter: 1.1, height: 0.1, tessellation: 48 }, scene);
    dish.position.set(-1.5, -0.06, -3.05); dish.material = mats.plastic('#c9a46a', { gloss: 0.3 }); dish.isPickable = false; dish.parent = root;
    for (let i = 0; i < 34; i++) {
        const { x, z } = F.xz(i);
        const size = i >= 32 ? 1.0 : i % 8 < 4 ? 0.95 : 0.8;
        const pick = B.MeshBuilder.CreateBox(`tile-${i}`, { width: size, height: TILE_H, depth: size }, scene);
        pick.position.set(x, -TILE_H / 2, z);
        pick.isVisible = false; pick.metadata = { cell: i }; pick.parent = root;
        cells.set(i, { pos: new B.Vector3(x, 0, z), pick });
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.82 }, markerLift: 0.02 };
}

// ── Sprouts: a sheet of squared paper on a desk ─

/** As SproutsRules: a 25×25 grid, row 0 the game's state, rows 1–24 the paper; 0.36 a cell. */
export const SPROUTS = { step: 0.36, xz: i => ({ x: (i % 25 - 12) * 0.36, z: (12.5 - Math.floor(i / 25)) * 0.36 }) };

function buildSprouts(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const S = SPROUTS.step, W = 25 * S + 0.6, D = 24 * S + 0.6;
    const desk = B.MeshBuilder.CreateBox('sprouts-desk', { width: W + 2.4, height: 0.3, depth: D + 1.6 }, scene);
    desk.position.y = -0.17; desk.material = mats.wood('sprouts-desk', '#7a5434', '#3e2614', 1967, 0.45);
    desk.receiveShadows = true; desk.isPickable = false; desk.parent = root;
    const res = 48;
    const paper = B.MeshBuilder.CreateGround('sprouts-paper', { width: W, height: D }, scene);
    paper.position.y = -0.015; paper.rotation.y = 0.01;
    paper.material = mats.canvas('sprouts-paper', Math.round(W * res), Math.round(D * res), (ctx, w, h) => {
        ctx.fillStyle = '#f6f1e2'; ctx.fillRect(0, 0, w, h);
        ctx.strokeStyle = 'rgba(90, 140, 200, 0.18)'; ctx.lineWidth = 1;
        for (let x = 0; x < w; x += S * res) { ctx.beginPath(); ctx.moveTo(x, 0); ctx.lineTo(x, h); ctx.stroke(); }
        for (let y = 0; y < h; y += S * res) { ctx.beginPath(); ctx.moveTo(0, y); ctx.lineTo(w, y); ctx.stroke(); }
        ctx.strokeStyle = 'rgba(200, 60, 60, 0.35)'; ctx.lineWidth = 2;
        ctx.beginPath(); ctx.moveTo(0.4 * res, 0); ctx.lineTo(0.4 * res, h); ctx.stroke();
    }, { gloss: 0.04 });
    paper.receiveShadows = true; paper.isPickable = false; paper.parent = root;
    // A pencil lying beside the sheet.
    const pencil = B.MeshBuilder.CreateCylinder('sprouts-pencil', { diameter: 0.16, height: 3.2, tessellation: 6 }, scene);
    pencil.rotation.x = Math.PI / 2; pencil.rotation.y = 0.2; pencil.position.set(W / 2 + 0.6, 0.06, -0.5);
    pencil.material = mats.plastic('#e8b92a', { gloss: 0.4 }); pencil.isPickable = false; pencil.parent = root;
    for (let i = 25; i < 625; i++) {
        const { x, z } = SPROUTS.xz(i);
        const pick = B.MeshBuilder.CreateBox(`tile-${i}`, { width: S, height: TILE_H, depth: S }, scene);
        pick.position.set(x, -TILE_H / 2, z);
        pick.isVisible = false; pick.metadata = { cell: i }; pick.parent = root;
        cells.set(i, { pos: new B.Vector3(x, 0, z), pick });
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.55 }, markerLift: 0.01 };
}

// ── Ultimate Tic-Tac-Toe: nine 3×3 boards with channels between them; won boards carry a big mark ─

const UTTT_LINES = [[0, 1, 2], [3, 4, 5], [6, 7, 8], [0, 3, 6], [1, 4, 7], [2, 5, 8], [0, 4, 8], [2, 4, 6]];

/** As UltimateTicTacToeRules: cell = row * 9 + col; the winner of each small board (0 open, 1 X, 2 O). */
export const ULTIMATE = {
    gap: 0.32,
    xz: i => {
        const r = Math.floor(i / 9), c = i % 9;
        return { x: c - 4 + (Math.floor(c / 3) - 1) * ULTIMATE.gap, z: 4 - r - (Math.floor(r / 3) - 1) * ULTIMATE.gap };
    },
    winners: owners => Array.from({ length: 9 }, (_, b) => {
        const at = s => owners[(Math.floor(b / 3) * 3 + Math.floor(s / 3)) * 9 + (b % 3) * 3 + (s % 3)] ?? 0;
        for (const [a, m, z] of UTTT_LINES) if (at(a) && at(a) === at(m) && at(a) === at(z)) return at(a);
        return 0;
    }),
};

function buildUltimate(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const span = 9 + ULTIMATE.gap * 2 + 0.8;
    const slab = B.MeshBuilder.CreateBox('uttt-slab', { width: span, height: 0.25, depth: span }, scene);
    slab.position.y = -TILE_H - 0.125;
    slab.material = mats.plastic('#1b1f2a', { gloss: 0.45 });
    slab.receiveShadows = true; slab.isPickable = false; slab.parent = root;
    const winners = ULTIMATE.winners(state.owners ?? []);
    const colour = w => (w === 1 ? state.xColor : state.oColor);
    for (let b = 0; b < 9; b++) {
        // A plate under each small board, glowing faintly in its winner's colour.
        const centre = ULTIMATE.xz((Math.floor(b / 3) * 3 + 1) * 9 + (b % 3) * 3 + 1);
        const plate = B.MeshBuilder.CreateBox(`uttt-plate-${b}`, { width: 3.1, height: 0.02, depth: 3.1 }, scene);
        plate.position.set(centre.x, -TILE_H - 0.005, centre.z);
        plate.material = winners[b] ? mats.plastic(colour(winners[b]), { gloss: 0.3, emissive: 0.35 }) : mats.plastic('#2c3342', { gloss: 0.4 });
        plate.receiveShadows = true; plate.isPickable = false; plate.parent = root;
        if (winners[b]) {
            const mark = B.MeshBuilder.CreateGround(`uttt-won-${b}`, { width: 2.9, height: 2.9 }, scene);
            mark.position.set(centre.x, 0.004, centre.z);
            mark.material = mats.canvas(`uttt-won-${winners[b]}-${colour(winners[b])}`, 256, 256, (ctx, w) => {
                ctx.clearRect(0, 0, w, w);
                ctx.strokeStyle = colour(winners[b]); ctx.globalAlpha = 0.55; ctx.lineWidth = 26; ctx.lineCap = 'round';
                ctx.beginPath();
                if (winners[b] === 1) { ctx.moveTo(40, 40); ctx.lineTo(216, 216); ctx.moveTo(216, 40); ctx.lineTo(40, 216); }
                else ctx.arc(128, 128, 88, 0, Math.PI * 2);
                ctx.stroke();
            }, { alpha: true, emissive: 0.8 });
            mark.isPickable = false; mark.parent = root;
        }
    }
    for (let i = 0; i < 81; i++) {
        const { x, z } = ULTIMATE.xz(i);
        const tile = B.MeshBuilder.CreateBox(`tile-${i}`, { width: 0.9, height: TILE_H, depth: 0.9 }, scene);
        tile.position.set(x, -TILE_H / 2, z);
        tile.material = winners[Math.floor(Math.floor(i / 9) / 3) * 3 + Math.floor((i % 9) / 3)] ? mats.plastic('#454d5e', { gloss: 0.5, alpha: 0.55 }) : mats.plastic('#3a4150', { gloss: 0.5 });
        tile.receiveShadows = true; tile.metadata = { cell: i }; tile.parent = root;
        cells.set(i, { pos: new B.Vector3(x, 0, z), pick: tile });
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.55 }, markerLift: 0.012 };
}

// ── Farkle: six dice on a felt tray with a strip for dice set aside, the cup, and a score pad ─

/**
 * As FarkleRules: an 8×8 grid. Row 0 holds the six dice (0–5), the cup (6) and the turn's points (7);
 * player p's score is cell p × 8. Dice set aside stand forward in the tray's strip.
 */
export const FARKLE = {
    dieX: k => -6.5 + k * 1.2, dieZ: 1.2, cup: { x: -3.5, z: 3.7 }, turn: { x: -0.6, z: 3.7 },
    slateX: 3.4, rowZ: p => 2.2 - (p - 1) * 1.15,
};

function buildFarkle(B, scene, mats, state) {
    const players = Math.max(2, Math.min(4, state.players ?? 2));
    const colours = state.colours?.length ? state.colours : [state.xColor, state.oColor];
    const root = new B.TransformNode('board', scene);
    const cells = new Map();

    const table = B.MeshBuilder.CreateBox('farkle-table', { width: 15.4, height: 0.3, depth: 9.6 }, scene);
    table.position.set(-1.2, -0.16, 0.6);
    table.material = mats.wood('farkle-table', '#6a4326', '#36200f', 1996, 0.4);
    table.receiveShadows = true; table.isPickable = false; table.parent = root;

    // The tray: red felt in a wooden rim, with a dashed strip for the dice set aside.
    const trayW = 8.0, trayD = 6.2, trayX = -3.5, trayZ = 0.6;
    const felt = B.MeshBuilder.CreateGround('farkle-felt', { width: trayW, height: trayD }, scene);
    felt.position.set(trayX, 0.002, trayZ);
    felt.material = mats.canvas('farkle-felt', 640, 500, (ctx, w, h) => {
        ctx.fillStyle = '#7a1f22'; ctx.fillRect(0, 0, w, h);
        for (let k = 0; k < 6000; k++) { ctx.fillStyle = k % 2 ? 'rgba(0, 0, 0, 0.09)' : 'rgba(255, 220, 220, 0.04)'; ctx.fillRect((k * 7919) % w, (k * 104729) % h, 2, 2); }
        ctx.strokeStyle = 'rgba(245, 220, 170, 0.4)'; ctx.lineWidth = 3; ctx.setLineDash([10, 8]);
        ctx.strokeRect(20, h * 0.66, w - 40, h * 0.22);
        ctx.setLineDash([]);
        ctx.fillStyle = 'rgba(245, 220, 170, 0.5)'; ctx.font = 'italic 600 26px Georgia, serif'; ctx.textAlign = 'center';
        ctx.fillText('set aside', w / 2, h * 0.95);
    }, { gloss: 0.02 });
    felt.receiveShadows = true; felt.isPickable = false; felt.parent = root;
    const rimMat = mats.wood('farkle-rim', '#4a2c16', '#24140a', 57, 0.35);
    for (const [w, d, x, z] of [[trayW + 0.3, 0.15, 0, trayD / 2], [trayW + 0.3, 0.15, 0, -trayD / 2], [0.15, trayD, trayW / 2, 0], [0.15, trayD, -trayW / 2, 0]]) {
        const rim = B.MeshBuilder.CreateBox('farkle-rim', { width: w, height: 0.28, depth: d }, scene);
        rim.position.set(trayX + x, 0.13, trayZ + z);
        rim.material = rimMat; rim.isPickable = false; rim.receiveShadows = true; rim.parent = root;
    }

    // The score pad: each player's colour on a ruled line, the scores inked on by the pieces.
    const slateW = 3.6, slateD = 1.15 * players + 1.0;
    const slate = B.MeshBuilder.CreateBox('farkle-pad', { width: slateW, height: 0.06, depth: slateD }, scene);
    const slateZ = (FARKLE.rowZ(1) + FARKLE.rowZ(players)) / 2 + 0.25;
    slate.position.set(FARKLE.slateX, 0.03, slateZ);
    slate.material = mats.wood('farkle-slate-frame', '#8a6a44', '#5a4026', 61, 0.3);
    slate.receiveShadows = true; slate.isPickable = false; slate.parent = root;
    const face = B.MeshBuilder.CreateGround('farkle-slate-face', { width: slateW, height: slateD }, scene);
    face.position.set(FARKLE.slateX, 0.061, slateZ);
    face.material = mats.canvas(`farkle-pad-${players}-${colours.join(',')}`, Math.round(slateW * 100), Math.round(slateD * 100), (ctx, w, h) => {
        ctx.fillStyle = '#f4ecd6'; ctx.fillRect(0, 0, w, h);
        ctx.strokeStyle = '#8a6a44'; ctx.lineWidth = 14; ctx.strokeRect(0, 0, w, h);
        ctx.strokeStyle = 'rgba(60, 90, 140, 0.35)'; ctx.lineWidth = 2;
        for (let y = 100; y < h - 20; y += 115) { ctx.beginPath(); ctx.moveTo(20, y); ctx.lineTo(w - 20, y); ctx.stroke(); }
        ctx.fillStyle = '#2b2116'; ctx.font = '700 40px Georgia, serif'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
        ctx.fillText('SCORES', w / 2, 52);
        for (let p = 1; p <= players; p++) {
            const y = 100 + (p - 1) * 115 + 40;
            ctx.fillStyle = colours[p - 1] ?? '#888';
            ctx.beginPath(); ctx.arc(46, y, 18, 0, Math.PI * 2); ctx.fill();
        }
    }, { gloss: 0.1 });
    face.receiveShadows = true; face.isPickable = false; face.parent = root;

    // "This turn" label beside the turn's points.
    const label = B.MeshBuilder.CreateGround('farkle-turn-label', { width: 2.8, height: 0.7 }, scene);
    label.position.set(FARKLE.turn.x, 0.004, FARKLE.turn.z + 0.7);
    label.material = mats.canvas('farkle-turn-label', 256, 64, (ctx, w, h) => {
        ctx.clearRect(0, 0, w, h);
        ctx.fillStyle = 'rgba(245, 225, 190, 0.95)'; ctx.font = 'italic 700 44px Georgia, serif'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
        ctx.fillText('this turn', w / 2, h / 2);
    }, { alpha: true, emissive: 0.4 });
    label.isPickable = false; label.parent = root;

    const place = (cell, x, z, w, d, y = 0.006) => {
        const pick = B.MeshBuilder.CreateBox(`tile-${cell}`, { width: w, height: TILE_H, depth: d }, scene);
        pick.position.set(x, y - TILE_H / 2, z);
        pick.isVisible = false; pick.metadata = { cell }; pick.parent = root;
        cells.set(cell, { pos: new B.Vector3(x, y, z), pick });
    };
    for (let k = 0; k < 6; k++) place(k, FARKLE.dieX(k), FARKLE.dieZ, 1.1, 1.2);
    place(6, FARKLE.cup.x, FARKLE.cup.z, 1.6, 1.6);
    place(7, FARKLE.turn.x, FARKLE.turn.z, 1.6, 0.8);
    for (let p = 1; p <= players; p++) {
        const z = 100 + (p - 1) * 115 + 40; // as drawn on the slate, in canvas pixels
        place(p * 8, FARKLE.slateX + 0.35, slateZ + slateD / 2 - z / 100, 2.0, 0.9, 0.065);
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.68 }, markerLift: 0.012 };
}

// ── Liar's Dice: cups round an oval table, the bid in the middle, and a bid pad before the viewer ─

/**
 * As LiarsDiceRules: a 10×10 grid. Row 0: the turn (0), the bid (1), the call's count (2), the loser (3).
 * Row p (players 1–6): five dice (0–4), the cup (5) and the player's last bid (6). Rows 7–9: the bid pad,
 * a column a face. The viewer sits nearest the camera, the others round the table in turn order.
 */
export const LIARS = {
    seat(state, p) {
        const players = Math.max(2, Math.min(6, state.players ?? 2)), viewer = (state.viewer ?? 1) - 1;
        const r = ((p - 1) - viewer + players) % players;
        const a = -Math.PI / 2 + r * 2 * Math.PI / players;
        return { x: 4.9 * Math.cos(a), z: 0.9 + 2.9 * Math.sin(a), a };
    },
    /** Five dice in a tight cluster under where the cup comes down. */
    die: k => [[-0.34, 0.2], [0.34, 0.2], [-0.5, -0.32], [0, -0.32], [0.5, -0.32]][k],
    pad: (row, face) => ({ x: -3.25 + (face - 1) * 1.3, z: -3.15 - row * 0.95 }),
};

function buildLiarsDice(B, scene, mats, state) {
    const players = Math.max(2, Math.min(6, state.players ?? 2));
    const root = new B.TransformNode('board', scene);
    const cells = new Map();

    const table = B.MeshBuilder.CreateBox('liar-table', { width: 15, height: 0.3, depth: 12.4 }, scene);
    table.position.set(0, -0.16, -0.4);
    table.material = mats.wood('liar-table', '#5a3820', '#2c190c', 1532, 0.4);
    table.receiveShadows = true; table.isPickable = false; table.parent = root;

    // Green baize in an oval (a disc stretched), with a pale ring where the bids are called. Opaque, so
    // the chalked bids on it always draw on top.
    const felt = B.MeshBuilder.CreateDisc('liar-felt', { radius: 1, tessellation: 96 }, scene);
    felt.rotation.x = Math.PI / 2;
    felt.scaling.set(6.6, 4.0, 1);
    felt.position.set(0, 0.002, 0.9);
    felt.material = mats.canvas('liar-felt', 1024, 1024, (ctx, w, h) => {
        ctx.fillStyle = '#1f5a3a'; ctx.fillRect(0, 0, w, h);
        for (let k = 0; k < 12000; k++) { ctx.fillStyle = k % 2 ? 'rgba(0, 0, 0, 0.08)' : 'rgba(220, 255, 220, 0.04)'; ctx.fillRect((k * 7919) % w, (k * 104729) % h, 2, 2); }
        ctx.strokeStyle = '#c9a45c'; ctx.lineWidth = 16;
        ctx.beginPath(); ctx.arc(w / 2, h / 2, w / 2 - 10, 0, Math.PI * 2); ctx.stroke();
        ctx.strokeStyle = 'rgba(245, 225, 170, 0.35)'; ctx.lineWidth = 5; ctx.setLineDash([18, 12]);
        ctx.beginPath(); ctx.arc(w / 2, h / 2, w * 0.15, 0, Math.PI * 2); ctx.stroke();
        ctx.setLineDash([]);
    }, { gloss: 0.02 });
    felt.receiveShadows = true; felt.isPickable = false; felt.parent = root;

    // The bid pad: a slate before the viewer, a column a face, its numbers chalked on by the pieces.
    const pad = B.MeshBuilder.CreateBox('liar-pad', { width: 8.3, height: 0.06, depth: 3.2 }, scene);
    pad.position.set(0, 0.03, -4.1);
    pad.material = mats.wood('liar-pad-frame', '#7a5a38', '#4a3220', 77, 0.3);
    pad.receiveShadows = true; pad.isPickable = false; pad.parent = root;
    const slate = B.MeshBuilder.CreateGround('liar-pad-face', { width: 8.0, height: 2.95 }, scene);
    slate.position.set(0, 0.061, -4.1);
    slate.material = mats.canvas(`liar-pad-${state.variant ?? 0}`, 800, 295, (ctx, w, h) => {
        ctx.fillStyle = '#26302c'; ctx.fillRect(0, 0, w, h);
        for (let k = 0; k < 3000; k++) { ctx.fillStyle = 'rgba(255, 255, 255, 0.025)'; ctx.fillRect((k * 7919) % w, (k * 104729) % h, 3, 2); }
        ctx.strokeStyle = 'rgba(240, 240, 230, 0.25)'; ctx.lineWidth = 2;
        for (let f = 1; f < 6; f++) { ctx.beginPath(); ctx.moveTo(f * w / 6.15 + 9, 10); ctx.lineTo(f * w / 6.15 + 9, h - 10); ctx.stroke(); }
        if ((state.variant ?? 0) !== 1) {
            ctx.fillStyle = 'rgba(240, 240, 230, 0.55)'; ctx.font = 'italic 600 24px Georgia, serif'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
            ctx.fillText('1s are', w / 12.3 + 4, h / 2 - 16); ctx.fillText('wild', w / 12.3 + 4, h / 2 + 16);
        }
    }, { gloss: 0.05 });
    slate.receiveShadows = true; slate.isPickable = false; slate.parent = root;

    const place = (cell, x, z, w, d, y = 0.006) => {
        const pick = B.MeshBuilder.CreateBox(`tile-${cell}`, { width: w, height: TILE_H, depth: d }, scene);
        pick.position.set(x, y - TILE_H / 2, z);
        pick.isVisible = false; pick.metadata = { cell }; pick.parent = root;
        cells.set(cell, { pos: new B.Vector3(x, y, z), pick });
    };
    place(0, 0, 0.9, 0.5, 0.5);
    place(1, 0, 1.15, 2.6, 1.0);
    place(2, 0, 0.35, 2.0, 0.5);
    place(3, 0, 0.0, 0.5, 0.5);
    for (let p = 1; p <= players; p++) {
        const s = LIARS.seat(state, p);
        for (let k = 0; k < 5; k++) {
            const [dx, dz] = LIARS.die(k);
            place(p * 10 + k, s.x + dx, s.z + dz, 0.5, 0.5);
        }
        place(p * 10 + 5, s.x, s.z, 1.7, 1.5);
        // The last bid, chalked between the seat and the middle.
        place(p * 10 + 6, s.x * 0.62, 0.9 + (s.z - 0.9) * 0.55, 1.5, 0.6);
    }
    for (let r = 0; r < 3; r++)
        for (let f = 1; f <= 6; f++) {
            const { x, z } = LIARS.pad(r, f);
            place((7 + r) * 10 + f - 1, x, z, 1.2, 0.85, 0.066);
        }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.72 }, markerLift: 0.012 };
}

// ── Goofspiel: a card table with the prize in the middle and each player's suit fanned before them ─

/**
 * As GoofspielRules: a 14×14 grid. Row 0: the turn, the prize (1), the prizes carried over (2). Row p:
 * player p's cards (count = value) and score (column 13). Row 4: the bids, face down; row 5: last round's,
 * face up, and its prize (cell 75). The viewer sits nearest the camera; with three, the others share the far side.
 */
export const GOOF = {
    suit: p => [0, 0, 1, 3][p] ?? 0, // spades, hearts, clubs; the prizes are diamonds (2)
    /** Where seat p sits: its hand's centre, card spacing and facing. */
    seat(state, p) {
        const n = Math.max(2, Math.min(3, state.players ?? 2)), viewer = (state.viewer ?? 1) - 1;
        const r = ((p - 1) - viewer + n) % n;
        if (r === 0) return { x: 0, z: -4.3, step: 0.92, yaw: 0, near: true };
        if (n === 2) return { x: 0, z: 4.5, step: 0.7, yaw: Math.PI, near: false };
        return { x: r === 1 ? 4.6 : -4.6, z: 4.5, step: 0.62, yaw: Math.PI, near: false };
    },
    hand: (s, v) => ({ x: s.x + (s.near ? 1 : -1) * (v - 7) * s.step, z: s.z }),
    bid: s => ({ x: s.x - 0.75, z: s.near ? -2.0 : 2.2 }),
    last: s => ({ x: s.x + 0.75, z: s.near ? -2.0 : 2.2 }),
    score: s => ({ x: s.near ? 7.4 : s.x, z: s.near ? -4.3 : 6.1 }),
    prize: { x: -0.8, z: 0.1 }, pot: { x: 0.8, z: 0.1 }, lastPrize: { x: -2.9, z: 0.1 },
};

function buildGoofspiel(B, scene, mats, state) {
    const players = Math.max(2, Math.min(3, state.players ?? 2));
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const W = 17.4, D = 13.6, cz = 0.4;

    const rim = B.MeshBuilder.CreateBox('goof-rim', { width: W + 0.6, height: 0.3, depth: D + 0.6 }, scene);
    rim.position.set(0, -0.16, cz);
    rim.material = mats.wood('goof-rim', '#4a2a18', '#22120a', 1930, 0.5);
    rim.receiveShadows = true; rim.isPickable = false; rim.parent = root;
    const felt = B.MeshBuilder.CreateGround('goof-felt', { width: W, height: D }, scene);
    felt.position.set(0, 0.001, cz);
    const res = 60;
    felt.material = mats.canvas(`goof-felt-${players}-${state.viewer ?? 1}`, Math.round(W * res), Math.round(D * res), (ctx, w, h) => {
        ctx.fillStyle = '#28305a'; ctx.fillRect(0, 0, w, h);
        for (let k = 0; k < 14000; k++) { ctx.fillStyle = k % 2 ? 'rgba(0, 0, 0, 0.08)' : 'rgba(255, 255, 255, 0.03)'; ctx.fillRect((k * 7919) % w, (k * 104729) % h, 2, 2); }
        const g = ctx.createRadialGradient(w / 2, h / 2, h * 0.15, w / 2, h / 2, w * 0.6);
        g.addColorStop(0, 'rgba(255, 250, 230, 0.08)'); g.addColorStop(1, 'rgba(0, 0, 0, 0.35)');
        ctx.fillStyle = g; ctx.fillRect(0, 0, w, h);
        const px = (x, z) => [(x + W / 2) * res, (cz + D / 2 - z) * res];
        const outline = (x, z, label) => {
            const [sx, sy] = px(x - 0.6, z + 0.8);
            ctx.strokeStyle = 'rgba(230, 230, 245, 0.35)'; ctx.lineWidth = 3;
            ctx.beginPath(); ctx.roundRect(sx, sy, 1.2 * res, 1.6 * res, 8); ctx.stroke();
            if (!label) return;
            ctx.fillStyle = 'rgba(230, 230, 245, 0.55)'; ctx.font = 'italic 600 20px Georgia, serif'; ctx.textAlign = 'center';
            ctx.fillText(label, sx + 0.6 * res, sy + 1.6 * res + 22);
        };
        outline(GOOF.prize.x, GOOF.prize.z, 'prize');
        outline(GOOF.lastPrize.x, GOOF.lastPrize.z, 'last prize');
        for (let p = 1; p <= players; p++) {
            const s = GOOF.seat(state, p), b = GOOF.bid(s), l = GOOF.last(s);
            outline(b.x, b.z, 'bid'); outline(l.x, l.z, 'last');
        }
    }, { gloss: 0.03 });
    felt.receiveShadows = true; felt.isPickable = false; felt.parent = root;

    const place = (cell, x, z, w, d, y = 0.006) => {
        const pick = B.MeshBuilder.CreateBox(`tile-${cell}`, { width: w, height: TILE_H, depth: d }, scene);
        pick.position.set(x, y - TILE_H / 2, z);
        pick.isVisible = false; pick.metadata = { cell }; pick.parent = root;
        cells.set(cell, { pos: new B.Vector3(x, y, z), pick });
    };
    place(1, GOOF.prize.x, GOOF.prize.z, 1.2, 1.6);
    place(2, GOOF.pot.x, GOOF.pot.z, 1.2, 1.6);
    place(75, GOOF.lastPrize.x, GOOF.lastPrize.z, 1.2, 1.6);
    for (let p = 1; p <= players; p++) {
        const s = GOOF.seat(state, p);
        for (let v = 1; v <= 13; v++) {
            const { x, z } = GOOF.hand(s, v);
            // Later cards lie a hair higher so the overlap is clean; only the uncovered strip is clicked.
            place(p * 14 + v - 1, x, z, s.step, 1.5, 0.006 + v * 0.002);
        }
        const b = GOOF.bid(s), l = GOOF.last(s), sc = GOOF.score(s);
        place(56 + p - 1, b.x, b.z, 1.2, 1.6);
        place(70 + p - 1, l.x, l.z, 1.2, 1.6);
        place(p * 14 + 13, sc.x, sc.z, 1.4, 0.8);
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.62 }, markerLift: 0.03 };
}

// ── Minesweeper: a steel tray of squares; covered ones are raised tiles drawn as pieces ─

/** As MinesweeperRules: the field fills the top-left of a square grid (9×9, 16×16 or 30×16). */
export const MINES = {
    field: size => ({ 11: [9, 9, 10], 18: [16, 16, 40], 32: [30, 16, 99] })[size] ?? [9, 9, 10],
    pos: (size, i) => {
        const [cols, rows] = MINES.field(size), r = Math.floor(i / size), c = i % size;
        return { x: c - (cols - 1) / 2, z: (rows - 1) / 2 - r };
    },
};

function buildMinesweeper(B, scene, mats, state) {
    const size = state.size, [cols, rows] = MINES.field(size);
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const frame = B.MeshBuilder.CreateBox('mine-frame', { width: cols + 1.2, height: 0.4, depth: rows + 1.2 }, scene);
    frame.position.y = -0.21;
    frame.material = mats.plastic('#4a5060', { gloss: 0.45 });
    frame.receiveShadows = true; frame.isPickable = false; frame.parent = root;
    const floor = B.MeshBuilder.CreateGround('mine-floor', { width: cols, height: rows }, scene);
    floor.position.y = 0.002;
    floor.material = mats.canvas(`mine-floor-${cols}x${rows}`, cols * 48, rows * 48, (ctx, w, h) => {
        ctx.fillStyle = '#d9d6cc'; ctx.fillRect(0, 0, w, h);
        ctx.strokeStyle = 'rgba(90, 90, 100, 0.45)'; ctx.lineWidth = 2;
        for (let c = 0; c <= cols; c++) { ctx.beginPath(); ctx.moveTo(c * 48, 0); ctx.lineTo(c * 48, h); ctx.stroke(); }
        for (let r = 0; r <= rows; r++) { ctx.beginPath(); ctx.moveTo(0, r * 48); ctx.lineTo(w, r * 48); ctx.stroke(); }
    }, { gloss: 0.1 });
    floor.receiveShadows = true; floor.isPickable = false; floor.parent = root;
    for (let r = 0; r < rows; r++)
        for (let c = 0; c < cols; c++) {
            const i = r * size + c, { x, z } = MINES.pos(size, i);
            const pick = B.MeshBuilder.CreateBox(`tile-${i}`, { width: 0.98, height: TILE_H, depth: 0.98 }, scene);
            pick.position.set(x, 0.006 - TILE_H / 2, z);
            pick.isVisible = false; pick.metadata = { cell: i }; pick.parent = root;
            cells.set(i, { pos: new B.Vector3(x, 0.006, z), pick });
        }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: cols > 20 ? 0.42 : 0.5 }, markerLift: 0.3 };
}

// ── Nonograms: a paper grid on a drawing board, the clues printed beside it ─

/** As NonogramRules: clues in the top rows and left columns, the picture below and to the right. */
export const NONO = {
    side: size => ({ 9: 5, 16: 10, 24: 15 })[size] ?? 5,
    clues: size => Math.ceil(NONO.side(size) / 2),
    pos: (size, i) => {
        const shown = NONO.side(size) + NONO.clues(size), r = Math.floor(i / size), c = i % size;
        return { x: c - (shown - 1) / 2, z: (shown - 1) / 2 - r };
    },
};

function buildNonogram(B, scene, mats, state) {
    const size = state.size, n = NONO.side(size), k = NONO.clues(size), shown = n + k;
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const desk = B.MeshBuilder.CreateBox('nono-board', { width: shown + 1.4, height: 0.3, depth: shown + 1.4 }, scene);
    desk.position.y = -0.16;
    desk.material = mats.wood('nono-board', '#b98a52', '#7a5430', 37, 0.35);
    desk.receiveShadows = true; desk.isPickable = false; desk.parent = root;
    const res = 64;
    const paper = B.MeshBuilder.CreateGround('nono-paper', { width: shown + 0.6, height: shown + 0.6 }, scene);
    paper.position.y = 0.002;
    paper.material = mats.canvas(`nono-paper-${n}`, Math.round((shown + 0.6) * res), Math.round((shown + 0.6) * res), (ctx, w, h) => {
        const o = 0.3 * res;
        ctx.fillStyle = '#f7f3e8'; ctx.fillRect(0, 0, w, h);
        ctx.fillStyle = '#ece5d2'; // the clue bands
        ctx.fillRect(o + k * res, o, n * res, k * res);
        ctx.fillRect(o, o + k * res, k * res, n * res);
        ctx.strokeStyle = '#9c927a'; ctx.lineWidth = 1.5;
        for (let j = 0; j <= n; j++) {
            ctx.lineWidth = j % 5 === 0 ? 3.5 : 1.5;
            ctx.beginPath(); ctx.moveTo(o + (k + j) * res, o); ctx.lineTo(o + (k + j) * res, o + shown * res); ctx.stroke();
            ctx.beginPath(); ctx.moveTo(o, o + (k + j) * res); ctx.lineTo(o + shown * res, o + (k + j) * res); ctx.stroke();
        }
    }, { gloss: 0.05 });
    paper.receiveShadows = true; paper.isPickable = false; paper.parent = root;
    for (let r = 0; r < shown; r++)
        for (let c = 0; c < shown; c++) {
            if (r < k && c < k) continue;
            const i = r * size + c, { x, z } = NONO.pos(size, i);
            const pick = B.MeshBuilder.CreateBox(`tile-${i}`, { width: 0.98, height: TILE_H, depth: 0.98 }, scene);
            pick.position.set(x, 0.006 - TILE_H / 2, z);
            pick.isVisible = false; pick.metadata = { cell: i }; pick.parent = root;
            cells.set(i, { pos: new B.Vector3(x, 0.006, z), pick });
        }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.32 }, markerLift: 0.02 };
}

// ── Concentration: the cards in a grid on green baize, each player's pairs stacked along the near edge ─

/** As ConcentrationRules: the cards fill rows 0–5 of a 14-wide grid (4×6, 6×6 or 4×13); row 7 holds the pairs. */
export const PAIRS = {
    layout: variant => [[4, 6], [6, 6], [4, 13]][variant ?? 0] ?? [4, 6],
    gapX: 1.3, gapZ: 1.75,
    pos(state, i) {
        const [rows, cols] = PAIRS.layout(state.variant), r = Math.floor(i / 14), c = i % 14;
        return { x: (c - (cols - 1) / 2) * PAIRS.gapX, z: ((rows - 1) / 2 - r) * PAIRS.gapZ + 0.9 };
    },
};

function buildConcentration(B, scene, mats, state) {
    const [rows, cols] = PAIRS.layout(state.variant), players = Math.max(2, Math.min(4, state.players ?? 2));
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const W = Math.max(cols * PAIRS.gapX + 1.6, 12), top = (rows / 2) * PAIRS.gapZ + 1.6, bottom = -(rows / 2) * PAIRS.gapZ - 2.6;
    const D = top - bottom, cz = (top + bottom) / 2;
    const rim = B.MeshBuilder.CreateBox('pairs-rim', { width: W + 0.6, height: 0.3, depth: D + 0.6 }, scene);
    rim.position.set(0, -0.16, cz);
    rim.material = mats.wood('pairs-rim', '#6a3c20', '#341c0c', 1959, 0.45);
    rim.receiveShadows = true; rim.isPickable = false; rim.parent = root;
    const felt = B.MeshBuilder.CreateGround('pairs-felt', { width: W, height: D }, scene);
    felt.position.set(0, 0.001, cz);
    felt.material = mats.canvas(`pairs-felt-${state.variant ?? 0}`, Math.round(W * 50), Math.round(D * 50), (ctx, w, h) => {
        ctx.fillStyle = '#21593f'; ctx.fillRect(0, 0, w, h);
        for (let k = 0; k < 14000; k++) { ctx.fillStyle = k % 2 ? 'rgba(0, 0, 0, 0.08)' : 'rgba(220, 255, 220, 0.035)'; ctx.fillRect((k * 7919) % w, (k * 104729) % h, 2, 2); }
        const g = ctx.createRadialGradient(w / 2, h / 2, h * 0.15, w / 2, h / 2, w * 0.6);
        g.addColorStop(0, 'rgba(255, 255, 230, 0.07)'); g.addColorStop(1, 'rgba(0, 0, 0, 0.3)');
        ctx.fillStyle = g; ctx.fillRect(0, 0, w, h);
    }, { gloss: 0.03 });
    felt.receiveShadows = true; felt.isPickable = false; felt.parent = root;

    const place = (cell, x, z, w, d, y = 0.006) => {
        const pick = B.MeshBuilder.CreateBox(`tile-${cell}`, { width: w, height: TILE_H, depth: d }, scene);
        pick.position.set(x, y - TILE_H / 2, z);
        pick.isVisible = false; pick.metadata = { cell }; pick.parent = root;
        cells.set(cell, { pos: new B.Vector3(x, y, z), pick });
    };
    for (let r = 0; r < rows; r++)
        for (let c = 0; c < cols; c++) {
            const i = r * 14 + c, { x, z } = PAIRS.pos(state, i);
            place(i, x, z, 1.2, 1.6);
        }
    // Each player's pairs, along the near edge.
    for (let p = 1; p <= players; p++) place(7 * 14 + p - 1, (p - (players + 1) / 2) * Math.min(4, W / players), bottom + 1.3, 2.4, 1.6);
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.5 }, markerLift: 0.03 };
}

// ── Carrom: a square plywood board in a wide frame, a pocket in each corner ─

/**
 * As CarromRules: millimetres on the board become units of 100 mm (x across, z = y up the board).
 * Aim points are cells r × 28 + c (r, c < 25), 30 mm apart; baseline spots are rows 25 (White, bottom)
 * and 26 (Black, top); the coins and striker are drawn where their counts say, so their cells sit at
 * the centre and the pieces carry the offset (`carromOffset`).
 */
export const CARROM_BOARD = {
    scale: 0.01,
    aim: (r, c) => ({ x: (-360 + 30 * c) / 100, z: (360 - 30 * r) / 100 }),
    baseline: k => (-234 + 18 * k) / 100,
};

/** Where a coin or the striker is drawn, from its count: on the board, or in its holder's tray beside it. */
export function carromOffset(count) {
    if (count >= CARROM.pocketed) {
        const holder = Math.floor(count / 1000) % 10, slot = count % 1000;
        const side = holder === 2 ? 1 : -1;
        return { x: 4.75 + (slot % 3) * 0.36, z: side * (0.9 + Math.floor(slot / 3) * 0.36), tray: true };
    }
    const p = CARROM.decodePos(count);
    return { x: p.x / 100, z: p.y / 100, tray: false };
}

function buildCarrom(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const S = 7.4, frame = 0.75;

    const base = B.MeshBuilder.CreateBox('carrom-frame', { width: S + frame * 2, height: 0.3, depth: S + frame * 2 }, scene);
    base.position.y = -0.17;
    base.material = mats.wood('carrom-frame', '#3a2212', '#1a0d05', 1988, 0.45);
    base.receiveShadows = true; base.isPickable = false; base.parent = root;
    // The raised cushion rails of the frame.
    for (const [w, d, x, z] of [[S + frame * 2, frame, 0, (S + frame) / 2], [S + frame * 2, frame, 0, -(S + frame) / 2], [frame, S, (S + frame) / 2, 0], [frame, S, -(S + frame) / 2, 0]]) {
        const rail = B.MeshBuilder.CreateBox('carrom-rail', { width: w, height: 0.14, depth: d }, scene);
        rail.position.set(x, 0.05, z);
        rail.material = base.material; rail.isPickable = false; rail.receiveShadows = true; rail.parent = root;
    }

    const px = 1024, mm = px / 740;
    const surface = B.MeshBuilder.CreateGround('carrom-surface', { width: S, height: S }, scene);
    surface.position.y = 0.001;
    surface.material = mats.canvas('carrom-surface', px, px, (ctx, w) => {
        drawWoodGrain(ctx, w, '#ecd3a4', '#d7b47e', 1956, 70);
        const X = v => w / 2 + v * mm, Y = v => w / 2 - v * mm;
        ctx.lineCap = 'round';
        // Baselines on all four sides: two lines with a red circle at each end.
        for (let side = 0; side < 4; side++) {
            ctx.save(); ctx.translate(w / 2, w / 2); ctx.rotate(side * Math.PI / 2); ctx.translate(-w / 2, -w / 2);
            ctx.strokeStyle = '#1c1c1c'; ctx.lineWidth = 2.2;
            for (const y of [-252 + 15.9, -252 - 15.9]) { ctx.beginPath(); ctx.moveTo(X(-235), Y(y)); ctx.lineTo(X(235), Y(y)); ctx.stroke(); }
            for (const x of [-235, 235]) {
                ctx.fillStyle = '#b3242a'; ctx.beginPath(); ctx.arc(X(x), Y(-252), 15.9 * mm, 0, Math.PI * 2); ctx.fill();
                ctx.strokeStyle = '#1c1c1c'; ctx.lineWidth = 1.6; ctx.stroke();
            }
            // The arrow towards each corner pocket.
            ctx.strokeStyle = '#1c1c1c'; ctx.lineWidth = 2;
            ctx.beginPath(); ctx.moveTo(X(-270), Y(-270)); ctx.lineTo(X(-140), Y(-140)); ctx.stroke();
            ctx.beginPath(); ctx.arc(X(-150), Y(-150), 32 * mm, Math.PI * 0.75 - 0.9, Math.PI * 0.75 + 0.9); ctx.stroke();
            ctx.restore();
        }
        // The centre: an outer circle and the ornament the coins are set on.
        ctx.strokeStyle = '#1c1c1c'; ctx.lineWidth = 2.2;
        ctx.beginPath(); ctx.arc(X(0), Y(0), 85 * mm, 0, Math.PI * 2); ctx.stroke();
        ctx.strokeStyle = '#b3242a'; ctx.lineWidth = 3;
        ctx.beginPath(); ctx.arc(X(0), Y(0), 16 * mm, 0, Math.PI * 2); ctx.stroke();
        for (let k = 0; k < 8; k++) {
            const a = k * Math.PI / 4;
            ctx.beginPath(); ctx.moveTo(X(Math.cos(a) * 20), Y(Math.sin(a) * 20)); ctx.lineTo(X(Math.cos(a) * 75), Y(Math.sin(a) * 75)); ctx.stroke();
        }
        // The pockets.
        for (const [x, y] of CARROM.pockets) {
            ctx.fillStyle = '#120a06'; ctx.beginPath(); ctx.arc(X(x), Y(y), CARROM.pocketR * mm * 1.05, 0, Math.PI * 2); ctx.fill();
            ctx.strokeStyle = '#5a3a20'; ctx.lineWidth = 3; ctx.stroke();
        }
    }, { gloss: 0.35 });
    surface.receiveShadows = true; surface.isPickable = false; surface.parent = root;

    // The trays beside the board for pocketed coins: White's nearer, Black's further away.
    for (const side of [-1, 1]) {
        const tray = B.MeshBuilder.CreateBox('carrom-tray', { width: 1.3, height: 0.08, depth: 1.5 }, scene);
        tray.position.set(5.11, -0.27, side * 1.45);
        tray.material = mats.wood('carrom-tray', '#5a3a20', '#2a180a', 77, 0.4);
        tray.receiveShadows = true; tray.isPickable = false; tray.parent = root;
    }
    const table = B.MeshBuilder.CreateBox('carrom-table', { width: 12.5, height: 0.2, depth: 9.6 }, scene);
    table.position.set(0.9, -0.42, 0);
    table.material = mats.wood('carrom-table', '#6e4a2c', '#3e2814', 2018, 0.4);
    table.receiveShadows = true; table.isPickable = false; table.parent = root;

    const place = (cell, x, z, w, d, y = 0) => {
        const pick = B.MeshBuilder.CreateBox(`tile-${cell}`, { width: w, height: TILE_H, depth: d }, scene);
        pick.position.set(x, y - TILE_H / 2 + 0.002, z);
        pick.isVisible = false; pick.metadata = { cell }; pick.parent = root;
        cells.set(cell, { pos: new B.Vector3(x, 0.002, z), pick });
    };
    for (let r = 0; r < 25; r++)
        for (let c = 0; c < 25; c++) { const p = CARROM_BOARD.aim(r, c); place(r * 28 + c, p.x, p.z, 0.3, 0.3); }
    for (let k = 0; k < 27; k++) {
        place(25 * 28 + k, CARROM_BOARD.baseline(k), -2.52, 0.18, 0.34, 0.02);
        place(26 * 28 + k, CARROM_BOARD.baseline(k), 2.52, 0.18, 0.34, 0.02);
    }
    // The coins and the striker: drawn at their own places, so their cells are the centre.
    for (let k = 0; k < CARROM.coins; k++) cells.set(CARROM.coinCell(k), { pos: new B.Vector3(0, 0.002, 0), pick: null, free: true });
    cells.set(CARROM.strikerCell, { pos: new B.Vector3(0, 0.002, 0), pick: null, free: true });
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.55 }, markerLift: 0.012, hoverSize: 0.3 };
}

// ── Letter Maze: the letter dice in a tray, the last word laid out above, the points along the near edge ─

/** As LetterMazeRules: a 16-wide grid; dice in the top-left 4×4 or 5×5, row 6 the state, row 7 the last word, row 8 the points. */
export const MAZE = {
    side: variant => (variant % 2 === 1 ? 5 : 4),
    gap: 1.12,
};

function buildLetterMaze(B, scene, mats, state) {
    const n = MAZE.side(state.variant ?? 0), players = Math.max(2, Math.min(4, state.players ?? 2));
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const half = (n - 1) / 2, trayW = n * MAZE.gap + 0.5;
    const wordZ = half * MAZE.gap + 1.55, pointsZ = -half * MAZE.gap - 1.65;
    const W = Math.max(trayW + 3, 12.4), top = wordZ + 1.5, bottom = pointsZ - 1.0, D = top - bottom, cz = (top + bottom) / 2;

    const rim = B.MeshBuilder.CreateBox('maze-rim', { width: W + 0.6, height: 0.3, depth: D + 0.6 }, scene);
    rim.position.set(0, -0.16, cz);
    rim.material = mats.wood('maze-rim', '#5a3a22', '#2a180c', 1972, 0.5);
    rim.receiveShadows = true; rim.isPickable = false; rim.parent = root;
    const felt = B.MeshBuilder.CreateGround('maze-felt', { width: W, height: D }, scene);
    felt.position.set(0, 0.001, cz);
    felt.material = mats.canvas(`maze-felt-${n}`, Math.round(W * 50), Math.round(D * 50), (ctx, w, h) => {
        ctx.fillStyle = '#7a2730'; ctx.fillRect(0, 0, w, h);
        for (let k = 0; k < 14000; k++) { ctx.fillStyle = k % 2 ? 'rgba(0, 0, 0, 0.08)' : 'rgba(255, 230, 220, 0.035)'; ctx.fillRect((k * 7919) % w, (k * 104729) % h, 2, 2); }
        const g = ctx.createRadialGradient(w / 2, h / 2, h * 0.15, w / 2, h / 2, w * 0.6);
        g.addColorStop(0, 'rgba(255, 245, 225, 0.08)'); g.addColorStop(1, 'rgba(0, 0, 0, 0.32)');
        ctx.fillStyle = g; ctx.fillRect(0, 0, w, h);
    }, { gloss: 0.03 });
    felt.receiveShadows = true; felt.isPickable = false; felt.parent = root;

    // The tray the dice sit in: a dark wooden well with a raised lip.
    const tray = B.MeshBuilder.CreateBox('maze-tray', { width: trayW, height: 0.06, depth: trayW }, scene);
    tray.position.set(0, 0.03, 0);
    tray.material = mats.wood('maze-tray', '#3b2414', '#1c0f07', 1973, 0.4);
    tray.receiveShadows = true; tray.isPickable = false; tray.parent = root;
    for (const [x, z, w, d] of [[0, trayW / 2, trayW + 0.24, 0.12], [0, -trayW / 2, trayW + 0.24, 0.12], [trayW / 2, 0, 0.12, trayW], [-trayW / 2, 0, 0.12, trayW]]) {
        const lip = B.MeshBuilder.CreateBox('maze-lip', { width: w, height: 0.22, depth: d }, scene);
        lip.position.set(x, 0.11, z);
        lip.material = mats.wood('maze-rim', '#5a3a22', '#2a180c', 1972, 0.5);
        lip.receiveShadows = true; lip.isPickable = false; lip.parent = root;
    }

    const place = (cell, x, z, w, d, y = 0.006) => {
        const pick = B.MeshBuilder.CreateBox(`tile-${cell}`, { width: w, height: TILE_H, depth: d }, scene);
        pick.position.set(x, y - TILE_H / 2, z);
        pick.isVisible = false; pick.metadata = { cell }; pick.parent = root;
        cells.set(cell, { pos: new B.Vector3(x, y, z), pick });
    };
    for (let r = 0; r < n; r++)
        for (let c = 0; c < n; c++) place(r * 16 + c, (c - half) * MAZE.gap, (half - r) * MAZE.gap, 1.05, 1.05, 0.06);
    // The last word, its letters in a row above the tray, and what it scored at the end of the row.
    for (let c = 0; c < 16; c++) place(7 * 16 + c, (c - 7.5) * 0.66, wordZ, 0.6, 0.6);
    place(6 * 16 + 3, 0, wordZ + 0.85, 3.2, 0.6);
    // Each player's points, along the near edge.
    for (let p = 1; p <= players; p++) place(8 * 16 + p - 1, (p - (players + 1) / 2) * Math.min(3.2, W / players), pointsZ, 1.6, 1.0);
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.55 }, markerLift: 0.5 };
}

// ── Shires: a 13 × 13 map on a large table, the tile in hand and the scores beside it ─

/** As ShiresRules: a 24-wide grid; the map is the top-left 13 × 13, row 17 the turn (the tile in hand at 413), rows 18–19 points and wardens. */
export const SHIRES = { size: 24, area: 13, hand: 17 * 24 + 5 };

function buildShires(B, scene, mats, state) {
    const players = Math.max(2, Math.min(4, state.players ?? 2));
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const A = SHIRES.area, half = (A - 1) / 2, W = A + 6.2, D = A + 1.2, cx = 2.6;
    const rim = B.MeshBuilder.CreateBox('shire-rim', { width: W + 0.6, height: 0.3, depth: D + 0.6 }, scene);
    rim.position.set(cx, -0.16, 0);
    rim.material = mats.wood('shire-rim', '#6a4426', '#33200f', 2000, 0.5);
    rim.receiveShadows = true; rim.isPickable = false; rim.parent = root;
    const top = B.MeshBuilder.CreateGround('shire-top', { width: W, height: D }, scene);
    top.position.set(cx, 0.001, 0);
    const res = 40;
    top.material = mats.canvas('shire-top', Math.round(W * res), Math.round(D * res), (ctx, w, h) => {
        ctx.fillStyle = '#2f4a3a'; ctx.fillRect(0, 0, w, h);
        for (let k = 0; k < 16000; k++) { ctx.fillStyle = k % 2 ? 'rgba(0, 0, 0, 0.07)' : 'rgba(230, 255, 230, 0.035)'; ctx.fillRect((k * 7919) % w, (k * 104729) % h, 2, 2); }
        // A faint grid where tiles can go.
        const x0 = (W / 2 - cx - A / 2) * res, y0 = (D / 2 - A / 2) * res;
        ctx.strokeStyle = 'rgba(255, 255, 255, 0.07)'; ctx.lineWidth = 2;
        for (let i = 0; i <= A; i++) {
            ctx.beginPath(); ctx.moveTo(x0 + i * res, y0); ctx.lineTo(x0 + i * res, y0 + A * res); ctx.stroke();
            ctx.beginPath(); ctx.moveTo(x0, y0 + i * res); ctx.lineTo(x0 + A * res, y0 + i * res); ctx.stroke();
        }
        // The spot for the tile in hand.
        const hx = (W / 2 - cx + half + 2.9) * res, hy = (D / 2 - 3.6) * res; // world (half + 2.9, 3.6)
        ctx.strokeStyle = 'rgba(255, 240, 200, 0.5)'; ctx.lineWidth = 4; ctx.strokeRect(hx - 0.65 * res, hy - 0.65 * res, 1.3 * res, 1.3 * res);
        ctx.fillStyle = 'rgba(255, 240, 200, 0.75)'; ctx.font = `600 ${Math.round(0.3 * res)}px Georgia, serif`; ctx.textAlign = 'center';
        ctx.fillText('in hand', hx, hy - 0.85 * res);
    }, { gloss: 0.04 });
    top.receiveShadows = true; top.isPickable = false; top.parent = root;

    const place = (cell, x, z, w, d, y = 0.006) => {
        const pick = B.MeshBuilder.CreateBox(`tile-${cell}`, { width: w, height: TILE_H, depth: d }, scene);
        pick.position.set(x, y - TILE_H / 2, z);
        pick.isVisible = false; pick.metadata = { cell }; pick.parent = root;
        cells.set(cell, { pos: new B.Vector3(x, y, z), pick });
    };
    for (let r = 0; r < A; r++)
        for (let c = 0; c < A; c++) place(r * SHIRES.size + c, c - half, half - r, 0.98, 0.98);
    place(SHIRES.hand, half + 2.9, 3.6, 1.2, 1.2);
    // Points and wardens left, a column per player down the right.
    for (let p = 1; p <= players; p++) {
        const z = 1.2 - (p - 1) * 1.6;
        place(18 * SHIRES.size + p - 1, half + 2.1, z, 1.5, 0.82);
        place(19 * SHIRES.size + p - 1, half + 3.8, z, 1.5, 0.82);
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.5 }, markerLift: 0.06 };
}

// ── Swings and Roundabouts: a winding road through the countryside, a fairground wheel to spin ─

/**
 * As SwingsAndRoundaboutsRules: spaces 0–97 the road (university 1–11 or work 12–18, the family way 45–55 or the
 * fast lane 56–64, the sensible road 76–83 or the scenic route 84–91), the spinner at 99, and each player's row
 * of 14 cells from 112, its first cell the car's space.
 */
export const ROAD = (() => {
    /** Each space's kind, picture and money (in thousands), in the order of the rules' Track. */
    const spaces = [
        ['start', '🎒', 0], ['cash', '🎉', -30], ['card', '🎠', 0], ['cash', '📚', -5], ['cash', '🍺', 10], ['cash', '🚧', -10], ['card', '🎠', 0],
        ['cash', '🏅', 10], ['cash', '☕', -10], ['cash', '📝', 10], ['card', '🎠', 0], ['graduation', '🎓', 0], ['cash', '👔', -5], ['payday', '💷', 0],
        ['card', '🎠', 0], ['cash', '⭐', 10], ['cash', '📧', -10], ['payday', '💷', 0], ['card', '🎠', 0], ['payday', '💷', 0], ['cash', '📦', -20],
        ['card', '🎠', 0], ['raise', '📈', 0], ['cash', '🏋️', -10], ['share', '🍀', 0], ['payday', '💷', 0], ['card', '🎠', 0], ['cash', '🎤', 15],
        ['love', '💍', 0], ['cash', '🌧️', -10], ['payday', '💷', 0], ['card', '🎠', 0], ['cash', '🪑', -15], ['job', '📰', 0], ['cash', '🎟️', 20],
        ['card', '🎠', 0], ['payday', '💷', 0], ['home', '🏠', 0], ['cash', '🛋️', -10], ['card', '🎠', 0], ['baby', '👶', 0], ['payday', '💷', 0],
        ['cash', '🫖', 20], ['tax', '🧾', 0], ['crossroads', '🔀', 0], ['baby', '👶', 0], ['cash', '🎨', -10], ['baby', '👶', 0], ['payday', '💷', 0],
        ['twins', '👯', 0], ['card', '🎠', 0], ['school', '🚌', -5], ['baby', '👶', 0], ['payday', '💷', 0], ['cash', '🍰', 20], ['card', '🎠', 0],
        ['raise', '📈', 0], ['card', '🎠', 0], ['payday', '💷', 0], ['cash', '🥂', -20], ['raise', '📈', 0], ['job', '📞', 0], ['payday', '💷', 0],
        ['cash', '💼', 30], ['card', '🎠', 0], ['payday', '💷', 0], ['card', '🎠', 0], ['school', '🎻', -10], ['share', '🍀', 0], ['cash', '🚿', -20],
        ['raise', '📈', 0], ['payday', '💷', 0], ['cash', '🐎', 25], ['card', '🎠', 0], ['tax', '🧾', 0], ['midlife', '🏍️', 0], ['cash', '🧦', 10],
        ['cash', '🌱', -5], ['payday', '💷', 0], ['cash', '🫙', 10], ['card', '🎠', 0], ['cash', '🏦', 15], ['cash', '🥾', -5], ['payday', '💷', 0],
        ['cash', '🏍️', -60], ['cash', '🎸', 70], ['payday', '💷', 0], ['cash', '🪂', -40], ['payday', '💷', 0], ['cash', '📖', 60], ['cash', '🦙', -50],
        ['cash', '🎬', 60], ['card', '🎠', 0], ['payday', '💷', 0], ['cash', '🚢', -20], ['cash', '🖼️', 25], ['tax', '🧾', 0], ['finish', '🏖️', 0],
    ];
    // Smooth roads through a few points, with the spaces evenly along each: [first space, how many, points].
    const roads = [
        [0, 1, [[-9.4, 5.0], [-9.3, 5.0]]],
        [1, 11, [[-8.4, 5.9], [-5.4, 6.3], [-2, 5.8], [1.3, 5.9]]],
        [12, 7, [[-8.2, 3.9], [-5, 3.5], [-2, 4.0], [1.2, 3.9]]],
        [19, 26, [[2.5, 4.9], [5.2, 5.4], [8.2, 4.7], [9.3, 3.1], [8.0, 1.6], [4, 1.2], [0, 1.7], [-4, 1.2], [-8, 1.6], [-9.7, 0.0]]],
        [45, 11, [[-8.6, -0.9], [-5.4, -0.5], [-2, -1.0], [2.1, -0.8]]],
        [56, 9, [[-8.6, -2.5], [-5, -2.9], [-2, -2.5], [2.1, -2.8]]],
        [65, 11, [[3.4, -1.8], [6.2, -1.4], [8.8, -2.0], [9.4, -3.8], [7.6, -5.0], [5.3, -5.2]]],
        [76, 8, [[4.2, -4.4], [1.6, -4.1], [-1.2, -4.5], [-3.7, -4.4]]],
        [84, 8, [[4.2, -6.1], [1.6, -6.4], [-1.2, -5.9], [-3.7, -6.1]]],
        [92, 6, [[-4.9, -5.2], [-6.6, -4.9], [-8.4, -5.4], [-9.9, -5.2]]],
    ];
    const at = [];
    for (const [first, n, pts] of roads) {
        const line = [];
        for (let k = 0; k < pts.length - 1; k++) {
            const p = j => pts[Math.max(0, Math.min(pts.length - 1, j))], [a, b, c, d] = [p(k - 1), p(k), p(k + 1), p(k + 2)];
            for (let i = 0; i < 24; i++) {
                const t = i / 24;
                line.push([0, 1].map(x => 0.5 * (2 * b[x] + (c[x] - a[x]) * t + (2 * a[x] - 5 * b[x] + 4 * c[x] - d[x]) * t * t + (3 * b[x] - a[x] - 3 * c[x] + d[x]) * t * t * t)));
            }
        }
        line.push(pts[pts.length - 1]);
        const run = [0];
        for (let k = 1; k < line.length; k++) run.push(run[k - 1] + Math.hypot(line[k][0] - line[k - 1][0], line[k][1] - line[k - 1][1]));
        for (let i = 0, k = 0; i < n; i++) {
            const want = n > 1 ? run[run.length - 1] * i / (n - 1) : 0;
            while (k < line.length - 2 && run[k + 1] < want) k++;
            const f = (want - run[k]) / (run[k + 1] - run[k] || 1);
            at[first + i] = [0, 1].map(x => line[k][x] + (line[k + 1][x] - line[k][x]) * f);
        }
    }
    const next = s => (s === 0 ? [1, 12] : s === 11 ? [19] : s === 44 ? [45, 56] : s === 55 ? [65] : s === 75 ? [76, 84] : s === 83 ? [92] : s === 97 ? [] : [s + 1]);
    const stops = new Set(['start', 'graduation', 'love', 'home', 'crossroads', 'midlife', 'finish']);
    const links = [];
    for (let s = 0; s < 98; s++) for (const n of next(s)) links.push([s, n]);
    return {
        spaces, next, links, spinner: 99, cars: 112, xz: s => at[s], isStop: s => stops.has(spaces[s][0]),
        wheel: { x: 12.1, z: 0, r: 1.95 },
        colours: ['#c0392b', '#e08e1b', '#d9bf1f', '#4f9d3a', '#2a9d8f', '#2f7fc1', '#3f51a8', '#7a45a8', '#b83280', '#8a5a34'],
        /** The turn of the arrow that points at a number: 1 at the top, going clockwise. */
        turn: n => (n < 1 ? 0 : (n - 1) * Math.PI / 5),
        carCell: p => 112 + (p - 1) * 14,
        /** The way a car on space s faces: along the road. */
        heading(s) {
            const [a, b] = s === 97 ? [96, 97] : [s, next(s)[0]];
            return -Math.atan2(at[b][1] - at[a][1], at[b][0] - at[a][0]);
        },
        /** The spaces driven through from one to another. */
        path(from, to) {
            const seen = new Map([[from, null]]), queue = [from];
            while (queue.length && !seen.has(to)) {
                const s = queue.shift();
                for (const n of next(s)) if (!seen.has(n)) { seen.set(n, s); queue.push(n); }
            }
            if (!seen.has(to)) return [from, to];
            const way = [];
            for (let s = to; s !== null; s = seen.get(s)) way.unshift(s);
            return way;
        },
        /** Where player p's car stands: on its space, and beside the others there. */
        carAt(state, p) {
            const space = q => state.counts?.[this.carCell(q)] ?? 0, s = space(p), here = [];
            for (let q = 1; q <= (state.players ?? 2); q++) if (space(q) === s) here.push(q);
            const [x, z] = at[s];
            if (here.length < 2) return [x, 0.02, z];
            const k = here.indexOf(p), n = here.length, rows = Math.ceil(n / 2);
            return [x + (n === 2 ? 0 : k % 2 ? 0.36 : -0.36), 0.02, z + (n === 2 ? (k ? -0.24 : 0.24) : (rows - 1) * 0.22 - Math.floor(k / 2) * 0.44)];
        },
    };
})();

const ROAD_FILLS = {
    payday: '#8fce7a', cash: '#f6efdc', baby: '#f7c6d6', twins: '#f7c6d6', card: '#f3b95f', raise: '#a5dfc0', job: '#a9cbee',
    share: '#c5e88a', school: '#f6d9a8', tax: '#d9b3a6', start: '#2f7fc1', graduation: '#3f51a8', love: '#b83268', home: '#b8541a', crossroads: '#7a45a8', midlife: '#8a3b3b', finish: '#1f7a55',
};
const ROAD_NAMES = { start: 'START', graduation: 'JOB', love: 'LOVE', home: 'HOME', crossroads: 'CHOOSE', midlife: 'CHOOSE', finish: 'RETIRE', payday: 'PAY DAY', baby: 'BABY', twins: 'TWINS', card: 'CARD', raise: 'RISE', job: 'JOBS', share: 'TIP', school: 'A CHILD', tax: 'TAX' };

function buildRoad(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const X0 = -10.9, X1 = 14.4, D = 14.6, W = X1 - X0, mid = (X0 + X1) / 2, res = 104;
    const still = m => { m.isPickable = false; m.receiveShadows = true; m.parent = root; return m; };
    const put = (m, x, y, z, mat) => { still(m).position.set(x, y, z); m.material = mat; return m; };

    put(B.MeshBuilder.CreateBox('road-slab', { width: W + 0.5, height: 0.35, depth: D + 0.5 }, scene), mid, -0.18, 0, mats.wood('road-rim', '#6b4a2c', '#33200f', 1860, 0.4));
    const px = ([x, z]) => [(x - X0) * res, (D / 2 - z) * res];
    const W1 = ROAD.wheel;
    put(B.MeshBuilder.CreateGround('road-ground', { width: W, height: D }, scene), mid, 0.002, 0, mats.canvas('road-ground', Math.round(W * res), Math.round(D * res), (ctx, w, h) => {
        ctx.fillStyle = '#7fb35a'; ctx.fillRect(0, 0, w, h);
        // Fields: soft patches in different greens and a yellow one, with a stream between.
        for (const [x, z, rx, rz, turn, colour] of [[-7, 2.6, 3.4, 1.2, 0.1, '#95c268'], [1, 2.9, 3.6, 1, -0.1, '#d9cf6a'], [6, 3.2, 2.2, 1, 0.2, '#8dbd62'], [-6, -4.2, 2.6, 0.8, 0, '#a5cb73'],
            [6.3, -3.3, 2, 1.1, 0.2, '#d9cf6a'], [-3, 0.3, 5, 0.6, 0.03, '#6fa450'], [5.5, 0, 3, 0.9, 0, '#95c268'], [12, 5, 3, 2.6, 0, '#95c268'], [12, -5, 3, 2.6, 0, '#a5cb73']]) {
            ctx.fillStyle = colour; ctx.beginPath(); ctx.ellipse(...px([x, z]), rx * res, rz * res, turn, 0, 7); ctx.fill();
        }
        for (let k = 0; k < 9000; k++) {
            ctx.fillStyle = k % 2 ? 'rgba(30, 80, 20, 0.14)' : 'rgba(250, 255, 200, 0.14)';
            ctx.fillRect((k * 7919) % w, (k * 104729) % h, 2 + k % 3, 5 + k % 5);
        }
        ctx.lineCap = 'round'; ctx.lineJoin = 'round';
        for (const [width, colour, dash] of [[1.12, '#5a6350', []], [1.0, '#4b4f57', []], [0.05, '#f5efcf', [18, 14]]]) {
            ctx.lineWidth = width * res; ctx.strokeStyle = colour; ctx.setLineDash(dash);
            for (const [a, b] of ROAD.links) { ctx.beginPath(); ctx.moveTo(...px(ROAD.xz(a))); ctx.lineTo(...px(ROAD.xz(b))); ctx.stroke(); }
        }
        ctx.setLineDash([]); ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
        const emoji = size => `${Math.round(size * res)}px "Segoe UI Emoji", "Apple Color Emoji", "Noto Color Emoji", sans-serif`;
        ROAD.spaces.forEach(([kind, icon, amount], s) => {
            const [x, y] = px(ROAD.xz(s)), stop = ROAD.isStop(s), r = (stop ? 0.66 : 0.43) * res;
            ctx.save(); ctx.translate(x, y); ctx.rotate(stop ? 0 : ROAD.heading(s));
            ctx.fillStyle = ROAD_FILLS[kind]; ctx.strokeStyle = stop ? '#fff4c8' : 'rgba(40, 36, 28, 0.75)'; ctx.lineWidth = stop ? 7 : 3;
            ctx.beginPath(); ctx.roundRect(-r, -r, r * 2, r * 2, stop ? r * 0.6 : r * 0.25); ctx.fill(); ctx.stroke();
            ctx.restore();
            ctx.font = emoji(stop ? 0.62 : 0.42); ctx.fillStyle = '#1d1a14';
            ctx.fillText(icon, x, y - (stop ? 0.16 : 0.1) * res);
            ctx.fillStyle = stop ? '#fff' : kind === 'cash' ? (amount < 0 ? '#a3201a' : '#1c6b2c') : '#1d1a14';
            const text = kind === 'cash' ? `${amount < 0 ? '\u2212' : '+'}\u00a3${Math.abs(amount)}k` : kind === 'school' ? `\u2212\u00a3${-amount}k each` : ROAD_NAMES[kind];
            ctx.font = `800 ${Math.round((stop ? 0.27 : text.length > 7 ? 0.16 : kind === 'cash' ? 0.24 : 0.19) * res)}px system-ui, "Segoe UI", sans-serif`;
            ctx.fillText(text, x, y + (stop ? 0.42 : 0.27) * res);
        });
        const name = (text, x, z) => {
            ctx.font = `italic 700 ${Math.round(0.31 * res)}px Georgia, serif`; ctx.lineWidth = 7; ctx.strokeStyle = 'rgba(255, 255, 240, 0.75)'; ctx.fillStyle = '#28401c';
            const at = px([x, z]); ctx.strokeText(text, ...at); ctx.fillText(text, ...at);
        };
        name('University', -3.4, 5.03); name('Straight to work', -3.4, 4.68); name('The family way', -3.2, -1.55); name('The fast lane', -3.2, -1.89);
        name('The sensible road', 0.2, -5.08); name('The scenic route', 0.2, -5.42);
        // The wheel: ten numbered wedges, 1 at the top.
        const [cx, cy] = px([W1.x, W1.z]);
        ROAD.colours.forEach((colour, k) => {
            const a = -Math.PI / 2 + (k - 0.5) * Math.PI / 5;
            ctx.fillStyle = colour; ctx.strokeStyle = '#fff4d8'; ctx.lineWidth = 5;
            ctx.beginPath(); ctx.moveTo(cx, cy); ctx.arc(cx, cy, W1.r * res, a, a + Math.PI / 5); ctx.closePath(); ctx.fill(); ctx.stroke();
            ctx.fillStyle = '#fff'; ctx.font = `800 ${Math.round(0.6 * res)}px Georgia, serif`;
            ctx.fillText(String(k + 1), cx + Math.cos(a + Math.PI / 10) * W1.r * 0.76 * res, cy + Math.sin(a + Math.PI / 10) * W1.r * 0.76 * res);
        });
    }, { gloss: 0.05 }));

    ROAD.spaces.forEach((_, s) => {
        const [x, z] = ROAD.xz(s), size = ROAD.isStop(s) ? 1.3 : 0.92;
        const pick = B.MeshBuilder.CreateBox(`tile-${s}`, { width: size, height: 0.04, depth: size }, scene);
        pick.position.set(x, 0, z); pick.rotation.y = ROAD.isStop(s) ? 0 : ROAD.heading(s);
        pick.isVisible = false; pick.metadata = { cell: s }; pick.parent = root;
        cells.set(s, { pos: new B.Vector3(x, 0.01, z), pick });
    });

    const cream = mats.plastic('#f6ecd0', { gloss: 0.3 }), red = mats.plastic('#c0392b', { gloss: 0.4 }), blue = mats.plastic('#2f7fc1', { gloss: 0.4 }), bark = mats.wood('road-bark', '#6b4a2c', '#33200f', 1861, 0.15);
    const cyl = (top, bottom, height, tessellation = 16) => B.MeshBuilder.CreateCylinder('scenery', { diameterTop: top, diameterBottom: bottom, height, tessellation }, scene);
    const box = (width, height, depth) => B.MeshBuilder.CreateBox('scenery', { width, height, depth }, scene);
    put(B.MeshBuilder.CreateTorus('wheel-rim', { diameter: W1.r * 2 + 0.12, thickness: 0.16, tessellation: 60 }, scene), W1.x, 0.05, W1.z, cream);

    // The roundabout: a striped roof on a pole, with horses under it.
    const rx = 12.1, rz = 4.75;
    put(cyl(2.5, 2.6, 0.16, 32), rx, 0.08, rz, red); put(cyl(0.22, 0.22, 1.3), rx, 0.75, rz, cream);
    for (let k = 0; k < 10; k++) {
        const wedge = B.MeshBuilder.CreateCylinder('scenery', { diameterTop: 0, diameterBottom: 2.7, height: 0.75, tessellation: 4, arc: 0.1, enclose: true }, scene);
        put(wedge, rx, 1.72, rz, k % 2 ? cream : red).rotation.y = k * Math.PI / 5;
    }
    put(B.MeshBuilder.CreateSphere('scenery', { diameter: 0.22, segments: 10 }, scene), rx, 2.15, rz, mats.metal('#d8b24a'));
    for (let k = 0; k < 6; k++) {
        const a = k * Math.PI / 3, x = rx + Math.cos(a) * 0.92, z = rz + Math.sin(a) * 0.92, y = 0.55 + (k % 2) * 0.16;
        put(cyl(0.04, 0.04, 1.25, 6), x, 0.75, z, mats.metal('#d8b24a'));
        const coat = mats.plastic(['#f4f0e6', '#8a5a34', '#3a3a44'][k % 3], { gloss: 0.4 });
        const body = put(B.MeshBuilder.CreateSphere('scenery', { diameter: 0.3, segments: 8 }, scene), x, y, z, coat); body.scaling.set(1.5, 0.8, 0.6); body.rotation.y = -a - Math.PI / 2;
        const head = put(B.MeshBuilder.CreateSphere('scenery', { diameter: 0.18, segments: 8 }, scene), x - Math.sin(a) * 0.22, y + 0.15, z + Math.cos(a) * 0.22, coat); head.scaling.y = 1.3;
    }
    // The swings: a frame and three seats.
    const sx = 12.1, sz = -4.9;
    for (const side of [-1.25, 1.25]) for (const lean of [-1, 1]) put(cyl(0.09, 0.09, 1.75, 8), sx + side, 0.83, sz + lean * 0.3, blue).rotation.x = lean * 0.36;
    put(cyl(0.1, 0.1, 2.6, 8), sx, 1.65, sz, blue).rotation.z = Math.PI / 2;
    for (const [k, x] of [-0.75, 0, 0.75].entries()) {
        const swing = [0.35, -0.25, 0.1][k], seat = put(box(0.4, 0.05, 0.2), sx + x, 1.65 - Math.cos(swing) * 1.15, sz + Math.sin(swing) * 1.15, red); seat.rotation.x = -swing;
        for (const s of [-0.17, 0.17]) put(cyl(0.025, 0.025, 1.15, 6), sx + x + s, 1.65 - Math.cos(swing) * 0.575, sz + Math.sin(swing) * 0.575, cream).rotation.x = -swing;
    }

    // Trees and cottages wherever there's no road, wheel, sign or fairground.
    const spots = ROAD.spaces.map((_, s) => ROAD.xz(s));
    const free = (x, z, gap) => spots.every(([a, b]) => Math.hypot(a - x, b - z) > gap) && Math.hypot(x - W1.x, z - W1.z) > 2.5 && Math.hypot(x - rx, z - rz) > 1.7 && !(Math.abs(x - sx) < 1.7 && Math.abs(z - sz) < 1)
        && !(Math.abs(x + 3.3) < 1.9 && z > 4.3 && z < 5.4) && !(Math.abs(x + 3.2) < 1.7 && z < -1.2 && z > -2.3) && !(Math.abs(x - 0.2) < 1.9 && z < -4.7 && z > -5.7);
    const leaf = ['#3d7a3a', '#4e8f42', '#66a34a'].map(c => mats.plastic(c, { gloss: 0.1 })), roof = mats.plastic('#a4482f', { gloss: 0.2 });
    let trees = 0, cottages = 0;
    for (let k = 1; k < 700 && trees < 46; k++) {
        const x = X0 + 0.4 + ((k * 0.6180339) % 1) * (W - 0.8), z = (((k * 0.7548777) % 1) - 0.5) * (D - 0.8);
        if (cottages < 5 && free(x, z, 1.25)) {
            cottages++; spots.push([x, z]);
            put(box(0.62, 0.36, 0.46), x, 0.18, z, cream);
            const top = put(cyl(0.5, 0.5, 0.7, 3), x, 0.46, z, roof); top.rotation.z = Math.PI / 2; top.rotation.x = Math.PI / 2; top.scaling.y = 1;
            put(box(0.09, 0.26, 0.09), x + 0.2, 0.68, z, roof);
        } else if (free(x, z, 0.86)) {
            trees++; spots.push([x, z]);
            put(cyl(0.1, 0.13, 0.26, 8), x, 0.13, z, bark);
            put(k % 3 ? B.MeshBuilder.CreateSphere('scenery', { diameter: 0.5, segments: 10 }, scene) : cyl(0, 0.52, 0.7, 12), x, 0.46, z, leaf[k % 3]);
        }
    }

    const spot = (cell, x, y, z) => cells.set(cell, { pos: new B.Vector3(x, y, z), pick: null, free: true });
    for (let p = 1; p <= (state.players ?? 2); p++) spot(ROAD.carCell(p), ...ROAD.carAt(state, p));
    spot(ROAD.spinner, W1.x, 0.03, W1.z);
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.55 }, markerLift: 0.03 };
}

// ── Six Feathers: a clearing in a wood, seen from above, with tree stumps to fly between ─

/**
 * As SixFeathersRules: spaces 0–35 the outer path (a nest every sixth), 36–41 the branches, 42–53 the inner
 * path, 54 the roost; the die at 65, the owls' spaces from 96, their feathers from 112 (16 a player).
 * Each subject has a colour and a symbol, as Subjects in QuestionBank.cs.
 */
export const FEATHERS = {
    spaces: 55, roost: 54, die: 65, owls: 96, won: 112,
    colours: ['#1f6fae', '#8a5a1c', '#2f7a3a', '#7a45a8', '#b83268', '#b84a14'],
    icons: ['🧭', '🏺', '🔬', '🎨', '🎬', '🎲'],
    kind: s => (s === 54 ? 'roost' : s >= 42 ? 'subject' : s >= 36 ? 'choice' : s % 6 === 0 ? 'nest' : s % 6 === 3 ? 'wind' : 'subject'),
    subject: s => (s >= 42 ? (s - 39) % 6 : (Math.floor(s / 6) + s % 6) % 6),
    /** Winding paths, wider than deep, so the wood fills the table: the angle runs clockwise from the top. */
    xz(s) {
        if (s === 54) return [0, 0];
        const at = (deg, rx, rz, wave) => {
            const a = deg * Math.PI / 180, r = 1 + wave * Math.sin(3 * a + 0.6);
            return [Math.sin(a) * rx * r, Math.cos(a) * rz * r];
        };
        if (s < 36) return at(s * 10, 7.4, 5.3, 0.06);
        if (s >= 42) return at((s - 42) * 30, 3.5, 2.55, 0.05);
        const [ax, az] = this.xz((s - 36) * 6), [bx, bz] = this.xz(42 + (s - 36) * 2);
        const bend = s % 2 ? 0.25 : -0.25;
        return [(ax + bx) / 2 + bend * (az - bz) * 0.4, (az + bz) / 2 - bend * (ax - bx) * 0.4];
    },
    links: (() => {
        const l = [];
        for (let i = 0; i < 36; i++) l.push([i, (i + 1) % 36]);
        for (let k = 0; k < 6; k++) l.push([k * 6, 36 + k], [36 + k, 42 + 2 * k]);
        for (let j = 0; j < 12; j++) l.push([42 + j, 42 + (j + 1) % 12]);
        for (const j of [43, 47, 51]) l.push([j, 54]);
        return l;
    })(),
    radius: s => ({ nest: 0.62, roost: 0.95 }[FEATHERS.kind(s)] ?? 0.42),
    top: s => ({ nest: 0.2, roost: 0.3 }[FEATHERS.kind(s)] ?? 0.12),
    /** The shortest way for an owl to fly between two spaces, as the spaces passed (null if more than 6). */
    path(from, to) {
        const seen = new Map([[from, null]]), queue = [from];
        while (queue.length) {
            const at = queue.shift();
            if (at === to) break;
            for (const [a, b] of this.links) {
                const next = a === at ? b : b === at ? a : -1;
                if (next >= 0 && !seen.has(next)) { seen.set(next, at); queue.push(next); }
            }
        }
        const way = [];
        for (let at = to; at !== null && at !== undefined; at = seen.get(at)) way.unshift(at);
        return way.length <= 7 ? way : null;
    },
    /** Where owl p stands: on its space, moved aside when others share it. */
    owlAt(state, p) {
        const s = state.counts[FEATHERS.owls + p - 1] ?? 54, [x, z] = FEATHERS.xz(s);
        const here = [];
        for (let q = 1; q <= (state.players ?? 2); q++) if ((state.counts[FEATHERS.owls + q - 1] ?? 54) === s) here.push(q);
        const y = FEATHERS.top(s);
        if (here.length < 2) return [x, y, z];
        const a = here.indexOf(p) / here.length * 2 * Math.PI + Math.PI / 2, r = s === 54 ? 0.62 : 0.3;
        return [x + Math.cos(a) * r, y, z + Math.sin(a) * r];
    },
};

function buildSixFeathers(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const W = 18.6, D = 13.8, res = 100;
    const still = m => { m.isPickable = false; m.receiveShadows = true; m.parent = root; return m; };

    const slab = still(B.MeshBuilder.CreateBox('wood-slab', { width: W + 0.5, height: 0.35, depth: D + 0.5 }, scene));
    slab.position.y = -0.18;
    slab.material = mats.wood('wood-rim', '#5a3a22', '#2a180c', 1979, 0.4);

    const ground = still(B.MeshBuilder.CreateGround('wood-ground', { width: W, height: D }, scene));
    ground.position.y = 0.002;
    const px = ([x, z]) => [(x + W / 2) * res, (D / 2 - z) * res];
    ground.material = mats.canvas('wood-ground', W * res, D * res, (ctx, w, h) => {
        ctx.fillStyle = '#3f6b38'; ctx.fillRect(0, 0, w, h);
        const glade = ctx.createRadialGradient(w / 2, h / 2, h * 0.1, w / 2, h / 2, w * 0.55);
        glade.addColorStop(0, 'rgba(178, 200, 110, 0.75)'); glade.addColorStop(0.6, 'rgba(110, 150, 74, 0.45)'); glade.addColorStop(1, 'rgba(18, 44, 26, 0.6)');
        ctx.fillStyle = glade; ctx.fillRect(0, 0, w, h);
        for (let k = 0; k < 9000; k++) { // blades of grass and fallen leaves
            const x = (k * 7919) % w, y = (k * 104729) % h;
            ctx.fillStyle = k % 9 === 0 ? 'rgba(196, 140, 60, 0.35)' : k % 2 ? 'rgba(20, 50, 20, 0.18)' : 'rgba(220, 240, 160, 0.12)';
            ctx.fillRect(x, y, 2 + k % 3, 5 + k % 5);
        }
        // Trodden paths between the stumps.
        ctx.lineCap = 'round';
        for (const [width, colour] of [[34, 'rgba(60, 44, 24, 0.45)'], [24, '#b99a68']]) {
            ctx.lineWidth = width; ctx.strokeStyle = colour;
            for (const [a, b] of FEATHERS.links) {
                ctx.beginPath(); ctx.moveTo(...px(FEATHERS.xz(a))); ctx.lineTo(...px(FEATHERS.xz(b))); ctx.stroke();
            }
        }
    }, { gloss: 0.04 });

    const face = (key, colour, icon, big) => mats.canvas(`stump-${key}`, 256, 256, (ctx, w) => {
        ctx.translate(0, w); ctx.scale(1, -1); // a disc laid flat shows its picture upside down
        ctx.fillStyle = '#e9d3a4'; ctx.fillRect(0, 0, w, w);
        ctx.strokeStyle = 'rgba(120, 84, 40, 0.5)'; ctx.lineWidth = 3;
        for (let r = 122; r > 100; r -= 8) { ctx.beginPath(); ctx.arc(w / 2, w / 2, r, 0, 7); ctx.stroke(); } // the tree's rings
        ctx.fillStyle = colour; ctx.beginPath(); ctx.arc(w / 2, w / 2, 100, 0, 7); ctx.fill();
        if (big) { ctx.strokeStyle = '#ffe9a8'; ctx.lineWidth = 9; ctx.beginPath(); ctx.arc(w / 2, w / 2, 92, 0, 7); ctx.stroke(); }
        ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.fillStyle = '#fff';
        ctx.font = `${big ? 108 : 122}px "Segoe UI Emoji", "Apple Color Emoji", "Noto Color Emoji", sans-serif`;
        ctx.fillText(icon, w / 2, w / 2 + 8);
    }, { gloss: 0.12 });
    const bark = mats.wood('stump-bark', '#6b4a2c', '#33200f', 1980, 0.15);
    const twig = mats.wood('nest-twig', '#8a6a3c', '#4a3418', 1981, 0.1);

    for (let s = 0; s < FEATHERS.spaces; s++) {
        const [x, z] = FEATHERS.xz(s), kind = FEATHERS.kind(s), r = FEATHERS.radius(s), top = FEATHERS.top(s);
        const stump = still(B.MeshBuilder.CreateCylinder('stump', { diameterTop: r * 2, diameterBottom: r * 2.2, height: top, tessellation: 36 }, scene));
        stump.position.set(x, top / 2, z);
        stump.material = bark;
        const disc = still(B.MeshBuilder.CreateDisc('stump-face', { radius: r * 0.98, tessellation: 40 }, scene));
        disc.rotation.x = Math.PI / 2; disc.position.set(x, top + 0.004, z);
        const k = FEATHERS.subject(s);
        disc.material = kind === 'roost' ? face('roost', '#6b4a2c', '🌳', true) : kind === 'choice' ? face('choice', '#3d4654', '❔', false)
            : kind === 'wind' ? face('wind', '#4f7f86', '🍃', false) : face(`${kind}-${k}`, FEATHERS.colours[k], FEATHERS.icons[k], kind === 'nest');
        if (kind === 'nest') // woven twigs round the rim
            for (const [d, y] of [[1.36, 0.02], [1.44, 0.08]]) {
                const ring = still(B.MeshBuilder.CreateTorus('nest-ring', { diameter: d, thickness: 0.13, tessellation: 28 }, scene));
                ring.position.set(x, top - 0.06 + y, z); ring.material = twig;
            }
        const pick = B.MeshBuilder.CreateCylinder(`tile-${s}`, { diameter: r * 2.25, height: top + 0.02, tessellation: 16 }, scene);
        pick.position.set(x, top / 2, z);
        pick.isVisible = false; pick.metadata = { cell: s }; pick.parent = root;
        cells.set(s, { pos: new B.Vector3(x, top, z), pick });
    }

    // Trees round the edge, low enough not to hide the path behind them.
    const leaf = ['#2f5d34', '#3d7040', '#557f3a', '#a8752c'].map(c => mats.plastic(c, { gloss: 0.1 }));
    const free = (x, z) => Array.from({ length: FEATHERS.spaces }, (_, s) => FEATHERS.xz(s)).every(([a, b]) => Math.hypot(a - x, b - z) > 1.05);
    for (let k = 0, n = 0; k < 400 && n < 34; k++) {
        const x = (((k * 0.6180339) % 1) - 0.5) * (W - 1), z = (((k * 0.7548777) % 1) - 0.5) * (D - 1);
        if (!free(x, z) || Math.hypot(x / 7.4, z / 5.3) < 0.62) continue;
        n++;
        const h = 0.55 + (k % 5) * 0.09;
        const trunk = still(B.MeshBuilder.CreateCylinder('trunk', { diameter: 0.13, height: 0.3, tessellation: 8 }, scene));
        trunk.position.set(x, 0.15, z); trunk.material = bark;
        const crown = still(k % 3 ? B.MeshBuilder.CreateSphere('crown', { diameter: 0.62, segments: 10 }, scene)
            : B.MeshBuilder.CreateCylinder('crown', { diameterTop: 0, diameterBottom: 0.62, height: h + 0.2, tessellation: 12 }, scene));
        crown.position.set(x, 0.25 + h / 2, z); crown.material = leaf[k % 4];
    }

    const spot = (cell, x, y, z) => cells.set(cell, { pos: new B.Vector3(x, y, z), pick: null, free: true });
    for (let p = 1; p <= (state.players ?? 2); p++) spot(FEATHERS.owls + p - 1, ...FEATHERS.owlAt(state, p));
    spot(FEATHERS.die, 1.75, 0.02, -1.15);
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 0.62 }, markerLift: 0.03 };
}

// ── Know Your Onions: a television studio with a curtain, a big sign and a podium each ─

/** As KnowYourOnionsRules: podiums in cells 0–3, the onions still held 4–7, who is out 8–11, whose light is on 12–15; players five and six 48 cells on. */
function buildQuizShow(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();
    const still = m => { m.isPickable = false; m.receiveShadows = true; m.parent = root; return m; };
    const box = (name, width, height, depth, x, y, z, mat) => { const m = still(B.MeshBuilder.CreateBox(name, { width, height, depth }, scene)); m.position.set(x, y, z); m.material = mat; return m; };

    const stage = still(B.MeshBuilder.CreateCylinder('stage', { diameter: 12.5, height: 0.3, tessellation: 72 }, scene));
    stage.position.set(0, -0.15, 1.2); stage.scaling.z = 0.42;
    stage.material = mats.plastic('#5a2348', { gloss: 0.7 });
    const rim = still(B.MeshBuilder.CreateTorus('stage-rim', { diameter: 12.5, thickness: 0.12, tessellation: 72 }, scene));
    rim.scaling.z = 0.42; rim.position.set(0, -0.02, 1.2); rim.material = mats.plastic('#ffd76a', { gloss: 0.6, emissive: 0.5 });

    // The curtain: a row of folds, with a pelmet over it.
    const velvet = [mats.plastic('#8c1f33', { gloss: 0.15 }), mats.plastic('#741729', { gloss: 0.15 })];
    for (let k = 0; k < 40; k++) {
        const fold = still(B.MeshBuilder.CreateCylinder('curtain', { diameter: 0.34, height: 4.6, tessellation: 12 }, scene));
        fold.position.set((k - 19.5) * 0.28, 2.3, 3.1 + (k % 2) * 0.07); fold.material = velvet[k % 2];
    }
    box('pelmet', 11.4, 0.55, 0.5, 0, 4.75, 3, velvet[1]);
    box('pelmet-trim', 11.4, 0.08, 0.54, 0, 4.47, 2.99, mats.plastic('#ffd76a', { gloss: 0.6 }));

    // The sign, ringed with bulbs, a few of which have gone.
    box('sign-back', 5.4, 1.75, 0.16, 0, 3.4, 2.6, mats.plastic('#2a1024', { gloss: 0.4 }));
    const sign = still(B.MeshBuilder.CreatePlane('sign', { width: 5.05, height: 1.4 }, scene));
    sign.position.set(0, 3.4, 2.51);
    sign.material = mats.canvas('onions-sign', 1010, 280, (ctx, w, h) => {
        ctx.fillStyle = '#f7e7c4'; ctx.fillRect(0, 0, w, h);
        ctx.fillStyle = '#8e2f5c'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
        ctx.font = '600 74px Georgia, serif'; ctx.fillText('Know Your', w / 2, h * 0.27);
        ctx.font = '800 138px Georgia, serif'; ctx.fillText('ONIONS', w / 2, h * 0.68);
    }, { emissive: 0.45 });
    const on = mats.plastic('#fff0b0', { gloss: 0.5, emissive: 0.9 }), off = mats.plastic('#6a5c48', { gloss: 0.5 });
    const bulbs = [];
    for (let k = 0; k < 19; k++) for (const y of [2.6, 4.2]) bulbs.push([(k - 9) * 0.29, y]);
    for (let k = 1; k < 6; k++) for (const x of [-2.61, 2.61]) bulbs.push([x, 2.6 + k * 0.267]);
    bulbs.forEach(([x, y], k) => {
        const bulb = still(B.MeshBuilder.CreateSphere('bulb', { diameter: 0.13, segments: 8 }, scene));
        bulb.position.set(x, y, 2.5); bulb.material = [7, 22, 41].includes(k) ? off : on;
    });

    // Monty: a shallot in a bow tie, at a desk that has seen better shows.
    const skin = mats.plastic('#a8587a', { gloss: 0.5 }), dark = mats.plastic('#17130f', { gloss: 0.8 }), white = mats.plastic('#fffdf4', { gloss: 0.5 });
    const ball = (d, x, y, z, mat, sx = 1, sy = 1, sz = 1) => { const m = still(B.MeshBuilder.CreateSphere('monty', { diameter: d, segments: 16 }, scene)); m.position.set(x, y, z); m.scaling.set(sx, sy, sz); m.material = mat; return m; };
    const hostX = -4.35, hostZ = 0.9;
    box('desk', 1.5, 1.1, 0.7, hostX, 0.55, hostZ, mats.wood('desk', '#7a4a28', '#40240f', 1995, 0.3));
    box('desk-top', 1.7, 0.09, 0.85, hostX, 1.14, hostZ, dark);
    box('card', 0.42, 0.02, 0.28, hostX + 0.35, 1.2, hostZ - 0.1, white);
    ball(0.95, hostX, 1.7, hostZ + 0.65, skin, 0.85, 1.25, 0.85);
    const tip = still(B.MeshBuilder.CreateCylinder('monty', { diameterTop: 0.05, diameterBottom: 0.42, height: 0.55, tessellation: 16 }, scene));
    tip.position.set(hostX, 2.38, hostZ + 0.65); tip.rotation.z = 0.12; tip.material = skin;
    for (const side of [-1, 1]) {
        ball(0.19, hostX + side * 0.15, 1.92, hostZ + 0.29, white);
        ball(0.085, hostX + side * 0.14, 1.89, hostZ + 0.205, dark);
        const lid = ball(0.21, hostX + side * 0.15, 1.96, hostZ + 0.3, skin, 1, 0.75, 1); lid.position.y += 0.02; // half shut: it's late
        const bow = still(B.MeshBuilder.CreateCylinder('monty', { diameterTop: 0.02, diameterBottom: 0.24, height: 0.24, tessellation: 4 }, scene));
        bow.position.set(hostX + side * 0.12, 1.5, hostZ + 0.2); bow.rotation.z = side * Math.PI / 2; bow.material = mats.plastic('#ffd76a', { gloss: 0.4 });
    }

    const players = state.players ?? 2, gap = players > 4 ? 1.5 : players > 3 ? 2.15 : 2.5;
    for (let p = 0; p < players; p++) {
        const x = 1.15 + (p - (players - 1) / 2) * gap, z = players > 4 ? (p % 2 ? 0.95 : -0.35) : 0.1; // five or six stand in two rows
        const spot = (cell, dx, y, dz) => cells.set(cell, { pos: new B.Vector3(x + dx, y, z + dz), pick: null, free: true });
        const at = p < 4 ? p : 48 + p - 4;
        spot(at, 0, 0, 0); spot(4 + at, -0.62, 1.45, -0.05); spot(8 + at, 0.62, 1.45, -0.05); spot(12 + at, 0.2, 1.45, -0.1);
    }
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2, beta: 1.38 }, markerLift: 0.03 };
}

// ── Timberstack: a tower of wooden blocks on a pub table ─────────────

/** As TimberstackRules: tower cells 3 × level + place (place 1 the middle), the state from cell 144. */
export const TOWER = {
    levels: 48, len: 1.5, w: 0.5, h: 0.3,
    selected: 145, shake: 146, fallen: 147, last: 148, margin: 149, hand: 150, stack: 151, tight: 152, lastShake: 153, lean: 154, way: 156,
    /** Whether a level's blocks run along x (even levels) or along z. */
    alongX: level => level % 2 === 0,
    /** Whether the block in a cell runs along x: the pulled block lies on the table along z. */
    cellAlongX: cell => cell === TOWER.hand ? false : TOWER.alongX(Math.floor(cell / 3)),
    /** Where the pulled block lies on the table, beside the tower towards the player. */
    handPos: { x: 1.45, y: 0, z: -0.75 },
    /** How far a block has slid (in world units) and turned, from its count (TimberstackRules.PackLie). */
    lie: count => {
        const n = Math.floor((count ?? 0) / 1000) - 1;
        if (n < 0) return null;
        return { x: (n % 121 - 60) / 100 * TOWER.w, z: (Math.floor(n / 121) % 121 - 60) / 100 * TOWER.w, turn: -(Math.floor(n / 14641) - 30) / 100 };
    },
    /** The bottom centre of the block in a cell. */
    pos: cell => {
        const level = Math.floor(cell / 3), off = (cell % 3 - 1) * TOWER.w;
        return TOWER.alongX(level) ? { x: 0, y: level * TOWER.h, z: off } : { x: off, y: level * TOWER.h, z: 0 };
    },
};

function buildTimberstack(B, scene, mats, state) {
    const root = new B.TransformNode('board', scene);
    const cells = new Map();

    // A round pub table top with a beer mat of a base under the tower.
    const table = B.MeshBuilder.CreateCylinder('ts-table', { diameter: 4.8, height: 0.2, tessellation: 64 }, scene);
    table.position.y = -0.1;
    table.material = mats.wood('ts-table', '#6a4426', '#3a2210', 1983, 0.4);
    table.receiveShadows = true; table.isPickable = false; table.parent = root;
    const base = B.MeshBuilder.CreateBox('ts-base', { width: 2.1, height: 0.04, depth: 2.1 }, scene);
    base.position.y = -0.02 + 0.001;
    base.material = mats.wood('ts-base', '#8a5a34', '#5a3618', 7, 0.3);
    base.receiveShadows = true; base.isPickable = false; base.parent = root;

    // Each place in the tower: an invisible box the size of a block, to click.
    for (let level = 0; level < TOWER.levels; level++)
        for (let place = 0; place < 3; place++) {
            const cell = level * 3 + place, p = TOWER.pos(cell), along = TOWER.alongX(level);
            const pick = B.MeshBuilder.CreateBox(`ts-pick-${cell}`, { width: along ? TOWER.len : TOWER.w * 0.98, height: TOWER.h * 0.98, depth: along ? TOWER.w * 0.98 : TOWER.len }, scene);
            pick.position.set(p.x, p.y + TOWER.h / 2, p.z);
            pick.isVisible = false; pick.metadata = { cell }; pick.parent = root;
            cells.set(cell, { pos: new B.Vector3(p.x, p.y, p.z), pick });
        }
    // The table beside the tower: where the "stack the tower" action points.
    const spot = B.MeshBuilder.CreateBox('ts-pick-stack', { width: 1.2, height: TILE_H, depth: 1.2 }, scene);
    spot.position.set(1.6, 0.001, 1.0);
    spot.isVisible = false; spot.metadata = { cell: TOWER.stack }; spot.parent = root;
    cells.set(TOWER.stack, { pos: new B.Vector3(1.6, 0.001, 1.0), pick: spot });

    // The pulled block's place on the table, until it is laid on top.
    const hand = B.MeshBuilder.CreateBox('ts-pick-hand', { width: TOWER.w, height: TOWER.h, depth: TOWER.len }, scene);
    hand.position.set(TOWER.handPos.x, TOWER.h / 2, TOWER.handPos.z);
    hand.isVisible = false; hand.metadata = { cell: TOWER.hand }; hand.parent = root;
    cells.set(TOWER.hand, { pos: new B.Vector3(TOWER.handPos.x, 0, TOWER.handPos.z), pick: hand });

    // What the camera frames: the table and a tower a little taller than the starting one.
    const frame = B.MeshBuilder.CreateBox('ts-frame', { width: 3.2, height: 7.4, depth: 3.2 }, scene);
    frame.position.y = 3.7;
    frame.isVisible = false; frame.isPickable = false; frame.parent = root;
    return { root, cells, vertical: false, camera: { alpha: -Math.PI / 2 + 0.55, beta: 1.12 }, markerLift: 0.01, hoverSize: 0.01 };
}
