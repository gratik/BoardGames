// Procedural piece meshes. Every piece is a TransformNode whose origin sits on the cell surface.
// Templates are built once per (game, piece, owner, variant) and cloned for each board cell.

import { heritagePiece } from './heritage.js';
import { mixHex, drawWoodGrain } from './materials.js';
import { MODERN } from './modern/index.js';
import { turnToStonePiece } from './turnToStone.js';
import { RAINBOW, PEGBRIDGE, CRIB, TOWER, FEATHERS } from './boards.js';

const IVORY = '#efe6d2';
const EBONY = '#2b2522';
const GOLD = '#e8b931';

export const CODE_COLOURS = {
    Mark: '#e53935',     // red
    Pawn: '#1e88e5',     // blue
    King: '#43a047',     // green
    Brain: '#fdd835',    // yellow
    Numskull: '#fb8c00', // orange
    Ninny: '#8e24aa',    // purple
};

export class PieceFactory {
    /**
     * @param {any} B Babylon namespace
     * @param {any} scene
     * @param {import('./materials.js').MaterialLibrary} mats
     * @param {{xColor:string, oColor:string, all?:string[]}} colours  all: every player's colour, X first
     */
    constructor(B, scene, mats, colours, options = {}) {
        this.B = B;
        this.scene = scene;
        this.mats = mats;
        this.colours = colours;
        this.traditionalStones = options.traditionalStones !== false;
        this.templates = new Map();
    }

    ownerHex(owner) {
        if (owner > 2 && this.colours.all?.[owner - 1]) return this.colours.all[owner - 1];
        return owner === 1 ? this.colours.xColor : this.colours.oColor;
    }

    /** Returns a new, enabled piece node, or null if this piece is not drawn. */
    create(game, piece, owner, variant = '') {
        const key = `${game}|${piece}|${owner}|${variant}`;
        let tpl = this.templates.get(key);
        if (tpl === undefined) {
            tpl = this.build(game, piece, owner, variant);
            if (tpl) {
                tpl.setEnabled(false);
                tpl.getChildMeshes().forEach(m => { m.isPickable = false; });
            }
            this.templates.set(key, tpl);
        }
        if (!tpl) return null;
        const node = tpl.clone(`piece-${key}`, null, false);
        node.setEnabled(true);
        const passClicks = !!tpl.metadata?.passClicks; // a piece lying over a spot to click (Mahjong's wall)
        node.getChildMeshes().forEach(m => {
            m.isPickable = !passClicks;
            if (!m.sourceMesh) m.receiveShadows = true; // instances take it from their source mesh
            m.metadata = { pieceRoot: node };
        });
        return node;
    }

    dispose() {
        for (const t of this.templates.values()) t?.dispose(false, false);
        this.templates.clear();
    }

    // ── builders ────────────────────────────────────────────────────

    build(game, piece, owner, variant) {
        if (MODERN[game]) return MODERN[game].piece(this, piece, owner, variant);
        switch (game) {
            case 'Chess': return this.chess(piece, owner);
            case 'Shatranj': case 'Makruk': case 'Senterej': case 'Shatar': case 'Sittuyin': return heritagePiece(this, game, piece, owner);
            case 'TurnToStone': return turnToStonePiece(this, piece, owner, variant);
            case 'Breakthrough': return piece === 'Pawn' ? this.chessPawnColoured(owner) : null;
            case 'Draughts': return this.checker(owner, piece === 'King');
            case 'Lasca': return this.lascaColumn(owner, variant);
            case 'Camelot': return this.camelotPiece(piece, owner);
            case 'Outbreak': return this.outbreakColony(owner);
            case 'LAttaque': return this.lattaqueCard(owner, variant, piece);
            case 'Overboard': return this.overboardMarble(owner);
            case 'TicTacToe':
            case 'UltimateTicTacToe': return piece === 'Mark' ? this.tttMark(owner) : null;
            case 'Othello': return this.othelloDisc(owner);
            case 'Gomoku': case 'Go': case 'Y': return this.traditionalStones ? this.goStone(owner) : this.stone(owner);
            case 'Hex': return this.stone(owner);
            case 'Threeways': return this.glassStone(owner);
            case 'Pegbridge': return this.pegbridgePeg(owner, variant);
            case 'ConnectFour': return this.connectDisc(owner);
            case 'TakeTheBrain': return this.brainPiece(piece, owner);
            case 'Battleship': return this.battleship(piece, owner, variant);
            case 'CodeBreaker': return this.codePeg(piece);
            case 'Mancala':
            case 'ToguzKorgool': return this.seeds(variant);
            case 'NineMensMorris': return this.morrisMan(owner);
            case 'Shax':
            case 'Morabaraba':
            case 'Chamgonu': return this.goStone(owner); // dark and light stones; black and white for Chamgonu
            case 'Hnefatafl': return this.taflPiece(piece, owner);
            case 'BaghChal':
            case 'AaduPuli': return piece === 'King' ? this.tiger(owner) : this.goat(owner);
            case 'Alquerque': return this.checker(owner, false);
            case 'Konane': return this.goStone(owner); // black lava and white coral
            case 'LinesOfAction': return this.goStone(owner); // Black (the first player) is slate
            case 'Surakarta': return this.goStone(owner === 1 ? 2 : 1); // shells for White (the first player), stones for Black
            case 'Kolowis': return this.checker(owner, false);
            case 'MakYek': return this.goStone(owner === 1 ? 2 : 1); // likewise: White moves first
            case 'Yote': return this.yotePiece(owner, variant);
            case 'Dominoes': return this.domino(variant);
            case 'CrazyEights': return piece === 'Mark' ? this.suitChip(variant) : this.crazyCard(variant);
            case 'GinRummy':
            case 'Hearts':
            case 'Whist': return this.crazyCard(variant);
            case 'Spades': return variant.startsWith('bid|') ? this.spadesBid(owner, parseInt(variant.slice(4), 10) || 0) : this.crazyCard(variant);
            case 'Belot': return variant.startsWith('bid|') ? this.belotBid(owner, parseInt(variant.slice(4), 10) || 0) : this.crazyCard(variant);
            case 'Baloot': return variant.startsWith('bid|') ? this.balootBid(owner, parseInt(variant.slice(4), 10) || 0) : this.crazyCard(variant);
            case 'Mahjong': return variant.startsWith('wall|') ? this.mahjongWall(variant) : this.mahjongTile(variant);
            case 'MahjongSolitaire': return this.mahjongTile(variant);
            case 'Cribbage': return variant.startsWith('peg|') ? this.cribPeg(variant) : this.crazyCard(variant);
            case 'Klondike': case 'FreeCell': case 'Spider': case 'Pyramid': case 'Golf': return this.klondikeCards(variant);
            case 'HasamiShogi': return this.shogiPiece('Pawn', owner, owner === 2 ? '1' : '0'); // 歩 for Black, と for White
            case 'MuTorere': return this.goStone(owner === 1 ? 2 : 1); // pale stones for White (the first player), dark for Black
            case 'Amazons': return piece === 'Arrow' ? this.amazonArrow(owner) : this.chess('Queen', owner);
            case 'Fanorona': return this.goStone(owner === 1 ? 2 : 1); // White (the first player) gets the pale shell
            case 'HareAndHounds': return piece === 'King' ? this.hare(owner) : this.hound(owner);
            case 'FoxAndGeese': return piece === 'King' ? this.fox(owner) : this.goose(owner);
            case 'Xiangqi': case 'Janggi': return this.palacePiece(game, piece, owner);
            case 'Shogi': return this.shogiPiece(piece, owner, variant);
            case 'Bao':
            case 'Omweso': return this.seeds(variant);
            case 'Patolli': return piece === 'Hit' ? this.patolliBeans(variant) : piece === 'Pawn' ? this.patolliStones(owner, variant) : null;
            case 'Puluc': return piece === 'Hit' ? this.cornKernels(variant) : piece === 'Pawn' ? this.pulucStack(owner, variant) : null;
            case 'LandlordsGame': return piece === 'Hit' ? this.dice(variant) : piece === 'Pawn' ? this.landlordSpace(owner, variant)
                : variant.startsWith('purse|') ? this.landlordPurse(owner, variant) : variant.startsWith('treasury|') ? this.landlordTreasury(variant) : null;
            case 'PegSolitaire': return this.solitaireMarble();
            case 'Nim': return piece === 'Pawn' ? this.match(variant) : null;
            case 'Focus': return this.focusStack(owner, variant);
            case 'Sprouts': return piece === 'Pawn' ? this.sproutSpot(variant) : this.sproutLine(owner, variant);
            case 'Fourfold': return piece === 'Pawn' ? this.fourfoldPiece(variant) : null;
            case 'Hedgerow': return piece === 'Pawn' ? this.hedgePawn(owner) : this.hedge(variant);
            case 'ShutTheBox': return piece === 'Pawn' ? this.boxTile(variant) : piece === 'Hit' ? this.yachtDie(`${variant}|0`)
                : piece === 'Queen' ? this.yachtCup(owner, '0', false) : this.yachtScore(owner, 'King', variant);
            case 'Carrom': return piece === 'King' ? this.carromStriker(owner) : this.carromCoin(piece === 'Queen' ? 0 : owner);
            case 'LiarsDice': return this.liarsPiece(piece, owner, variant);
            case 'Concentration': return piece === 'King' ? this.pairsPile(owner, variant) : piece === 'Mark' ? null : this.crazyCard(variant);
            case 'LetterMaze': return this.mazePiece(piece, owner, variant);
            case 'Shires': return this.shiresPiece(piece, owner, variant);
            case 'KnowYourOnions': return piece === 'King' ? this.podium(owner, variant) : piece === 'Pawn' ? this.onion('#d9a24a') : this.podiumLamp(owner, piece === 'Hit');
            case 'SwingsAndRoundabouts': return piece === 'Pawn' ? this.roadCar(owner, variant) : piece === 'Hit' ? this.wheelArrow() : null;
            case 'SixFeathers': return piece === 'Hit' ? this.dice(variant) : piece === 'Pawn' ? this.owl(owner, parseInt(variant, 10) || 0) : null;
            case 'Timberstack': return piece === 'Pawn' ? this.timberBlock(variant) : null;
            case 'Minesweeper': return this.minePiece(piece, variant);
            case 'Nonogram': return this.nonoPiece(piece, variant);
            case 'Goofspiel': return piece === 'King' ? this.goofScore(owner, variant) : piece === 'Pawn' && owner === 0 ? null : this.crazyCard(variant);
            case 'Farkle': return piece === 'Hit' ? this.farkleDie(variant) : piece === 'Pawn' ? this.yachtCup(owner, '0', false) : piece === 'King' || piece === 'Queen' ? this.yachtScore(owner, piece, variant) : null;
            case 'Yacht': return piece === 'Hit' ? this.yachtDie(variant) : piece === 'Pawn' ? this.yachtCup(owner, variant) : this.yachtScore(owner, piece, variant);
            case 'ChineseCheckers': return this.marble(owner);
            case 'Backgammon': return variant.startsWith('cube|') ? this.doublingCube(variant) : piece === 'Hit' ? this.dice(variant) : this.checkerStack(owner, variant);
            case 'SnakesAndLadders': return this.raceTokens(variant);
            case 'Knockabout': return piece === 'Pawn' ? this.ludoTokens(variant) : piece === 'Hit' ? variant === '0' ? this.knockPile('1') : this.knockCard(variant)
                : piece === 'Mark' && variant.startsWith('pile|') ? this.knockPile(variant.slice(5)) : null;
            case 'RainbowTrail': return piece === 'Pawn' ? this.raceTokens(variant) : piece === 'Hit' ? this.trailCard(variant) : piece === 'Mark' ? this.cardPile(variant) : null;
            case 'Ludo': return piece === 'Hit' ? this.dice(variant) : piece === 'Pawn' ? this.ludoTokens(variant) : null;
            case 'Goose': return piece === 'Hit' ? this.dice(variant) : piece === 'Pawn' ? this.raceTokens(variant) : null;
            case 'Senet': return piece === 'Hit' ? this.senetSticks(variant) : piece === 'Pawn' ? this.senetPieces(owner, variant) : null;
            case 'Ur': return piece === 'Hit' ? this.urDice(variant) : piece === 'Pawn' ? this.urStack(owner, variant) : null;
            case 'Pachisi': return piece === 'Hit' ? this.cowries(variant) : piece === 'Miss' ? this.dice(variant)
                : piece === 'Pawn' ? this.pachisiPieces(variant) : null;
            case 'DotsAndBoxes': return piece === 'Pawn' ? this.claimedBox(owner) : this.pencilLine(owner, variant);
            default: return this.fallback(owner);
        }
    }

    root(name) {
        return new this.B.TransformNode(name, this.scene);
    }

    lathe(name, profile, mat, parent, tessellation = 48) {
        const B = this.B;
        const shape = profile.map(([r, y]) => new B.Vector3(r, y, 0));
        const m = B.MeshBuilder.CreateLathe(name, { shape, tessellation, sideOrientation: B.Mesh.DOUBLESIDE }, this.scene);
        m.material = mat;
        m.parent = parent;
        return m;
    }

    // Chess ------------------------------------------------------------

    chess(piece, owner) {
        const white = owner === 1;
        const body = this.mats.wood(white ? 'ivory' : 'ebony', white ? IVORY : EBONY, white ? '#cdbb98' : '#140f0d', white ? 11 : 23, 0.55);
        const accent = this.mats.plastic(this.ownerHex(owner), { gloss: 0.7 });
        const root = this.root(`chess-${piece}-${owner}`);
        this.chessBody(piece, root, body, owner);
        // thin player-colour band around the base ties the set to the player's chosen colour
        const band = this.B.MeshBuilder.CreateTorus('band', { diameter: 0.7, thickness: 0.035, tessellation: 48 }, this.scene);
        band.position.y = 0.05;
        band.material = accent;
        band.parent = root;
        root.scaling.setAll(0.95);
        return root;
    }

    chessPawnColoured(owner) {
        const root = this.root(`bt-pawn-${owner}`);
        const mat = this.mats.plastic(this.ownerHex(owner), { gloss: 0.65 });
        this.chessBody('Pawn', root, mat, owner);
        return root;
    }

    chessBody(piece, root, mat, owner) {
        const B = this.B, s = this.scene;
        const base = [[0, 0], [0.35, 0], [0.36, 0.03], [0.35, 0.07], [0.3, 0.1], [0.25, 0.14]];
        switch (piece) {
            case 'Pawn': {
                this.lathe('pawn', [...base, [0.17, 0.2], [0.12, 0.33], [0.1, 0.4], [0.19, 0.43], [0.19, 0.46], [0.09, 0.48], [0, 0.48]], mat, root);
                const head = B.MeshBuilder.CreateSphere('pawn-head', { diameter: 0.27, segments: 24 }, s);
                head.position.y = 0.58;
                head.material = mat; head.parent = root;
                break;
            }
            case 'Rook': {
                this.lathe('rook', [...base, [0.22, 0.2], [0.2, 0.5], [0.27, 0.54], [0.27, 0.66], [0.19, 0.66], [0.19, 0.62], [0, 0.62]], mat, root);
                for (let i = 0; i < 4; i++) {
                    const a = (i / 4) * Math.PI * 2 + Math.PI / 4;
                    const merlon = B.MeshBuilder.CreateBox('merlon', { width: 0.13, height: 0.1, depth: 0.1 }, s);
                    merlon.position.set(Math.cos(a) * 0.21, 0.71, Math.sin(a) * 0.21);
                    merlon.rotation.y = -a;
                    merlon.material = mat; merlon.parent = root;
                }
                break;
            }
            case 'Bishop': {
                this.lathe('bishop', [...base, [0.16, 0.24], [0.12, 0.45], [0.21, 0.5], [0.21, 0.52], [0.12, 0.55], [0.16, 0.62],
                    [0.18, 0.7], [0.15, 0.78], [0.09, 0.85], [0.04, 0.88], [0, 0.89]], mat, root);
                const tip = B.MeshBuilder.CreateSphere('bishop-tip', { diameter: 0.1, segments: 12 }, s);
                tip.position.y = 0.93;
                tip.material = mat; tip.parent = root;
                break;
            }
            case 'Queen': {
                this.lathe('queen', [...base, [0.16, 0.28], [0.12, 0.56], [0.22, 0.61], [0.22, 0.63], [0.13, 0.66], [0.15, 0.72],
                    [0.23, 0.86], [0.18, 0.88], [0.1, 0.9], [0, 0.91]], mat, root);
                for (let i = 0; i < 8; i++) {
                    const a = (i / 8) * Math.PI * 2;
                    const ball = B.MeshBuilder.CreateSphere('crown', { diameter: 0.075, segments: 8 }, s);
                    ball.position.set(Math.cos(a) * 0.21, 0.89, Math.sin(a) * 0.21);
                    ball.material = mat; ball.parent = root;
                }
                const top = B.MeshBuilder.CreateSphere('queen-top', { diameter: 0.13, segments: 16 }, s);
                top.position.y = 0.97;
                top.material = mat; top.parent = root;
                break;
            }
            case 'King': {
                this.lathe('king', [...base, [0.17, 0.28], [0.13, 0.6], [0.23, 0.65], [0.23, 0.67], [0.14, 0.7], [0.16, 0.76],
                    [0.22, 0.9], [0.12, 0.93], [0, 0.94]], mat, root);
                const v = B.MeshBuilder.CreateBox('cross-v', { width: 0.06, height: 0.24, depth: 0.06 }, s);
                v.position.y = 1.05;
                const h = B.MeshBuilder.CreateBox('cross-h', { width: 0.18, height: 0.06, depth: 0.06 }, s);
                h.position.y = 1.08;
                for (const m of [v, h]) { m.material = mat; m.parent = root; }
                break;
            }
            case 'Knight': {
                this.lathe('knight-base', [...base, [0.24, 0.2], [0, 0.2]], mat, root);
                const head = this.knightHead(mat);
                head.parent = root;
                // Face the opponent: white looks "up" the board (+z), black looks down (-z).
                head.rotation.y = owner === 1 ? 0 : Math.PI;
                break;
            }
            default:
                this.lathe('generic', [...base, [0.2, 0.3], [0, 0.4]], mat, root);
        }
    }

    knightHead(mat) {
        const B = this.B;
        // Side profile: (forward, up). Extruded sideways for thickness, then re-oriented.
        const profile = [
            [-0.2, 0.18], [0.17, 0.18], [0.13, 0.3], [0.09, 0.38], [0.2, 0.45], [0.31, 0.49], [0.34, 0.55],
            [0.3, 0.61], [0.18, 0.65], [0.1, 0.72], [0.05, 0.8], [0.0, 0.86], [-0.05, 0.8], [-0.12, 0.79],
            [-0.2, 0.7], [-0.25, 0.55], [-0.25, 0.36],
        ];
        const shape = profile.map(([u, v]) => new B.Vector3(u, 0, v));
        const depth = 0.22;
        const mesh = B.MeshBuilder.ExtrudePolygon('knight-head', { shape, depth, sideOrientation: B.Mesh.DOUBLESIDE }, this.scene, window.earcut);
        // Extrusion is in XZ, thickness along -Y. Bake (x,y,z) -> (y + d/2, z, x): thickness → X, up → Y, forward → Z.
        const pos = mesh.getVerticesData(B.VertexBuffer.PositionKind);
        for (let i = 0; i < pos.length; i += 3) {
            const x = pos[i], y = pos[i + 1], z = pos[i + 2];
            pos[i] = y + depth / 2; pos[i + 1] = z; pos[i + 2] = x;
        }
        const idx = mesh.getIndices();
        const normals = [];
        B.VertexData.ComputeNormals(pos, idx, normals);
        mesh.setVerticesData(B.VertexBuffer.PositionKind, pos);
        mesh.setVerticesData(B.VertexBuffer.NormalKind, normals);
        mesh.refreshBoundingInfo();
        mesh.material = mat;
        // Eyes
        const eyeMat = this.mats.plastic('#111111', { gloss: 0.9 });
        for (const side of [-1, 1]) {
            const eye = B.MeshBuilder.CreateSphere('eye', { diameter: 0.045, segments: 8 }, this.scene);
            eye.position.set(side * (depth / 2 + 0.005), 0.64, 0.12);
            eye.material = eyeMat;
            eye.parent = mesh;
        }
        return mesh;
    }

    // Checkers -------------------------------------------------------------

    checker(owner, king) {
        const B = this.B;
        const hex = this.ownerHex(owner);
        const mat = this.mats.plastic(hex, { gloss: 0.6 });
        const rim = this.mats.plastic(mixHex(hex, '#000000', 0.25), { gloss: 0.5 });
        const root = this.root(`checker-${owner}-${king}`);
        const disc = (y) => {
            this.lathe('checker', [[0, 0], [0.37, 0], [0.39, 0.015], [0.39, 0.105], [0.37, 0.12], [0.3, 0.12], [0.29, 0.105],
                [0.22, 0.105], [0.21, 0.12], [0, 0.12]], mat, root).position.y = y;
            const ridge = B.MeshBuilder.CreateTorus('ridge', { diameter: 0.78, thickness: 0.025, tessellation: 48 }, this.scene);
            ridge.position.y = y + 0.06;
            ridge.material = rim; ridge.parent = root;
        };
        disc(0);
        if (king) {
            disc(0.125);
            const crown = B.MeshBuilder.CreateTorus('crown', { diameter: 0.36, thickness: 0.06, tessellation: 32 }, this.scene);
            crown.position.y = 0.26;
            crown.material = this.mats.metal(GOLD);
            crown.parent = root;
            for (let i = 0; i < 5; i++) {
                const a = (i / 5) * Math.PI * 2;
                const spike = B.MeshBuilder.CreateCylinder('spike', { diameterTop: 0, diameterBottom: 0.07, height: 0.1, tessellation: 8 }, this.scene);
                spike.position.set(Math.cos(a) * 0.18, 0.31, Math.sin(a) * 0.18);
                spike.material = crown.material; spike.parent = root;
            }
        }
        return root;
    }

    // Placement games ------------------------------------------------------

    tttMark(owner) {
        const B = this.B;
        const mat = this.mats.plastic(this.ownerHex(owner), { gloss: 0.8, emissive: 0.12 });
        const root = this.root(`ttt-${owner}`);
        if (owner === 1) {
            for (const a of [Math.PI / 4, -Math.PI / 4]) {
                const bar = B.MeshBuilder.CreateCapsule('x-bar', { radius: 0.085, height: 0.82, tessellation: 24, orientation: new B.Vector3(1, 0, 0) }, this.scene);
                bar.rotation.y = a;
                bar.position.y = 0.09;
                bar.material = mat; bar.parent = root;
            }
        } else {
            const ring = B.MeshBuilder.CreateTorus('o-ring', { diameter: 0.6, thickness: 0.17, tessellation: 48 }, this.scene);
            ring.position.y = 0.085;
            ring.material = mat; ring.parent = root;
        }
        return root;
    }

    othelloDisc(owner) {
        const B = this.B;
        const top = this.mats.plastic(this.ownerHex(owner), { gloss: 0.7 });
        const bottom = this.mats.plastic(this.ownerHex(owner === 1 ? 2 : 1), { gloss: 0.7 });
        const root = this.root(`othello-${owner}`);
        // The disc pivots around its own centre so flips look right.
        const pivot = new B.TransformNode('pivot', this.scene);
        pivot.parent = root;
        pivot.position.y = 0.045;
        pivot.metadata = { flipPivot: true };
        const upper = B.MeshBuilder.CreateCylinder('upper', { diameter: 0.8, height: 0.045, tessellation: 48 }, this.scene);
        upper.position.y = 0.0225;
        upper.material = top; upper.parent = pivot;
        const lower = B.MeshBuilder.CreateCylinder('lower', { diameter: 0.8, height: 0.045, tessellation: 48 }, this.scene);
        lower.position.y = -0.0225;
        lower.material = bottom; lower.parent = pivot;
        return root;
    }

    /** A biconvex (lens-shaped) stone profile sitting on the surface. */
    lensProfile(radius = 0.43, half = 0.18) {
        const pts = [];
        for (let k = 0; k <= 16; k++) {
            const t = -Math.PI / 2 + (k / 16) * Math.PI;
            pts.push([radius * Math.pow(Math.max(0, Math.cos(t)), 0.55), half + half * Math.sin(t)]);
        }
        return pts;
    }

    stone(owner) {
        const mat = this.mats.plastic(this.ownerHex(owner), { gloss: 0.95 });
        const root = this.root(`stone-${owner}`);
        this.lathe('stone', this.lensProfile(), mat, root, 40);
        return root;
    }

    /**
     * Pegbridge: a peg, with a bar for each link that runs down the board from it (bits 0–3 of its variant); the
     * links running up are drawn by the peg at their other end.
     */
    pegbridgePeg(owner, variant) {
        const B = this.B;
        const root = this.root(`peg-${owner}-${variant}`);
        const mat = this.mats.plastic(owner === 1 ? '#c8322a' : '#1e1e22', { gloss: 0.7 }); // the sides are named Red and Black
        const peg = B.MeshBuilder.CreateCylinder('peg', { diameterTop: 0.16, diameterBottom: 0.2, height: 0.36, tessellation: 18 }, this.scene);
        peg.position.y = 0.18; peg.material = mat; peg.parent = root;
        const cap = B.MeshBuilder.CreateSphere('peg-cap', { diameter: 0.2, segments: 12 }, this.scene);
        cap.position.y = 0.36; cap.scaling.y = 0.6; cap.material = mat; cap.parent = root;
        const links = Number(variant) || 0;
        const dirs = [[1, 2], [2, 1], [2, -1], [1, -2]]; // (rows down, columns across), as the rules
        dirs.forEach(([dr, dc], k) => {
            if (!(links & (1 << k))) return;
            const dx = dc * PEGBRIDGE.step, dz = -dr * PEGBRIDGE.step, len = Math.hypot(dx, dz);
            const bar = B.MeshBuilder.CreateBox('link', { width: len, height: 0.07, depth: 0.09 }, this.scene);
            bar.position.set(dx / 2, 0.3, dz / 2);
            bar.rotation.y = -Math.atan2(dz, dx);
            bar.material = mat; bar.parent = root;
        });
        return root;
    }

    /** Threeways: a stone of amber or jade glass. */
    glassStone(owner) {
        const root = this.root(`glass-stone-${owner}`);
        this.lathe('stone', this.lensProfile(), this.mats.glass(owner === 1 ? '#e8902a' : '#2aa070'), root, 40);
        return root;
    }

    /** Go and Gomoku: traditional slate (first player, black) and shell (second player, white) stones. */
    goStone(owner) {
        const root = this.root(`go-stone-${owner}`);
        const s = this.lathe('stone', this.lensProfile(), owner === 1 ? this.mats.slate() : this.mats.shell(), root, 40);
        s.rotation.y = owner * 1.3; // vary where the grain falls
        return root;
    }

    /** Game of the Amazons: a charred block with the arrow that hit it, fletched in the shooter's colour. */
    amazonArrow(owner) {
        const B = this.B, s = this.scene;
        const root = this.root(`amz-arrow-${owner}`);
        const block = B.MeshBuilder.CreateBox('amz-block', { width: 0.78, height: 0.14, depth: 0.78 }, s);
        block.position.y = 0.07;
        block.material = this.mats.wood('amz-charred', '#3a2c22', '#15100c', 919, 0.2);
        block.parent = root;
        const tilt = new B.TransformNode('amz-shaft', s);
        tilt.parent = root;
        tilt.position.set(0.05, 0.14, -0.04);
        tilt.rotation.set(0.5, 0.7, 0.25);
        const shaft = B.MeshBuilder.CreateCylinder('amz-shaft-rod', { height: 0.62, diameter: 0.035, tessellation: 10 }, s);
        shaft.position.y = 0.26;
        shaft.material = this.mats.wood('amz-cane', '#c8a868', '#8a6a3a', 921, 0.3);
        shaft.parent = tilt;
        const fletch = this.mats.plastic(this.ownerHex(owner), { gloss: 0.3 });
        for (let k = 0; k < 3; k++) {
            const vane = B.MeshBuilder.CreateBox('amz-vane', { width: 0.11, height: 0.16, depth: 0.006 }, s);
            vane.position.set(Math.cos(k * 2.094) * 0.045, 0.5, Math.sin(k * 2.094) * 0.045);
            vane.rotation.y = -k * 2.094;
            vane.material = fletch; vane.parent = tilt;
        }
        return root;
    }

    connectDisc(owner) {
        const B = this.B;
        const hex = this.ownerHex(owner);
        const mat = this.mats.plastic(hex, { gloss: 0.75 });
        const rim = this.mats.plastic(mixHex(hex, '#000000', 0.2), { gloss: 0.6 });
        const root = this.root(`c4-${owner}`);
        // Stands upright, facing the camera (-z).
        const disc = this.lathe('c4-disc', [[0, -0.09], [0.36, -0.09], [0.4, -0.06], [0.4, 0.06], [0.36, 0.09], [0.26, 0.09],
            [0.25, 0.07], [0, 0.07]], mat, root);
        disc.rotation.x = -Math.PI / 2;
        const ring = B.MeshBuilder.CreateTorus('c4-ring', { diameter: 0.6, thickness: 0.03, tessellation: 40 }, this.scene);
        ring.rotation.x = -Math.PI / 2;
        ring.position.z = -0.075;
        ring.material = rim; ring.parent = root;
        return root;
    }

    // Take the Brain -------------------------------------------------------
    // Glossy single-colour moulded figurines on round bases, modelled on the original
    // pieces in REFERENCE/TakeTheBrain. Faces point at -z (towards the camera) so the
    // characters are readable for both players.

    brainPiece(piece, owner) {
        const hex = this.ownerHex(owner);
        const f = {
            root: this.root(`ttb-${piece}-${owner}`),
            body: this.mats.plastic(hex, { gloss: 0.9 }),
            detail: this.mats.plastic(mixHex(hex, '#000000', 0.55), { gloss: 0.7 }),
        };
        if (piece === 'Brain') this.brainFigure(f);
        else if (piece === 'Numskull') this.numskullFigure(f);
        else this.ninnyFigure(f);
        return f.root;
    }

    part(mesh, mat, root, x = 0, y = 0, z = 0) {
        mesh.position.set(x, y, z);
        mesh.material = mat;
        mesh.parent = root;
        return mesh;
    }

    sphere(f, d, x, y, z, mat = f.body, opts = {}) {
        const s = this.B.MeshBuilder.CreateSphere('fig', { diameter: d, segments: 20, ...opts }, this.scene);
        return this.part(s, mat, f.root, x, y, z);
    }

    tube(f, pts, radius, mat = f.body) {
        const B = this.B;
        const t = B.MeshBuilder.CreateTube('fig-tube', {
            path: pts.map(([x, y, z]) => new B.Vector3(x, y, z)), radius, tessellation: 12, cap: B.Mesh.CAP_ALL,
        }, this.scene);
        t.material = mat;
        t.parent = f.root;
        return t;
    }

    /** Point on the front (-z) surface of a sphere, for placing facial features. */
    onFace(cx, cy, cz, r, x, y, lift = 0.004) {
        const dz = Math.sqrt(Math.max(0, r * r - (x - cx) ** 2 - (y - cy) ** 2));
        return [x, y, cz - dz - lift];
    }

    /** A curved mouth across the face; bend > 0 makes a grin. */
    smile(f, cx, cy, cz, r, y, width, bend, radius) {
        const pts = [];
        for (let i = 0; i <= 10; i++) {
            const t = i / 5 - 1;
            pts.push(this.onFace(cx, cy, cz, r, cx + t * width, y - (1 - t * t) * bend));
        }
        this.tube(f, pts, radius, f.detail);
    }

    base(f, d) {
        const c = this.B.MeshBuilder.CreateCylinder('fig-base', { diameter: d, height: 0.045, tessellation: 40 }, this.scene);
        this.part(c, f.body, f.root, 0, 0.0225, 0);
    }

    brainFigure(f) {
        const B = this.B;
        this.base(f, 0.62);
        // Flared stem ("legs") rising from the base
        this.lathe('brain-stem', [[0, 0.04], [0.2, 0.045], [0.13, 0.09], [0.09, 0.18], [0.08, 0.32], [0.11, 0.4], [0, 0.4]], f.body, f.root);
        // Egg-shaped body
        this.lathe('brain-body', [[0, 0.36], [0.13, 0.38], [0.21, 0.46], [0.23, 0.56], [0.21, 0.66], [0.16, 0.74], [0.12, 0.79], [0, 0.8]], f.body, f.root);
        // Folded arms: a V-shaped collar and forearms crossed over the chest
        this.tube(f, [[-0.16, 0.74, -0.1], [-0.07, 0.62, -0.19], [0, 0.55, -0.215]], 0.032);
        this.tube(f, [[0.16, 0.74, -0.1], [0.07, 0.62, -0.19], [0, 0.55, -0.215]], 0.032);
        this.tube(f, [[-0.22, 0.58, -0.02], [-0.12, 0.52, -0.2], [0.12, 0.54, -0.2], [0.22, 0.6, -0.02]], 0.045);
        // Big round head
        const hy = 0.94, hr = 0.18;
        this.sphere(f, hr * 2, 0, hy, 0);
        // Spectacles
        for (const side of [-1, 1]) {
            const ring = B.MeshBuilder.CreateTorus('specs', { diameter: 0.12, thickness: 0.024, tessellation: 24 }, this.scene);
            ring.rotation.x = Math.PI / 2;
            const [x, y, z] = this.onFace(0, hy, 0, hr, side * 0.065, hy - 0.01, 0.01);
            this.part(ring, f.body, f.root, x, y, z);
            this.sphere(f, 0.035, side * 0.065, hy - 0.01, z + 0.02, f.detail);
        }
        // Black hair cap
        const hair = B.MeshBuilder.CreateSphere('hair', { diameter: hr * 2 + 0.03, segments: 20, slice: 0.36 }, this.scene);
        this.part(hair, this.mats.plastic('#151515', { gloss: 0.95 }), f.root, 0, hy + 0.005, 0.01);
        hair.rotation.x = -0.25;
    }

    numskullFigure(f) {
        const B = this.B;
        this.base(f, 0.62);
        // Stubby legs and boots
        for (const side of [-1, 1]) {
            this.lathe('ns-leg', [[0, 0.04], [0.08, 0.04], [0.075, 0.12], [0.065, 0.24], [0, 0.24]], f.body, f.root).position.x = side * 0.085;
            this.sphere(f, 0.13, side * 0.09, 0.07, -0.05).scaling.set(1, 0.6, 1.3);
        }
        // Pear-shaped body with a belt line
        this.lathe('ns-body', [[0, 0.2], [0.17, 0.22], [0.25, 0.32], [0.26, 0.42], [0.22, 0.53], [0.15, 0.6], [0, 0.62]], f.body, f.root);
        const belt = B.MeshBuilder.CreateTorus('belt', { diameter: 0.46, thickness: 0.035, tessellation: 40 }, this.scene);
        this.part(belt, f.body, f.root, 0, 0.3, 0);
        // Arms flung up in the air with fists
        for (const side of [-1, 1]) {
            this.tube(f, [[side * 0.2, 0.5, 0], [side * 0.33, 0.5, -0.03], [side * 0.36, 0.7, -0.04]], 0.05);
            this.sphere(f, 0.12, side * 0.36, 0.74, -0.04);
        }
        // Head with a cheeky grin
        const hy = 0.74, hr = 0.17;
        this.sphere(f, hr * 2, 0, hy, 0);
        for (const side of [-1, 1]) {
            const [x, y, z] = this.onFace(0, hy, 0, hr, side * 0.06, hy + 0.02);
            this.sphere(f, 0.06, x, y, z, f.detail);
            this.tube(f, [this.onFace(0, hy, 0, hr, side * 0.1, hy + 0.08), this.onFace(0, hy, 0, hr, side * 0.025, hy + 0.06)], 0.012, f.detail);
        }
        this.smile(f, 0, hy, 0, hr, hy - 0.06, 0.08, 0.03, 0.016);
        // Flat cap with a peak
        const cap = B.MeshBuilder.CreateSphere('cap', { diameter: hr * 2 + 0.05, segments: 20, slice: 0.4 }, this.scene);
        this.part(cap, f.body, f.root, 0, hy + 0.02, 0.02);
        cap.scaling.y = 0.75;
        cap.rotation.x = 0.2;
        const peak = B.MeshBuilder.CreateCylinder('peak', { diameter: 0.26, height: 0.025, tessellation: 24 }, this.scene);
        this.part(peak, f.body, f.root, 0, hy + 0.1, -0.13);
        peak.scaling.z = 0.55;
        peak.rotation.x = -0.25;
    }

    ninnyFigure(f) {
        const B = this.B;
        this.base(f, 0.56);
        // Little feet
        for (const side of [-1, 1]) this.sphere(f, 0.12, side * 0.08, 0.07, -0.04).scaling.set(1, 0.6, 1.3);
        // Round body
        this.lathe('ninny-body', [[0, 0.06], [0.14, 0.08], [0.21, 0.16], [0.22, 0.26], [0.18, 0.34], [0, 0.37]], f.body, f.root);
        // Arms hanging at the sides
        for (const side of [-1, 1]) {
            this.tube(f, [[side * 0.17, 0.32, 0], [side * 0.23, 0.24, -0.02], [side * 0.22, 0.16, -0.04]], 0.04);
            this.sphere(f, 0.08, side * 0.22, 0.15, -0.04);
        }
        // Oversized head with a huge grin
        const hy = 0.5, hr = 0.19;
        this.sphere(f, hr * 2, 0, hy, 0);
        for (const side of [-1, 1]) {
            const [x, y, z] = this.onFace(0, hy, 0, hr, side * 0.065, hy + 0.04);
            this.sphere(f, 0.055, x, y, z, f.detail);
        }
        this.smile(f, 0, hy, 0, hr, hy - 0.04, 0.12, 0.06, 0.022);
        // Pudding-bowl hair with a fringe
        const hair = B.MeshBuilder.CreateSphere('hair', { diameter: hr * 2 + 0.04, segments: 20, slice: 0.45 }, this.scene);
        this.part(hair, f.body, f.root, 0, hy + 0.01, 0.015);
        hair.rotation.x = -0.15;
        for (let i = -2; i <= 2; i++) {
            const [x, y, z] = this.onFace(0, hy, 0, hr + 0.02, i * 0.05, hy + 0.11, 0);
            this.sphere(f, 0.07, x, y, z).scaling.set(1, 1.3, 0.7);
        }
    }

    // Battleship ----------------------------------------------------------

    battleship(piece, owner, variant) {
        const B = this.B;
        if (piece === 'Hit' || piece === 'Miss') {
            const root = this.root(`peg-${piece}-${owner}`);
            const hit = piece === 'Hit';
            const mat = this.mats.plastic(hit ? '#e53935' : '#f5f5f5', { gloss: 0.6, emissive: hit ? 0.25 : 0.05 });
            const stem = B.MeshBuilder.CreateCylinder('peg', { diameter: 0.16, height: 0.32, tessellation: 20 }, this.scene);
            stem.position.y = 0.16;
            stem.material = mat; stem.parent = root;
            const cap = B.MeshBuilder.CreateSphere('peg-cap', { diameter: 0.2, segments: 16 }, this.scene);
            cap.position.y = 0.33;
            cap.material = mat; cap.parent = root;
            const ring = B.MeshBuilder.CreateTorus('shooter', { diameter: 0.34, thickness: 0.04, tessellation: 32 }, this.scene);
            ring.position.y = 0.02;
            ring.material = this.mats.plastic(this.ownerHex(owner), { gloss: 0.5 });
            ring.parent = root;
            return root;
        }
        // Ship segment. variant = "<h|v><front?><back?>" e.g. "h10" means horizontal, bow at -x end only.
        const horizontal = variant[0] !== 'v';
        const bow = variant[1] === '1';
        const stern = variant[2] === '1';
        const hull = this.mats.plastic(mixHex('#4f5965', this.ownerHex(owner), 0.35), { gloss: 0.45 });
        const deck = this.mats.plastic(mixHex('#7f8893', this.ownerHex(owner), 0.2), { gloss: 0.3 });
        const root = this.root(`ship-${piece}-${owner}-${variant}`);
        const len = 1.0 - (bow ? 0.25 : 0) - (stern ? 0.25 : 0);
        const offset = ((bow ? 0.25 : 0) - (stern ? 0.25 : 0)) / 2;
        const body = B.MeshBuilder.CreateBox('hull', { width: len, height: 0.2, depth: 0.56 }, this.scene);
        body.position.set(offset, 0.1, 0);
        body.material = hull; body.parent = root;
        const deckTop = B.MeshBuilder.CreateBox('deck', { width: len, height: 0.02, depth: 0.5 }, this.scene);
        deckTop.position.set(offset, 0.21, 0);
        deckTop.material = deck; deckTop.parent = root;
        const tip = (dir) => {
            const t = B.MeshBuilder.CreateCylinder('tip', { diameter: 0.56, height: 0.2, tessellation: 3 }, this.scene);
            t.scaling.x = 0.9;
            t.rotation.y = dir < 0 ? 0 : Math.PI;
            t.position.set(dir * 0.32, 0.1, 0);
            t.material = hull; t.parent = root;
        };
        if (bow) tip(-1);
        if (stern) tip(1);
        // Superstructure varies a little by ship class.
        if (!bow && !stern || piece === 'Destroyer') {
            const tower = B.MeshBuilder.CreateBox('tower', { width: 0.3, height: piece === 'Carrier' ? 0.08 : 0.16, depth: 0.28 }, this.scene);
            tower.position.set(offset, 0.3, piece === 'Carrier' ? 0.14 : 0);
            tower.material = deck; tower.parent = root;
            if (piece === 'Battleship' || piece === 'Cruiser') {
                const gun = B.MeshBuilder.CreateCylinder('turret', { diameter: 0.2, height: 0.08, tessellation: 16 }, this.scene);
                gun.position.set(offset + 0.28, 0.25, 0);
                gun.material = hull; gun.parent = root;
            }
            if (piece === 'Submarine') tower.scaling.set(0.6, 1.4, 0.7);
        }
        if (!horizontal) root.rotation.y = Math.PI / 2;
        return root;
    }

    // Code Breaker ---------------------------------------------------------

    codePeg(piece) {
        const B = this.B;
        if (piece === 'BlackPeg' || piece === 'WhitePeg') {
            const root = this.root(`key-${piece}`);
            const mat = this.mats.plastic(piece === 'BlackPeg' ? '#1b1b1b' : '#fafafa', { gloss: 0.8 });
            const s = B.MeshBuilder.CreateSphere('key', { diameter: 0.17, segments: 16 }, this.scene);
            s.position.y = 0.07;
            s.material = mat; s.parent = root;
            if (piece === 'BlackPeg') {
                // A silver collar keeps black pegs readable on the dark board.
                const rim = B.MeshBuilder.CreateTorus('key-rim', { diameter: 0.17, thickness: 0.03, tessellation: 24 }, this.scene);
                rim.position.y = 0.04;
                rim.material = this.mats.metal('#c0c6cf');
                rim.parent = root;
            }
            return root;
        }
        const hex = CODE_COLOURS[piece];
        if (!hex) return null; // e.g. the hidden "row submitted" marker
        const root = this.root(`code-${piece}`);
        const mat = this.mats.plastic(hex, { gloss: 0.85, emissive: 0.08 });
        const stem = B.MeshBuilder.CreateCylinder('stem', { diameter: 0.14, height: 0.12, tessellation: 16 }, this.scene);
        stem.position.y = 0.06;
        stem.material = mat; stem.parent = root;
        const head = B.MeshBuilder.CreateSphere('head', { diameter: 0.52, segments: 24 }, this.scene);
        head.scaling.y = 0.72;
        head.position.y = 0.24;
        head.material = mat; head.parent = root;
        return root;
    }

    // Backgammon --------------------------------------------------------------

    /** variant = "count|dir|kind", with "|pin" when an enemy checker lies under the first (Plakoto): a row of flat checkers along a point, a pile on the bar, or slices in the tray. */
    checkerStack(owner, variant) {
        const B = this.B;
        const [n, dir, kind, pin] = variant.split('|');
        const count = parseInt(n, 10) || 0;
        if (!count) return null;
        const hex = this.ownerHex(owner);
        const face = this.mats.marbled(hex, owner * 17);
        const root = this.root(`bg-${owner}-${variant}`);
        // One bevelled, grooved checker; the stack is clones of it.
        const thick = (h) => {
            const t = h / 2;
            return [[0, -t], [0.39, -t], [0.42, -t + 0.025], [0.42, t - 0.025], [0.39, t], [0.33, t], [0.32, t - 0.014], [0.3, t - 0.014],
                [0.29, t], [0.17, t], [0.16, t - 0.01], [0.14, t - 0.01], [0.13, t], [0, t]];
        };
        const proto = this.lathe('checker', thick(kind === 'off' ? 0.06 : 0.14), face, null, 40);
        proto.setEnabled(false);
        for (let i = 0; i < count; i++) {
            let x = 0, y, z;
            if (kind === 'off') { y = 0.03 + i * 0.065; z = -parseInt(dir, 10) * 0.05 * (i % 2); }
            else if (kind === 'bar') { y = 0.08 + i * 0.15; z = 0; }
            else { const row = i % 5, layer = Math.floor(i / 5) + (pin && row === 0 ? 1 : 0); y = 0.08 + layer * 0.15; z = parseInt(dir, 10) * (0.45 + row * 0.86); }
            const disc = proto.clone('checker');
            disc.setEnabled(true);
            disc.position.set(x, y, z);
            disc.rotation.y = i * 0.9; // so the marbling differs from checker to checker
            disc.parent = root;
        }
        if (pin) {
            const under = this.lathe('checker', thick(0.14), this.mats.marbled(this.ownerHex(3 - owner), (3 - owner) * 17), null, 40);
            under.position.set(0, 0.08, parseInt(dir, 10) * 0.45);
            under.parent = root;
        }
        proto.dispose();
        return root;
    }

    /**
     * The doubling cube (`cube|value|holder|offered|out`): in the middle it shows 64, as a new cube is set
     * down; held, it lies towards its holder, showing its value. On offer it stands in the middle at the
     * value it would go to. It is left out of a Crawford game.
     */
    doublingCube(variant) {
        const [, value, holder, offered, out] = variant.split('|').map(Number);
        if (out) return null;
        const B = this.B, shown = offered ? value * 2 : value <= 1 ? 64 : value;
        const root = this.root(`bg-${variant}`);
        const faces = this.mats.canvas(`bg-cube-${shown}`, 128, 128, (ctx, w, h) => {
            ctx.fillStyle = '#f5efe0'; ctx.fillRect(0, 0, w, h);
            ctx.strokeStyle = '#b9ad93'; ctx.lineWidth = 5; ctx.strokeRect(5, 5, w - 10, h - 10);
            ctx.fillStyle = offered ? '#b3261e' : '#1d1a16'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
            ctx.font = '700 76px Georgia, "Times New Roman", serif'; ctx.fillText(String(shown), w / 2, h / 2 + 5);
        }, { gloss: 0.5 });
        const cube = B.MeshBuilder.CreateBox('bg-cube', { size: 0.8 }, this.scene);
        cube.material = faces; cube.parent = root;
        cube.position.set(0, 0.4, offered ? 0 : holder === 1 ? -0.85 : holder === 2 ? 0.85 : 0);
        return root;
    }

    /** Know Your Onions: a contestant's podium in their colour, the score on its front, and the contestant (an onion) behind it. */
    podium(owner, score) {
        const B = this.B, root = this.root(`podium-${owner}-${score}`), colour = this.ownerHex(owner);
        const add = (m, mat, x, y, z) => { m.position.set(x, y, z); m.material = mat; m.parent = root; return m; };
        const box = (width, height, depth) => B.MeshBuilder.CreateBox('podium', { width, height, depth }, this.scene);
        const shell = this.mats.plastic(colour, { gloss: 0.5 }), dark = this.mats.plastic('#1c1420', { gloss: 0.6 });
        add(box(1.7, 1.35, 0.7), shell, 0, 0.675, 0);
        add(box(1.9, 0.1, 0.9), dark, 0, 1.4, 0);
        const n = Number(score), text = (n < 0 ? '−' : '') + Math.abs(n).toLocaleString('en-US');
        const face = add(B.MeshBuilder.CreatePlane('podium', { width: 1.45, height: 0.62 }, this.scene), this.mats.canvas(`score-${text}`, 384, 164, (ctx, w, h) => {
            ctx.fillStyle = '#120a10'; ctx.fillRect(0, 0, w, h);
            ctx.fillStyle = n < 0 ? '#ff7a6a' : '#ffd76a'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
            ctx.font = `700 ${text.length > 6 ? 84 : 104}px "Courier New", monospace`;
            ctx.fillText(text, w / 2, h / 2 + 6);
        }, { emissive: 0.6 }), 0, 0.8, -0.356);
        face.isPickable = false;
        const guest = this.onion(colour);
        guest.scaling.setAll(2.1); guest.position.set(0, 1.35, 0.75); guest.parent = root;
        return root;
    }

    /** An onion with a face: a player's own to pass, or (in their colour) the contestant. */
    onion(hex) {
        const B = this.B, root = this.root(`onion-${hex}`);
        const add = (m, mat, x, y, z) => { m.position.set(x, y, z); m.material = mat; m.parent = root; return m; };
        const ball = (d, segments = 16) => B.MeshBuilder.CreateSphere('onion', { diameter: d, segments }, this.scene);
        const skin = this.mats.plastic(hex, { gloss: 0.6 }), white = this.mats.plastic('#fffdf4', { gloss: 0.5 }), black = this.mats.plastic('#17130f', { gloss: 0.9 }), green = this.mats.plastic('#5f8f3a', { gloss: 0.3 });
        add(ball(0.5, 20), skin, 0, 0.22, 0).scaling.set(1.05, 0.88, 1.05);
        const neck = B.MeshBuilder.CreateCylinder('onion', { diameterTop: 0.06, diameterBottom: 0.24, height: 0.2, tessellation: 16 }, this.scene);
        add(neck, skin, 0, 0.47, 0);
        for (const tilt of [-0.4, 0, 0.45]) {
            const shoot = B.MeshBuilder.CreateCylinder('onion', { diameterTop: 0, diameterBottom: 0.05, height: 0.24, tessellation: 8 }, this.scene);
            add(shoot, green, -tilt * 0.14, 0.64, 0).rotation.z = tilt;
        }
        for (const side of [-1, 1]) {
            add(ball(0.12, 12), white, side * 0.09, 0.28, -0.22);
            add(ball(0.055, 10), black, side * 0.085, 0.28, -0.275);
        }
        return root;
    }

    /** The lamp on a podium: lit for whoever is answering, red for whoever is out of the question. */
    podiumLamp(owner, lit) {
        const root = this.root(`lamp-${owner}-${lit}`);
        const dome = this.B.MeshBuilder.CreateSphere('lamp', { diameter: 0.34, segments: 16, slice: 0.5 }, this.scene);
        dome.material = this.mats.plastic(lit ? '#ffe680' : '#7a1d1d', { gloss: 0.8, emissive: lit ? 0.9 : 0.1 });
        dome.parent = root;
        return root;
    }

    /** Six Feathers: an owl in its player's colour, wearing each feather it has won (a bitmask) in its wings. */
    /** A little open-topped car facing along +x (variant: partner aboard|children), with a passenger for everyone in the family. */
    roadCar(owner, variant) {
        const B = this.B, [partner, children] = variant.split('|').map(Number);
        const root = this.root(`road-car-${owner}-${variant}`);
        const add = (m, mat, x, y, z) => { m.position.set(x, y, z); m.material = mat; m.parent = root; m.isPickable = false; return m; };
        const box = (width, height, depth) => B.MeshBuilder.CreateBox('car', { width, height, depth }, this.scene);
        const paint = this.mats.plastic(this.ownerHex(owner), { gloss: 0.85 }), dark = this.mats.plastic('#22242a', { gloss: 0.3 }), chrome = this.mats.metal('#d6dade');
        const seat = this.mats.plastic('#ead9b8', { gloss: 0.2 }), lamp = this.mats.plastic('#fff3b0', { gloss: 0.8, emissive: 0.5 });
        add(box(0.8, 0.15, 0.4), paint, 0, 0.17, 0);
        for (const [x, d] of [[0.4, 0.15], [-0.4, 0.15]]) { // rounded ends
            const end = add(B.MeshBuilder.CreateCylinder('car', { diameter: d, height: 0.4, tessellation: 16 }, this.scene), paint, x, 0.17, 0); end.rotation.x = Math.PI / 2;
        }
        const bonnet = add(B.MeshBuilder.CreateSphere('car', { diameter: 0.38, segments: 12 }, this.scene), paint, 0.27, 0.23, 0); bonnet.scaling.set(1, 0.42, 1);
        add(box(0.5, 0.05, 0.32), seat, -0.12, 0.25, 0);
        const screen = add(box(0.02, 0.14, 0.34), this.mats.plastic('#bfe3f2', { gloss: 0.9 }), 0.13, 0.32, 0); screen.rotation.z = 0.35;
        for (const side of [-1, 1]) {
            for (const x of [-0.24, 0.25]) {
                const tyre = add(B.MeshBuilder.CreateCylinder('car', { diameter: 0.19, height: 0.08, tessellation: 18 }, this.scene), dark, x, 0.1, side * 0.2); tyre.rotation.x = Math.PI / 2;
                const hub = add(B.MeshBuilder.CreateCylinder('car', { diameter: 0.09, height: 0.09, tessellation: 12 }, this.scene), chrome, x, 0.1, side * 0.2); hub.rotation.x = Math.PI / 2;
            }
            add(B.MeshBuilder.CreateSphere('car', { diameter: 0.07, segments: 8 }, this.scene), lamp, 0.46, 0.19, side * 0.12);
        }
        // Heads: the driver, a partner beside, then children in the back (they get smaller to fit).
        const head = (x, z, size, hex) => {
            const coat = this.mats.plastic(hex, { gloss: 0.3 });
            add(B.MeshBuilder.CreateCylinder('car', { diameterTop: size * 0.7, diameterBottom: size, height: size * 1.1, tessellation: 12 }, this.scene), coat, x, 0.27 + size * 0.5, z);
            add(B.MeshBuilder.CreateSphere('car', { diameter: size, segments: 10 }, this.scene), this.mats.plastic('#f2d7a6', { gloss: 0.3 }), x, 0.27 + size * 1.4, z);
        };
        head(0.0, -0.08, 0.13, '#3c4a63');
        if (partner) head(0.0, 0.08, 0.13, '#7b4a63');
        for (let k = 0; k < Math.min(children, 8); k++) head(-0.13 - Math.floor(k / 2) * 0.085, k % 2 ? 0.075 : -0.075, 0.085, ['#c0392b', '#2f7fc1', '#4f9d3a', '#e08e1b'][k % 4]);
        return root;
    }

    /** The wheel's arrow, pointing to the top (number 1) until it is turned. */
    wheelArrow() {
        const B = this.B, root = this.root('wheel-arrow');
        const paint = this.mats.plastic('#1f1d1a', { gloss: 0.6 });
        const add = (m, mat, y, z) => { m.position.set(0, y, z); m.material = mat; m.parent = root; m.isPickable = false; return m; };
        add(B.MeshBuilder.CreateBox('arrow', { width: 0.14, height: 0.06, depth: 1.5 }, this.scene), paint, 0.16, 0.2);
        const tip = add(B.MeshBuilder.CreateCylinder('arrow', { diameterTop: 0, diameterBottom: 0.42, height: 0.42, tessellation: 4 }, this.scene), paint, 0.16, 1.1);
        tip.rotation.x = Math.PI / 2; tip.scaling.z = 0.3;
        add(B.MeshBuilder.CreateCylinder('arrow', { diameterTop: 0.4, diameterBottom: 0.55, height: 0.24, tessellation: 28 }, this.scene), this.mats.metal('#d8b24a'), 0.12, 0);
        return root;
    }

    owl(owner, won) {
        const B = this.B;
        const root = this.root(`owl-${owner}-${won}`);
        const add = (m, mat, x, y, z) => { m.position.set(x, y, z); m.material = mat; m.parent = root; return m; };
        const coat = this.mats.plastic(this.ownerHex(owner), { gloss: 0.35 });
        const pale = this.mats.plastic('#f3e6c8', { gloss: 0.25 }), dark = this.mats.plastic('#17130f', { gloss: 0.9 }), beak = this.mats.plastic('#e9a227', { gloss: 0.5 });
        const ball = (d, seg = 14) => B.MeshBuilder.CreateSphere('owl', { diameter: d, segments: seg }, this.scene);
        add(ball(0.5, 18), coat, 0, 0.3, 0).scaling.set(0.95, 1.2, 0.85);
        add(ball(0.36), pale, 0, 0.27, -0.09).scaling.set(0.85, 1.15, 0.75);
        add(ball(0.44, 18), coat, 0, 0.66, 0).scaling.set(1.05, 0.85, 0.9);
        for (const side of [-1, 1]) {
            add(ball(0.2), pale, side * 0.1, 0.68, -0.13).scaling.z = 0.5;
            add(ball(0.09, 10), dark, side * 0.095, 0.685, -0.185);
            const tuft = B.MeshBuilder.CreateCylinder('owl', { diameterTop: 0, diameterBottom: 0.12, height: 0.2, tessellation: 8 }, this.scene);
            add(tuft, coat, side * 0.15, 0.86, 0).rotation.z = -side * 0.45;
        }
        const nib = B.MeshBuilder.CreateCylinder('owl', { diameterTop: 0, diameterBottom: 0.075, height: 0.13, tessellation: 8 }, this.scene);
        add(nib, beak, 0, 0.62, -0.215).rotation.x = Math.PI + 0.5;
        // Three feathers to a wing, fanned out: plain stubs until won.
        for (let k = 0; k < 6; k++) {
            const side = k < 3 ? -1 : 1, n = k % 3, has = won >> k & 1;
            const quill = B.MeshBuilder.CreateSphere('owl', { diameter: 1, segments: 10 }, this.scene);
            quill.scaling.set(has ? 0.13 : 0.1, has ? 0.5 : 0.34, 0.06);
            add(quill, has ? this.mats.plastic(FEATHERS.colours[k], { gloss: 0.4, emissive: 0.15 }) : coat,
                side * (0.27 + (has ? 0.07 + n * 0.05 : 0)), 0.36 - n * 0.05, 0.02 + n * 0.07);
            quill.rotation.z = side * (has ? 0.35 + n * 0.4 : 0.15);
        }
        return root;
    }

    /** White dice showing the dice still to play (variant = comma-separated values). */
    dice(variant) {
        const B = this.B;
        const values = variant.split(',').map(Number).filter(v => v >= 1 && v <= 6);
        if (!values.length) return null;
        const root = this.root(`dice-${variant}`);
        const body = this.mats.plastic('#fbfaf6', { gloss: 0.8 });
        const pip = this.mats.plastic('#1b1b1b', { gloss: 0.4 });
        const layout = {
            1: [[0, 0]], 2: [[-1, -1], [1, 1]], 3: [[-1, -1], [0, 0], [1, 1]],
            4: [[-1, -1], [1, -1], [-1, 1], [1, 1]], 5: [[-1, -1], [1, -1], [0, 0], [-1, 1], [1, 1]],
            6: [[-1, -1], [1, -1], [-1, 0], [1, 0], [-1, 1], [1, 1]],
        };
        values.forEach((v, k) => {
            const x = (k - (values.length - 1) / 2) * 0.95;
            const cube = B.MeshBuilder.CreateBox('die', { size: 0.66 }, this.scene);
            cube.position.set(x, 0.33, 0);
            cube.rotation.y = (k % 2 ? 0.25 : -0.2);
            cube.material = body; cube.parent = root;
            for (const [px, pz] of layout[v]) {
                const dot = B.MeshBuilder.CreateSphere('pip', { diameter: 0.12, segments: 8 }, this.scene);
                dot.scaling.y = 0.35;
                dot.position.set(px * 0.18, 0.335, pz * 0.18);
                dot.material = pip; dot.parent = cube;
            }
        });
        return root;
    }

    // Peg Solitaire --------------------------------------------------------------

    /** A glass marble sitting in its hole, swirled with colour, as on a marble solitaire board. */
    solitaireMarble() {
        const B = this.B;
        const root = this.root('peg-marble');
        const ball = B.MeshBuilder.CreateSphere('peg-marble', { diameter: 0.62, segments: 20 }, this.scene);
        ball.position.y = 0.2;
        ball.material = this.mats.plastic('#2e7fb8', { gloss: 1, emissive: 0.08 });
        ball.parent = root;
        const swirl = B.MeshBuilder.CreateTorus('peg-swirl', { diameter: 0.4, thickness: 0.08, tessellation: 24 }, this.scene);
        swirl.position.y = 0.2; swirl.rotation.set(0.7, 0.3, 0.4);
        swirl.material = this.mats.plastic('#f2f6fa', { gloss: 0.9 });
        swirl.scaling.setAll(0.98); swirl.parent = root;
        return root;
    }

    // Sprouts --------------------------------------------------------------------

    /** A spot of ink (variant: its lines); greyed once it has all three. */
    sproutSpot(variant) {
        const lines = parseInt(variant, 10) || 0;
        const root = this.root(`sprout-spot-${lines}`);
        const dot = this.B.MeshBuilder.CreateCylinder('sprout-dot', { diameter: 0.4, height: 0.03, tessellation: 24 }, this.scene);
        dot.position.y = 0.015; dot.material = this.mats.plastic(lines >= 3 ? '#8a8a8a' : '#1a1a22', { gloss: 0.3 }); dot.parent = root;
        return root;
    }

    /**
     * A piece of drawn line through one cell (variant: bits|spotBits|pending; bits 1 up, 2 right, 4 down,
     * 8 left): a stroke from the middle toward each neighbour it joins, all the way into a spot. Blue
     * ink for the first player, red for the second, pencil grey while still being drawn.
     */
    sproutLine(owner, variant) {
        const [bits, spotBits, pending] = variant.split('|').map(v => parseInt(v, 10) || 0);
        const root = this.root(`sprout-line-${owner}-${variant}`);
        const mat = this.mats.plastic(pending ? '#7a7a7a' : owner === 1 ? '#2a4fb0' : '#b0302a', { gloss: 0.25 });
        const S = 0.36;
        const knot = this.B.MeshBuilder.CreateCylinder('sprout-knot', { diameter: 0.08, height: 0.02, tessellation: 12 }, this.scene);
        knot.position.y = 0.012; knot.material = mat; knot.parent = root;
        for (const [bit, dx, dz] of [[1, 0, 1], [2, 1, 0], [4, 0, -1], [8, -1, 0]]) {
            if (!(bits & bit)) continue;
            const len = spotBits & bit ? S : S / 2 + 0.01;
            const seg = this.B.MeshBuilder.CreateBox('sprout-seg', { width: dx ? len : 0.08, height: 0.02, depth: dz ? len : 0.08 }, this.scene);
            seg.position.set(dx * len / 2, 0.012, dz * len / 2); seg.material = mat; seg.parent = root;
        }
        return root;
    }

    // Fourfold -------------------------------------------------------------------

    /**
     * A Fourfold piece from its traits + 1 (FourfoldRules: 1 tall, 2 dark, 4 square, 8 hollow): a turned
     * maple or walnut column, round or square, with a hollow cut in the top of the hollow ones.
     */
    fourfoldPiece(variant) {
        const B = this.B;
        const t = (parseInt(variant, 10) || 1) - 1;
        const tall = t & 1, dark = t & 2, square = t & 4, hollow = t & 8;
        const root = this.root(`ff-${t}`);
        const mat = dark ? this.mats.wood('ff-walnut', '#5a3418', '#2a1608', 31, 0.5) : this.mats.wood('ff-maple', '#e8cf9c', '#c4a46a', 37, 0.5);
        const H = tall ? 0.95 : 0.5, D = 0.6;
        const body = square
            ? B.MeshBuilder.CreateBox('ff-body', { width: D * 0.9, height: H, depth: D * 0.9 }, this.scene)
            : B.MeshBuilder.CreateCylinder('ff-body', { diameter: D, height: H, tessellation: 40 }, this.scene);
        body.position.y = H / 2; body.material = mat; body.parent = root;
        if (hollow) {
            const pit = square
                ? B.MeshBuilder.CreateBox('ff-pit', { width: 0.3, height: 0.02, depth: 0.3 }, this.scene)
                : B.MeshBuilder.CreateCylinder('ff-pit', { diameter: 0.32, height: 0.02, tessellation: 32 }, this.scene);
            pit.position.y = H + 0.002; pit.material = this.mats.plastic(dark ? '#140a04' : '#4a3018', { gloss: 0.05 }); pit.parent = root;
        }
        return root;
    }

    // Hedgerow -------------------------------------------------------------------

    /** A turned wooden pawn, red (X) or blue (O), as the sides are named. */
    hedgePawn(owner) {
        const root = this.root(`hedge-pawn-${owner}`);
        const mat = this.mats.plastic(owner === 1 ? '#c8352e' : '#2f62c8', { gloss: 0.6 });
        this.chessBody('Pawn', root, mat, owner);
        root.scaling.setAll(1.15);
        return root;
    }

    /**
     * A length of clipped hedge filling one cell of a gap (variant a: a gap across, d: a gap down, ca/cd:
     * the crossing in the middle of a hedge running across or down). Leafy green, a little uneven on top.
     */
    hedge(variant) {
        const B = this.B;
        const across = variant === 'a' || variant === 'ca', crossing = variant.startsWith('c');
        const len = crossing ? 0.24 : 0.92;
        const root = this.root(`hedge-${variant}`);
        const leaf = this.mats.canvas('hedge-leaves', 128, 128, (ctx, w) => {
            ctx.fillStyle = '#2f5e26'; ctx.fillRect(0, 0, w, w);
            for (let k = 0; k < 900; k++) {
                ctx.fillStyle = ['#3f7a32', '#28501f', '#4f8c3a', '#1f4018'][k % 4];
                ctx.beginPath(); ctx.ellipse((k * 7919) % w, (k * 104729) % w, 3 + k % 3, 2, (k % 7) * 0.5, 0, Math.PI * 2); ctx.fill();
            }
        }, { gloss: 0.05 });
        const box = B.MeshBuilder.CreateBox('hedge-body', { width: across ? len : 0.2, height: 0.42, depth: across ? 0.2 : len }, this.scene);
        box.position.y = 0.21; box.material = leaf; box.parent = root;
        if (!crossing) {
            for (let k = -1; k <= 1; k++) {
                const tuft = B.MeshBuilder.CreateSphere('hedge-tuft', { diameterX: across ? 0.34 : 0.22, diameterY: 0.14, diameterZ: across ? 0.22 : 0.34, segments: 8 }, this.scene);
                tuft.position.set(across ? k * 0.28 : 0, 0.42, across ? 0 : k * 0.28); tuft.material = leaf; tuft.parent = root;
            }
        }
        return root;
    }

    // Focus ----------------------------------------------------------------------

    /**
     * A Focus stack, bottom to top (variant: the stack as FocusRules.Code, a leading 1 then a bit a piece,
     * 1 = red), or a pile in a corner tray (variant: pile|count, all of the owner's colour). Red and green
     * square-edged discs, as the 1960s sets.
     */
    focusStack(owner, variant) {
        const B = this.B;
        let pieces;
        if (variant.startsWith('pile|')) {
            const n = Math.min(parseInt(variant.slice(5), 10) || 0, 18);
            pieces = Array(n).fill(owner === 1);
        } else {
            const code = parseInt(variant, 10) || 0;
            const h = code > 0 ? Math.floor(Math.log2(code)) : 0;
            pieces = [];
            for (let k = 0; k < h; k++) pieces.push(((code >> k) & 1) === 1);
        }
        if (!pieces.length) return null;
        const root = this.root(`focus-${owner}-${variant}`);
        const red = this.mats.plastic('#c4302a', { gloss: 0.55 }), green = this.mats.plastic('#2c8a48', { gloss: 0.55 });
        const H = 0.12;
        pieces.forEach((isRed, k) => {
            const disc = B.MeshBuilder.CreateCylinder('focus-piece', { diameter: 0.74, height: H - 0.01, tessellation: 32 }, this.scene);
            disc.position.set(Math.sin(k * 2.3) * 0.02, k * H + H / 2, Math.cos(k * 2.3) * 0.02);
            disc.material = isRed ? red : green; disc.parent = root;
        });
        return root;
    }

    // Nim ------------------------------------------------------------------------

    /** A matchstick lying on the baize, head away from the player, each turned a little differently. */
    match(variant) {
        const B = this.B;
        const k = parseInt(variant, 10) || 0;
        const root = this.root('nim-match');
        const stick = B.MeshBuilder.CreateBox('nim-stick', { width: 0.09, height: 0.09, depth: 1.0 }, this.scene);
        stick.position.set(0, 0.045, -0.05);
        stick.material = this.mats.wood('nim-stick', '#e6cf9c', '#c8a870', 3, 0.15); stick.parent = root;
        const head = B.MeshBuilder.CreateSphere('nim-head', { diameterX: 0.15, diameterY: 0.14, diameterZ: 0.2, segments: 12 }, this.scene);
        head.position.set(0, 0.06, 0.47);
        head.material = this.mats.plastic('#b3242a', { gloss: 0.3 }); head.parent = root;
        root.rotation.y = [0.04, -0.05, 0.02, -0.03, 0.06, -0.02, 0.03][k % 7];
        return root;
    }

    // Shut the Box ---------------------------------------------------------------

    /** A numbered tile on its hinge (variant: number|0 open, 1 picked, 2 shut): standing, tipped forward, or down flat. */
    boxTile(variant) {
        const B = this.B;
        const [nText, stateText] = variant.split('|');
        const n = parseInt(nText, 10) || 0, st = parseInt(stateText, 10) || 0;
        const root = this.root(`stb-tile-${variant}`);
        const hinge = new B.TransformNode('stb-hinge', this.scene);
        hinge.parent = root; hinge.position.set(0, 0.08, -0.08);
        hinge.rotation.x = st === 2 ? -Math.PI / 2 + 0.04 : st === 1 ? -0.75 : -0.12; // shut ones fall towards the player
        const face = this.mats.canvas(`stb-face-${n}-${st === 1 ? 'p' : 'n'}`, 128, 180, (ctx, w, h) => {
            ctx.fillStyle = st === 1 ? '#fff0c0' : '#f4e8cc'; ctx.fillRect(0, 0, w, h);
            ctx.strokeStyle = 'rgba(90, 60, 30, 0.6)'; ctx.lineWidth = 6; ctx.strokeRect(5, 5, w - 10, h - 10);
            ctx.fillStyle = '#2a1a0c'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
            ctx.font = `900 ${n >= 10 ? 64 : 86}px Georgia, serif`; ctx.fillText(`${n}`, w / 2, h / 2 + 4);
        }, { gloss: 0.25, emissive: st === 1 ? 0.25 : 0.1 });
        const body = B.MeshBuilder.CreateBox('stb-tile', { width: 0.82, height: 1.2, depth: 0.1 }, this.scene);
        body.position.set(0, 0.6, 0);
        body.material = this.mats.wood('stb-tile', '#b8864c', '#7a5226', 9, 0.3);
        body.parent = hinge;
        const front = B.MeshBuilder.CreatePlane('stb-tile-face', { width: 0.78, height: 1.14 }, this.scene);
        front.position.set(0, 0.6, -0.051);
        front.material = face; front.parent = hinge;
        return root;
    }

    // Yacht ----------------------------------------------------------------------

    /** One die of five (variant: face|1 when kept): kept dice stand forward in the tray's "kept" strip. */
    yachtDie(variant, farkle = false) {
        const B = this.B;
        const [faceText, state] = variant.split('|');
        const face = parseInt(faceText, 10);
        if (!(face >= 1 && face <= 6)) return null;
        // Yacht: state 1 = kept (moved to the strip, gold ring). Farkle: 1 = picked (gold ring where it lies), 2 = set aside (in the strip, dimmed).
        const moved = farkle ? state === '2' : state === '1';
        const held = (farkle ? state === '1' : state === '1') ? '1' : '0';
        const root = this.root(`${farkle ? 'farkle' : 'yacht'}-die-${variant}`);
        const body = this.mats.plastic(farkle && moved ? '#d9d4c4' : held === '1' ? '#fff6dc' : '#fbfaf6', { gloss: 0.85 });
        const pip = this.mats.plastic(face === 1 ? '#b3242a' : '#1b1b1b', { gloss: 0.4 });
        const layout = {
            1: [[0, 0]], 2: [[-1, -1], [1, 1]], 3: [[-1, -1], [0, 0], [1, 1]],
            4: [[-1, -1], [1, -1], [-1, 1], [1, 1]], 5: [[-1, -1], [1, -1], [0, 0], [-1, 1], [1, 1]],
            6: [[-1, -1], [1, -1], [-1, 0], [1, 0], [-1, 1], [1, 1]],
        };
        const s = 0.78;
        const cube = B.MeshBuilder.CreateBox('yacht-die', { size: s }, this.scene);
        cube.position.set(0, s / 2, moved ? -2.0 : 0);
        cube.rotation.y = [0.12, -0.2, 0.3, -0.08, 0.22, -0.28][face - 1]; // dice never land square
        cube.material = body; cube.parent = root;
        for (const [px, pz] of layout[face]) {
            const dot = B.MeshBuilder.CreateSphere('pip', { diameter: 0.15, segments: 8 }, this.scene);
            dot.scaling.y = 0.35;
            dot.position.set(px * 0.21, s / 2 + 0.005, pz * 0.21);
            dot.material = pip; dot.parent = cube;
        }
        if (held === '1') {
            const glow = B.MeshBuilder.CreateTorus('yacht-held', { diameter: 1.05, thickness: 0.04, tessellation: 32 }, this.scene);
            glow.position.set(0, 0.02, moved ? -2.0 : 0);
            glow.material = this.mats.plastic('#f2c14e', { gloss: 0.6, emissive: 0.5 }); glow.parent = root;
        }
        return root;
    }

    /** A Goofspiel score, chalked large in the player's colour on a small dark card. */
    goofScore(owner, variant, label = 'score') {
        const B = this.B;
        const n = parseInt(variant, 10) || 0, ink = this.ownerHex(owner);
        const key = `goof-score-${label}-${ink}-${n}`;
        const root = this.root(key);
        const mat = this.mats.canvas(key, 256, 140, (ctx, w, h) => {
            ctx.fillStyle = 'rgba(15, 18, 35, 0.85)'; ctx.beginPath(); ctx.roundRect(4, 4, w - 8, h - 8, 18); ctx.fill();
            ctx.strokeStyle = ink; ctx.lineWidth = 6; ctx.stroke();
            ctx.fillStyle = '#f4f1e6'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
            ctx.font = '600 30px Georgia, serif'; ctx.fillText(label, w / 2, 30);
            ctx.font = '700 78px Georgia, serif'; ctx.fillText(`${n}`, w / 2, h / 2 + 18);
        }, { alpha: true, gloss: 0.05, emissive: 0.35 });
        const plane = B.MeshBuilder.CreatePlane('goof-score', { width: 1.5, height: 0.82 }, this.scene);
        plane.rotation.x = Math.PI / 2; plane.position.y = 0.006;
        plane.material = mat; plane.isPickable = false; plane.parent = root;
        return root;
    }

    /** A Concentration player's pairs: a stack of backs as high as the pairs, and the count in the player's colour. */
    pairsPile(owner, variant) {
        const n = parseInt(variant, 10) || 0;
        const root = this.root(`pairs-pile-${owner}-${n}`);
        const score = this.goofScore(owner, `${n}`, 'pairs');
        score.position.x = 0.75; score.parent = root;
        if (n > 0) {
            const stack = this.klondikeCards(`s|${n * 2}`);
            if (stack) { stack.position.x = -0.6; stack.parent = root; }
        }
        return root;
    }

    /** A Belot call on a small dark card in the player's colour: "pass", a trump suit, "No trumps" or "All trumps" (count = code + 1). */
    belotBid(owner, n) {
        const B = this.B;
        const ink = this.ownerHex(owner);
        const code = n - 1, suits = { 1: '♣', 2: '♦', 3: '♥', 4: '♠' };
        const [top, text, red] = code <= 0 ? ['', 'pass', false] : code === 5 ? ['No', 'trumps', false] : code === 6 ? ['All', 'trumps', false]
            : code === 7 ? ['', 'contra', false] : code === 8 ? ['', 'recontra', false]
            : code === 17 ? ['', 'kontra', false] : code === 18 ? ['', 'rekontra', false] : ['trumps', suits[code], code === 2 || code === 3];
        const key = `belot-bid-${ink}-${n}`;
        const root = this.root(key);
        const mat = this.mats.canvas(key, 256, 140, (ctx, w, h) => {
            ctx.fillStyle = 'rgba(14, 30, 22, 0.88)'; ctx.beginPath(); ctx.roundRect(4, 4, w - 8, h - 8, 18); ctx.fill();
            ctx.strokeStyle = ink; ctx.lineWidth = 6; ctx.stroke();
            ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.fillStyle = '#f4f1e6';
            if (top) { ctx.font = '600 30px Georgia, serif'; ctx.fillText(top, w / 2, 30); }
            ctx.fillStyle = red ? '#ff6b5e' : '#f4f1e6';
            const big = text.length <= 2;
            ctx.font = `700 ${big ? 70 : 50}px Georgia, "Segoe UI Symbol", serif`; ctx.fillText(text, w / 2, top ? h / 2 + 18 : h / 2 + 4);
        }, { alpha: true, gloss: 0.05, emissive: 0.35 });
        const plane = B.MeshBuilder.CreatePlane('belot-bid', { width: 1.4, height: 0.77 }, this.scene);
        plane.rotation.x = Math.PI / 2; plane.position.y = 0.006;
        plane.material = mat; plane.isPickable = false; plane.parent = root;
        return root;
    }

    /** A Baloot call on a small dark card in the player's colour: "pass", "Sun" or "Hokm" with its suit (count = code + 1). */
    balootBid(owner, n) {
        const B = this.B;
        const ink = this.ownerHex(owner);
        const suits = ['♠', '♥', '♦', '♣'];
        const raises = { 7: ['', 'ashkal'], 12: ['', 'double'], 13: ['locked', 'double'], 14: ['', 'triple'], 15: ['', 'four'], 16: ['locked', 'four'], 17: ['', 'gahwa'] };
        const [top, text, red] = raises[n] ? [...raises[n], false] : n <= 1 ? ['', 'pass', false] : n === 2 ? ['', 'Sun', false] : ['Hokm', suits[n - 3], n === 4 || n === 5];
        const key = `baloot-bid-${ink}-${n}`;
        const root = this.root(key);
        const mat = this.mats.canvas(key, 256, 140, (ctx, w, h) => {
            ctx.fillStyle = 'rgba(35, 22, 12, 0.88)'; ctx.beginPath(); ctx.roundRect(4, 4, w - 8, h - 8, 18); ctx.fill();
            ctx.strokeStyle = ink; ctx.lineWidth = 6; ctx.stroke();
            ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
            if (n === 2) { ctx.fillStyle = '#f5c542'; ctx.beginPath(); ctx.arc(w / 2 - 62, h / 2, 18, 0, Math.PI * 2); ctx.fill(); }
            ctx.fillStyle = '#f4f1e6';
            if (top) { ctx.font = '600 30px Georgia, serif'; ctx.fillText(top, w / 2, 30); }
            ctx.fillStyle = red ? '#ff6b5e' : '#f4f1e6';
            ctx.font = `700 ${raises[n] ? 52 : top ? 70 : 60}px Georgia, "Segoe UI Symbol", serif`; ctx.fillText(text, w / 2 + (n === 2 ? 14 : 0), top ? h / 2 + 18 : h / 2 + 4);
        }, { alpha: true, gloss: 0.05, emissive: 0.35 });
        const plane = B.MeshBuilder.CreatePlane('baloot-bid', { width: 1.4, height: 0.77 }, this.scene);
        plane.rotation.x = Math.PI / 2; plane.position.y = 0.006;
        plane.material = mat; plane.isPickable = false; plane.parent = root;
        return root;
    }

    /** A Spades bid, chalked on a small dark card in the player's colour: "bid 4", or "nil". */
    spadesBid(owner, n) {
        const B = this.B;
        const ink = this.ownerHex(owner), text = n <= 1 ? 'nil' : `${n - 1}`;
        const key = `spades-bid-${ink}-${n}`;
        const root = this.root(key);
        const mat = this.mats.canvas(key, 256, 140, (ctx, w, h) => {
            ctx.fillStyle = 'rgba(15, 18, 35, 0.85)'; ctx.beginPath(); ctx.roundRect(4, 4, w - 8, h - 8, 18); ctx.fill();
            ctx.strokeStyle = ink; ctx.lineWidth = 6; ctx.stroke();
            ctx.fillStyle = '#f4f1e6'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
            ctx.font = '600 30px Georgia, serif'; ctx.fillText('bid', w / 2, 30);
            ctx.font = `700 ${n <= 1 ? 64 : 78}px Georgia, serif`; ctx.fillText(text, w / 2, h / 2 + 18);
        }, { alpha: true, gloss: 0.05, emissive: 0.35 });
        const plane = B.MeshBuilder.CreatePlane('spades-bid', { width: 1.4, height: 0.77 }, this.scene);
        plane.rotation.x = Math.PI / 2; plane.position.y = 0.006;
        plane.material = mat; plane.isPickable = false; plane.parent = root;
        return root;
    }

    // Shires ---------------------------------------------------------------------

    /** Shires: a land tile (with a warden on one of its parts), points or wardens left. */
    shiresPiece(piece, owner, variant) {
        const [kind, a, b, c] = variant.split('|');
        if (kind === 'p' && piece === 'King') return this.goofScore(owner, a, 'points');
        if (kind === 'w' && piece === 'Pawn') return this.goofScore(owner, a, 'wardens');
        if (kind !== 't') return null;
        const type = parseInt(a, 10), turn = parseInt(b, 10) || 0, seg = parseInt(c, 10);
        return SHIRE_TILES[type] ? this.shireTile(type, turn, seg, owner) : null;
    }

    shireTile(type, turn, seg, owner) {
        const B = this.B;
        const root = this.root(`shire-${type}-${turn}-${seg}-${owner}`);
        const tile = B.MeshBuilder.CreateBox('shire-tile', { width: 0.97, height: 0.06, depth: 0.97 }, this.scene);
        tile.position.y = 0.03; tile.material = this.mats.plastic('#b9a77a', { gloss: 0.2 }); tile.parent = root;
        const face = B.MeshBuilder.CreatePlane('shire-face', { width: 0.97, height: 0.97 }, this.scene);
        face.rotation.x = Math.PI / 2; face.position.y = 0.062;
        face.material = this.shireFace(type); face.isPickable = false;
        const spin = new B.TransformNode('shire-spin', this.scene);
        spin.rotation.y = turn * Math.PI / 2; spin.parent = root;
        face.parent = spin;
        if (seg >= 0) {
            const farmer = seg >= SHIRE_TILES[type][1].length;
            const [x, z] = farmer ? shireFieldAnchor(type, seg - SHIRE_TILES[type][1].length) : shireAnchor(type, seg);
            const body = this.mats.plastic(this.ownerHex(owner), { gloss: 0.55 });
            const fig = B.MeshBuilder.CreateCylinder('warden', { height: 0.2, diameterTop: 0.1, diameterBottom: 0.2, tessellation: 14 }, this.scene);
            fig.position.set(x, 0.162, z); fig.material = body; fig.parent = spin;
            if (farmer) { fig.rotation.z = Math.PI / 2; fig.position.set(x + 0.04, 0.13, z); } // farmers lie down: they stay to the end
            const head = B.MeshBuilder.CreateSphere('warden-head', { diameter: 0.13, segments: 10 }, this.scene);
            head.position.set(farmer ? x - 0.1 : x, farmer ? 0.13 : 0.3, z); head.material = body; head.parent = spin;
        }
        return root;
    }

    /** The painted face of a tile type: fields, towns with walls and roofs, roads, an abbey. */
    shireFace(type) {
        const [edges, segs] = SHIRE_TILES[type];
        return this.mats.canvas(`shire-face-${type}`, 256, 256, (ctx, w, h) => {
            ctx.fillStyle = '#7fa556'; ctx.fillRect(0, 0, w, h);
            for (let k = 0; k < 900; k++) { ctx.fillStyle = k % 3 ? 'rgba(40, 80, 20, 0.12)' : 'rgba(220, 240, 150, 0.12)'; ctx.fillRect((k * 7919) % w, (k * 104729) % h, 3, 3); }
            const mid = [[w / 2, 0], [w, h / 2], [w / 2, h], [0, h / 2]];
            const corner = [[0, 0], [w, 0], [w, h], [0, h]]; // NW, NE, SE, SW: edge e runs from corner e to corner e + 1
            const inward = [[0, 1], [-1, 0], [0, -1], [1, 0]];
            // Towns first, then roads over the fields, then the abbey.
            for (const [kind, mask] of segs) {
                if (kind !== 'T') continue;
                const inc = [0, 1, 2, 3].filter(e => (mask >> e & 1) === 1);
                ctx.beginPath();
                if (inc.length === 4) ctx.rect(0, 0, w, h);
                else {
                    // Walk the edges from just after an excluded run, drawing included edges straight and each run of excluded edges as one inward curve.
                    let start = inc.find(e => (mask >> ((e + 3) % 4) & 1) === 0);
                    ctx.moveTo(...corner[start]);
                    let e = start, guard = 0;
                    while (guard++ < 8) {
                        if ((mask >> e & 1) === 1) { ctx.lineTo(...corner[(e + 1) % 4]); e = (e + 1) % 4; if (e === start) break; continue; }
                        let run = 0, f = e;
                        while ((mask >> f & 1) === 0) { run++; f = (f + 1) % 4; }
                        let ctl;
                        if (run === 1) ctl = [mid[e][0] + inward[e][0] * 0.3 * w, mid[e][1] + inward[e][1] * 0.3 * h];
                        else if (run === 2) { const k = corner[(e + 1) % 4]; ctl = [w / 2 + (k[0] - w / 2) * 0.25, h / 2 + (k[1] - h / 2) * 0.25]; }
                        else { const only = inc[0]; ctl = [mid[only][0] + inward[only][0] * 0.62 * h, mid[only][1] + inward[only][1] * 0.62 * h]; }
                        ctx.quadraticCurveTo(ctl[0], ctl[1], ...corner[f]);
                        e = f;
                        if (e === start) break;
                    }
                    ctx.closePath();
                }
                ctx.fillStyle = '#c98a4f'; ctx.fill();
                ctx.strokeStyle = '#6b4a2e'; ctx.lineWidth = 9; ctx.stroke();
                // Roofs: little red blocks scattered in the town.
                const cxs = inc.reduce((s, e) => s + mid[e][0] + inward[e][0] * 0.22 * w, 0) / inc.length;
                const cys = inc.reduce((s, e) => s + mid[e][1] + inward[e][1] * 0.22 * h, 0) / inc.length;
                for (const [dx, dy] of [[-22, -8], [10, -16], [-4, 12], [20, 10]]) {
                    ctx.fillStyle = '#9e3b2a'; ctx.fillRect(cxs + dx - 9, cys + dy - 7, 18, 14);
                    ctx.fillStyle = '#e8d6b0'; ctx.fillRect(cxs + dx - 9, cys + dy + 2, 18, 5);
                }
            }
            for (const [kind, mask] of segs) {
                if (kind !== 'R') continue;
                const inc = [0, 1, 2, 3].filter(e => (mask >> e & 1) === 1);
                ctx.beginPath();
                if (inc.length === 2) { ctx.moveTo(...mid[inc[0]]); ctx.quadraticCurveTo(w / 2, h / 2, ...mid[inc[1]]); }
                else { ctx.moveTo(...mid[inc[0]]); ctx.lineTo(w / 2 + (mid[inc[0]][0] - w / 2) * 0.12, h / 2 + (mid[inc[0]][1] - h / 2) * 0.12); }
                ctx.strokeStyle = '#6e5a3a'; ctx.lineWidth = 30; ctx.lineCap = 'round'; ctx.stroke();
                ctx.strokeStyle = '#e6d6a8'; ctx.lineWidth = 22; ctx.stroke();
            }
            if (segs.some(([k, m]) => k === 'R' && [0, 1, 2, 3].filter(e => (m >> e & 1) === 1).length === 1) && !segs.some(([k]) => k === 'A')) {
                // A junction where roads end: a village well.
                ctx.fillStyle = '#7a7268'; ctx.beginPath(); ctx.arc(w / 2, h / 2, 24, 0, Math.PI * 2); ctx.fill();
                ctx.fillStyle = '#3c5a7a'; ctx.beginPath(); ctx.arc(w / 2, h / 2, 13, 0, Math.PI * 2); ctx.fill();
            }
            if (segs.some(([k]) => k === 'A')) {
                ctx.fillStyle = '#e9e0cc'; ctx.fillRect(w / 2 - 40, h / 2 - 26, 80, 58);
                ctx.fillStyle = '#8a2f24'; ctx.beginPath(); ctx.moveTo(w / 2 - 48, h / 2 - 24); ctx.lineTo(w / 2, h / 2 - 62); ctx.lineTo(w / 2 + 48, h / 2 - 24); ctx.closePath(); ctx.fill();
                ctx.fillStyle = '#5a3a22'; ctx.fillRect(w / 2 - 9, h / 2 + 6, 18, 26);
                ctx.fillStyle = '#f5ecd2'; ctx.fillRect(w / 2 - 3, h / 2 - 92, 6, 28); ctx.fillRect(w / 2 - 11, h / 2 - 84, 22, 6);
            }
            ctx.strokeStyle = 'rgba(60, 40, 20, 0.45)'; ctx.lineWidth = 4; ctx.strokeRect(2, 2, w - 4, h - 4);
        }, { gloss: 0.15 });
    }

    // Letter Maze ----------------------------------------------------------------

    /** Letter Maze: a letter die (lifted on gold, with its place, while in the word), a letter of the last word, a score, or what the last word scored. */
    mazePiece(piece, owner, variant) {
        const [kind, a, b] = variant.split('|');
        const n = parseInt(a, 10) || 0;
        if (kind === 'p') return piece === 'King' ? this.goofScore(owner, `${n}`, 'points') : null;
        if (kind === 'd') return n > 0 && (piece === 'Pawn' || piece === 'Hit') ? this.mazeDie(n, piece === 'Hit' ? parseInt(b, 10) || 0 : 0) : null;
        if (kind === 'w') return piece === 'Mark' && n > 0 ? this.mazeTile(n, owner) : null;
        if (kind === 'l') return piece === 'Mark' || piece === 'Hit' ? this.mazeNote(piece === 'Mark' ? n - 1 : -1, owner) : null;
        return null;
    }

    mazeFace(letter) { return letter === 17 ? 'Qu' : String.fromCharCode(64 + letter); }

    mazeDie(letter, place) {
        const B = this.B;
        const face = this.mazeFace(letter), held = place > 0;
        const root = this.root(`maze-die-${letter}-${place}`);
        const key = `maze-face-${letter}-${held ? 1 : 0}`;
        const mat = this.mats.canvas(key, 256, 256, (ctx, w, h) => {
            ctx.fillStyle = held ? '#ffe9a8' : '#f6f1e2'; ctx.fillRect(0, 0, w, h);
            ctx.fillStyle = '#1d1a16'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
            ctx.font = `800 ${face.length > 1 ? 122 : 168}px Georgia, serif`;
            ctx.fillText(face, w / 2, h / 2 + 10);
            if (face === 'M' || face === 'W' || face === 'N' || face === 'Z') { ctx.fillRect(w / 2 - 34, h - 44, 68, 10); } // so M and W can't be read upside down
        }, { gloss: 0.5 });
        const s = 0.88;
        const cube = B.MeshBuilder.CreateBox('maze-die', { size: s }, this.scene);
        cube.position.y = s / 2 + (held ? 0.18 : 0);
        cube.material = this.mats.plastic(held ? '#ffe9a8' : '#f6f1e2', { gloss: 0.6 });
        cube.parent = root;
        const top = B.MeshBuilder.CreatePlane('maze-letter', { width: s * 0.98, height: s * 0.98 }, this.scene);
        top.rotation.x = Math.PI / 2; top.position.y = s / 2 + 0.002;
        top.material = mat; top.isPickable = false; top.parent = cube;
        if (held) {
            const glow = B.MeshBuilder.CreateTorus('maze-held', { diameter: 1.12, thickness: 0.045, tessellation: 32 }, this.scene);
            glow.position.y = 0.04;
            glow.material = this.mats.plastic('#f2c14e', { gloss: 0.6, emissive: 0.5 }); glow.parent = root;
            const tagKey = `maze-place-${place}`;
            const tagMat = this.mats.canvas(tagKey, 96, 96, (ctx, w, h) => {
                ctx.clearRect(0, 0, w, h);
                ctx.fillStyle = '#b8860b'; ctx.beginPath(); ctx.arc(w / 2, h / 2, w / 2 - 3, 0, Math.PI * 2); ctx.fill();
                ctx.fillStyle = '#fff'; ctx.font = '800 54px Georgia, serif'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
                ctx.fillText(`${place}`, w / 2, h / 2 + 3);
            }, { alpha: true, emissive: 0.4 });
            const tag = B.MeshBuilder.CreatePlane('maze-place', { width: 0.3, height: 0.3 }, this.scene);
            tag.rotation.x = Math.PI / 2; tag.position.set(0.36, s + 0.18 + 0.004, -0.36);
            tag.material = tagMat; tag.isPickable = false; tag.parent = root;
        }
        return root;
    }

    /** A small letter tile of the last word, edged in the colour of the player who played it. */
    mazeTile(letter, owner) {
        const B = this.B;
        const face = this.mazeFace(letter), ink = this.ownerHex(owner);
        const key = `maze-tile-${letter}-${ink}`;
        const root = this.root(key);
        const mat = this.mats.canvas(key, 128, 128, (ctx, w, h) => {
            ctx.fillStyle = '#f6f1e2'; ctx.fillRect(0, 0, w, h);
            ctx.strokeStyle = ink; ctx.lineWidth = 12; ctx.strokeRect(6, 6, w - 12, h - 12);
            ctx.fillStyle = '#1d1a16'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
            ctx.font = `800 ${face.length > 1 ? 58 : 80}px Georgia, serif`; ctx.fillText(face, w / 2, h / 2 + 5);
        }, { gloss: 0.3 });
        const tile = B.MeshBuilder.CreateBox('maze-tile', { width: 0.58, height: 0.08, depth: 0.58 }, this.scene);
        tile.position.y = 0.04; tile.material = this.mats.plastic('#f6f1e2', { gloss: 0.3 }); tile.parent = root;
        const top = B.MeshBuilder.CreatePlane('maze-tile-face', { width: 0.57, height: 0.57 }, this.scene);
        top.rotation.x = Math.PI / 2; top.position.y = 0.082;
        top.material = mat; top.isPickable = false; top.parent = root;
        return root;
    }

    /** What the last word scored ("+3 points"), or that it wasn't in the word list, chalked in the player's colour. */
    mazeNote(points, owner) {
        const B = this.B;
        const ink = this.ownerHex(owner), text = points < 0 ? 'not a word' : `+${points} ${points === 1 ? 'point' : 'points'}`;
        const key = `maze-note-${points}-${ink}`;
        const root = this.root(key);
        const mat = this.mats.canvas(key, 512, 96, (ctx, w, h) => {
            ctx.clearRect(0, 0, w, h);
            ctx.fillStyle = 'rgba(15, 18, 35, 0.8)'; ctx.beginPath(); ctx.roundRect(4, 4, w - 8, h - 8, 20); ctx.fill();
            ctx.strokeStyle = ink; ctx.lineWidth = 5; ctx.stroke();
            ctx.fillStyle = points < 0 ? '#ffb3a8' : '#f4f1e6'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
            ctx.font = '700 54px Georgia, serif'; ctx.fillText(text, w / 2, h / 2 + 3);
        }, { alpha: true, gloss: 0.05, emissive: 0.35 });
        const plane = B.MeshBuilder.CreatePlane('maze-note', { width: 3.0, height: 0.56 }, this.scene);
        plane.rotation.x = Math.PI / 2; plane.position.y = 0.006;
        plane.material = mat; plane.isPickable = false; plane.parent = root;
        return root;
    }

    // Minesweeper ----------------------------------------------------------------

    /** A raised covered tile (with a flag, or a crossed flag), a printed number, or a mine. */
    minePiece(piece, variant) {
        const B = this.B;
        const n = parseInt(variant, 10) || 0;
        const root = this.root(`mine-${piece}-${n}`);
        const tile = () => {
            const t = B.MeshBuilder.CreateBox('mine-tile', { width: 0.94, height: 0.22, depth: 0.94 }, this.scene);
            t.position.y = 0.11; t.material = this.mats.plastic('#7d8595', { gloss: 0.5 }); t.parent = root;
            const top = B.MeshBuilder.CreateBox('mine-tile-top', { width: 0.78, height: 0.02, depth: 0.78 }, this.scene);
            top.position.y = 0.225; top.material = this.mats.plastic('#98a0ae', { gloss: 0.55 }); top.parent = root;
        };
        const flag = crossed => {
            const pole = B.MeshBuilder.CreateCylinder('mine-pole', { diameter: 0.04, height: 0.5 }, this.scene);
            pole.position.set(0.05, 0.48, 0); pole.material = this.mats.plastic('#333', { gloss: 0.4 }); pole.parent = root;
            const cloth = B.MeshBuilder.CreateBox('mine-flag', { width: 0.26, height: 0.18, depth: 0.02 }, this.scene);
            cloth.position.set(-0.08, 0.63, 0); cloth.material = this.mats.plastic('#d32f2f', { gloss: 0.3, emissive: 0.15 }); cloth.parent = root;
            if (!crossed) return;
            for (const a of [Math.PI / 4, -Math.PI / 4]) {
                const bar = B.MeshBuilder.CreateBox('mine-wrong', { width: 0.8, height: 0.03, depth: 0.08 }, this.scene);
                bar.rotation.y = a; bar.position.y = 0.25; bar.material = this.mats.plastic('#111', { gloss: 0.2 }); bar.parent = root;
            }
        };
        if (piece === 'Cover') { tile(); return root; }
        if (piece === 'Mark') { tile(); flag(false); return root; }
        if (piece === 'Miss') { tile(); flag(true); return root; }
        if (piece === 'Hit') {
            if (n === 1) {
                const red = B.MeshBuilder.CreateGround('mine-boom', { width: 0.96, height: 0.96 }, this.scene);
                red.position.y = 0.004; red.material = this.mats.plastic('#d6453d', { gloss: 0.2, emissive: 0.3 }); red.parent = root;
            }
            const ball = B.MeshBuilder.CreateSphere('mine', { diameter: 0.42, segments: 16 }, this.scene);
            ball.position.y = 0.24; ball.material = this.mats.plastic('#1b1b1f', { gloss: 0.8 }); ball.parent = root;
            for (const [x, y, z] of [[1, 0, 0], [-1, 0, 0], [0, 1, 0], [0, 0, 1], [0, 0, -1], [0.7, 0.7, 0], [-0.7, 0.7, 0], [0, 0.7, 0.7], [0, 0.7, -0.7]]) {
                const spike = B.MeshBuilder.CreateCylinder('mine-spike', { diameterTop: 0, diameterBottom: 0.08, height: 0.14, tessellation: 8 }, this.scene);
                spike.position.set(x * 0.24, 0.24 + y * 0.24, z * 0.24);
                spike.lookAt(new B.Vector3(x * 2, 0.24 + y * 2, z * 2)); spike.rotation.x += Math.PI / 2;
                spike.material = ball.material; spike.parent = root;
            }
            return root;
        }
        if (piece === 'Pawn') {
            if (n === 0) return null; // a clear square: just the floor
            const colours = ['', '#1f4fd1', '#2a7a2a', '#c62828', '#1a237e', '#7b1f1f', '#00838f', '#222222', '#777777'];
            const key = `mine-num-${n}`;
            const mat = this.mats.canvas(key, 128, 128, (ctx, w, h) => {
                ctx.clearRect(0, 0, w, h);
                ctx.fillStyle = colours[n] ?? '#222'; ctx.font = '900 104px "Segoe UI", system-ui, sans-serif'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
                ctx.fillText(`${n}`, w / 2, h / 2 + 6);
            }, { alpha: true, gloss: 0.05, emissive: 0.2 });
            const plane = B.MeshBuilder.CreatePlane('mine-num', { width: 0.82, height: 0.82 }, this.scene);
            plane.rotation.x = Math.PI / 2; plane.position.y = 0.006;
            plane.material = mat; plane.isPickable = false; plane.parent = root;
            return root;
        }
        return null;
    }

    // Nonograms ------------------------------------------------------------------

    /** A filled square (an inked block), a cross, or a printed clue (faded once its line matches). */
    nonoPiece(piece, variant) {
        const B = this.B;
        const n = parseInt(variant, 10) || 0;
        const root = this.root(`nono-${piece}-${n}`);
        if (piece === 'Pawn') {
            const block = B.MeshBuilder.CreateBox('nono-fill', { width: 0.9, height: 0.06, depth: 0.9 }, this.scene);
            block.position.y = 0.03; block.material = this.mats.plastic('#23262f', { gloss: 0.3 }); block.parent = root;
            return root;
        }
        if (piece === 'Miss') {
            for (const a of [Math.PI / 4, -Math.PI / 4]) {
                const bar = B.MeshBuilder.CreateBox('nono-cross', { width: 0.6, height: 0.01, depth: 0.07 }, this.scene);
                bar.rotation.y = a; bar.position.y = 0.006; bar.material = this.mats.plastic('#9a8f74', { gloss: 0.1 }); bar.parent = root;
            }
            return root;
        }
        if (piece === 'Mark') {
            const value = n % 100, done = n >= 100;
            const key = `nono-clue-${value}-${done ? 1 : 0}`;
            const mat = this.mats.canvas(key, 128, 128, (ctx, w, h) => {
                ctx.clearRect(0, 0, w, h);
                ctx.fillStyle = done ? 'rgba(60, 60, 60, 0.35)' : '#1d2a4a'; ctx.font = '800 84px Georgia, serif'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
                ctx.fillText(`${value}`, w / 2, h / 2 + 4);
            }, { alpha: true, gloss: 0.05, emissive: 0.15 });
            const plane = B.MeshBuilder.CreatePlane('nono-clue', { width: 0.8, height: 0.8 }, this.scene);
            plane.rotation.x = Math.PI / 2; plane.position.y = 0.004;
            plane.material = mat; plane.isPickable = false; plane.parent = root;
            return root;
        }
        return null;
    }

    // Liar's Dice ---------------------------------------------------------------

    liarsPiece(piece, owner, variant) {
        if (piece === 'Hit' || piece === 'Revealed') {
            const node = this.yachtDie(`${variant}|0`);
            if (node) node.scaling.setAll(0.55);
            return node;
        }
        if (piece === 'King') return this.liarCup(owner, variant);
        if (variant.startsWith('pad|')) return this.liarPad(variant);
        if (variant.startsWith('bid|') || variant.startsWith('call|')) return this.liarChalk(owner, variant);
        return null;
    }

    /** A leather cup: mouth down over the dice while they're hidden, lifted aside and on its side once they show. */
    liarCup(owner, variant) {
        const B = this.B;
        const [leftText, shownText] = variant.split('|');
        const left = parseInt(leftText, 10) || 0, shown = shownText === '1';
        const root = this.root(`liar-cup-${owner}-${left}-${shown ? 1 : 0}`);
        const leather = this.mats.plastic('#4a2a18', { gloss: 0.25 });
        const band = this.mats.plastic(this.ownerHex(owner), { gloss: 0.6, emissive: 0.1 });
        const body = new B.TransformNode('liar-cup-body', this.scene);
        body.parent = root;
        const cup = B.MeshBuilder.CreateCylinder('liar-cup', { diameterTop: 1.05, diameterBottom: 1.35, height: 1.05, tessellation: 40 }, this.scene);
        cup.position.y = 0.525; cup.material = leather; cup.parent = body;
        for (const [y, d] of [[0.12, 1.33], [0.95, 1.08]]) {
            const ring = B.MeshBuilder.CreateTorus('liar-cup-band', { diameter: d, thickness: 0.07, tessellation: 40 }, this.scene);
            ring.position.y = y; ring.material = band; ring.parent = body;
        }
        if (shown) body.position.x = 1.45; // lifted off the dice and set down beside them
        // Pips for the dice left, in front of the cup.
        for (let k = 0; k < left; k++) {
            const chip = B.MeshBuilder.CreateCylinder('liar-left', { diameter: 0.16, height: 0.04, tessellation: 16 }, this.scene);
            chip.position.set((k - (left - 1) / 2) * 0.22 + (shown ? 1.45 : 0), 0.02, -0.95);
            chip.material = band; chip.parent = root;
        }
        return root;
    }

    /** "3 × ⚃" chalked on the felt: the bid standing (big), a player's last bid, or how many there were. */
    liarChalk(owner, variant) {
        const B = this.B;
        const [kind, codeText, size] = variant.split('|');
        const code = parseInt(codeText, 10) || 0;
        if (code === 0 && kind === 'bid') return null;
        const big = size === 'big';
        const ink = kind === 'call' ? '#f2c14e' : '#fff8e6', dot = big || kind === 'call' ? null : this.ownerHex(owner);
        const key = `liar-chalk-${kind}-${code}-${big ? 1 : 0}-${dot}`;
        const root = this.root(key);
        const mat = this.mats.canvas(key, 512, 200, (ctx, w, h) => {
            ctx.clearRect(0, 0, w, h);
            ctx.fillStyle = ink; ctx.strokeStyle = ink; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
            if (kind === 'call') {
                ctx.font = 'italic 700 96px Georgia, serif';
                ctx.fillText(`there were ${code}`, w / 2, h / 2 + 4);
                return;
            }
            const q = Math.floor(code / 10), f = code % 10;
            ctx.font = '700 130px Georgia, serif';
            if (dot) { ctx.fillStyle = dot; ctx.beginPath(); ctx.arc(w * 0.1, h / 2, 34, 0, Math.PI * 2); ctx.fill(); ctx.fillStyle = ink; } // whose bid
            ctx.fillText(`${q} ×`, w * 0.38, h / 2 + 8);
            drawPips(ctx, w * 0.72, h / 2, 140, f);
        }, { alpha: true, gloss: 0.05, emissive: 0.35 });
        const plane = B.MeshBuilder.CreatePlane('liar-chalk', { width: big ? 2.6 : kind === 'call' ? 2.2 : 1.9, height: big ? 1.0 : kind === 'call' ? 0.86 : 0.74 }, this.scene);
        plane.rotation.x = Math.PI / 2; plane.position.y = 0.006;
        plane.material = mat; plane.isPickable = false; plane.parent = root;
        return root;
    }

    /** A bid on the pad: how many, and a drawn die face. */
    liarPad(variant) {
        const B = this.B;
        const [, qText, fText] = variant.split('|');
        const q = parseInt(qText, 10) || 0, f = parseInt(fText, 10) || 1;
        if (q === 0) return null;
        const key = `liar-pad-${q}-${f}`;
        const root = this.root(key);
        const mat = this.mats.canvas(key, 256, 180, (ctx, w, h) => {
            ctx.clearRect(0, 0, w, h);
            ctx.fillStyle = 'rgba(245, 245, 235, 0.95)'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
            ctx.font = '700 92px Georgia, serif';
            ctx.fillText(`${q}`, w * 0.3, h / 2 + 6);
            drawPips(ctx, w * 0.7, h / 2, 100, f);
        }, { alpha: true, gloss: 0.05, emissive: 0.45 });
        const plane = B.MeshBuilder.CreatePlane('liar-pad-bid', { width: 1.15, height: 0.8 }, this.scene);
        plane.rotation.x = Math.PI / 2; plane.position.y = 0.004;
        plane.material = mat; plane.isPickable = false; plane.parent = root;
        return root;
    }

    // Carrom --------------------------------------------------------------------

    /** A carrom coin (owner 1 white, 2 black, 0 the red queen): a flat turned disc with grooves. */
    /**
     * Timberstack: one wooden block. Variant: along x (1) or z (0) | how the picked block feels (0 not
     * picked, 1 loose, 2 snug, 3 tight, 4 wedged) | shade 0–5 | 1 when picked, so it pokes out of the
     * tower towards the player.
     */
    timberBlock(variant) {
        const B = this.B;
        const [alongX, known, shade, picked] = variant.split('|').map(v => parseInt(v, 10) || 0);
        const root = this.root(`ts-block-${variant}`);
        const len = TOWER.len, w = TOWER.w * 0.985, h = TOWER.h * 0.97;
        const tones = [['#e8c99a', '#c9a06a'], ['#e2c08e', '#c39862'], ['#ecd0a4', '#cfa874'], ['#dcb684', '#ba8c58'], ['#e6c494', '#c59c66'], ['#efd5ac', '#d1ad7c']];
        const [base, grain] = tones[shade % tones.length];
        const block = B.MeshBuilder.CreateBox('ts-block', { width: alongX ? len : w, height: h, depth: alongX ? w : len }, this.scene);
        block.position.y = TOWER.h / 2;
        block.material = this.mats.wood(`ts-block-${shade}`, base, grain, 31 + shade * 17, 0.2);
        block.parent = root;
        if (known) {
            // A chalk dot on each end: green loose, amber snug, orange tight, red wedged.
            const colour = ['#3a9d4a', '#e0c020', '#e07820', '#c8322b'][known - 1];
            const mat = this.mats.plastic(colour, { gloss: 0.1 });
            for (const s of [-1, 1]) {
                const dot = B.MeshBuilder.CreateCylinder('ts-mark', { diameter: 0.18, height: 0.01, tessellation: 20 }, this.scene);
                if (alongX) { dot.rotation.z = Math.PI / 2; dot.position.set(s * (len / 2 + 0.004), TOWER.h / 2, 0); }
                else { dot.rotation.x = Math.PI / 2; dot.position.set(0, TOWER.h / 2, s * (len / 2 + 0.004)); }
                dot.material = mat; dot.parent = root;
            }
        }
        if (picked) {
            // Pulled part way out, towards the player.
            for (const m of root.getChildMeshes()) {
                if (alongX) m.position.x += 0.45; else m.position.z -= 0.45;
            }
        }
        return root;
    }

    carromCoin(owner) {
        const B = this.B;
        const root = this.root(`carrom-coin-${owner}`);
        const colour = owner === 1 ? '#f1e6cf' : owner === 2 ? '#2a2320' : '#c0262d';
        const mat = this.mats.plastic(colour, { gloss: 0.55 });
        const disc = B.MeshBuilder.CreateCylinder('carrom-coin', { diameter: 0.302, height: 0.075, tessellation: 40 }, this.scene);
        disc.position.y = 0.0375; disc.material = mat; disc.parent = root;
        const groove = this.mats.plastic(owner === 1 ? '#c9b48e' : owner === 2 ? '#4a3e38' : '#8a1a1e', { gloss: 0.4 });
        for (const d of [0.22, 0.12]) {
            const ring = B.MeshBuilder.CreateTorus('carrom-groove', { diameter: d, thickness: 0.012, tessellation: 32 }, this.scene);
            ring.position.y = 0.076; ring.scaling.y = 0.3; ring.material = groove; ring.parent = root;
        }
        return root;
    }

    /** The striker: bigger and heavier, ivory with a ring in the colour of the player shooting. */
    carromStriker(owner) {
        const B = this.B;
        const root = this.root(`carrom-striker-${owner}`);
        const disc = B.MeshBuilder.CreateCylinder('carrom-striker', { diameter: 0.413, height: 0.085, tessellation: 48 }, this.scene);
        disc.position.y = 0.0425; disc.material = this.mats.plastic('#f7f1e4', { gloss: 0.85 }); disc.parent = root;
        const ring = B.MeshBuilder.CreateTorus('carrom-striker-ring', { diameter: 0.3, thickness: 0.03, tessellation: 40 }, this.scene);
        ring.position.y = 0.086; ring.scaling.y = 0.3; ring.material = this.mats.plastic(this.ownerHex(owner), { gloss: 0.6, emissive: 0.2 }); ring.parent = root;
        return root;
    }

    /** A Farkle die (variant: face|0 free, 1 picked, 2 set aside). */
    farkleDie(variant) { return this.yachtDie(variant, true); }

    /** The dice cup of the player to roll (variant: rolls used), with three counters for the rolls of a turn. */
    yachtCup(owner, variant, counters = true) {
        const B = this.B;
        const used = Math.max(0, Math.min(3, parseInt(variant, 10) || 0));
        const root = this.root(`yacht-cup-${owner}-${used}`);
        const leather = this.mats.plastic('#4a2a18', { gloss: 0.25 });
        const band = this.mats.plastic(this.ownerHex(owner), { gloss: 0.6 });
        const cup = B.MeshBuilder.CreateCylinder('yacht-cup', { diameterTop: 1.15, diameterBottom: 0.95, height: 1.25, tessellation: 40 }, this.scene);
        cup.position.y = 0.625; cup.material = leather; cup.parent = root;
        const inside = B.MeshBuilder.CreateDisc('yacht-cup-in', { radius: 0.52, tessellation: 40 }, this.scene);
        inside.rotation.x = Math.PI / 2; inside.position.y = 1.251;
        inside.material = this.mats.plastic('#120a06', { gloss: 0.05 }); inside.parent = root;
        for (const y of [0.15, 1.1]) {
            const ring = B.MeshBuilder.CreateTorus('yacht-cup-band', { diameter: y > 1 ? 1.13 : 0.97, thickness: 0.07, tessellation: 40 }, this.scene);
            ring.position.y = y; ring.material = band; ring.parent = root;
        }
        // Three roll counters in front of the cup: the ones used are turned down.
        for (let k = 0; k < (counters ? 3 : 0); k++) {
            const chip = B.MeshBuilder.CreateCylinder('yacht-roll', { diameter: 0.32, height: 0.07, tessellation: 24 }, this.scene);
            chip.position.set((k - 1) * 0.42, 0.035, -1.0);
            chip.material = k < used ? this.mats.plastic('#5a5048', { gloss: 0.2 }) : band;
            chip.parent = root;
        }
        return root;
    }

    /** A number written in a box of the score card (variant: the score): ink in the player's colour, pencil while only a choice, bold for totals. */
    yachtScore(owner, piece, variant) {
        const B = this.B;
        const n = parseInt(variant, 10) || 0;
        if (piece === 'Queen' && n === 0 && variant.endsWith('|b')) return null; // an empty bonus line stays blank
        const ink = piece === 'Miss' ? '#7a7468' : this.ownerHex(owner);
        const key = `yacht-ink-${piece}-${ink}-${n}`;
        const root = this.root(key);
        const mat = this.mats.canvas(key, 256, 128, (ctx, w, h) => {
            ctx.clearRect(0, 0, w, h);
            ctx.fillStyle = ink; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
            ctx.font = piece === 'Miss' ? 'italic 500 70px Georgia, serif' : piece === 'Queen' ? '900 84px Georgia, serif' : '700 80px "Segoe Print", "Comic Sans MS", Georgia, serif';
            ctx.fillText(`${n}`, w / 2, h / 2 + 4);
        }, { alpha: true, gloss: 0.05, emissive: 0.25 });
        const plane = B.MeshBuilder.CreatePlane('yacht-ink', { width: 1.2, height: 0.6 }, this.scene);
        plane.rotation.x = Math.PI / 2; plane.position.y = 0.004;
        plane.material = mat; plane.isPickable = false; plane.parent = root;
        if (piece === 'Miss') plane.visibility = 0.75;
        return root;
    }

    // Chinese Checkers ----------------------------------------------------------

    /** A glossy glass marble resting in its hole. */
    marble(owner) {
        const B = this.B;
        const root = this.root(`marble-${owner}`);
        const ball = B.MeshBuilder.CreateSphere('marble', { diameter: 0.5, segments: 24 }, this.scene);
        ball.position.y = 0.22;
        ball.material = this.mats.plastic(this.ownerHex(owner), { gloss: 1, emissive: 0.12 });
        ball.parent = root;
        return root;
    }

    // Snakes and Ladders ------------------------------------------------------

    /**
     * Every token on a square (variant: bitmask of players, plus '|start' on the start mat). One
     * token stands in the middle; several share the square in a small ring, or a grid on the mat.
     */
    raceTokens(variant) {
        const [maskText, where] = variant.split('|');
        const mask = parseInt(maskText, 10) || 0;
        const players = [1, 2, 3, 4, 5, 6].filter(p => mask & (1 << (p - 1)));
        if (!players.length) return null;
        const root = this.root(`sl-${variant}`);
        players.forEach((p, k) => {
            const token = this.racePawn(p);
            token.parent = root;
            if (where === 'start') token.position.set((k % 3 - 1) * 0.55, 0, (Math.floor(k / 3) - 0.5) * 0.6);
            else if (players.length > 1) {
                const a = (k / players.length) * Math.PI * 2 + Math.PI / 4;
                const r = players.length > 3 ? 0.26 : 0.2;
                token.position.set(Math.cos(a) * r, 0, Math.sin(a) * r);
                token.scaling.setAll(players.length > 3 ? 0.72 : 0.85);
            }
        });
        return root;
    }

    /** Every token on a Ludo square: the count holds one base-5 digit per player. */
    ludoTokens(variant) {
        const owners = [];
        for (let p = 1, code = parseInt(variant, 10) || 0; p <= 4; p++, code = Math.floor(code / 5))
            for (let n = code % 5; n > 0; n--) owners.push(p);
        if (!owners.length) return null;
        const root = this.root(`ludo-${variant}`);
        owners.forEach((p, k) => {
            const token = this.racePawn(p);
            token.parent = root;
            if (owners.length > 1) {
                const a = (k / owners.length) * Math.PI * 2 + Math.PI / 4;
                const r = owners.length > 3 ? 0.27 : 0.2;
                token.position.set(Math.cos(a) * r, 0, Math.sin(a) * r);
                token.scaling.setAll(owners.length > 3 ? 0.66 : 0.82);
            }
        });
        return root;
    }

    // The Landlord's Game -------------------------------------------------------

    /**
     * A track space (variant: bitmask of the players on it). A held lot or franchise carries a little
     * house in its holder's colour at the back of the space; the players' tokens stand in front.
     */
    landlordSpace(owner, variant) {
        const B = this.B;
        const mask = parseInt(variant, 10) || 0;
        if (!owner && !mask) return null;
        const root = this.root(`landlord-space-${owner}-${mask}`);
        if (owner) {
            const house = this.root('deed');
            const paint = this.mats.plastic(this.ownerHex(owner), { gloss: 0.55 });
            const body = B.MeshBuilder.CreateBox('deed-body', { width: 0.26, height: 0.16, depth: 0.2 }, this.scene);
            body.position.y = 0.08; body.material = paint; body.parent = house;
            const roof = B.MeshBuilder.CreateCylinder('deed-roof', { diameter: 0.25, height: 0.3, tessellation: 3 }, this.scene);
            roof.rotation.z = Math.PI / 2; roof.rotation.y = Math.PI / 2;
            roof.scaling.set(1, 1, 0.9);
            roof.position.y = 0.2; roof.material = this.mats.plastic(mixHex(this.ownerHex(owner), '#000000', 0.35), { gloss: 0.4 });
            roof.parent = house;
            house.position.set(0, 0, 0.3);
            house.parent = root;
        }
        const tokens = this.raceTokens(String(mask));
        if (tokens) {
            tokens.parent = root;
            if (owner) { tokens.position.z = -0.1; tokens.scaling.setAll(0.85); }
        }
        return root;
    }

    /**
     * A player's purse (variant: purse|cash|rounds|rounds to play|notes|tickets|in jail): a stack of
     * banknotes in their colour, higher the richer they are, and a card reading the sums.
     */
    landlordPurse(owner, variant) {
        const B = this.B;
        const [, cashText, rounds, toPlay, notes, tickets, jail] = variant.split('|');
        const cash = parseInt(cashText, 10) || 0;
        const hex = this.ownerHex(owner);
        const root = this.root(`landlord-purse-${owner}-${variant}`);
        const bills = Math.min(12, Math.ceil(cash / 100));
        const paper = this.mats.plastic(mixHex(hex, '#f4f0e0', 0.55), { gloss: 0.15 });
        const band = this.mats.plastic(hex, { gloss: 0.4 });
        for (let k = 0; k < bills; k++) {
            const bill = B.MeshBuilder.CreateBox('bill', { width: 0.6, height: 0.025, depth: 0.3 }, this.scene);
            bill.position.set(Math.sin(k * 2.1) * 0.02, 0.013 + k * 0.026, 0.38 + Math.cos(k * 1.7) * 0.02);
            bill.rotation.y = Math.sin(k * 1.3) * 0.12;
            bill.material = paper; bill.parent = root;
        }
        if (bills) {
            const strap = B.MeshBuilder.CreateBox('strap', { width: 0.12, height: bills * 0.026 + 0.004, depth: 0.31 }, this.scene);
            strap.position.set(0, bills * 0.013, 0.38);
            strap.material = band; strap.parent = root;
        }
        const lines = [`$${cash}`, `Round ${Math.min(+rounds + 1, +toPlay)} of ${toPlay}`];
        const extras = [];
        if (+notes) extras.push(`${notes} ${+notes === 1 ? 'note' : 'notes'}`);
        if (+tickets) extras.push(`${tickets} lux.`);
        if (jail === '1') extras.push('in jail');
        if (+rounds >= +toPlay) lines[1] = 'Finished';
        if (extras.length) lines.push(extras.join(' · '));
        const card = this.mats.canvas(`landlord-card-${hex}-${lines.join('/')}`, 256, 160, (ctx, w, h) => {
            ctx.fillStyle = '#fbf6e8'; ctx.fillRect(0, 0, w, h);
            ctx.fillStyle = hex; ctx.fillRect(0, 0, w, 16);
            ctx.strokeStyle = 'rgba(60, 40, 20, 0.6)'; ctx.lineWidth = 4; ctx.strokeRect(2, 2, w - 4, h - 4);
            ctx.fillStyle = '#2b2116'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
            ctx.font = '900 54px Georgia, serif'; ctx.fillText(lines[0], w / 2, 62);
            ctx.font = '600 24px Georgia, serif'; ctx.fillText(lines[1], w / 2, 108);
            if (lines[2]) { ctx.font = '600 21px Georgia, serif'; ctx.fillText(lines[2], w / 2, 138); }
        }, { gloss: 0.1, emissive: 0.15 });
        // The card leans back on a little wedge in front of the notes, tilted up towards the camera.
        const tilt = Math.PI / 2 - 0.45;
        const face = B.MeshBuilder.CreatePlane('purse-card', { width: 0.96, height: 0.6 }, this.scene);
        face.position.set(0, 0.14, -0.12);
        face.rotation.x = tilt;
        face.material = card; face.parent = root;
        const wedge = B.MeshBuilder.CreateBox('purse-wedge', { width: 0.96, height: 0.6, depth: 0.02 }, this.scene);
        wedge.position.set(0, 0.12, -0.105); wedge.rotation.x = tilt;
        wedge.material = this.mats.plastic('#6b4a2e', { gloss: 0.2 }); wedge.parent = root;
        return root;
    }

    /** The public treasury (variant: treasury|dollars taken): a heap of coins that grows as it fills. */
    landlordTreasury(variant) {
        const B = this.B;
        const taken = parseInt(variant.split('|')[1], 10) || 0;
        if (taken <= 0) return null;
        const root = this.root(`landlord-treasury-${Math.min(30, Math.ceil(taken / 25))}`);
        const gold = this.mats.metal('#d8b24a');
        const coins = Math.min(30, Math.ceil(taken / 25));
        for (let k = 0; k < coins; k++) {
            const coin = B.MeshBuilder.CreateCylinder('coin', { diameter: 0.18, height: 0.03, tessellation: 20 }, this.scene);
            const ring = Math.floor(k / 8), a = k * 2.4;
            coin.position.set(Math.cos(a) * 0.08 * (ring + 0.3), 0.015 + ring * 0.03 + (k % 8) * 0.004, Math.sin(a) * 0.08 * (ring + 0.3));
            coin.rotation.x = Math.sin(k) * 0.15;
            coin.material = gold; coin.parent = root;
        }
        return root;
    }
    /** Every piece on a Pachisi square: two base-5 digits per player (going out, coming back). */
    pachisiPieces(variant) {
        const owners = [];
        for (let k = 0, code = parseInt(variant, 10) || 0; k < 8; k++, code = Math.floor(code / 5))
            for (let n = code % 5; n > 0; n--) owners.push(Math.floor(k / 2) + 1);
        if (!owners.length) return null;
        const root = this.root(`pachisi-${variant}`);
        owners.forEach((p, k) => {
            const piece = this.beehive(p);
            piece.parent = root;
            if (owners.length > 1) {
                const a = (k / owners.length) * Math.PI * 2 + Math.PI / 4;
                const r = owners.length > 3 ? 0.27 : 0.2;
                piece.position.set(Math.cos(a) * r, 0, Math.sin(a) * r);
                piece.scaling.setAll(owners.length > 3 ? 0.66 : 0.82);
            }
        });
        return root;
    }

    /** A turned wooden Pachisi piece: a rounded beehive with a bead on top, lacquered in the player colour. */
    beehive(owner) {
        const B = this.B;
        const hex = this.ownerHex(owner);
        const mat = this.mats.plastic(hex, { gloss: 0.7 });
        const root = this.root(`pachisi-piece-${owner}`);
        this.lathe('beehive', [[0, 0], [0.2, 0], [0.21, 0.03], [0.2, 0.1], [0.17, 0.2], [0.13, 0.28], [0.08, 0.34], [0.03, 0.37], [0, 0.375]], mat, root, 28);
        for (const y of [0.1, 0.2]) {
            const ring = B.MeshBuilder.CreateTorus('beehive-ring', { diameter: y === 0.1 ? 0.4 : 0.34, thickness: 0.025, tessellation: 28 }, this.scene);
            ring.position.y = y; ring.material = this.mats.plastic(mixHex(hex, '#000000', 0.35), { gloss: 0.6 }); ring.parent = root;
        }
        const bead = B.MeshBuilder.CreateSphere('beehive-bead', { diameter: 0.08, segments: 10 }, this.scene);
        bead.position.y = 0.39; bead.material = this.mats.plastic('#e8c35a', { gloss: 0.9 }); bead.parent = root;
        return root;
    }

    /**
     * Senet pieces (variant: how many; more than one for the borne-off pile, set out in a row):
     * X plays the tall cones and O the spools, as on the boards found in Egyptian tombs.
     */
    senetPieces(owner, variant) {
        const n = parseInt(variant, 10) || 1;
        const hex = this.ownerHex(owner);
        const mat = this.mats.plastic(hex, { gloss: 0.6 });
        const root = this.root(`senet-${owner}-${n}`);
        const cone = [[0, 0], [0.27, 0], [0.28, 0.03], [0.22, 0.2], [0.13, 0.46], [0.08, 0.56], [0.1, 0.6], [0.06, 0.66], [0, 0.68]];
        const spool = [[0, 0], [0.27, 0], [0.28, 0.04], [0.26, 0.08], [0.15, 0.13], [0.13, 0.25], [0.15, 0.36], [0.26, 0.41], [0.28, 0.45], [0.26, 0.49], [0, 0.49]];
        for (let k = 0; k < n; k++) {
            const piece = this.lathe('senet-piece', owner === 2 ? spool : cone, mat, root, 32);
            if (n > 1) piece.position.set(0, 0, (k - (n - 1) / 2) * 0.52 * (owner === 2 ? 1 : -1));
        }
        return root;
    }

    /**
     * Four Senet throwing sticks as thrown (variant: the sticks as a bit mask + 1). Each is flat and
     * white on one side, rounded and dark on the other; a stick scores with its white side up.
     */
    senetSticks(variant) {
        const mask = (parseInt(variant, 10) || 0) - 1;
        if (mask < 0) return null;
        const B = this.B;
        const root = this.root(`senet-sticks-${mask}`);
        const wood = this.mats.plastic('#5a3a1e', { gloss: 0.4 });
        const white = this.mats.plastic('#f3ecdc', { gloss: 0.5, emissive: 0.15 });
        for (let k = 0; k < 4; k++) {
            const up = (mask >> k) & 1;
            const stick = B.MeshBuilder.CreateBox('senet-stick', { width: 0.2, height: 0.07, depth: 1.5 }, this.scene);
            stick.position.set((k - 1.5) * 0.36, 0.035, (k % 2 ? 0.1 : -0.08));
            stick.rotation.y = (k - 1.5) * 0.08;
            stick.material = up ? white : wood;
            stick.parent = root;
            if (!up) { // the rounded back
                const back = B.MeshBuilder.CreateCylinder('senet-stick-back', { diameter: 0.2, height: 1.5, tessellation: 16 }, this.scene);
                back.rotation.x = Math.PI / 2; back.scaling.z = 0.5; back.position.y = 0.035;
                back.material = wood; back.parent = stick;
            }
        }
        return root;
    }

    /**
     * A pile of Ur counters (variant: how many): flat discs in the player's colour, each inlaid with
     * five dots like the originals. Up to four lie in a stack; more start a second, leaning stack.
     */
    /**
     * A double-six domino in ivory with black pips (variant "code|yaw", code 0 face down), or the
     * boneyard's face-down pile (variant "pile|n"). Doubles lie across the line, as they're played.
     */
    domino(variant) {
        const B = this.B;
        const [head, tail] = variant.split('|');
        const L = 1.25, Wd = 0.62, H = 0.18;
        const ivory = this.mats.plastic('#f4efe2', { gloss: 0.55 });
        const back = this.mats.plastic('#1c1a18', { gloss: 0.6 });
        const brass = this.mats.plastic('#c9a24a', { gloss: 0.8 });
        const ink = this.mats.plastic('#141414', { gloss: 0.3 });
        const root = this.root(`domino-${variant}`);
        const slab = (parent, faceUp) => {
            const body = B.MeshBuilder.CreateBox('domino-body', { width: L, height: H, depth: Wd }, this.scene);
            body.position.y = H / 2;
            body.material = faceUp ? ivory : back;
            body.parent = parent;
            const spinner = B.MeshBuilder.CreateCylinder('domino-spinner', { diameter: 0.09, height: 0.02, tessellation: 14 }, this.scene);
            spinner.position.y = H + 0.005;
            spinner.material = brass; spinner.parent = parent;
            return body;
        };
        if (head === 'pile') {
            const n = parseInt(tail, 10) || 0;
            let seed = 17;
            const rnd = () => (seed = (seed * 16807) % 2147483647) / 2147483647;
            for (let k = 0; k < n; k++) {
                const t = new B.TransformNode('domino-pile', this.scene);
                t.parent = root;
                const layer = Math.floor(k / 7);
                t.position.set((rnd() - 0.5) * 1.6, layer * (H + 0.005), (rnd() - 0.5) * 1.0);
                t.rotation.y = rnd() * Math.PI;
                slab(t, false);
            }
            return root;
        }
        const code = parseInt(head, 10) || 0;
        const spin = new B.TransformNode('domino', this.scene);
        spin.parent = root;
        const left = Math.floor((code - 1) / 7), right = (code - 1) % 7;
        spin.rotation.y = parseFloat(tail) || 0;
        slab(spin, code > 0);
        if (code === 0) return root;
        const line = B.MeshBuilder.CreateBox('domino-line', { width: 0.015, height: 0.01, depth: Wd * 0.8 }, this.scene);
        line.position.y = H + 0.001; line.material = ink; line.parent = spin;
        const PIPS = {
            0: [], 1: [[0, 0]], 2: [[-1, -1], [1, 1]], 3: [[-1, -1], [0, 0], [1, 1]], 4: [[-1, -1], [-1, 1], [1, -1], [1, 1]],
            5: [[-1, -1], [-1, 1], [0, 0], [1, -1], [1, 1]], 6: [[-1, -1], [-1, 0], [-1, 1], [1, -1], [1, 0], [1, 1]],
        };
        const pip = B.MeshBuilder.CreateCylinder('domino-pip', { diameter: 0.095, height: 0.012, tessellation: 12 }, this.scene);
        pip.material = ink;
        pip.setEnabled(false);
        for (const [half, n] of [[-1, left], [1, right]]) {
            for (const [a, b] of PIPS[n]) {
                const p = pip.clone('domino-pip');
                p.setEnabled(true);
                p.position.set(half * L / 4 + a * 0.16, H + 0.003, b * 0.16);
                p.parent = spin;
            }
        }
        pip.dispose();
        return root;
    }

    /**
     * Klondike's cards. Variant: a card's count (card + 1, plus 100 face down); "s|n" for the stock, a
     * pile of n backs; "w|count" for the waste, its top card or (Draw three) a fan of three, as
     * KlondikeRules.FanOf reads them.
     */
    /** A Crazy Eights card: the stock (`s|n`), or a card (`n|yaw`, 100 for a back) turned to face its holder. */
    crazyCard(variant) {
        if (variant.startsWith('s|')) return this.klondikeCards(variant);
        const [n, yaw] = variant.split('|');
        const card = this.klondikeCards(n);
        if (!card) return null;
        const root = this.root(`c8-card-${variant}`);
        card.parent = root;
        card.rotation.y = parseFloat(yaw) || 0;
        return root;
    }

    /** The ivory face and jade back of a mahjong tile, shared by every tile. */
    mahjongMats() {
        return {
            body: this.mats.plastic('#f3ecd8', { gloss: 0.5 }),
            back: this.mats.plastic('#1f7a52', { gloss: 0.65 }),
        };
    }

    /**
     * A mahjong tile (`tile|pose|yaw`, tile −1 for one you can't see): `flat` face up, `down` face down,
     * `stand` on its edge facing its holder, `tilt` standing but leaning back so its holder (the viewer) can
     * read it. The yaw turns it to face its holder.
     */
    mahjongTile(variant) {
        const B = this.B;
        const [t, pose, yaw] = variant.split('|');
        const tile = parseInt(t, 10);
        const W = 0.8, D = 1.08, H = 0.54;
        const { body, back } = this.mahjongMats();
        const root = this.root(`mj-${variant}`);
        const spin = new B.TransformNode('mj-spin', this.scene);
        spin.parent = root;
        spin.rotation.y = parseFloat(yaw) || 0;
        const tileNode = new B.TransformNode('mj-tile', this.scene);
        tileNode.parent = spin;
        // Built lying face up about its centre: an ivory face over a jade back.
        const ivory = B.MeshBuilder.CreateBox('mj-ivory', { width: W, height: H * 0.62, depth: D }, this.scene);
        ivory.position.y = H * 0.19; ivory.material = body; ivory.parent = tileNode;
        const jade = B.MeshBuilder.CreateBox('mj-jade', { width: W, height: H * 0.38, depth: D }, this.scene);
        jade.position.y = -H * 0.31; jade.material = back; jade.parent = tileNode;
        if (tile >= 0) {
            const face = B.MeshBuilder.CreateGround('mj-face', { width: W * 0.94, height: D * 0.95 }, this.scene);
            face.position.y = H / 2 + 0.002;
            face.material = this.mahjongFace(tile);
            face.parent = tileNode;
        }
        switch (pose) {
            case 'down': tileNode.rotation.z = Math.PI; tileNode.position.y = H / 2; break;
            case 'stand': tileNode.rotation.x = -Math.PI / 2; tileNode.position.y = D / 2; break;
            case 'tilt': tileNode.rotation.x = -Math.PI / 2 + 0.5; tileNode.position.y = D / 2 * Math.cos(0.5) + H / 2 * Math.sin(0.5); break;
            default: tileNode.position.y = H / 2;
        }
        return root;
    }

    /** A tile's face, drawn once per kind: dots, bamboo, characters, winds, dragons, flowers and seasons. */
    mahjongFace(tile) {
        return this.mats.canvas(`mj-face-${tile}`, 248, 336, (ctx, w, h) => {
            const cjk = '"Microsoft YaHei", "PingFang SC", "Hiragino Sans GB", "Noto Sans CJK SC", "Noto Serif CJK SC", "SimSun", serif';
            ctx.fillStyle = '#f7f1df'; ctx.fillRect(0, 0, w, h);
            ctx.strokeStyle = 'rgba(160, 140, 100, 0.5)'; ctx.lineWidth = 6; ctx.strokeRect(3, 3, w - 6, h - 6);
            const blue = '#1f4f9a', green = '#1d7a3a', red = '#b8242a', black = '#1a1a1a';
            const glyph = (text, colour, size, y) => {
                ctx.fillStyle = colour; ctx.font = `700 ${size}px ${cjk}`;
                ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.fillText(text, w / 2, y);
            };
            const index = (text, colour) => {
                ctx.fillStyle = colour; ctx.font = '700 34px "Segoe UI", system-ui, sans-serif';
                ctx.textAlign = 'left'; ctx.textBaseline = 'top'; ctx.fillText(text, 14, 10);
            };
            if (tile < 9) {
                // Dots: coloured roundels in the traditional patterns.
                const n = tile + 1;
                const layouts = {
                    1: [[0.5, 0.5]], 2: [[0.5, 0.28], [0.5, 0.72]], 3: [[0.27, 0.24], [0.5, 0.5], [0.73, 0.76]],
                    4: [[0.3, 0.3], [0.7, 0.3], [0.3, 0.7], [0.7, 0.7]], 5: [[0.28, 0.27], [0.72, 0.27], [0.5, 0.5], [0.28, 0.73], [0.72, 0.73]],
                    6: [[0.3, 0.24], [0.7, 0.24], [0.3, 0.5], [0.7, 0.5], [0.3, 0.76], [0.7, 0.76]],
                    7: [[0.25, 0.18], [0.5, 0.27], [0.75, 0.36], [0.3, 0.6], [0.7, 0.6], [0.3, 0.82], [0.7, 0.82]],
                    8: [[0.3, 0.16], [0.7, 0.16], [0.3, 0.39], [0.7, 0.39], [0.3, 0.62], [0.7, 0.62], [0.3, 0.85], [0.7, 0.85]],
                    9: [[0.24, 0.2], [0.5, 0.2], [0.76, 0.2], [0.24, 0.5], [0.5, 0.5], [0.76, 0.5], [0.24, 0.8], [0.5, 0.8], [0.76, 0.8]],
                };
                const r = n === 1 ? 78 : n <= 4 ? 40 : n <= 6 ? 34 : 28;
                layouts[n].forEach(([x, y], k) => {
                    const colour = n === 1 ? red : [blue, green, red][(k + n) % 3];
                    ctx.fillStyle = colour; ctx.beginPath(); ctx.arc(x * w, y * h, r, 0, Math.PI * 2); ctx.fill();
                    ctx.fillStyle = '#f7f1df'; ctx.beginPath(); ctx.arc(x * w, y * h, r * 0.62, 0, Math.PI * 2); ctx.fill();
                    ctx.fillStyle = colour; ctx.beginPath(); ctx.arc(x * w, y * h, r * 0.34, 0, Math.PI * 2); ctx.fill();
                });
                index(`${n}`, blue);
            } else if (tile < 18) {
                // Bamboo: jointed green sticks (the one is a sparrow on a stem).
                const n = tile - 8;
                const stick = (x, y, colour) => {
                    ctx.fillStyle = colour; ctx.beginPath(); ctx.roundRect(x - 10, y - 32, 20, 64, 8); ctx.fill();
                    ctx.fillStyle = 'rgba(255, 255, 255, 0.55)'; ctx.fillRect(x - 10, y - 2, 20, 4);
                };
                if (n === 1) {
                    ctx.fillStyle = green; ctx.beginPath(); ctx.ellipse(w / 2, h * 0.52, 52, 70, 0, 0, Math.PI * 2); ctx.fill();
                    ctx.fillStyle = red; ctx.beginPath(); ctx.arc(w / 2, h * 0.3, 30, 0, Math.PI * 2); ctx.fill();
                    ctx.fillStyle = '#f7f1df'; ctx.beginPath(); ctx.arc(w / 2 + 8, h * 0.28, 7, 0, Math.PI * 2); ctx.fill();
                    ctx.fillStyle = '#c88a2a'; ctx.beginPath(); ctx.moveTo(w / 2 + 26, h * 0.3); ctx.lineTo(w / 2 + 48, h * 0.32); ctx.lineTo(w / 2 + 26, h * 0.35); ctx.fill();
                    ctx.fillStyle = blue; ctx.beginPath(); ctx.moveTo(w / 2 - 20, h * 0.7); ctx.lineTo(w / 2, h * 0.9); ctx.lineTo(w / 2 + 20, h * 0.7); ctx.fill();
                } else {
                    const rows = n <= 3 ? [n] : n === 4 ? [2, 2] : n === 5 ? [2, 1, 2] : n === 6 ? [3, 3] : n === 7 ? [1, 3, 3] : n === 8 ? [4, 4] : [3, 3, 3];
                    rows.forEach((count, r) => {
                        const y = h * (rows.length === 1 ? 0.5 : 0.24 + r * (0.52 / (rows.length - 1)));
                        for (let k = 0; k < count; k++) {
                            const x = w * (0.5 + (k - (count - 1) / 2) * (count === 4 ? 0.2 : 0.26));
                            stick(x, y, (n === 7 && r === 0) || (n === 5 && r === 1) || (n === 9 && k === 1) ? red : green);
                        }
                    });
                }
                index(`${n}`, green);
            } else if (tile < 27) {
                // Characters: the number in black above 萬 (ten thousand) in red.
                const n = tile - 17;
                glyph('一二三四五六七八九'[n - 1], black, 104, h * 0.3);
                glyph('萬', red, 116, h * 0.7);
                index(`${n}`, red);
            } else if (tile < 31) {
                glyph('東南西北'[tile - 27], black, 150, h * 0.52);
                index('ESWN'[tile - 27], blue);
            } else if (tile === 31) {
                glyph('中', red, 170, h * 0.52);
            } else if (tile === 32) {
                glyph('發', green, 160, h * 0.52);
            } else if (tile === 33) {
                // The white dragon: an empty blue frame.
                ctx.strokeStyle = blue; ctx.lineWidth = 12; ctx.strokeRect(w * 0.18, h * 0.16, w * 0.64, h * 0.68);
                ctx.lineWidth = 4; ctx.strokeRect(w * 0.26, h * 0.24, w * 0.48, h * 0.52);
            } else {
                // Flowers (梅蘭菊竹) and seasons (春夏秋冬), with their number.
                const k = tile - 34;
                glyph((k < 4 ? '梅蘭菊竹' : '春夏秋冬')[k % 4], k < 4 ? red : blue, 130, h * 0.55);
                index(`${k % 4 + 1}`, k < 4 ? red : blue);
            }
        }, { gloss: 0.3 });
    }

    /**
     * The wall (`wall|left|dealer place|round wind`): a square ring of face-down stacks two high, as many as
     * there are tiles left; a red disc on the dealer's side, and the round's wind in the middle.
     */
    mahjongWall(variant) {
        const B = this.B;
        const [, left, dealerPlace, wind] = variant.split('|').map(Number);
        const root = this.root(`mj-wall-${variant}`);
        const { body, back } = this.mahjongMats();
        const w = 0.34, d = 0.46, h = 0.22, per = 18, halfSide = 3.1;
        const proto = B.MeshBuilder.CreateBox('mj-wall-tile', { width: w, height: h * 0.6, depth: d }, this.scene);
        proto.material = body; proto.parent = root; proto.isVisible = false;
        const protoBack = B.MeshBuilder.CreateBox('mj-wall-back', { width: w, height: h * 0.4, depth: d }, this.scene);
        protoBack.material = back; protoBack.parent = root; protoBack.isVisible = false;
        for (let k = 0; k < 72; k++) {
            for (let layer = 0; layer < 2; layer++) {
                if (2 * k + layer >= left) continue;
                const side = Math.floor(k / per), along = (k % per - (per - 1) / 2) * (2 * halfSide / per);
                const [x, z] = [[along, -halfSide], [halfSide, along], [-along, halfSide], [-halfSide, -along]][side];
                const yaw = side % 2 === 1 ? Math.PI / 2 : 0;
                const y0 = layer * h;
                const a = proto.createInstance('mj-wall'); a.parent = root; a.position.set(x, y0 + h * 0.3, z); a.rotation.y = yaw;
                const b = protoBack.createInstance('mj-wall-b'); b.parent = root; b.position.set(x, y0 + h * 0.8, z); b.rotation.y = yaw;
            }
        }
        // The round's wind on a lacquer disc in the middle, and a red disc marking the dealer's side.
        const disc = B.MeshBuilder.CreateCylinder('mj-round', { diameter: 1.3, height: 0.08, tessellation: 48 }, this.scene);
        disc.position.y = 0.04; disc.parent = root;
        disc.material = this.mats.canvas(`mj-round-${wind}`, 160, 160, (ctx, cw, ch) => {
            ctx.fillStyle = '#7a1a16'; ctx.fillRect(0, 0, cw, ch);
            ctx.strokeStyle = '#d6b260'; ctx.lineWidth = 8; ctx.beginPath(); ctx.arc(cw / 2, ch / 2, cw / 2 - 10, 0, Math.PI * 2); ctx.stroke();
            ctx.fillStyle = '#f0d890'; ctx.font = '700 84px "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "SimSun", serif';
            ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.fillText('東南西北'[wind] ?? '東', cw / 2, ch / 2 + 4);
        }, { gloss: 0.4 });
        const [dx, dz] = [[0, -1], [1, 0], [0, 1], [-1, 0]][dealerPlace] ?? [0, -1];
        const marker = B.MeshBuilder.CreateCylinder('mj-dealer', { diameter: 0.5, height: 0.1, tessellation: 32 }, this.scene);
        marker.position.set(dx * 2.3, 0.05, dz * 2.3); marker.parent = root;
        marker.material = this.mats.canvas('mj-dealer', 96, 96, (ctx, cw, ch) => {
            ctx.fillStyle = '#c0262d'; ctx.fillRect(0, 0, cw, ch);
            ctx.fillStyle = '#fff6dc'; ctx.font = '700 56px "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "SimSun", serif';
            ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.fillText('莊', cw / 2, ch / 2 + 3);
        }, { gloss: 0.4 });
        root.metadata = { passClicks: true }; // clicks go through to the discard spot underneath
        return root;
    }

    /** A cribbage peg (`peg|seat|score`), standing in its hole on the pegboard: red for X, blue for O. */
    cribPeg(variant) {
        const [, seat, score] = variant.split('|').map(Number);
        const B = this.B;
        const root = this.root(`crib-peg-${variant}`);
        const [x, z] = CRIB.hole(seat, score);
        const mat = this.mats.plastic(seat === 0 ? '#c0282e' : '#2848b0', { gloss: 0.7 });
        const shaft = B.MeshBuilder.CreateCylinder('crib-peg', { diameterTop: 0.09, diameterBottom: 0.07, height: 0.34, tessellation: 16 }, this.scene);
        shaft.position.set(x, 0.33, z);
        const cap = B.MeshBuilder.CreateSphere('crib-peg-cap', { diameter: 0.13, segments: 12 }, this.scene);
        cap.position.set(x, 0.52, z);
        for (const m of [shaft, cap]) { m.material = mat; m.parent = root; }
        return root;
    }

    /** The suit called with an eight: a cream token with the suit on it (`suit|k`, k = suit + 1). */
    suitChip(variant) {
        const k = parseInt(variant.split('|')[1], 10) || 0;
        if (k <= 0) return null;
        const B = this.B, suit = ['♠', '♥', '♦', '♣'][k - 1];
        const root = this.root(`c8-suit-${k}`);
        const disc = B.MeshBuilder.CreateCylinder('c8-chip', { diameter: 0.85, height: 0.08, tessellation: 40 }, this.scene);
        disc.position.y = 0.04;
        disc.material = this.mats.canvas(`c8-chip-${k}`, 128, 128, (ctx, w, h) => {
            ctx.fillStyle = '#f6efdc'; ctx.fillRect(0, 0, w, h);
            ctx.strokeStyle = '#b08a3a'; ctx.lineWidth = 8; ctx.beginPath(); ctx.arc(w / 2, h / 2, w / 2 - 8, 0, Math.PI * 2); ctx.stroke();
            ctx.fillStyle = k === 2 || k === 3 ? '#b8282e' : '#1e1e1e';
            ctx.font = '600 80px "Segoe UI Symbol", "Segoe UI", system-ui, sans-serif';
            ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.fillText(suit, w / 2, h / 2 + 4);
        }, { gloss: 0.3 });
        disc.parent = root;
        return root;
    }

    klondikeCards(variant) {
        const B = this.B;
        const W = 1.1, D = 1.5, T = 0.012;
        const card = (parent, id, faceDown, x = 0, y = 0) => {
            const slab = B.MeshBuilder.CreateBox('kl-card', { width: W, height: T, depth: D, faceUV: this.cardUV() }, this.scene);
            slab.position.set(x, y + T / 2, 0);
            slab.material = faceDown ? this.klondikeBack() : this.klondikeFace(id);
            slab.parent = parent;
        };
        if (variant.startsWith('s|')) {
            const n = parseInt(variant.slice(2), 10) || 0;
            if (n <= 0) return null;
            const root = this.root(`kl-stock-${n}`);
            const height = T + n * 0.004;
            const stack = B.MeshBuilder.CreateBox('kl-stock', { width: W, height, depth: D, faceUV: this.cardUV() }, this.scene);
            stack.position.y = height / 2;
            stack.material = this.klondikeBack(); stack.parent = root;
            return root;
        }
        if (variant.startsWith('w|')) {
            let count = parseInt(variant.slice(2), 10) || 0;
            const fan = [];
            for (let k = 0; k < 3 && count > 0; k++, count = Math.floor(count / 53)) if (count % 53 > 0) fan.push(count % 53 - 1);
            if (!fan.length) return null;
            const root = this.root(`kl-waste-${variant}`);
            // Bottom of the fan first, each card a little to the right of and above the one before; the top card is the last.
            fan.reverse().forEach((id, k) => card(root, id, false, k * 0.3, k * (T + 0.002)));
            return root;
        }
        const n = parseInt(variant, 10) || 0;
        if (n <= 0) return null;
        const root = this.root(`kl-card-${n}`);
        card(root, (n % 100) - 1, n >= 100);
        return root;
    }

    /** A joker's face: the word down two corners and a jester's cap in the middle, red for the big one. */
    jokerFace(big) {
        return this.mats.canvas(`kl-joker-${big}`, 350, 256, (ctx) => {
            const w = 256, h = 350, ink = big ? '#c0262d' : '#1b1b1f';
            this.cardUpright(ctx);
            ctx.fillStyle = '#fbfaf4'; ctx.fillRect(0, 0, w, h);
            ctx.strokeStyle = '#c8c4b8'; ctx.lineWidth = 4; ctx.strokeRect(2, 2, w - 4, h - 4);
            const corner = () => {
                ctx.fillStyle = ink; ctx.textAlign = 'center'; ctx.textBaseline = 'top';
                ctx.font = '800 30px "Segoe UI", system-ui, sans-serif';
                [...'JOKER'].forEach((letter, k) => ctx.fillText(letter, 28, 14 + k * 31));
            };
            corner();
            ctx.save(); ctx.translate(w, h); ctx.rotate(Math.PI); corner(); ctx.restore();
            // The cap: three points, each with a bell, over a band.
            const cx = w / 2, cy = h / 2 + 20;
            ctx.fillStyle = ink;
            ctx.beginPath();
            ctx.moveTo(cx - 50, cy + 30);
            ctx.quadraticCurveTo(cx - 50, cy - 40, cx - 74, cy - 34);
            ctx.quadraticCurveTo(cx - 40, cy - 70, cx - 22, cy - 26);
            ctx.lineTo(cx, cy - 92);
            ctx.lineTo(cx + 22, cy - 26);
            ctx.quadraticCurveTo(cx + 40, cy - 70, cx + 74, cy - 34);
            ctx.quadraticCurveTo(cx + 50, cy - 40, cx + 50, cy + 30);
            ctx.closePath(); ctx.fill();
            ctx.fillStyle = '#d9a520';
            for (const [x, y] of [[-74, -30], [0, -94], [74, -30]]) { ctx.beginPath(); ctx.arc(cx + x, cy + y, 9, 0, Math.PI * 2); ctx.fill(); }
            ctx.fillRect(cx - 52, cy + 30, 104, 14);
            ctx.fillStyle = ink; ctx.textAlign = 'center'; ctx.textBaseline = 'top';
            ctx.font = '700 24px "Segoe UI", system-ui, sans-serif'; ctx.fillText(big ? 'BIG' : 'LITTLE', cx, cy + 52);
        }, { gloss: 0.25 });
    }

    /**
     * A card's face, double-ended like a real card so it reads the same either way up: the index (rank
     * and suit) in the top-left corner, where a column's overlap leaves it showing, and again upside down
     * in the bottom-right; the pips of a number card laid out in the usual pattern, the lower half upside
     * down; a court card's letter and suit mirrored across a diagonal.
     */
    klondikeFace(id) {
        if (id >= 52) return this.jokerFace(id === 53);
        const ranks = ['A', '2', '3', '4', '5', '6', '7', '8', '9', '10', 'J', 'Q', 'K'];
        const suits = ['♠', '♥', '♦', '♣'];
        const rankNo = id % 13 + 1, rank = ranks[id % 13], suit = suits[Math.floor(id / 13)];
        const red = Math.floor(id / 13) === 1 || Math.floor(id / 13) === 2;
        return this.mats.canvas(`kl-face-${id}`, 350, 256, (ctx) => {
            const ink = red ? '#c0262d' : '#1b1b1f';
            const w = 256, h = 350;
            const symbol = '"Segoe UI Symbol", "Segoe UI", system-ui, sans-serif';
            this.cardUpright(ctx);
            ctx.fillStyle = '#fbfaf4'; ctx.fillRect(0, 0, w, h);
            ctx.strokeStyle = '#c8c4b8'; ctx.lineWidth = 4; ctx.strokeRect(2, 2, w - 4, h - 4);
            /** Draws with the card turned half round about its centre (for the lower half). */
            const turned = (draw) => { ctx.save(); ctx.translate(w, h); ctx.rotate(Math.PI); draw(); ctx.restore(); };
            const index = () => {
                ctx.fillStyle = ink; ctx.textBaseline = 'top'; ctx.textAlign = 'left';
                ctx.font = `800 ${rank === '10' ? 56 : 64}px "Segoe UI", system-ui, sans-serif`;
                ctx.fillText(rank, 12, 8);
                const rankW = ctx.measureText(rank).width;
                ctx.font = `700 54px ${symbol}`;
                ctx.fillText(suit, 16 + rankW, 12);
            };
            index();
            turned(index);
            /** A pip centred at (x, y), upside down if it sits in the card's lower half. */
            const pip = (x, y, size) => {
                const draw = (px, py) => { ctx.fillStyle = ink; ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.font = `700 ${size}px ${symbol}`; ctx.fillText(suit, px, py); };
                if (y > h / 2 + 1) turned(() => draw(w - x, h - y)); else draw(x, y);
            };
            if (rankNo === 1) {
                pip(w / 2, h / 2, 150);
            } else if (rankNo <= 10) {
                // The usual layouts: columns left, centre, right; rows as a fraction of the pip area.
                const L = 74, C = w / 2, R = w - 74, top = 104, bottom = h - 104, at = f => top + (bottom - top) * f;
                const third = [0, 1 / 3, 2 / 3, 1];
                const layouts = {
                    2: [[C, 0], [C, 1]],
                    3: [[C, 0], [C, 0.5], [C, 1]],
                    4: [[L, 0], [R, 0], [L, 1], [R, 1]],
                    5: [[L, 0], [R, 0], [C, 0.5], [L, 1], [R, 1]],
                    6: [[L, 0], [R, 0], [L, 0.5], [R, 0.5], [L, 1], [R, 1]],
                    7: [[L, 0], [R, 0], [C, 0.25], [L, 0.5], [R, 0.5], [L, 1], [R, 1]],
                    8: [[L, 0], [R, 0], [C, 0.25], [L, 0.5], [R, 0.5], [C, 0.75], [L, 1], [R, 1]],
                    9: [...third.flatMap(f => [[L, f], [R, f]]), [C, 0.5]],
                    10: [...third.flatMap(f => [[L, f], [R, f]]), [C, 1 / 6], [C, 5 / 6]],
                };
                for (const [x, f] of layouts[rankNo]) pip(x, at(f), rankNo >= 9 ? 46 : 52);
            } else {
                // A court card: a frame split on the diagonal, the letter and suit in each half, one upside down.
                const fx = 44, fy = 84;
                ctx.fillStyle = red ? 'rgba(192, 38, 45, 0.08)' : 'rgba(27, 27, 31, 0.06)'; ctx.fillRect(fx, fy, w - 2 * fx, h - 2 * fy);
                ctx.strokeStyle = ink; ctx.lineWidth = 3; ctx.strokeRect(fx, fy, w - 2 * fx, h - 2 * fy);
                ctx.lineWidth = 2; ctx.beginPath(); ctx.moveTo(fx, h - fy); ctx.lineTo(w - fx, fy); ctx.stroke();
                const half = () => {
                    ctx.fillStyle = ink; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
                    ctx.font = '800 78px Georgia, "Times New Roman", serif'; ctx.fillText(rank, w / 2 - 22, h / 2 - 58);
                    ctx.font = `700 40px ${symbol}`; ctx.fillText(suit, w / 2 + 40, h / 2 - 72);
                };
                half();
                turned(half);
            }
        }, { gloss: 0.35 });
    }

    /**
     * A card box's top face (`cardUV`) shows its texture a quarter turn round: the canvas's x runs down the
     * card and its y across it. So card canvases are landscape (e.g. 350 × 256), and this turns the drawing
     * so it can be done as an upright card `across` wide (256 × 350), its top at the far edge on the table.
     */
    cardUpright(ctx, across = 256) {
        ctx.setTransform(0, -1, 1, 0, 0, across);
    }

    /** The back of every card: an oxblood lattice inside a cream border, with a gold diamond at its heart. */
    klondikeBack() {
        return this.mats.canvas('kl-back', 350, 256, (ctx) => {
            const w = 256, h = 350;
            this.cardUpright(ctx);
            ctx.fillStyle = '#f3ecdc'; ctx.fillRect(0, 0, w, h);
            ctx.fillStyle = '#6b1f2a'; ctx.fillRect(16, 16, w - 32, h - 32);
            ctx.strokeStyle = 'rgba(243, 220, 190, 0.35)'; ctx.lineWidth = 2;
            ctx.save(); ctx.beginPath(); ctx.rect(16, 16, w - 32, h - 32); ctx.clip();
            for (let k = -h; k < w + h; k += 22) {
                ctx.beginPath(); ctx.moveTo(k, 0); ctx.lineTo(k + h, h); ctx.stroke();
                ctx.beginPath(); ctx.moveTo(k + h, 0); ctx.lineTo(k, h); ctx.stroke();
            }
            ctx.restore();
            ctx.strokeStyle = '#d4a84a'; ctx.lineWidth = 4; ctx.strokeRect(26, 26, w - 52, h - 52);
            ctx.fillStyle = '#d4a84a';
            ctx.beginPath(); ctx.moveTo(w / 2, h / 2 - 40); ctx.lineTo(w / 2 + 28, h / 2); ctx.lineTo(w / 2, h / 2 + 40); ctx.lineTo(w / 2 - 28, h / 2); ctx.closePath(); ctx.fill();
        }, { gloss: 0.4 });
    }

    /**
     * Yoté: smooth pale pebbles against short dark sticks. On the board a single piece; in hand
     * (variant "hN") a heap of N, the pebbles piled, the sticks in a bundle.
     */
    yotePiece(owner, variant) {
        const B = this.B;
        const n = variant.startsWith('h') ? parseInt(variant.slice(1), 10) || 0 : 1;
        if (!n) return null;
        const root = this.root(`yote-${owner}-${variant}`);
        let seed = 31 + owner * 7;
        const rnd = () => (seed = (seed * 16807) % 2147483647) / 2147483647;
        if (owner === 1) {
            const mat = this.mats.plastic('#ece4d4', { gloss: 0.35 });
            for (let k = 0; k < n; k++) {
                const p = B.MeshBuilder.CreateSphere('yote-pebble', { diameter: 0.5, segments: 14 }, this.scene);
                p.scaling.set(1 + rnd() * 0.15, 0.5, 0.85 + rnd() * 0.15);
                p.material = mat; p.parent = root;
                if (n === 1) { p.position.y = 0.12; continue; }
                const ring = k < 7 ? 0 : 1, a = k * 2.4;
                p.position.set(Math.cos(a) * (0.18 + ring * 0.05) * Math.sqrt(k % 7), 0.12 + ring * 0.22, Math.sin(a) * (0.18 + ring * 0.05) * Math.sqrt(k % 7));
                p.rotation.y = rnd() * Math.PI;
            }
        } else {
            const mat = this.mats.wood('yote-stick', '#5a3a1e', '#2e1c0c', 957, 0.4);
            for (let k = 0; k < n; k++) {
                const s = B.MeshBuilder.CreateCylinder('yote-stick', { diameter: 0.13, height: 0.62, tessellation: 8 }, this.scene);
                s.rotation.z = Math.PI / 2;
                s.material = mat; s.parent = root;
                if (n === 1) { s.position.y = 0.07; s.rotation.y = 0.6; continue; }
                const layer = Math.floor(k / 4), slot = k % 4;
                s.position.set(0, 0.07 + layer * 0.12, (slot - 1.5) * 0.14 + (layer % 2) * 0.07);
                s.rotation.y = (layer % 2 ? 0.25 : -0.15) + (rnd() - 0.5) * 0.2;
            }
        }
        return root;
    }

    urStack(owner, variant) {
        const n = parseInt(variant, 10) || 0;
        if (!n) return null;
        const B = this.B;
        const hex = this.ownerHex(owner);
        const root = this.root(`ur-${owner}-${n}`);
        const body = this.mats.plastic(hex, { gloss: 0.55 });
        const inlay = this.mats.plastic(mixHex(hex, '#ffffff', 0.75), { gloss: 0.6 });
        const disc = this.lathe('ur-counter', [[0, 0], [0.33, 0], [0.36, 0.03], [0.36, 0.1], [0.33, 0.13], [0, 0.13]], body, null, 36);
        for (const [x, z] of [[0, 0], [0.16, 0.16], [-0.16, 0.16], [0.16, -0.16], [-0.16, -0.16]]) {
            const dot = B.MeshBuilder.CreateCylinder('ur-dot', { diameter: 0.075, height: 0.012, tessellation: 12 }, this.scene);
            dot.position.set(x, 0.13, z); dot.material = inlay; dot.parent = disc;
        }
        disc.setEnabled(false);
        for (let k = 0; k < n; k++) {
            const c = disc.clone('ur-counter');
            c.setEnabled(true);
            const second = k >= 4;
            c.position.set(second ? 0.2 : (n > 4 ? -0.14 : 0), (second ? k - 4 : k) * 0.135, second ? 0.05 : 0);
            c.rotation.y = k * 0.7;
            c.parent = root;
        }
        disc.dispose();
        return root;
    }

    /**
     * Ur's four pyramid dice as thrown (variant: the dice as a bit mask + 1). Two of each die's four
     * tips are marked; a die scores when a marked tip points up, shown by a white inlaid point.
     */
    urDice(variant) {
        const mask = (parseInt(variant, 10) || 0) - 1;
        if (mask < 0) return null;
        const B = this.B;
        const root = this.root(`ur-dice-${mask}`);
        const body = this.mats.plastic('#3b2a1e', { gloss: 0.45 });
        const tip = this.mats.plastic('#fbf7ee', { gloss: 0.85, emissive: 0.25 });
        for (let k = 0; k < 4; k++) {
            const die = B.MeshBuilder.CreateCylinder('ur-die', { diameterTop: 0, diameterBottom: 0.72, height: 0.58, tessellation: 3 }, this.scene);
            die.position.set((k - 1.5) * 0.72, 0.29, (k % 2 ? 0.14 : -0.12));
            die.rotation.y = k * 1.1 + 0.3;
            die.material = body; die.parent = root;
            if (!((mask >> k) & 1)) continue; // an unmarked tip is plain
            const point = B.MeshBuilder.CreateCylinder('ur-tip', { diameterTop: 0, diameterBottom: 0.25, height: 0.2, tessellation: 3 }, this.scene);
            point.position.y = 0.2;
            point.material = tip;
            point.parent = die;
        }
        return root;
    }

    /** Patolli's stones: polished pebbles in the side's colour, piled when several wait or are home. */
    patolliStones(owner, variant) {
        const n = parseInt(variant, 10) || 0;
        if (!n) return null;
        const B = this.B;
        const root = this.root(`patolli-${owner}-${n}`);
        const stone = this.mats.plastic(this.ownerHex(owner), { gloss: 0.8 });
        const spots = [[0, 0], [0.2, 0.12], [-0.2, 0.12], [0, -0.22], [0.22, -0.12], [-0.22, -0.12]];
        for (let k = 0; k < n; k++) {
            const [x, z] = spots[k % spots.length];
            const p = B.MeshBuilder.CreateSphere('patolli-stone', { diameter: 0.4, segments: 16 }, this.scene);
            p.scaling.set(1, 0.55, 0.85);
            p.position.set(n === 1 ? 0 : x, 0.11 + Math.floor(k / spots.length) * 0.2, n === 1 ? 0 : z);
            p.rotation.y = k * 1.3;
            p.material = stone; p.parent = root;
        }
        return root;
    }

    /**
     * A Puluc stack (variant: 8 × its own warriors + prisoners). Its own warriors stand on top, in the
     * side's colour; prisoners lie beneath in the other's. At an end, the waiting warriors stand in a ring.
     */
    /** Overboard: a big polished marble, copper or steel. */
    overboardMarble(owner) {
        const B = this.B;
        const root = this.root(`overboard-${owner}`);
        const ball = B.MeshBuilder.CreateSphere('marble', { diameter: 0.84, segments: 28 }, this.scene);
        ball.position.y = 0.4;
        ball.material = this.mats.plastic(owner === 1 ? '#c87533' : '#b8c0c8', { gloss: 0.95, emissive: owner === 1 ? 0.05 : 0.08 });
        ball.parent = root;
        return root;
    }

    /**
     * L'Attaque: a standing card in a wooden foot, as the 1910 sets had. Where the viewer knows its rank (their own
     * piece, or one shown in a battle) both faces carry it; otherwise both show the plain back, so the board never
     * says which way a card faces. A card revealed in battle wears a white pennant.
     */
    lattaqueCard(owner, variant, piece) {
        const B = this.B;
        const rank = Number(variant) || 0;
        const red = owner === 1;
        const names = ['', 'Spy', 'Scout', 'Sapper', 'Sergeant', 'Lieutenant', 'Captain', 'Commandant', 'Colonel', 'Brigadier', 'Commander', 'Mine', 'Flag'];
        const face = this.mats.canvas(`lattaque-${owner}-${rank}`, 160, 200, (ctx, w, h) => {
            ctx.fillStyle = red ? '#b8322a' : '#2c4f9a'; ctx.fillRect(0, 0, w, h);
            ctx.strokeStyle = '#f2e6c8'; ctx.lineWidth = 8; ctx.strokeRect(8, 8, w - 16, h - 16);
            ctx.fillStyle = '#f2e6c8'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
            if (!rank) { // the back: crossed sabres
                ctx.lineWidth = 10; ctx.strokeStyle = '#f2e6c8';
                ctx.beginPath(); ctx.moveTo(40, 150); ctx.lineTo(120, 50); ctx.moveTo(120, 150); ctx.lineTo(40, 50); ctx.stroke();
                ctx.beginPath(); ctx.arc(w / 2, h / 2, 22, 0, Math.PI * 2); ctx.fill();
                return;
            }
            const mark = rank === 11 ? '✹' : rank === 12 ? '⚑' : rank === 1 ? 'S' : String(rank);
            ctx.font = `bold ${rank >= 11 ? 92 : 96}px Georgia, serif`;
            ctx.fillText(mark, w / 2, 86);
            ctx.font = `600 ${names[rank].length > 8 ? 22 : 26}px Georgia, serif`;
            ctx.fillText(names[rank], w / 2, 162);
        }, { gloss: 0.15 });
        const root = this.root(`lattaque-${owner}-${rank}-${piece}`);
        const card = B.MeshBuilder.CreateBox('card', { width: 0.66, height: 0.82, depth: 0.05, faceUV: [
            new B.Vector4(0, 0, 1, 1), new B.Vector4(0, 0, 1, 1), new B.Vector4(0, 0, 0, 0), new B.Vector4(0, 0, 0, 0), new B.Vector4(0, 0, 0, 0), new B.Vector4(0, 0, 0, 0)] }, this.scene);
        card.position.y = 0.5;
        card.material = face; card.parent = root;
        const foot = B.MeshBuilder.CreateBox('foot', { width: 0.72, height: 0.1, depth: 0.3 }, this.scene);
        foot.position.y = 0.05;
        foot.material = this.mats.wood('lattaque-foot', '#6a4a2a', '#3a2614', 1305, 0.4); foot.parent = root;
        if (piece === 'Revealed') {
            // A white cap along the top of the card and a pennant above it: seen by both sides.
            const white = this.mats.plastic('#f6f2e6', { gloss: 0.4, emissive: 0.15 });
            const cap = B.MeshBuilder.CreateBox('cap', { width: 0.7, height: 0.07, depth: 0.09 }, this.scene);
            cap.position.y = 0.94; cap.material = white; cap.parent = root;
            const pole = B.MeshBuilder.CreateCylinder('pole', { diameter: 0.035, height: 0.42, tessellation: 8 }, this.scene);
            pole.position.set(0.26, 1.16, 0); pole.material = this.mats.plastic('#3a2a1a'); pole.parent = root;
            const flag = B.MeshBuilder.CreatePlane('pennant', { width: 0.26, height: 0.16, sideOrientation: B.Mesh.DOUBLESIDE }, this.scene);
            flag.position.set(0.4, 1.28, 0); flag.material = white; flag.parent = root;
        }
        return root;
    }

    /**
     * Outbreak: a glossy colony, a dome of its own colour over a dome of the other's, on a pivot so an
     * infected piece flips over like a Reversi disc.
     */
    outbreakColony(owner) {
        const B = this.B;
        const colour = o => (o === 1 ? '#34c46a' : '#9a4ad6');
        const root = this.root(`outbreak-${owner}`);
        const pivot = new B.TransformNode('pivot', this.scene);
        pivot.parent = root;
        pivot.position.y = 0.1;
        const dome = (o, flip) => {
            const m = B.MeshBuilder.CreateSphere('colony', { diameter: 0.78, segments: 24, slice: 0.5 }, this.scene);
            m.scaling.y = 0.42;
            m.rotation.x = flip ? Math.PI : 0;
            m.material = this.mats.plastic(colour(o), { gloss: 0.9, emissive: 0.12 });
            m.parent = pivot;
        };
        dome(owner, false);
        dome(owner === 1 ? 2 : 1, true);
        return root;
    }

    /** Camelot: a knight is the chess knight, a man a squat turned piece; ivory for White, ebony for Black. */
    camelotPiece(piece, owner) {
        if (piece === 'Knight') {
            // Turned side-on: the board is long and seen from behind, where a forward-facing head is just an edge.
            const knight = this.chess('Knight', owner);
            knight.scaling.setAll(0.9);
            knight.rotation.y = owner === 1 ? -Math.PI / 2 : Math.PI / 2;
            return knight;
        }
        const white = owner === 1;
        const body = this.mats.wood(white ? 'ivory' : 'ebony', white ? IVORY : EBONY, white ? '#cdbb98' : '#140f0d', white ? 11 : 23, 0.55);
        const root = this.root(`camelot-man-${owner}`);
        this.lathe('camelot-man', [[0, 0], [0.34, 0], [0.36, 0.03], [0.34, 0.08], [0.27, 0.12], [0.24, 0.2], [0.26, 0.26], [0.22, 0.31], [0.12, 0.35], [0, 0.36]], body, root, 40);
        const band = this.B.MeshBuilder.CreateTorus('band', { diameter: 0.68, thickness: 0.03, tessellation: 40 }, this.scene);
        band.position.y = 0.05; band.material = this.mats.plastic(this.ownerHex(owner), { gloss: 0.7 }); band.parent = root;
        return root;
    }

    /**
     * A Lasca column, bottom to top: the prisoners, then the commander's own men (variant: the column
     * as LascaColumn.Encode). Ivory for White, ebony for Black; every officer wears a gold band, and
     * an officer in command a crown.
     */
    lascaColumn(owner, variant) {
        const n = parseInt(variant, 10) || 0;
        const own = n & 15, prisoners = (n >> 4) & 15, ownOfficers = (n >> 8) & 0x7ff, prisonerOfficers = (n >> 19) & 0x7ff;
        if (!own) return null;
        const B = this.B;
        const root = this.root(`lasca-${owner}-${n}`);
        const ivory = this.mats.plastic('#efe6d0', { gloss: 0.55 }), ebony = this.mats.plastic('#2b2420', { gloss: 0.6 });
        const ivoryRim = this.mats.plastic('#c9bb98', { gloss: 0.45 }), ebonyRim = this.mats.plastic('#120e0c', { gloss: 0.5 });
        const gold = this.mats.metal(GOLD);
        const H = 0.1;
        const man = (white, officer, y) => {
            this.lathe('lasca-man', [[0, 0], [0.35, 0], [0.37, 0.012], [0.37, H - 0.012], [0.35, H], [0.27, H], [0.26, H - 0.012], [0, H - 0.012]],
                white ? ivory : ebony, root, 36).position.y = y;
            const ring = B.MeshBuilder.CreateTorus('lasca-ring', { diameter: 0.62, thickness: 0.018, tessellation: 32 }, this.scene);
            ring.position.y = y + H - 0.01; ring.material = white ? ivoryRim : ebonyRim; ring.parent = root;
            if (officer) {
                const band = B.MeshBuilder.CreateTorus('lasca-band', { diameter: 0.745, thickness: 0.035, tessellation: 40 }, this.scene);
                band.position.y = y + H / 2; band.material = gold; band.parent = root;
            }
        };
        const topWhite = owner === 1;
        let y = 0;
        for (let k = prisoners - 1; k >= 0; k--, y += H) man(!topWhite, (prisonerOfficers >> k) & 1, y);
        for (let k = own - 1; k >= 0; k--, y += H) man(topWhite, (ownOfficers >> k) & 1, y);
        if (ownOfficers & 1) { // the commander is an officer: a small crown on top
            const crown = B.MeshBuilder.CreateTorus('lasca-crown', { diameter: 0.3, thickness: 0.05, tessellation: 28 }, this.scene);
            crown.position.y = y + 0.03; crown.material = gold; crown.parent = root;
            for (let i = 0; i < 5; i++) {
                const a = (i / 5) * Math.PI * 2;
                const spike = B.MeshBuilder.CreateCylinder('lasca-spike', { diameterTop: 0, diameterBottom: 0.06, height: 0.09, tessellation: 8 }, this.scene);
                spike.position.set(Math.cos(a) * 0.15, y + 0.08, Math.sin(a) * 0.15);
                spike.material = gold; spike.parent = root;
            }
        }
        return root;
    }

    pulucStack(owner, variant) {
        const n = parseInt(variant, 10) || 0;
        const own = Math.floor(n / 8), prisoners = n % 8;
        if (!own) return null;
        const B = this.B;
        const root = this.root(`puluc-${owner}-${n}`);
        const mine = this.mats.plastic(this.ownerHex(owner), { gloss: 0.6 });
        const theirs = this.mats.plastic(this.ownerHex(owner === 1 ? 2 : 1), { gloss: 0.6 });
        const disc = (mat, y, k) => {
            const d = B.MeshBuilder.CreateCylinder('puluc-warrior', { diameterTop: 0.5, diameterBottom: 0.56, height: 0.14, tessellation: 24 }, this.scene);
            d.position.set(Math.sin(k * 2.1) * 0.03, y, Math.cos(k * 2.1) * 0.03);
            d.material = mat; d.parent = root;
            return d;
        };
        let y = 0.07, k = 0;
        for (let i = 0; i < prisoners; i++, k++) { disc(theirs, y, k); y += 0.15; }
        for (let i = 0; i < own; i++, k++) {
            const d = disc(mine, y, k); y += 0.15;
            if (i === own - 1) { // a carved face on the top warrior
                const eye = this.mats.plastic('#1a120c', { gloss: 0.3 });
                for (const x of [-0.09, 0.09]) {
                    const e = B.MeshBuilder.CreateCylinder('puluc-eye', { diameter: 0.07, height: 0.02, tessellation: 10 }, this.scene);
                    e.position.set(x, 0.075, -0.06); e.material = eye; e.parent = d;
                }
            }
        }
        return root;
    }

    /** Puluc's four corn kernels as thrown (variant: the marks as a bit mask + 1). A marked kernel shows a burnt spot. */
    cornKernels(variant) {
        const mask = (parseInt(variant, 10) || 0) - 1;
        if (mask < 0) return null;
        const B = this.B;
        const root = this.root(`puluc-kernels-${mask}`);
        const kernel = this.mats.plastic('#f2c43a', { gloss: 0.7 });
        const burnt = this.mats.plastic('#2a1a0e', { gloss: 0.3 });
        const spots = [[-0.45, -0.1], [-0.12, 0.22], [0.2, -0.18], [0.5, 0.15]];
        spots.forEach(([x, z], k) => {
            const b = B.MeshBuilder.CreateSphere('puluc-kernel', { diameter: 0.3, segments: 12 }, this.scene);
            b.scaling.set(1.05, 0.55, 1.25);
            b.position.set(x, 0.08, z);
            b.rotation.y = k * 1.9 + 0.3;
            b.material = kernel; b.parent = root;
            if ((mask >> k) & 1) {
                const d = B.MeshBuilder.CreateCylinder('puluc-mark', { diameter: 0.16, height: 0.02, tessellation: 14 }, this.scene);
                d.position.y = 0.15; d.material = burnt; d.parent = b;
            }
        });
        return root;
    }

    /** Patolli's five beans as thrown (variant: the marks as a bit mask + 1). A marked bean shows a white dot. */
    patolliBeans(variant) {
        const mask = (parseInt(variant, 10) || 0) - 1;
        if (mask < 0) return null;
        const B = this.B;
        const root = this.root(`patolli-beans-${mask}`);
        const bean = this.mats.plastic('#4a2414', { gloss: 0.75 });
        const dot = this.mats.plastic('#fbf4e4', { gloss: 0.6, emissive: 0.2 });
        const spots = [[-0.55, -0.1], [-0.2, 0.25], [0.15, -0.2], [0.5, 0.18], [0.05, 0.55]];
        spots.forEach(([x, z], k) => {
            const b = B.MeshBuilder.CreateSphere('patolli-bean', { diameter: 0.34, segments: 14 }, this.scene);
            b.scaling.set(1.25, 0.6, 0.8);
            b.position.set(x, 0.1, z);
            b.rotation.y = k * 1.7 + 0.4;
            b.material = bean; b.parent = root;
            if ((mask >> k) & 1) {
                const d = B.MeshBuilder.CreateCylinder('patolli-mark', { diameter: 0.13, height: 0.02, tessellation: 14 }, this.scene);
                d.position.y = 0.17; d.material = dot; d.parent = b;
            }
        });
        return root;
    }

    /** Six cowrie shells as thrown (variant: shells mouth up + 1). Mouth-up shells show their toothed slit. */
    cowries(variant) {
        const up = (parseInt(variant, 10) || 0) - 1;
        if (up < 0) return null;
        const B = this.B;
        const root = this.root(`cowries-${variant}`);
        const shell = this.mats.plastic('#f4ead2', { gloss: 0.9 });
        const back = this.mats.plastic('#d9b98a', { gloss: 0.8 });
        const slit = this.mats.plastic('#4a3426', { gloss: 0.3 });
        const spots = [[-0.42, -0.2], [0, -0.32], [0.4, -0.18], [-0.36, 0.24], [0.06, 0.18], [0.42, 0.3]];
        spots.forEach(([x, z], k) => {
            const mouthUp = k < up;
            const body = B.MeshBuilder.CreateSphere('cowrie', { diameter: 0.34, segments: 14 }, this.scene);
            body.scaling.set(0.72, 0.42, 1);
            body.position.set(x, 0.07, z);
            body.rotation.y = (k * 1.3) % Math.PI;
            body.material = mouthUp ? shell : back;
            body.parent = root;
            if (mouthUp) {
                const groove = B.MeshBuilder.CreateBox('cowrie-slit', { width: 0.03, height: 0.02, depth: 0.26 }, this.scene);
                groove.position.y = 0.18; groove.material = slit; groove.parent = body;
            } else {
                const ridge = B.MeshBuilder.CreateSphere('cowrie-spots', { diameter: 0.22, segments: 8 }, this.scene);
                ridge.scaling.set(0.8, 0.3, 1); ridge.position.y = 0.12; ridge.material = this.mats.plastic('#b08a5a', { gloss: 0.7 }); ridge.parent = body;
            }
        });
        return root;
    }

    /** The Rainbow Trail card just drawn, face up (variant: card + 1): one or two blobs of colour, or a landmark. */
    trailCard(variant) {
        const card = (parseInt(variant, 10) || 0) - 1;
        if (card < 0) return null;
        const B = this.B;
        const root = this.root(`rt-card-${card}`);
        const face = this.mats.canvas(`rt-card-${card}`, 356, 256, (ctx) => {
            const w = 256, h = 356;
            this.cardUpright(ctx);
            ctx.fillStyle = '#fffdf6'; ctx.fillRect(0, 0, w, h);
            ctx.strokeStyle = '#d9cbb0'; ctx.lineWidth = 10; ctx.strokeRect(8, 8, w - 16, h - 16);
            if (card >= 12) {
                const name = Object.values(RAINBOW.landmarks)[card - 12];
                ctx.font = '120px "Segoe UI Emoji", sans-serif'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
                ctx.fillText(['🌉', '🌬️', '🌳'][card - 12], w / 2, h * 0.42);
                ctx.fillStyle = '#5d4037'; ctx.font = '800 30px "Segoe UI", system-ui, sans-serif';
                ctx.fillText(name, w / 2, h * 0.8);
                return;
            }
            ctx.fillStyle = RAINBOW.colours[card % 6];
            const blobs = card >= 6 ? [h * 0.3, h * 0.7] : [h / 2];
            for (const y of blobs) { ctx.beginPath(); ctx.arc(w / 2, y, card >= 6 ? 62 : 86, 0, Math.PI * 2); ctx.fill(); }
        }, { gloss: 0.3 });
        const slab = B.MeshBuilder.CreateBox('rt-card', { width: 0.9, height: 0.03, depth: 1.25, faceUV: this.cardUV() }, this.scene);
        slab.position.y = 0.015; slab.rotation.y = -0.08;
        slab.material = face; slab.parent = root;
        return root;
    }

    /** Knockabout's card in hand, face up (variant: card + 1): a big number or sign and the card's name. */
    knockCard(variant) {
        const card = (parseInt(variant, 10) || 0) - 1;
        if (card < 0 || card > 10) return null;
        const B = this.B;
        const signs = ['GO', '2', '3', '−4', '5', '7', '8', '10', '⇄', '12', '!'];
        const names = ['Launch', 'Two', 'Three', 'Back Four', 'Five', 'Split Seven', 'Eight', 'Ten or Back One', 'Trade Places', 'Twelve', 'Knock!'];
        const inks = ['#2e7d32', '#1565c0', '#1565c0', '#c62828', '#1565c0', '#6a1b9a', '#1565c0', '#ef6c00', '#00838f', '#1565c0', '#d32f2f'];
        const root = this.root(`knock-card-${card}`);
        const face = this.mats.canvas(`knock-card-${card}`, 356, 256, (ctx) => {
            const w = 256, h = 356;
            this.cardUpright(ctx);
            ctx.fillStyle = '#fbfcfd'; ctx.fillRect(0, 0, w, h);
            ctx.strokeStyle = inks[card]; ctx.lineWidth = 14; ctx.strokeRect(10, 10, w - 20, h - 20);
            ctx.fillStyle = inks[card]; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
            ctx.font = `900 ${signs[card].length > 2 ? 104 : 140}px "Segoe UI", system-ui, sans-serif`;
            ctx.fillText(signs[card], w / 2, h * 0.44);
            ctx.font = '800 27px "Segoe UI", system-ui, sans-serif';
            ctx.fillText(names[card], w / 2, h * 0.83);
        }, { gloss: 0.3 });
        const slab = B.MeshBuilder.CreateBox('knock-card', { width: 1.1, height: 0.03, depth: 1.5, faceUV: this.cardUV() }, this.scene);
        slab.position.y = 0.015; slab.rotation.y = 0.06;
        slab.material = face; slab.parent = root;
        return root;
    }

    /** Knockabout's face-down pile (cards left): a stack with a starburst on its back. */
    knockPile(variant) {
        const left = parseInt(variant, 10) || 0;
        if (left <= 0) return null;
        const B = this.B;
        const root = this.root(`knock-pile-${left}`);
        const back = this.mats.canvas('knock-card-back', 356, 256, (ctx) => {
            const w = 256, h = 356;
            this.cardUpright(ctx);
            ctx.fillStyle = '#263238'; ctx.fillRect(0, 0, w, h);
            ctx.fillStyle = '#ffca28';
            ctx.beginPath();
            for (let k = 0; k < 24; k++) {
                const a = k * Math.PI / 12, r = k % 2 ? 46 : 100;
                ctx.lineTo(w / 2 + Math.cos(a) * r, h / 2 + Math.sin(a) * r);
            }
            ctx.closePath(); ctx.fill();
            ctx.fillStyle = '#d32f2f'; ctx.font = '900 64px "Segoe UI", system-ui, sans-serif';
            ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.fillText('!', w / 2, h / 2 + 4);
            ctx.strokeStyle = '#eceff1'; ctx.lineWidth = 10; ctx.strokeRect(8, 8, w - 16, h - 16);
        }, { gloss: 0.35 });
        const height = 0.04 + left * 0.007;
        const stack = B.MeshBuilder.CreateBox('knock-pile', { width: 1.1, height, depth: 1.5, faceUV: this.cardUV() }, this.scene);
        stack.position.y = height / 2;
        stack.material = back; stack.parent = root;
        return root;
    }

    /** The face-down pile (variant: cards left): a stack that shrinks as it is drawn. */
    cardPile(variant) {
        const left = parseInt(variant, 10) || 0;
        if (left <= 0) return null;
        const B = this.B;
        const root = this.root(`rt-pile-${left}`);
        const back = this.mats.canvas('rt-card-back', 356, 256, (ctx) => {
            const w = 256, h = 356;
            this.cardUpright(ctx);
            ctx.fillStyle = '#fffdf6'; ctx.fillRect(0, 0, w, h);
            RAINBOW.colours.forEach((c, k) => {
                ctx.strokeStyle = c; ctx.lineWidth = 16;
                ctx.beginPath(); ctx.arc(w / 2, h * 0.68, 104 - k * 16, Math.PI, 0); ctx.stroke();
            });
            ctx.strokeStyle = '#d9cbb0'; ctx.lineWidth = 10; ctx.strokeRect(8, 8, w - 16, h - 16);
        }, { gloss: 0.3 });
        const height = 0.04 + left * 0.006;
        const stack = B.MeshBuilder.CreateBox('rt-pile', { width: 0.9, height, depth: 1.25, faceUV: this.cardUV() }, this.scene);
        stack.position.y = height / 2;
        stack.material = back; stack.parent = root;
        return root;
    }

    /** Box UVs that put the whole texture on the top face and a thin strip of it on the sides. */
    cardUV() {
        const B = this.B, edge = new B.Vector4(0, 0, 0.02, 0.02);
        return [edge, edge, edge, edge, new B.Vector4(1, 1, 0, 0), edge];
    }

    /** A classic turned playing pawn: round base, tapered body, collar and ball head. */
    racePawn(owner) {
        const B = this.B;
        const hex = this.ownerHex(owner);
        const mat = this.mats.plastic(hex, { gloss: 0.8, emissive: 0.08 });
        const root = this.root(`sl-pawn-${owner}`);
        this.lathe('sl-pawn', [[0, 0], [0.2, 0], [0.21, 0.04], [0.17, 0.08], [0.1, 0.3], [0.13, 0.33], [0.13, 0.35], [0.07, 0.37], [0, 0.37]], mat, root, 32);
        const head = B.MeshBuilder.CreateSphere('sl-head', { diameter: 0.2, segments: 16 }, this.scene);
        head.position.y = 0.44;
        head.material = mat; head.parent = root;
        return root;
    }

    // Fox and Geese ----------------------------------------------------------

    /** A base in the side's colour, so the sides read at a glance whatever colours are picked. */
    huntBase(owner, root) {
        const base = this.B.MeshBuilder.CreateCylinder('hunt-base', { diameter: 0.62, height: 0.06, tessellation: 32 }, this.scene);
        base.position.y = 0.03;
        base.material = this.mats.plastic(this.ownerHex(owner), { gloss: 0.6 });
        base.parent = root;
    }

    /** A white goose looking up the board (+z), with an orange beak. */
    goose(owner) {
        const B = this.B;
        const root = this.root(`goose-${owner}`);
        this.huntBase(owner, root);
        const white = this.mats.plastic('#f4f1ea', { gloss: 0.5 });
        const orange = this.mats.plastic('#f08a24', { gloss: 0.6 });
        const body = B.MeshBuilder.CreateSphere('goose-body', { diameter: 0.5, segments: 16 }, this.scene);
        body.scaling.set(0.8, 0.62, 1.05); body.position.set(0, 0.24, -0.03);
        body.material = white; body.parent = root;
        const tail = B.MeshBuilder.CreateCylinder('goose-tail', { diameterTop: 0, diameterBottom: 0.2, height: 0.18, tessellation: 12 }, this.scene);
        tail.rotation.x = -Math.PI / 2 - 0.5; tail.position.set(0, 0.3, -0.3);
        tail.material = white; tail.parent = root;
        const neck = B.MeshBuilder.CreateCylinder('goose-neck', { diameterTop: 0.08, diameterBottom: 0.12, height: 0.32, tessellation: 12 }, this.scene);
        neck.rotation.x = 0.35; neck.position.set(0, 0.46, 0.15);
        neck.material = white; neck.parent = root;
        const head = B.MeshBuilder.CreateSphere('goose-head', { diameter: 0.15, segments: 12 }, this.scene);
        head.scaling.set(0.9, 0.9, 1.15); head.position.set(0, 0.62, 0.22);
        head.material = white; head.parent = root;
        const beak = B.MeshBuilder.CreateCylinder('goose-beak', { diameterTop: 0.01, diameterBottom: 0.07, height: 0.14, tessellation: 10 }, this.scene);
        beak.rotation.x = Math.PI / 2; beak.position.set(0, 0.6, 0.34);
        beak.material = orange; beak.parent = root;
        const eye = this.mats.plastic('#151515', { gloss: 1 });
        for (const side of [-1, 1]) {
            const e = B.MeshBuilder.CreateSphere('goose-eye', { diameter: 0.03, segments: 6 }, this.scene);
            e.position.set(side * 0.06, 0.64, 0.26); e.material = eye; e.parent = root;
        }
        return root;
    }

    /** A red fox sitting up, facing the flock (−z), with a white-tipped brush. */
    fox(owner) {
        const B = this.B;
        const root = this.root(`fox-${owner}`);
        this.huntBase(owner, root);
        const red = this.mats.plastic('#d4621f', { gloss: 0.45 });
        const cream = this.mats.plastic('#f6ead6', { gloss: 0.45 });
        const dark = this.mats.plastic('#2a1a10', { gloss: 0.6 });
        const body = B.MeshBuilder.CreateSphere('fox-body', { diameter: 0.5, segments: 16 }, this.scene);
        body.scaling.set(0.75, 1.05, 0.8); body.position.set(0, 0.32, 0.04);
        body.material = red; body.parent = root;
        const chest = B.MeshBuilder.CreateSphere('fox-chest', { diameter: 0.3, segments: 12 }, this.scene);
        chest.scaling.set(0.8, 1.1, 0.5); chest.position.set(0, 0.36, -0.12);
        chest.material = cream; chest.parent = root;
        const head = B.MeshBuilder.CreateSphere('fox-head', { diameter: 0.3, segments: 16 }, this.scene);
        head.scaling.set(1, 0.85, 0.95); head.position.set(0, 0.66, -0.02);
        head.material = red; head.parent = root;
        const snout = B.MeshBuilder.CreateCylinder('fox-snout', { diameterTop: 0.03, diameterBottom: 0.15, height: 0.2, tessellation: 12 }, this.scene);
        snout.rotation.x = -Math.PI / 2; snout.position.set(0, 0.62, -0.2);
        snout.material = cream; snout.parent = root;
        const nose = B.MeshBuilder.CreateSphere('fox-nose', { diameter: 0.045, segments: 8 }, this.scene);
        nose.position.set(0, 0.62, -0.3); nose.material = dark; nose.parent = root;
        for (const side of [-1, 1]) {
            const ear = B.MeshBuilder.CreateCylinder('fox-ear', { diameterTop: 0, diameterBottom: 0.11, height: 0.16, tessellation: 4 }, this.scene);
            ear.position.set(side * 0.08, 0.83, 0); ear.rotation.z = -side * 0.25;
            ear.material = dark; ear.parent = root;
            const eye = B.MeshBuilder.CreateSphere('fox-eye', { diameter: 0.035, segments: 6 }, this.scene);
            eye.position.set(side * 0.06, 0.7, -0.14); eye.material = dark; eye.parent = root;
        }
        // The brush curls round the feet.
        const path = [];
        for (let k = 0; k <= 12; k++) {
            const a = -0.3 + k / 12 * 2.2;
            path.push(new B.Vector3(Math.sin(a) * 0.3, 0.08 + k * 0.004, Math.cos(a) * 0.3));
        }
        const tail = B.MeshBuilder.CreateTube('fox-tail', { path, tessellation: 12, radiusFunction: (i, d) => 0.04 + Math.sin(i / 12 * Math.PI) * 0.07, cap: B.Mesh.CAP_ALL }, this.scene);
        tail.material = red; tail.parent = root;
        const tip = B.MeshBuilder.CreateSphere('fox-tail-tip', { diameter: 0.1, segments: 8 }, this.scene);
        tip.position.copyFrom(path[path.length - 1]); tip.material = cream; tip.parent = root;
        return root;
    }

    // Hare and Hounds -----------------------------------------------------------

    /** A tan-and-white hound with long ears, nose down and running towards the hare (+x). */
    hound(owner) {
        const B = this.B;
        const root = this.root(`hound-${owner}`);
        this.huntBase(owner, root);
        const tan = this.mats.plastic('#b9773a', { gloss: 0.45 });
        const white = this.mats.plastic('#f2ece2', { gloss: 0.45 });
        const dark = this.mats.plastic('#2a1a10', { gloss: 0.6 });
        const body = B.MeshBuilder.CreateSphere('hound-body', { diameter: 0.5, segments: 16 }, this.scene);
        body.scaling.set(1.1, 0.62, 0.6); body.position.set(-0.04, 0.34, 0);
        body.material = tan; body.parent = root;
        const belly = B.MeshBuilder.CreateSphere('hound-belly', { diameter: 0.4, segments: 12 }, this.scene);
        belly.scaling.set(1.1, 0.5, 0.62); belly.position.set(-0.02, 0.27, 0);
        belly.material = white; belly.parent = root;
        for (const [x, z] of [[0.15, 0.09], [0.15, -0.09], [-0.2, 0.09], [-0.2, -0.09]]) {
            const leg = B.MeshBuilder.CreateCylinder('hound-leg', { diameter: 0.07, height: 0.26, tessellation: 8 }, this.scene);
            leg.position.set(x, 0.16, z); leg.material = white; leg.parent = root;
        }
        const head = B.MeshBuilder.CreateSphere('hound-head', { diameter: 0.24, segments: 14 }, this.scene);
        head.position.set(0.28, 0.5, 0); head.material = tan; head.parent = root;
        const muzzle = B.MeshBuilder.CreateCylinder('hound-muzzle', { diameterTop: 0.09, diameterBottom: 0.13, height: 0.18, tessellation: 12 }, this.scene);
        muzzle.rotation.z = -Math.PI / 2 - 0.3; muzzle.position.set(0.42, 0.45, 0);
        muzzle.material = white; muzzle.parent = root;
        const nose = B.MeshBuilder.CreateSphere('hound-nose', { diameter: 0.06, segments: 8 }, this.scene);
        nose.position.set(0.51, 0.42, 0); nose.material = dark; nose.parent = root;
        for (const side of [-1, 1]) {
            const ear = B.MeshBuilder.CreateBox('hound-ear', { width: 0.1, height: 0.2, depth: 0.03 }, this.scene);
            ear.position.set(0.25, 0.43, side * 0.12); ear.rotation.x = side * 0.2;
            ear.material = dark; ear.parent = root;
            const eye = B.MeshBuilder.CreateSphere('hound-eye', { diameter: 0.03, segments: 6 }, this.scene);
            eye.position.set(0.37, 0.53, side * 0.06); eye.material = dark; eye.parent = root;
        }
        const tail = B.MeshBuilder.CreateCylinder('hound-tail', { diameterTop: 0.02, diameterBottom: 0.06, height: 0.26, tessellation: 8 }, this.scene);
        tail.rotation.z = 0.7; tail.position.set(-0.36, 0.5, 0);
        tail.material = white; tail.parent = root;
        return root;
    }

    /** A brown hare sitting up, long ears raised, looking back at the hounds (−x). */
    hare(owner) {
        const B = this.B;
        const root = this.root(`hare-${owner}`);
        this.huntBase(owner, root);
        const brown = this.mats.plastic('#9a6b3f', { gloss: 0.4 });
        const cream = this.mats.plastic('#efe2c8', { gloss: 0.4 });
        const dark = this.mats.plastic('#1e140c', { gloss: 0.6 });
        const body = B.MeshBuilder.CreateSphere('hare-body', { diameter: 0.5, segments: 16 }, this.scene);
        body.scaling.set(0.95, 0.85, 0.7); body.position.set(0.04, 0.27, 0);
        body.material = brown; body.parent = root;
        const head = B.MeshBuilder.CreateSphere('hare-head', { diameter: 0.25, segments: 14 }, this.scene);
        head.scaling.set(1.15, 0.95, 0.9); head.position.set(-0.13, 0.5, 0);
        head.material = brown; head.parent = root;
        const scut = B.MeshBuilder.CreateSphere('hare-tail', { diameter: 0.12, segments: 8 }, this.scene);
        scut.position.set(0.28, 0.26, 0); scut.material = cream; scut.parent = root;
        for (const side of [-1, 1]) {
            const ear = B.MeshBuilder.CreateSphere('hare-ear', { diameter: 0.1, segments: 10 }, this.scene);
            ear.scaling.set(0.8, 3.3, 0.4); ear.position.set(-0.08, 0.76, side * 0.06); ear.rotation.x = side * 0.18; ear.rotation.z = 0.2;
            ear.material = brown; ear.parent = root;
            const tip = B.MeshBuilder.CreateSphere('hare-ear-tip', { diameter: 0.06, segments: 8 }, this.scene);
            tip.position.set(-0.04, 0.92, side * 0.09); tip.material = dark; tip.parent = root;
            const eye = B.MeshBuilder.CreateSphere('hare-eye', { diameter: 0.045, segments: 8 }, this.scene);
            eye.position.set(-0.2, 0.53, side * 0.09); eye.material = dark; eye.parent = root;
            const foot = B.MeshBuilder.CreateSphere('hare-foot', { diameter: 0.12, segments: 8 }, this.scene);
            foot.scaling.set(2, 0.6, 0.8); foot.position.set(0.02, 0.06, side * 0.13); foot.material = brown; foot.parent = root;
        }
        const nose = B.MeshBuilder.CreateSphere('hare-nose', { diameter: 0.04, segments: 6 }, this.scene);
        nose.position.set(-0.28, 0.48, 0); nose.material = cream; nose.parent = root;
        return root;
    }

    // Bagh Chal ----------------------------------------------------------------

    /** A striped tiger crouched to spring, facing down the board (−z), on a base in its side's colour. */
    tiger(owner) {
        const B = this.B;
        const root = this.root(`tiger-${owner}`);
        this.huntBase(owner, root);
        const fur = this.mats.canvas('tiger-fur', 256, 256, (ctx, w) => {
            ctx.fillStyle = '#e07a1f'; ctx.fillRect(0, 0, w, w);
            ctx.fillStyle = '#1d120a';
            for (let k = 0; k < 9; k++) {
                const x = k * w / 9 + 6;
                ctx.beginPath(); ctx.moveTo(x, 0); ctx.quadraticCurveTo(x + 14, w * 0.25, x + 3, w * 0.5); ctx.quadraticCurveTo(x + 12, w * 0.7, x + 2, w);
                ctx.lineTo(x + 9, w); ctx.quadraticCurveTo(x + 18, w * 0.7, x + 9, w * 0.5); ctx.quadraticCurveTo(x + 20, w * 0.25, x + 8, 0); ctx.fill();
            }
        }, { gloss: 0.35 });
        const cream = this.mats.plastic('#f5ead8', { gloss: 0.4 });
        const dark = this.mats.plastic('#1d120a', { gloss: 0.6 });
        const body = B.MeshBuilder.CreateSphere('tiger-body', { diameter: 0.5, segments: 16 }, this.scene);
        body.scaling.set(0.72, 0.6, 1.2); body.position.set(0, 0.23, 0.06);
        body.material = fur; body.parent = root;
        const head = B.MeshBuilder.CreateSphere('tiger-head', { diameter: 0.3, segments: 16 }, this.scene);
        head.scaling.set(1.05, 0.9, 0.95); head.position.set(0, 0.36, -0.27);
        head.material = fur; head.parent = root;
        const muzzle = B.MeshBuilder.CreateSphere('tiger-muzzle', { diameter: 0.15, segments: 12 }, this.scene);
        muzzle.scaling.set(1.2, 0.75, 0.8); muzzle.position.set(0, 0.31, -0.39);
        muzzle.material = cream; muzzle.parent = root;
        const nose = B.MeshBuilder.CreateSphere('tiger-nose', { diameter: 0.045, segments: 8 }, this.scene);
        nose.position.set(0, 0.34, -0.45); nose.material = dark; nose.parent = root;
        for (const side of [-1, 1]) {
            const ear = B.MeshBuilder.CreateSphere('tiger-ear', { diameter: 0.09, segments: 8 }, this.scene);
            ear.scaling.set(1, 1, 0.5); ear.position.set(side * 0.1, 0.49, -0.24);
            ear.material = dark; ear.parent = root;
            const eye = B.MeshBuilder.CreateSphere('tiger-eye', { diameter: 0.035, segments: 6 }, this.scene);
            eye.position.set(side * 0.065, 0.4, -0.39); eye.material = this.mats.plastic('#e8d44a', { gloss: 1 }); eye.parent = root;
            for (const z of [-0.12, 0.28]) {
                const leg = B.MeshBuilder.CreateCylinder('tiger-leg', { diameter: 0.09, height: 0.16, tessellation: 10 }, this.scene);
                leg.position.set(side * 0.13, 0.1, z); leg.material = fur; leg.parent = root;
            }
        }
        const path = [0, 1, 2, 3, 4, 5, 6].map(k => new B.Vector3(Math.sin(k * 0.5) * 0.08, 0.22 + k * 0.035, 0.36 + k * 0.035));
        const tail = B.MeshBuilder.CreateTube('tiger-tail', { path, radius: 0.03, tessellation: 8, cap: B.Mesh.CAP_ALL }, this.scene);
        tail.material = fur; tail.parent = root;
        return root;
    }

    /** A white goat with small curved horns and a beard, facing up the board (+z). */
    goat(owner) {
        const B = this.B;
        const root = this.root(`goat-${owner}`);
        this.huntBase(owner, root);
        const coat = this.mats.plastic('#f2eee6', { gloss: 0.35 });
        const horn = this.mats.plastic('#8a7458', { gloss: 0.5 });
        const dark = this.mats.plastic('#2a2018', { gloss: 0.6 });
        const body = B.MeshBuilder.CreateSphere('goat-body', { diameter: 0.42, segments: 14 }, this.scene);
        body.scaling.set(0.75, 0.68, 1.15); body.position.set(0, 0.3, -0.04);
        body.material = coat; body.parent = root;
        for (const sx of [-1, 1]) for (const z of [-0.16, 0.1]) {
            const leg = B.MeshBuilder.CreateCylinder('goat-leg', { diameter: 0.06, height: 0.2, tessellation: 8 }, this.scene);
            leg.position.set(sx * 0.09, 0.12, z); leg.material = coat; leg.parent = root;
        }
        const head = B.MeshBuilder.CreateSphere('goat-head', { diameter: 0.18, segments: 12 }, this.scene);
        head.scaling.set(0.85, 0.9, 1.2); head.position.set(0, 0.47, 0.2);
        head.material = coat; head.parent = root;
        const beard = B.MeshBuilder.CreateCylinder('goat-beard', { diameterTop: 0.05, diameterBottom: 0, height: 0.09, tessellation: 8 }, this.scene);
        beard.position.set(0, 0.37, 0.27); beard.material = coat; beard.parent = root;
        for (const side of [-1, 1]) {
            const path = [0, 1, 2, 3, 4].map(k => new B.Vector3(side * (0.04 + k * 0.012), 0.53 + k * 0.03 - k * k * 0.004, 0.17 - k * 0.03));
            const h = B.MeshBuilder.CreateTube('goat-horn', { path, radiusFunction: (i) => 0.022 * (1 - i / 5), tessellation: 8, cap: B.Mesh.CAP_START }, this.scene);
            h.material = horn; h.parent = root;
            const ear = B.MeshBuilder.CreateSphere('goat-ear', { diameter: 0.07, segments: 6 }, this.scene);
            ear.scaling.set(1.4, 0.4, 0.7); ear.position.set(side * 0.1, 0.48, 0.17); ear.material = coat; ear.parent = root;
            const eye = B.MeshBuilder.CreateSphere('goat-eye', { diameter: 0.025, segments: 6 }, this.scene);
            eye.position.set(side * 0.055, 0.5, 0.28); eye.material = dark; eye.parent = root;
        }
        return root;
    }

    // Hnefatafl ---------------------------------------------------------------

    /** Turned wooden warriors: attackers wear a pointed helm, defenders carry a round shield. */
    taflPiece(piece, owner) {
        const B = this.B;
        const hex = this.ownerHex(owner);
        const body = this.mats.plastic(hex, { gloss: 0.55 });
        const trim = this.mats.plastic(mixHex(hex, '#000000', 0.35), { gloss: 0.6 });
        const root = this.root(`tafl-${piece}-${owner}`);
        const king = piece === 'King';
        const s = king ? 1.25 : 1;
        this.lathe('tafl-body', [[0, 0], [0.3, 0], [0.31, 0.05], [0.24, 0.1], [0.18, 0.3], [0.2, 0.42], [0.13, 0.48], [0, 0.49]].map(([r, y]) => [r * s, y * s]), body, root);
        const head = B.MeshBuilder.CreateSphere('tafl-head', { diameter: 0.24 * s, segments: 16 }, this.scene);
        head.position.y = 0.58 * s;
        head.material = body; head.parent = root;
        if (king) {
            const crown = B.MeshBuilder.CreateCylinder('crown', { diameterTop: 0.3, diameterBottom: 0.26, height: 0.12, tessellation: 24 }, this.scene);
            crown.position.y = 0.78;
            crown.material = this.mats.metal('#e8b931'); crown.parent = root;
            for (let i = 0; i < 6; i++) {
                const a = (i / 6) * Math.PI * 2;
                const spike = B.MeshBuilder.CreateCylinder('crown-spike', { diameterTop: 0, diameterBottom: 0.07, height: 0.1, tessellation: 8 }, this.scene);
                spike.position.set(Math.cos(a) * 0.13, 0.88, Math.sin(a) * 0.13);
                spike.material = crown.material; spike.parent = root;
            }
        } else if (owner === 1) {
            const helm = B.MeshBuilder.CreateCylinder('helm', { diameterTop: 0, diameterBottom: 0.27, height: 0.2, tessellation: 20 }, this.scene);
            helm.position.y = 0.7;
            helm.material = trim; helm.parent = root;
        } else {
            const shield = B.MeshBuilder.CreateCylinder('shield', { diameter: 0.32, height: 0.04, tessellation: 24 }, this.scene);
            shield.rotation.x = Math.PI / 2;
            shield.position.set(0, 0.3, -0.21);
            shield.material = trim; shield.parent = root;
            const boss = B.MeshBuilder.CreateSphere('boss', { diameter: 0.08, segments: 8 }, this.scene);
            boss.position.set(0, 0.3, -0.24);
            boss.material = this.mats.metal('#c0c6cf'); boss.parent = root;
        }
        return root;
    }

    // Xiangqi and Janggi ---------------------------------------------------------

    /**
     * A wooden disc with its character on top: round and all one size for Xiangqi; octagonal and
     * sized by rank for Janggi. The character keeps the traditional colours (Xiangqi red and black,
     * Janggi green and red); a thin rim in the player's colour ties it to the chosen colours.
     */
    palacePiece(game, piece, owner) {
        const B = this.B;
        const janggi = game === 'Janggi';
        const glyph = palaceGlyph(game, piece, owner);
        const ink = janggi ? (owner === 1 ? '#13734f' : '#b3261e') : (owner === 1 ? '#b3261e' : '#1c1a1a');
        const radius = !janggi ? 0.4 : piece === 'King' ? 0.46 : piece === 'Advisor' || piece === 'Pawn' ? 0.31 : 0.39;
        const sides = janggi ? 8 : 40;
        const height = janggi ? 0.16 : 0.2;
        const root = this.root(`${game}-${piece}-${owner}`);

        const body = B.MeshBuilder.CreateCylinder('palace-body', { diameter: radius * 2, height, tessellation: sides }, this.scene);
        body.position.y = height / 2;
        body.material = this.mats.wood('palace-wood', '#e9d3a6', '#c4a26c', 159, 0.45);
        body.parent = root;
        if (janggi) body.rotation.y = Math.PI / 8; // a flat edge towards each side

        const face = B.MeshBuilder.CreateDisc('palace-face', { radius: radius * 0.9, tessellation: sides }, this.scene);
        face.rotation.x = Math.PI / 2;
        if (janggi) face.rotation.y = Math.PI / 8;
        face.position.y = height + 0.002;
        face.material = this.mats.canvas(`palace-${game}-${glyph}-${ink}`, 256, 256, (ctx, w) => {
            drawWoodGrain(ctx, w, '#f1dfb8', '#cfb07a', 161, 60);
            ctx.strokeStyle = ink; ctx.lineWidth = 10;
            ctx.beginPath();
            if (janggi) {
                for (let k = 0; k < 8; k++) {
                    const a = (k + 0.5) / 8 * Math.PI * 2;
                    ctx.lineTo(w / 2 + Math.cos(a) * w * 0.42, w / 2 + Math.sin(a) * w * 0.42);
                }
                ctx.closePath();
            } else ctx.arc(w / 2, w / 2, w * 0.42, 0, Math.PI * 2);
            ctx.stroke();
            ctx.fillStyle = ink;
            ctx.font = `${Math.round(w * 0.56)}px 'KaiTi', 'STKaiti', 'BiauKai', 'Noto Serif SC', 'Noto Serif CJK SC', 'Batang', 'SimSun', serif`;
            ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
            ctx.fillText(glyph, w / 2, w / 2 + w * 0.03);
        }, { gloss: 0.35 });
        face.parent = root;

        const rim = B.MeshBuilder.CreateTorus('palace-rim', { diameter: radius * 2, thickness: 0.035, tessellation: sides === 8 ? 8 : 48 }, this.scene);
        rim.position.y = 0.03;
        if (janggi) rim.rotation.y = Math.PI / 8;
        rim.material = this.mats.plastic(this.ownerHex(owner), { gloss: 0.7 });
        rim.parent = root;
        return root;
    }

    // Shogi ------------------------------------------------------------------

    /**
     * A five-sided wooden koma pointing at the opponent, sized by rank, its character in black, or in
     * red once promoted. variant: '1' promoted, or 'h<n>' for n held in hand (a count beside it).
     */
    shogiPiece(piece, owner, variant) {
        const B = this.B;
        const inHand = variant.startsWith('h');
        const held = inHand ? parseInt(variant.slice(1), 10) || 0 : 0;
        const promoted = variant === '1';
        const glyph = shogiGlyph(piece, owner, promoted);
        const w = { King: 0.8, Rook: 0.76, Bishop: 0.76, Gold: 0.72, Silver: 0.72, Knight: 0.68, Lance: 0.64, Pawn: 0.62 }[piece] ?? 0.66;
        const h = w * 1.12, thick = w * 0.24;
        const root = this.root(`shogi-${piece}-${owner}-${variant}`);
        const spin = new B.TransformNode('koma', this.scene);
        spin.parent = root;
        if (owner === 2) spin.rotation.y = Math.PI; // White's pieces point down the board

        const shape = [[-w / 2, -h / 2], [w / 2, -h / 2], [w * 0.4, h * 0.22], [0, h / 2], [-w * 0.4, h * 0.22]]
            .map(([x, z]) => new B.Vector3(x, 0, z));
        const body = B.MeshBuilder.ExtrudePolygon('koma-body', { shape, depth: thick }, this.scene, window.earcut);
        body.position.y = thick;
        body.material = this.mats.wood('koma-wood', '#f0cf8e', '#c99a55', 921, 0.4);
        body.parent = spin;

        const face = B.MeshBuilder.CreateGround('koma-face', { width: w * 0.9, height: h * 0.9 }, this.scene);
        face.position.y = thick + 0.002;
        face.position.z = -h * 0.04;
        face.material = this.mats.canvas(`koma-${glyph}-${promoted}`, 128, 160, (ctx, cw, ch) => {
            ctx.clearRect(0, 0, cw, ch);
            ctx.fillStyle = promoted ? '#b3261e' : '#1c1612';
            const big = glyph.length === 1;
            ctx.font = `${big ? 92 : 62}px 'Yu Mincho', 'YuMincho', 'Hiragino Mincho ProN', 'MS Mincho', 'Noto Serif JP', 'Noto Serif CJK JP', serif`;
            ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
            if (big) ctx.fillText(glyph, cw / 2, ch * 0.56);
            else { ctx.fillText(glyph[0], cw / 2, ch * 0.36); ctx.fillText(glyph[1], cw / 2, ch * 0.78); }
        }, { alpha: true, gloss: 0.2 });
        face.parent = spin;

        // A thin edge in the player's colour along the back, to tie the pieces to the chosen colours.
        const edge = B.MeshBuilder.CreateBox('koma-edge', { width: w * 0.96, height: thick * 0.5, depth: 0.03 }, this.scene);
        edge.position.set(0, thick * 0.5, -h / 2 - 0.012);
        edge.material = this.mats.plastic(this.ownerHex(owner), { gloss: 0.6 });
        edge.parent = spin;

        if (held > 1) {
            const tag = B.MeshBuilder.CreateGround('koma-count', { width: 0.36, height: 0.3 }, this.scene);
            tag.position.set(w / 2 + 0.06, 0.02, -h / 2 + 0.1);
            tag.material = this.mats.canvas(`koma-count-${held}`, 96, 80, (ctx, cw, ch) => {
                ctx.clearRect(0, 0, cw, ch);
                ctx.fillStyle = 'rgba(30, 20, 10, 0.85)';
                ctx.beginPath(); ctx.roundRect(4, 4, cw - 8, ch - 8, 18); ctx.fill();
                ctx.fillStyle = '#fff4dc';
                ctx.font = '800 50px "Segoe UI", system-ui, sans-serif';
                ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
                ctx.fillText(`×${held}`, cw / 2, ch / 2 + 2);
            }, { alpha: true, emissive: 0.6 });
            tag.parent = root;
        }
        return root;
    }

    // Dots and Boxes ----------------------------------------------------------

    /** A coloured-pencil stroke between two dots; variant 'h' runs across, 'v' runs up the page. */
    pencilLine(owner, variant) {
        const B = this.B;
        const root = this.root(`pencil-${owner}-${variant}`);
        const bar = B.MeshBuilder.CreateCapsule('stroke', { radius: 0.045, height: 0.98, tessellation: 12, orientation: new B.Vector3(1, 0, 0) }, this.scene);
        bar.scaling.y = 0.45;
        bar.position.y = 0.025;
        if (variant === 'v') bar.rotation.y = Math.PI / 2;
        bar.material = this.mats.plastic(this.ownerHex(owner), { gloss: 0.3, emissive: 0.15 });
        bar.parent = root;
        return root;
    }

    /** A claimed box: hatched in the owner's colour with their letter. */
    claimedBox(owner) {
        const B = this.B;
        const hex = this.ownerHex(owner);
        const letter = owner === 1 ? 'X' : 'O';
        const root = this.root(`box-${owner}`);
        const tile = B.MeshBuilder.CreateGround('box-fill', { width: 0.95, height: 0.95 }, this.scene);
        tile.position.y = 0.004;
        tile.material = this.mats.canvas(`box-${letter}-${hex}`, 128, 128, ctx => {
            ctx.clearRect(0, 0, 128, 128);
            ctx.strokeStyle = hex; ctx.globalAlpha = 0.45; ctx.lineWidth = 5;
            for (let k = -128; k < 128; k += 18) { ctx.beginPath(); ctx.moveTo(k, 128); ctx.lineTo(k + 128, 0); ctx.stroke(); }
            ctx.globalAlpha = 1;
            ctx.fillStyle = hex;
            ctx.font = '800 76px "Segoe UI", system-ui, sans-serif';
            ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
            ctx.fillText(letter, 64, 70);
        }, { alpha: true, emissive: 0.25 });
        tile.parent = root;
        return root;
    }

    // Nine Men's Morris --------------------------------------------------------

    /** A turned wooden man: a domed disc in the player's colour with a lighter top ring. */
    morrisMan(owner) {
        const B = this.B;
        const hex = this.ownerHex(owner);
        const mat = this.mats.plastic(hex, { gloss: 0.7 });
        const root = this.root(`morris-${owner}`);
        this.lathe('man', [[0, 0], [0.33, 0], [0.35, 0.03], [0.35, 0.1], [0.3, 0.16], [0.2, 0.2], [0.08, 0.22], [0, 0.22]], mat, root);
        const ring = B.MeshBuilder.CreateTorus('man-ring', { diameter: 0.4, thickness: 0.03, tessellation: 32 }, this.scene);
        ring.position.y = 0.18;
        ring.material = this.mats.plastic(mixHex(hex, '#ffffff', 0.35), { gloss: 0.8 });
        ring.parent = root;
        return root;
    }

    // Mancala ----------------------------------------------------------------

    /**
     * A pile of glossy glass stones. variant = "<count>" for a pit or "<count>s" for a store.
     * Stones spiral outwards in layers; colours and jitter are deterministic per stone.
     */
    seeds(variant) {
        const B = this.B;
        const store = variant.endsWith('s');
        const count = parseInt(variant, 10) || 0;
        if (count === 0) return null;
        const palette = ['#e6194b', '#3cb44b', '#ffe119', '#4363d8', '#f58231', '#911eb4', '#42d4f4', '#f032e6', '#bfef45', '#fabed4'];
        const root = this.root(`seeds-${variant}`);
        const perLayer = store ? 26 : 9;
        const shown = Math.min(count, store ? 60 : 30);
        for (let i = 0; i < shown; i++) {
            const layer = Math.floor(i / perLayer), j = i % perLayer;
            const r = 0.34 * Math.sqrt((j + 0.5) / perLayer) * (1 - layer * 0.12);
            const a = j * 2.39996 + layer * 0.9;
            const stone = B.MeshBuilder.CreateSphere('stone', { diameter: 0.17, segments: 12 }, this.scene);
            stone.scaling.set(1, 0.72, 0.9 + ((i * 37) % 10) / 50);
            stone.rotation.y = (i * 1.7) % Math.PI;
            stone.position.set(Math.cos(a) * r, 0.065 + layer * 0.095, Math.sin(a) * r * (store ? 2.4 : 1));
            stone.material = this.mats.glass(palette[(i * 7) % palette.length]);
            stone.parent = root;
        }
        return root;
    }

    fallback(owner) {
        const B = this.B;
        const root = this.root(`generic-${owner}`);
        const c = B.MeshBuilder.CreateCylinder('generic', { diameter: 0.7, height: 0.2, tessellation: 32 }, this.scene);
        c.position.y = 0.1;
        c.material = this.mats.plastic(this.ownerHex(owner));
        c.parent = root;
        return root;
    }
}

/** The characters on a shogi piece: the king is 玉 for Black (sente) and 王 for White; promoted pieces in their red forms. */
function shogiGlyph(piece, owner, promoted) {
    if (promoted) return { Rook: '龍', Bishop: '馬', Silver: '全', Knight: '圭', Lance: '杏', Pawn: 'と' }[piece] ?? '';
    return { King: owner === 1 ? '玉' : '王', Rook: '飛', Bishop: '角', Gold: '金', Silver: '銀', Knight: '桂', Lance: '香', Pawn: '歩' }[piece] ?? '';
}

/** The character on a Xiangqi or Janggi piece (mirrors PalaceChess.Glyph in C#). */
function palaceGlyph(game, piece, owner) {
    const x = owner === 1;
    if (game === 'Janggi') {
        return { King: x ? '楚' : '漢', Advisor: '士', Elephant: '象', Knight: '馬', Rook: '車', Cannon: '包', Pawn: x ? '卒' : '兵' }[piece] ?? '';
    }
    return {
        King: x ? '帥' : '將', Advisor: x ? '仕' : '士', Elephant: x ? '相' : '象', Knight: x ? '傌' : '馬',
        Rook: x ? '俥' : '車', Cannon: x ? '炮' : '砲', Pawn: x ? '兵' : '卒',
    }[piece] ?? '';
}

/** A white die face of <paramref name="face"/> pips, <paramref name="size"/> pixels square, centred on (x, y). */
function drawPips(ctx, x, y, size, face) {
    const r = size * 0.16;
    ctx.save();
    ctx.fillStyle = '#fbfaf6';
    ctx.beginPath();
    ctx.roundRect(x - size / 2, y - size / 2, size, size, r);
    ctx.fill();
    ctx.fillStyle = face === 1 ? '#b3242a' : '#1b1b1b';
    const layout = {
        1: [[0, 0]], 2: [[-1, -1], [1, 1]], 3: [[-1, -1], [0, 0], [1, 1]],
        4: [[-1, -1], [1, -1], [-1, 1], [1, 1]], 5: [[-1, -1], [1, -1], [0, 0], [-1, 1], [1, 1]],
        6: [[-1, -1], [1, -1], [-1, 0], [1, 0], [-1, 1], [1, 1]],
    }[face] ?? [];
    for (const [px, py] of layout) {
        ctx.beginPath(); ctx.arc(x + px * size * 0.27, y + py * size * 0.27, size * 0.09, 0, Math.PI * 2); ctx.fill();
    }
    ctx.restore();
}

/** Shires' tiles, as ShiresRules.Tiles: edges north, east, south, west, and the parts ([kind, edges bitmask]). */
export const SHIRE_TILES = [
    ['FFFF', [['A', 0]]], ['FFRF', [['A', 0], ['R', 4]]], ['RFRF', [['R', 5]]], ['FFRR', [['R', 12]]],
    ['FRRR', [['R', 2], ['R', 4], ['R', 8]]], ['RRRR', [['R', 1], ['R', 2], ['R', 4], ['R', 8]]],
    ['TFFF', [['T', 1]]], ['TRFR', [['T', 1], ['R', 10]]], ['TFRR', [['T', 1], ['R', 12]]], ['TRRF', [['T', 1], ['R', 6]]],
    ['TRRR', [['T', 1], ['R', 2], ['R', 4], ['R', 8]]], ['TFTF', [['T', 1], ['T', 4]]], ['TTFF', [['T', 1], ['T', 2]]],
    ['TTFF', [['T', 3]]], ['TTRR', [['T', 3], ['R', 12]]], ['FTFT', [['T', 10]]], ['TTFT', [['T', 11]]],
    ['TTRT', [['T', 11], ['R', 4]]], ['TTTT', [['T', 15]]],
];

/**
 * Each tile's fields, as ShiresRules.Fields works them out: the half edges each reaches (two an edge, clockwise
 * from the north edge's western half), as a mask. ShiresTests checks the two agree.
 */
export const SHIRE_FIELDS = [[255], [255], [225, 30], [159, 96], [135, 24, 96], [129, 6, 24, 96], [252], [132, 120], [156, 96], [228, 24], [132, 24, 96], [204], [240], [240], [144, 96], [3, 48], [48], [16, 32], []];

/** Where a farmer lies in a field of an unturned tile: by a whole edge of it, else in a corner, else by half an edge. */
export function shireFieldAnchor(type, field) {
    const halves = SHIRE_FIELDS[type]?.[field] ?? 255, has = h => (halves >> (h % 8) & 1) === 1;
    const corner = [[0.34, 0.34], [0.34, -0.34], [-0.34, -0.34], [-0.34, 0.34]]; // NE, SE, SW, NW
    for (let e = 0; e < 4; e++) if (has(2 * e + 1) && has(2 * e + 2)) return corner[e];
    const side = [[0, 0.42], [0.36, 0], [0, -0.42], [-0.36, 0]];
    for (let e = 0; e < 4; e++) if (has(2 * e) && has(2 * e + 1)) return side[e];
    const half = [[-0.26, 0.38], [0.26, 0.38], [0.36, 0.2], [0.36, -0.2], [0.26, -0.38], [-0.26, -0.38], [-0.36, -0.2], [-0.36, 0.2]];
    return half[[0, 1, 2, 3, 4, 5, 6, 7].find(has) ?? 0];
}

/** Where a warden stands on a part of an unturned tile, in tile units from its centre (x east, z north). */
export function shireAnchor(type, seg) {
    const [kind, mask] = SHIRE_TILES[type][1][seg];
    if (kind === 'A') return [0, -0.05];
    const dir = [[0, 1], [1, 0], [0, -1], [-1, 0]];
    const inc = [0, 1, 2, 3].filter(e => (mask >> e & 1) === 1);
    let x = 0, z = 0;
    for (const e of inc) { x += dir[e][0]; z += dir[e][1]; }
    if (inc.length === 2 && x === 0 && z === 0) return kind === 'R' ? [0.12, 0.12] : [0, 0]; // straight through: beside the middle
    const n = Math.hypot(x, z) || 1, r = kind === 'T' ? (inc.length >= 3 ? 0.08 : 0.3) : (inc.length === 1 ? 0.3 : 0.2);
    return [(x / n) * r, (z / n) * r];
}
