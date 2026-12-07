// Babylon.js board renderer for the Blazor GameBoard component.
//
// Blazor owns the rules and state; every render it sends a JSON snapshot (BoardSceneState).
// This module diffs consecutive snapshots to animate moves, captures, drops and flips,
// and reports cell clicks / hovers back through a DotNetObjectReference.

import { loadBabylon } from './babylonLoader.js';
import { MaterialLibrary, normaliseHex } from './materials.js';
import { PieceFactory } from './pieces.js';
import { buildBoard, backgammonCell } from './boards.js';
import { buildBackdrop } from './backdrops.js';
import { Tweens, ease } from './tween.js';

const MOVEMENT_GAMES = new Set(['Chess', 'Draughts', 'Breakthrough', 'TakeTheBrain', 'NineMensMorris', 'Hnefatafl', 'ChineseCheckers']);
const STONE_GAMES = new Set(['Go', 'Gomoku']);
const LINE_GAMES = new Set(['TicTacToe', 'ConnectFour', 'Gomoku']);
/** Games whose captured pieces are set out in trays beside the board. */
const CAPTURE_GAMES = new Set(['Draughts', 'TakeTheBrain', 'Chess', 'Breakthrough', 'Hnefatafl']);
/** Last move: a tinted square under the piece on chequered boards, a ring around it elsewhere. */
const LAST_MOVE_TILES = new Set(['Chess', 'Draughts', 'Breakthrough', 'TakeTheBrain', 'Hnefatafl', 'Othello', 'TicTacToe']);
const LAST_MOVE_RINGS = new Set(['Gomoku', 'Go', 'Hex', 'NineMensMorris', 'ChineseCheckers', 'ConnectFour']);
const GHOST_GAMES = new Set(['TicTacToe', 'Gomoku', 'ConnectFour', 'Othello', 'Hex', 'DotsAndBoxes', 'Go']);

// Marker colours for each palette (graphics setting); COLOURS holds the active one.
const PALETTES = {
    standard: {
        valid: '#4ade80', capture: '#f87171', selected: '#facc15', hint: '#818cf8', lastMove: '#fbbf24', fork: '#ffe066',
        block: '#64b5f6', draw: '#bdbdbd', focus: '#a5b4fc', win: '#fde047', submit: '#22c55e', target: '#ef4444',
    },
    // Okabe–Ito: distinguishable with red-green and blue-yellow colour blindness.
    colourBlind: {
        valid: '#56b4e9', capture: '#d55e00', selected: '#f0e442', hint: '#cc79a7', lastMove: '#e69f00', fork: '#f0e442',
        block: '#0072b2', draw: '#bbbbbb', focus: '#ffffff', win: '#f0e442', submit: '#009e73', target: '#d55e00',
    },
    highContrast: {
        valid: '#00ffff', capture: '#ff00ff', selected: '#ffff00', hint: '#ffffff', lastMove: '#ff8800', fork: '#ffff00',
        block: '#00aaff', draw: '#ffffff', focus: '#ffffff', win: '#ffff00', submit: '#00ff66', target: '#ff00ff',
    },
};

const COLOURS = {
    valid: '#4ade80',
    capture: '#f87171',
    selected: '#facc15',
    hint: '#818cf8',
    lastMove: '#fbbf24',
    fork: '#ffe066',
    block: '#64b5f6',
    draw: '#bdbdbd',
    focus: '#a5b4fc',
    win: '#fde047',
    submit: '#22c55e',
    target: '#ef4444',
};

export function createBoardRenderer(canvas, domGrid, dotnet) {
    return new BoardRenderer(canvas, domGrid, dotnet);
}

/**
 * Renders one still of a board state on an off-screen canvas and returns it as a JPEG data URL
 * (null if WebGL is unavailable). Used for the start screen's previews.
 */
export async function renderPreview(json, width = 480, height = 270) {
    const B = await loadBabylon();
    if (!B || !B.Engine.isSupported()) return null;
    const canvas = document.createElement('canvas');
    canvas.width = width;
    canvas.height = height;
    canvas.style.cssText = `position:fixed;left:-10000px;top:0;width:${width}px;height:${height}px;pointer-events:none`;
    document.body.appendChild(canvas);
    const r = new BoardRenderer(canvas, null, null);
    r.preview = true;
    try {
        r.B = B;
        r.init();
        r.engine.stopRenderLoop();
        r.apply(JSON.parse(json));
        await new Promise(res => r.scene.executeWhenReady(res));
        await new Promise(res => setTimeout(res, 150)); // backdrop pictures
        r.scene.render();
        return canvas.toDataURL('image/jpeg', 0.82);
    } catch (err) {
        console.warn('[board3d] preview failed:', err);
        return null;
    } finally {
        r.dispose();
        canvas.remove();
    }
}

class BoardRenderer {
    constructor(canvas, domGrid, dotnet) {
        this.canvas = canvas;
        this.domGrid = domGrid;
        this.dotnet = dotnet;
        this.state = null;
        this.layoutKey = null;
        this.pieces = new Map();     // cell index → { owner, piece, variant, key, node, animating }
        this.effects = new Map();    // cell index → persistent particle system (Battleship fires)
        this.markers = [];           // { mesh, pulse }
        this.trayPieces = [];        // { owner, piece, node, pending } set out beside the board
        this.reflected = [];         // [mesh, original material, lacquered clone] while high quality is on
        this.ownedMaterials = [];    // per-update materials (heat labels) to dispose with markers
        this.hoverCell = -1;
        this.focusCell = -1;
        this.lastUpdate = 0;
        this.pace = 320;
        this.disposed = false;
    }

    // ── Blazor-facing API ───────────────────────────────────────────

    async start(json) {
        try {
            const B = await loadBabylon();
            if (this.disposed || !B || !B.Engine.isSupported()) return false;
            this.B = B;
            this.init();
            this.apply(JSON.parse(json));
            window.tttSound?.setBoardSounds(true);
            return true;
        } catch (err) {
            console.warn('[board3d] 3D board unavailable, using DOM board instead:', err);
            this.dispose();
            return false;
        }
    }

    update(json) {
        if (!this.scene || this.disposed) return;
        try {
            this.apply(JSON.parse(json));
        } catch (err) {
            console.error('[board3d] update failed', err);
        }
    }

    dispose() {
        this.disposed = true;
        if (!this.preview) {
            window.tttSound?.setBoardSounds(false);
            window.bgAmbience?.stop();
        }
        this.resizeObserver?.disconnect();
        this.canvas.removeEventListener('pointerleave', this.onLeave);
        this.domGrid?.removeEventListener('focusin', this.onFocusIn);
        this.domGrid?.removeEventListener('focusout', this.onFocusOut);
        if (this.engine) {
            this.engine.stopRenderLoop();
            this.scene?.dispose();
            this.engine.dispose();
        }
        this.engine = this.scene = null;
    }

    // ── Setup ───────────────────────────────────────────────────────

    init() {
        const B = this.B;
        const engine = (this.engine = new B.Engine(this.canvas, true, { stencil: true, antialias: true, preserveDrawingBuffer: false }, true));
        const scene = (this.scene = new B.Scene(engine));
        scene.clearColor = new B.Color4(0, 0, 0, 0); // let the page/card background show through
        scene.ambientColor = new B.Color3(0.25, 0.25, 0.28);
        this.mats = new MaterialLibrary(B, scene);
        this.tweens = new Tweens();

        const cam = (this.camera = new B.ArcRotateCamera('cam', -Math.PI / 2, 0.8, 14, B.Vector3.Zero(), scene));
        cam.attachControl(true);
        cam.inputs.removeByType('ArcRotateCameraMouseWheelInput'); // keep page scrolling usable
        cam.panningSensibility = 0;
        cam.lowerBetaLimit = 0.05;
        cam.upperBetaLimit = 1.5;
        cam.angularSensibilityX = 1800;
        cam.angularSensibilityY = 1800;
        cam.pinchPrecision = 60;
        cam.fov = 0.7;
        cam.minZ = 0.1;
        cam.maxZ = 2000;

        const hemi = (this.hemi = new B.HemisphericLight('hemi', new B.Vector3(0.2, 1, -0.3), scene));
        hemi.intensity = 0.55;
        hemi.groundColor = new B.Color3(0.18, 0.17, 0.2);
        hemi.specular = new B.Color3(0.08, 0.08, 0.08);
        const sun = (this.sun = new B.DirectionalLight('sun', new B.Vector3(-0.45, -1, 0.6), scene));
        sun.position = new B.Vector3(9, 18, -12);
        sun.intensity = 0.95;
        const rim = new B.DirectionalLight('rim', new B.Vector3(0.5, -0.6, -0.8), scene);
        rim.intensity = 0.22;

        const sg = (this.shadows = new B.ShadowGenerator(2048, sun));
        sg.usePercentageCloserFiltering = true;
        sg.filteringQuality = B.ShadowGenerator.QUALITY_MEDIUM;
        sg.bias = 0.002;
        sg.normalBias = 0.01;
        sg.setDarkness(0.3);

        // Only meshes that opt in (metadata.glow) contribute to bloom.
        this.glow = new B.GlowLayer('glow', scene, { blurKernelSize: 48 });
        this.glow.intensity = 0.75;
        this.glow.customEmissiveColorSelector = (mesh, _sub, _mat, result) => {
            const g = mesh.metadata?.glow;
            if (g) result.copyFrom(g); else result.set(0, 0, 0, 0);
        };
        this.highlight = new B.HighlightLayer('hl', scene);
        this.highlight.innerGlow = false;
        this.highlight.outerGlow = true;

        this.flare = this.makeFlareTexture();
        this.markerRoot = new B.TransformNode('markers', scene);
        this.trayRoot = new B.TransformNode('trays', scene);

        scene.onPointerObservable.add(pi => this.onPointer(pi));
        this.onLeave = () => this.setHover(-1);
        this.canvas.addEventListener('pointerleave', this.onLeave);

        this.onFocusIn = e => {
            const idx = parseInt(e.target?.dataset?.index ?? '', 10);
            this.focusCell = Number.isNaN(idx) ? -1 : idx;
            if (this.state) this.updateMarkers(this.state);
        };
        this.onFocusOut = () => {
            this.focusCell = -1;
            if (this.state) this.updateMarkers(this.state);
        };
        this.domGrid?.addEventListener('focusin', this.onFocusIn);
        this.domGrid?.addEventListener('focusout', this.onFocusOut);

        engine.runRenderLoop(() => {
            const dt = engine.getDeltaTime();
            this.tweens.tick(dt);
            this.backdrop?.tick(dt);
            this.pulseMarkers();
            scene.render();
        });
        this.resizeObserver = new ResizeObserver(() => {
            engine.resize();
            // A camera move still in flight (e.g. switching games, when the canvas also changes
            // shape) would land at a distance fitted for the old shape: re-aim it instead.
            if (this.cameraGoal) this.refitCameraGoal();
            else this.frameCamera(false, true);
        });
        this.resizeObserver.observe(this.canvas);
    }

    makeFlareTexture() {
        const B = this.B;
        const tex = new B.DynamicTexture('flare', 64, this.scene, false);
        const ctx = tex.getContext();
        const g = ctx.createRadialGradient(32, 32, 0, 32, 32, 32);
        g.addColorStop(0, 'rgba(255,255,255,1)');
        g.addColorStop(0.4, 'rgba(255,255,255,0.6)');
        g.addColorStop(1, 'rgba(255,255,255,0)');
        ctx.fillStyle = g;
        ctx.fillRect(0, 0, 64, 64);
        tex.hasAlpha = true;
        tex.update();
        return tex;
    }

    // ── State application ───────────────────────────────────────────

    apply(state) {
        const prev = this.state;
        this.state = state;
        this.gfx = { backgrounds: true, shadows: true, effects: true, animations: true, highQuality: false, traditionalStones: true,
            palette: 'standard', reduceMotion: false, ...(state.graphics ?? {}) };
        Object.assign(COLOURS, PALETTES[this.gfx.palette] ?? PALETTES.standard);
        if (this.gfx.reduceMotion) this.gfx.effects = false; // no drifting particles or bursts
        this.tweens.speed = this.gfx.reduceMotion ? 3 : 1;
        this.sun.shadowEnabled = this.gfx.shadows;
        this.clickable = new Set(state.clickable);
        const now = performance.now();
        // Fast CvC games get snappier animations so the board never lags the engine.
        this.pace = prev ? Math.max(90, Math.min(360, (now - this.lastUpdate) * 0.7)) : 360;
        this.lastUpdate = now;

        const key = [state.game, state.size, state.depth, state.perspective,
            state.depth > 1 && state.perspective ? state.spacing : '',
            normaliseHex(state.xColor), normaliseHex(state.oColor),
            STONE_GAMES.has(state.game) ? this.gfx.traditionalStones : ''].join('|');

        if (key !== this.layoutKey) {
            const fresh = !prev || prev.game !== state.game || prev.size !== state.size || prev.depth !== state.depth;
            this.layoutKey = key;
            this.rebuildBoard(state);
            this.syncTrays(state, false);
            this.syncPieces(state, fresh ? 'dropAll' : 'instant');
            if (fresh) this.flyIn();
            else this.frameCamera(!!prev);
        } else {
            if (state.perspective && prev && (prev.rotationX !== state.rotationX || prev.rotationZ !== state.rotationZ)) {
                this.home = { ...this.home, ...this.board.camera, ...perspectiveAngles(state) };
                this.moveCamera(this.home, 250);
            }
            this.syncTrays(state, true);
            this.syncPieces(state, 'diff');
        }
        this.releaseTrayPieces();

        this.syncBackdrop(state);
        this.updateResult(prev, state);
        this.updateMarkers(state);
        this.syncQuality();
        if (this.hoverCell >= 0) this.updateHoverMesh();
        if (!this.gfx.animations) this.tweens.finishAll(); // every change lands instantly
    }

    // ── High quality: lacquered, reflective board and soft shadows ───

    syncQuality() {
        const B = this.B;
        const hq = !!this.gfx.highQuality;
        const sg = this.shadows;
        if (hq !== this.softShadows) {
            this.softShadows = hq;
            sg.usePercentageCloserFiltering = !hq;
            sg.useContactHardeningShadow = hq;
            sg.contactHardeningLightSizeUVRatio = 0.035;
            sg.filteringQuality = hq ? B.ShadowGenerator.QUALITY_HIGH : B.ShadowGenerator.QUALITY_MEDIUM;
            sg.setDarkness(hq ? 0.24 : 0.3);
        }
        const key = `${this.layoutKey}|${hq && !this.board.vertical}`;
        if (key === this.qualityKey) return;
        this.qualityKey = key;
        this.clearReflections();
        if (!hq || this.board.vertical) return;

        // The playing surface: flat, wide board meshes whose top is level with the cells.
        const keys = [...this.board.cells.keys()];
        const y = this.cellPos(keys[0]).y;
        const mirror = new B.MirrorTexture('board-mirror', 1024, this.scene, true);
        mirror.mirrorPlane = B.Plane.FromPositionAndNormal(new B.Vector3(0, y, 0), new B.Vector3(0, -1, 0));
        mirror.renderListPredicate = m => !!m.metadata?.pieceRoot && m.isEnabled() && m.isVisible;
        mirror.level = 0.26;
        mirror.adaptiveBlurKernel = 20;
        this.mirror = mirror;
        for (const m of this.board.root.getChildMeshes()) {
            const mat = m.material;
            if (!(mat instanceof B.StandardMaterial) || mat.disableLighting || m.name.startsWith('tray')) continue;
            m.computeWorldMatrix(true);
            const bb = m.getBoundingInfo().boundingBox;
            const ext = bb.extendSizeWorld;
            if (Math.abs(bb.maximumWorld.y - y) > 0.06 || ext.x * ext.z * 4 < 0.8) continue;
            const lacquer = mat.clone(`${mat.name}-lacquer`);
            // clone() copies textures, and a copied canvas texture is never ready: share the originals.
            for (const slot of ['diffuseTexture', 'emissiveTexture', 'bumpTexture', 'opacityTexture', 'specularTexture']) {
                if (lacquer[slot] !== mat[slot]) { lacquer[slot]?.dispose(); lacquer[slot] = mat[slot]; }
            }
            lacquer.reflectionTexture = mirror;
            lacquer.specularColor = new B.Color3(0.45, 0.45, 0.45);
            lacquer.specularPower = 120;
            m.material = lacquer;
            this.reflected.push([m, mat, lacquer]);
        }
    }

    clearReflections() {
        for (const [m, original, lacquer] of this.reflected) {
            if (!m.isDisposed()) m.material = original;
            lacquer.reflectionTexture = null;
            lacquer.dispose(false, false);
        }
        this.reflected = [];
        this.mirror?.dispose();
        this.mirror = null;
    }

    /** Themed surroundings: rebuilt only when the game, the board size or the graphics switches change. */
    syncBackdrop(state) {
        const switches = `${state.game}|${this.gfx.backgrounds}|${this.gfx.effects}`;
        if (!this.layoutChanged && this.backdropKey?.startsWith(switches + '|')) return;
        this.layoutChanged = false;
        const box = this.boardBounds();
        const size = box ? `${(box.max.x - box.min.x).toFixed(1)}x${(box.max.z - box.min.z).toFixed(1)}@${box.min.y.toFixed(2)}` : '';
        const key = `${switches}|${size}`;
        if (key === this.backdropKey) return; // e.g. a colour change: same game, same footprint
        this.backdropKey = key;
        this.backdrop?.dispose();
        this.backdrop = null;
        if (this.gfx.backgrounds) {
            if (box) {
                this.backdrop = buildBackdrop(this.B, this.scene, state.game, box, {
                    engine: this.engine, camera: this.camera, home: this.board.camera,
                    lights: { sun: this.sun, hemi: this.hemi }, effects: this.gfx.effects,
                });
            }
        }
        if (!this.backdrop) this.scene.clearColor = new this.B.Color4(0, 0, 0, 0); // let the page show through
        if (!this.preview) {
            // The backdrop's soundscape plays with it (ambience.js has its own switch and follows Mute).
            if (this.backdrop) window.bgAmbience?.set(state.game); else window.bgAmbience?.stop();
        }
    }

    rebuildBoard(state) {
        const B = this.B;
        this.clearPieces();
        this.clearEffects();
        this.clearTrays();
        this.board?.root.dispose(false, false);
        this.factory?.dispose();
        this.hoverMesh?.dispose();
        this.hoverCell = -1;

        this.factory = new PieceFactory(B, this.scene, this.mats, { xColor: state.xColor, oColor: state.oColor }, { traditionalStones: this.gfx.traditionalStones });
        this.board = buildBoard(B, this.scene, this.mats, state);
        this.board.root.getChildMeshes().forEach(m => {
            if (m.name.startsWith('c4-rail') || m.name.startsWith('c4-foot') || m.name.startsWith('c4-bottom') || m.name === 'cb-shield') {
                this.shadows.addShadowCaster(m);
            }
        });

        if (state.game === 'TakeTheBrain' && state.pointers?.length) this.buildPointerDecals(state);
        this.trays = CAPTURE_GAMES.has(state.game) ? this.buildTrays() : null;

        this.layoutChanged = true; // board bounds may have changed: re-check the backdrop

        // Hover highlight: a translucent cell plate (or a column strip for Connect Four).
        const vertical = this.board.vertical;
        this.hoverMesh = B.MeshBuilder.CreatePlane('hover', {
            width: 0.96, height: vertical ? state.size : 0.96, sideOrientation: B.Mesh.DOUBLESIDE,
        }, this.scene);
        this.hoverMesh.material = this.mats.glow('#ffffff', 0.16);
        if (!vertical) this.hoverMesh.rotation.x = Math.PI / 2;
        this.hoverMesh.isPickable = false;
        this.hoverMesh.setEnabled(false);
    }

    buildPointerDecals(state) {
        const B = this.B;
        const dirs = [[0, -1], [1, -1], [1, 0], [1, 1], [0, 1], [-1, 1], [-1, 0], [-1, -1]];
        const size = state.size;
        state.pointers.forEach((mask, i) => {
            const cell = this.board.cells.get(i);
            if (!mask || !cell) return;
            // Like the original board: blue arrows on orange squares, green arrows on yellow ones.
            const orange = (Math.floor(i / size) + (i % size)) % 2 === 1;
            const fill = orange ? '#1f63d6' : '#1d7a3c';
            const mat = this.mats.canvas(`ptr-${mask}-${orange ? 'b' : 'g'}`, 256, 256, ctx => {
                ctx.clearRect(0, 0, 256, 256);
                ctx.fillStyle = fill;
                ctx.strokeStyle = 'rgba(20, 15, 5, 0.85)';
                ctx.lineWidth = 3;
                ctx.lineJoin = 'round';
                dirs.forEach(([dx, dy], bit) => {
                    if (!(mask & (1 << bit))) return;
                    const len = Math.hypot(dx, dy);
                    const ux = dx / len, uy = dy / len, px = -uy, py = ux;
                    const at = (r, w) => [128 + ux * r + px * w, 128 + uy * r + py * w];
                    const reach = len > 1 ? 122 : 116;
                    const pts = [at(60, -9), at(reach - 30, -9), at(reach - 30, -24), at(reach, 0), at(reach - 30, 24), at(reach - 30, 9), at(60, 9)];
                    ctx.beginPath();
                    pts.forEach(([x, y], k) => (k ? ctx.lineTo(x, y) : ctx.moveTo(x, y)));
                    ctx.closePath();
                    ctx.fill();
                    ctx.stroke();
                });
            }, { alpha: true });
            const decal = B.MeshBuilder.CreateGround(`ptr-${i}`, { width: 0.98, height: 0.98 }, this.scene);
            decal.position.copyFrom(cell.pos);
            decal.position.y += 0.002;
            decal.material = mat;
            decal.isPickable = false;
            decal.parent = this.board.root;
        });
    }

    cellPos(i) {
        return this.board.cells.get(i).pos.clone();
    }

    // ── Pieces ──────────────────────────────────────────────────────

    desiredPieces(state) {
        const next = new Map();
        for (let i = 0; i < state.pieces.length; i++) {
            const piece = state.pieces[i];
            if (!piece || !this.board.cells.has(i)) continue;
            const owner = state.owners[i];
            const variant = variantFor(state, i, piece);
            next.set(i, { owner, piece, variant, key: `${owner}|${piece}|${variant}` });
        }
        return next;
    }

    spawn(i, d) {
        const node = this.factory.create(this.state.game, d.piece, d.owner, d.variant);
        if (!node) return null;
        node.position.copyFrom(this.cellPos(i));
        node.metadata = { cell: i };
        node.getChildMeshes().forEach(m => this.shadows.addShadowCaster(m));
        const entry = { ...d, node, animating: false };
        this.pieces.set(i, entry);
        return entry;
    }

    clearPieces() {
        this.tweens?.cancelOwner('piece', true);
        for (const e of this.pieces.values()) e.node.dispose(false, false);
        this.pieces.clear();
    }

    syncPieces(state, mode) {
        this.tweens.cancelOwner('piece', true);
        const next = this.desiredPieces(state);

        if (mode !== 'diff') {
            this.clearPieces();
            let k = 0;
            for (const [i, d] of next) {
                const e = this.spawn(i, d);
                if (e && mode === 'dropAll') this.animateDrop(e, i, Math.min(k++ * 12, 600), true);
            }
            this.refreshEffects(state);
            return;
        }

        if (state.game === 'Mancala') {
            this.sowMancala(state, next);
            return;
        }
        if (state.game === 'Backgammon') {
            this.syncBackgammon(state, next);
            return;
        }

        const prev = this.pieces;
        const removed = [];
        const added = [];
        for (const i of new Set([...prev.keys(), ...next.keys()])) {
            const p = prev.get(i), n = next.get(i);
            if (p?.key === n?.key) continue;
            // Same piece, only its shape variant changed (Battleship hull ends): swap in place.
            if (p && n && p.owner === n.owner && p.piece === n.piece) {
                p.node.dispose(false, false);
                prev.delete(i);
                this.spawn(i, n);
                continue;
            }
            // Othello: same disc, new owner → flip.
            if (p && n && state.game === 'Othello' && p.piece === n.piece) {
                p.node.dispose(false, false);
                prev.delete(i);
                const e = this.spawn(i, n);
                if (e) this.animateFlip(e, i);
                continue;
            }
            if (p) removed.push(i);
            if (n) added.push(i);
        }

        const bulk = removed.length + added.length > 14;
        const matched = new Set();

        if (MOVEMENT_GAMES.has(state.game)) {
            const pickSource = (n, preferSamePiece) => removed.find(r => !matched.has(r)
                && prev.get(r).owner === n.owner
                && (!preferSamePiece || prev.get(r).piece === n.piece)
                && (!next.has(r) || next.get(r).owner !== n.owner));
            const moves = [];
            for (const a of added) {
                const n = next.get(a);
                const r = pickSource(n, true) ?? pickSource(n, false);
                if (r === undefined) continue;
                matched.add(r);
                moves.push([r, a, n]);
            }
            // Detach movers first so captures on their destination squares don't clobber them.
            const movers = moves.map(([r, a, n]) => {
                const e = prev.get(r);
                prev.delete(r);
                return [e, r, a, n];
            });
            for (const [, , a] of movers) added.splice(added.indexOf(a), 1);
            for (const r of removed) if (!matched.has(r) && prev.has(r)) this.animateCapture(prev.get(r), r, bulk);
            for (const r of removed) prev.delete(r);
            for (const [e, r, a, n] of movers) this.animateMove(e, r, a, n);
        } else {
            for (const r of removed) {
                const e = prev.get(r);
                prev.delete(r);
                this.animateCapture(e, r, bulk);
            }
        }

        let k = 0;
        for (const a of added) {
            const n = next.get(a);
            const e = this.spawn(a, n);
            if (!e) continue;
            this.animateDrop(e, a, bulk ? Math.min(k++ * 10, 400) : 0, bulk);
        }
        this.refreshEffects(state);
    }

    /**
     * Mancala: every changed pit is swapped for its new pile, with a pop that ripples around
     * the board in sowing order from the pit that was emptied. Captured pits shrink away.
     */
    sowMancala(state, next) {
        const prev = this.pieces;
        const changed = [];
        for (let i = 0; i < 14; i++) if (prev.get(i)?.key !== next.get(i)?.key) changed.push(i);
        if (!changed.length) return;
        const source = changed.find(i => prev.has(i) && !next.has(i) && i !== 6 && i !== 13) ?? changed[0];
        const step = Math.min(110, this.pace * 0.3);
        for (const i of changed) {
            const old = prev.get(i);
            prev.delete(i);
            const n = next.get(i);
            if (old && !n) {
                this.animateCapture(old, i, true);
                if (i !== source) this.sfx('capture', 200);
                continue;
            }
            old?.node.dispose(false, false);
            if (!n) continue;
            const e = this.spawn(i, n);
            if (!e) continue;
            const delay = ((i - source + 14) % 14) * step;
            this.sfx('seed', delay);
            const node = e.node, base = node.scaling.clone();
            node.scaling.copyFrom(base.scale(0.6));
            e.animating = true;
            this.tweens.add({
                owner: 'piece', delay, duration: this.pace * 0.9, easing: ease.outBack,
                update: t => node.scaling.copyFrom(base.scale(0.6 + 0.4 * t)),
                done: () => { e.animating = false; node.scaling.copyFrom(base); },
            });
        }
    }

    /**
     * Backgammon: stacks are rebuilt in place, and a single checker flies from the stack that
     * shrank to the one that grew (plus a hit checker flying to the bar).
     */
    syncBackgammon(state, next) {
        const B = this.B;
        const prev = this.pieces;
        const before = new Map([...prev].map(([i, e]) => [i, { owner: e.owner, n: parseInt(e.variant, 10) || 0 }]));
        const changed = [];
        for (let i = 0; i <= 28; i++) if (prev.get(i)?.key !== next.get(i)?.key) changed.push(i);
        for (const i of changed) {
            prev.get(i)?.node.dispose(false, false);
            prev.delete(i);
            const n = next.get(i);
            if (n) this.spawn(i, n);
        }
        if (changed.includes(28)) this.sfx('peg');

        // Who moved what: a cell that lost one checker and a cell that gained one, same colour.
        const countOf = (i, map) => map.get(i)?.n ?? 0;
        const after = new Map([...next].map(([i, d]) => [i, { owner: d.owner, n: parseInt(d.variant, 10) || 0 }]));
        const lost = changed.filter(i => i < 28 && countOf(i, after) < countOf(i, before));
        const gained = changed.filter(i => i < 28 && countOf(i, after) > countOf(i, before));
        for (const src of lost) {
            const owner = before.get(src).owner;
            const dst = gained.find(g => after.get(g)?.owner === owner && g !== 24 && g !== 25)
                ?? gained.find(g => after.get(g)?.owner === owner);
            if (dst === undefined) continue;
            this.flyChecker(owner, src, dst);
            gained.splice(gained.indexOf(dst), 1);
        }
        for (const bar of gained.filter(g => g === 24 || g === 25)) this.sfx('capture', 120);
    }

    flyChecker(owner, from, to) {
        const B = this.B;
        const stackTop = (i, n) => {
            const c = backgammonCell(i);
            const p = new B.Vector3(c.x, 0.1, c.z);
            if (c.kind === 'pt') { p.z += c.dir * (0.45 + ((n - 1) % 5) * 0.86); p.y += Math.floor((n - 1) / 5) * 0.15; }
            else if (c.kind === 'bar') p.y += (n - 1) * 0.15;
            else p.y += n * 0.065;
            return p;
        };
        const nFrom = (parseInt(this.pieces.get(from)?.variant, 10) || 0) + 1;
        const nTo = parseInt(this.pieces.get(to)?.variant, 10) || 1;
        const a = stackTop(from, nFrom), b = stackTop(to, nTo);
        const disc = B.MeshBuilder.CreateCylinder('flying-checker', { diameter: 0.84, height: 0.14, tessellation: 32 }, this.scene);
        disc.material = this.mats.plastic(owner === 1 ? this.state.xColor : this.state.oColor, { gloss: 0.75 });
        disc.position.copyFrom(a);
        disc.isPickable = false;
        const target = this.pieces.get(to)?.node;
        target?.setEnabled(false);
        const lift = 0.6 + B.Vector3.Distance(a, b) * 0.08;
        this.tweens.add({
            owner: 'piece', duration: this.pace * 1.2, easing: ease.inOutCubic,
            update: t => { B.Vector3.LerpToRef(a, b, t, disc.position); disc.position.y += Math.sin(Math.PI * t) * lift; },
            done: () => { disc.dispose(); target?.setEnabled(true); this.sfx('wood'); },
        });
    }

    // ── Capture trays ───────────────────────────────────────────────

    /**
     * Two wooden trays beside the board. Pieces X has taken sit in the right-hand tray starting
     * at X's end of the board; pieces O has taken sit in the left-hand tray from O's end.
     * The trays belong to the board, so the camera frames them too.
     */
    buildTrays() {
        const B = this.B;
        const box = this.boardBounds();
        if (!box) return null;
        const keys = [...this.board.cells.keys()];
        const first = this.cellPos(Math.min(...keys)), last = this.cellPos(Math.max(...keys));
        const y = first.y;
        const length = box.max.z - box.min.z - 0.2;
        const mat = this.mats.wood('tray', '#4a2f1b', '#2e1c0f', 11, 0.35);
        const felt = this.mats.plastic('#1f3b2d', { gloss: 0.05 });
        const make = (name, x) => {
            const tray = B.MeshBuilder.CreateBox(name, { width: 1.05, depth: length, height: 0.14 }, this.scene);
            tray.position.set(x, y - 0.07, box.center.z);
            tray.material = mat;
            tray.receiveShadows = true;
            tray.isPickable = false;
            tray.parent = this.board.root;
            const lining = B.MeshBuilder.CreateGround(name + '-felt', { width: 0.85, height: length - 0.2 }, this.scene);
            lining.position.set(x, y + 0.002, box.center.z);
            lining.material = felt;
            lining.receiveShadows = true;
            lining.isPickable = false;
            lining.parent = this.board.root;
            this.shadows.addShadowCaster(tray);
        };
        const right = box.max.x + 0.75, left = box.min.x - 0.75;
        make('tray-x', right);
        make('tray-o', left);
        // Direction from each player's end of the board towards the middle.
        const towardsO = Math.sign(first.z - last.z) || 1;
        return {
            y, length,
            // Pieces O lost were taken by X: X's tray.
            2: { x: right, from: last.z, dir: towardsO },
            1: { x: left, from: first.z, dir: -towardsO },
        };
    }

    traySlot(lostBy, k, n) {
        const t = this.trays[lostBy];
        const span = this.trays.length - 0.5;
        const step = Math.min(0.62, span / Math.max(n, 1));
        const start = t.from - t.dir * 0.15; // a little in from the board's end
        return new this.B.Vector3(t.x, this.trays.y, start + t.dir * (k * step));
    }

    clearTrays() {
        for (const t of this.trayPieces) t.node.dispose(false, false);
        this.trayPieces = [];
        this.trayKey = '';
    }

    /**
     * Sets out the lost pieces listed in the state. With <paramref name="animate"/>, pieces that
     * weren't there before wait (hidden) for the captured piece to fly in (see animateCapture).
     */
    syncTrays(state, animate) {
        if (!this.trays) return;
        const list = state.captured ?? [];
        const key = list.map(c => c.owner + c.piece).join(',');
        if (key === this.trayKey) return;
        const had = new Map();
        for (const t of this.trayPieces) had.set(t.owner + t.piece, (had.get(t.owner + t.piece) ?? 0) + 1);
        for (const t of this.trayPieces) t.node.dispose(false, false);
        this.trayPieces = [];
        this.trayKey = key;

        for (const owner of [1, 2]) {
            const mine = list.filter(c => c.owner === owner);
            mine.forEach((c, k) => {
                const node = this.factory.create(state.game, c.piece, owner, '');
                if (!node) return;
                node.scaling.scaleInPlace(0.55);
                node.position.copyFrom(this.traySlot(owner, k, mine.length));
                node.getChildMeshes().forEach(m => { m.isPickable = false; this.shadows.addShadowCaster(m); });
                node.parent = this.trayRoot;
                const id = owner + c.piece;
                const known = had.get(id) ?? 0;
                const pending = animate && known === 0;
                if (known > 0) had.set(id, known - 1);
                if (pending) node.setEnabled(false);
                this.trayPieces.push({ owner, piece: c.piece, node, pending });
            });
        }
    }

    /** A tray place waiting for this captured piece (same owner, preferably the same kind). */
    claimTraySlot(e) {
        const open = this.trayPieces.filter(t => t.pending && t.owner === e.owner);
        const slot = open.find(t => t.piece === e.piece) ?? open[0];
        if (slot) slot.pending = false;
        return slot;
    }

    /** Shows any tray piece whose captured piece never flew in (e.g. several changes at once). */
    releaseTrayPieces() {
        for (const t of this.trayPieces) {
            if (t.pending) { t.pending = false; t.node.setEnabled(true); }
        }
    }

    // ── Landing feel ────────────────────────────────────────────────

    /** A soft puff of dust where a piece lands. */
    dust(pos) {
        if (!this.gfx.effects || this.board.vertical) return;
        const B = this.B;
        const ps = new B.ParticleSystem('dust', 26, this.scene);
        ps.particleTexture = this.flare;
        ps.emitter = pos.add(new B.Vector3(0, 0.04, 0));
        ps.createCylinderEmitter(0.32, 0.02, 0.05, 0);
        ps.direction1 = new B.Vector3(-1, 0.25, -1);
        ps.direction2 = new B.Vector3(1, 0.6, 1);
        ps.color1 = new B.Color4(0.92, 0.88, 0.8, 0.5);
        ps.color2 = new B.Color4(0.75, 0.7, 0.62, 0.35);
        ps.colorDead = new B.Color4(0.7, 0.66, 0.6, 0);
        ps.minSize = 0.08; ps.maxSize = 0.22;
        ps.minLifeTime = 0.3; ps.maxLifeTime = 0.6;
        ps.minEmitPower = 0.35; ps.maxEmitPower = 0.9;
        ps.gravity = new B.Vector3(0, -0.6, 0);
        ps.manualEmitCount = 26;
        ps.blendMode = B.ParticleSystem.BLENDMODE_STANDARD;
        ps.start();
        setTimeout(() => { if (!this.disposed) ps.dispose(false); }, 1200);
    }

    /** Squash on landing, then spring back. */
    squash(e) {
        const node = e.node;
        const base = node.scaling.clone();
        this.tweens.add({
            owner: 'piece',
            duration: 260,
            easing: ease.linear,
            update: t => {
                // Quick squash over the first 30%, then a damped spring back through the rest.
                let k;
                if (t < 0.3) k = Math.sin((t / 0.3) * Math.PI / 2);
                else { const u = (t - 0.3) / 0.7; k = (1 - u) * Math.cos(u * Math.PI * 1.5); }
                node.scaling.set(base.x * (1 + 0.06 * k), base.y * (1 - 0.12 * k), base.z * (1 + 0.06 * k));
            },
            done: () => node.scaling.copyFrom(base),
        });
    }

    animateDrop(e, i, delay, quiet) {
        const B = this.B;
        const end = this.cellPos(i);
        const vertical = this.board.vertical;
        const start = vertical
            ? new B.Vector3(end.x, this.board.dropHeight, end.z)
            : end.add(new B.Vector3(0, 1.4, 0));
        const dist = B.Vector3.Distance(start, end);
        const node = e.node;
        node.position.copyFrom(start);
        if (delay > 0) node.setEnabled(false);
        e.animating = true;
        this.tweens.add({
            owner: 'piece',
            delay,
            duration: vertical ? this.pace + dist * 55 : this.pace * 1.1,
            easing: vertical ? ease.outBounce : ease.outCubic,
            update: t => {
                if (!node.isEnabled()) node.setEnabled(true);
                B.Vector3.LerpToRef(start, end, t, node.position);
            },
            done: () => {
                e.animating = false;
                node.setEnabled(true);
                if (!quiet) {
                    this.landingEffect(e, end);
                    this.sfx(this.landingSound(e));
                    if (!vertical && this.state.game !== 'Battleship') { this.dust(end); this.squash(e); }
                }
            },
        });
    }

    animateMove(e, from, to, n) {
        const B = this.B;
        this.tweens.cancelOwner(e);
        const a = this.cellPos(from);
        const b = this.cellPos(to);
        const dist = B.Vector3.Distance(a, b);
        // Pieces are picked up, carried in an arc (higher for long moves and knights' jumps), and set down.
        const lift = 0.22;
        const arc = e.piece === 'Knight' ? 0.9 : Math.min(0.75, 0.15 + dist * 0.1);
        const node = e.node;
        const dir = b.subtract(a);
        const tiltAxis = dist > 0.01 ? new B.Vector3(dir.z, 0, -dir.x).normalize() : null;
        node.metadata = { cell: to };
        e.animating = true;
        this.pieces.set(to, e);
        const duration = this.pace * (1.05 + Math.min(dist, 6) * 0.12);
        this.tweens.add({
            owner: 'piece',
            duration,
            easing: ease.linear,
            update: t => {
                // 0–18%: lift; 18–85%: travel; 85–100%: set down.
                const up = t < 0.18 ? ease.outCubic(t / 0.18) : t > 0.85 ? 1 - ease.inCubic((t - 0.85) / 0.15) : 1;
                const travel = t <= 0.18 ? 0 : t >= 0.85 ? 1 : ease.inOutCubic((t - 0.18) / 0.67);
                B.Vector3.LerpToRef(a, b, travel, node.position);
                node.position.y += lift * up + Math.sin(Math.PI * travel) * arc;
                if (tiltAxis) {
                    // Lean into the move, straightening as it lands.
                    const lean = Math.sin(Math.PI * travel) * 0.16;
                    node.rotationQuaternion = B.Quaternion.RotationAxis(tiltAxis, lean);
                }
            },
            done: () => {
                e.animating = false;
                node.position.copyFrom(b);
                node.rotationQuaternion = null;
                this.sfx('wood');
                if (e.piece !== n.piece || e.variant !== n.variant) {
                    // Promotion (e.g. draughts king, chess queen): swap the model and pop it.
                    this.sfx('chime', 60);
                    node.dispose(false, false);
                    this.pieces.delete(to);
                    const promoted = this.spawn(to, n);
                    if (promoted) this.animatePop(promoted);
                } else {
                    Object.assign(e, n, { node });
                    this.dust(b);
                    this.squash(e);
                }
            },
        });
    }

    animateCapture(e, i, quiet) {
        const B = this.B;
        const node = e.node;
        node.isPickable = false;
        node.getChildMeshes().forEach(m => { m.isPickable = false; });
        const startPos = node.position.clone();
        const slot = this.trays ? this.claimTraySlot(e) : null;
        if (slot) {
            // Knocked off the board in a high arc into the capturer's tray.
            if (!quiet) {
                this.burst(startPos.add(new B.Vector3(0, 0.3, 0)), '#ffffff', '#9ca3af', 14, 1.2);
                this.sfx('capture');
            }
            const end = slot.node.position.clone();
            const baseScale = node.scaling.clone();
            const endScale = slot.node.scaling.clone();
            const height = 1.6 + B.Vector3.Distance(startPos, end) * 0.12;
            const spin = (Math.random() < 0.5 ? -1 : 1) * Math.PI * 2;
            this.tweens.add({
                owner: 'piece',
                duration: this.pace * (quiet ? 0.8 : 2),
                easing: ease.linear,
                update: t => {
                    const u = ease.inOutCubic(t);
                    B.Vector3.LerpToRef(startPos, end, u, node.position);
                    node.position.y += Math.sin(Math.PI * u) * height;
                    B.Vector3.LerpToRef(baseScale, endScale, u, node.scaling);
                    node.rotation.y = spin * u;
                },
                done: () => {
                    node.dispose(false, false);
                    slot.node.setEnabled(true);
                    if (!quiet) this.dust(end);
                },
            });
            return;
        }
        const baseScale = node.scaling.clone();
        if (!quiet) {
            this.burst(startPos.add(new B.Vector3(0, 0.3, 0)), '#ffffff', '#9ca3af', 18, 1.4);
            this.sfx('capture');
        }
        this.tweens.add({
            owner: 'piece',
            duration: this.pace * (quiet ? 0.6 : 1),
            easing: ease.inCubic,
            update: t => {
                node.scaling.copyFrom(baseScale.scale(1 - t * 0.9));
                node.position.y = startPos.y - t * 0.25;
                node.getChildMeshes().forEach(m => { m.visibility = 1 - t; });
            },
            done: () => node.dispose(false, false),
        });
    }

    animateFlip(e) {
        const pivot = e.node.getChildTransformNodes(false).find(n => n.name.endsWith('pivot'));
        if (!pivot) return;
        const baseY = pivot.position.y;
        this.sfx('flip');
        e.animating = true;
        this.tweens.add({
            owner: 'piece',
            duration: this.pace * 1.3,
            easing: ease.inOutCubic,
            update: t => {
                pivot.rotation.z = Math.PI * (1 - t);
                pivot.position.y = baseY + Math.sin(Math.PI * t) * 0.35;
            },
            done: () => {
                e.animating = false;
                pivot.rotation.z = 0;
                pivot.position.y = baseY;
            },
        });
    }

    animatePop(e) {
        const node = e.node;
        const base = node.scaling.clone();
        e.animating = true;
        this.tweens.add({
            owner: 'piece',
            duration: this.pace * 1.2,
            easing: ease.outBack,
            update: t => node.scaling.copyFrom(base.scale(Math.max(0.01, t))),
            done: () => { e.animating = false; node.scaling.copyFrom(base); },
        });
        this.burst(node.position.add(new this.B.Vector3(0, 0.4, 0)), '#fde047', '#f59e0b', 30, 2);
    }

    landingEffect(e, pos) {
        if (this.state.game !== 'Battleship') return;
        if (e.piece === 'Hit') this.burst(pos.add(new this.B.Vector3(0, 0.3, 0)), '#ffb74d', '#e53935', 50, 3);
        else if (e.piece === 'Miss') this.burst(pos.add(new this.B.Vector3(0, 0.1, 0)), '#e0f2fe', '#38bdf8', 36, 2.2);
    }

    // ── Particles ───────────────────────────────────────────────────

    burst(pos, hexA, hexB, count, power) {
        if (!this.gfx.effects) return;
        const B = this.B;
        const ps = new B.ParticleSystem('burst', count, this.scene);
        ps.particleTexture = this.flare;
        ps.emitter = pos.clone();
        ps.createSphereEmitter(0.15);
        ps.color1 = B.Color4.FromHexString(normaliseHex(hexA) + 'ff');
        ps.color2 = B.Color4.FromHexString(normaliseHex(hexB) + 'ff');
        ps.colorDead = new B.Color4(0, 0, 0, 0);
        ps.minSize = 0.04; ps.maxSize = 0.14;
        ps.minLifeTime = 0.25; ps.maxLifeTime = 0.7;
        ps.minEmitPower = power * 0.4; ps.maxEmitPower = power;
        ps.gravity = new B.Vector3(0, -5, 0);
        ps.manualEmitCount = count;
        ps.blendMode = B.ParticleSystem.BLENDMODE_ADD;
        ps.start();
        setTimeout(() => { if (!this.disposed) ps.dispose(false); }, 1500);
    }

    refreshEffects(state) {
        if (state.game !== 'Battleship' || !this.gfx?.effects) { this.clearEffects(); return; }
        const B = this.B;
        for (const [i, ps] of this.effects) {
            if (state.pieces[i] !== 'Hit') { ps.dispose(false); this.effects.delete(i); }
        }
        state.pieces.forEach((p, i) => {
            if (p !== 'Hit' || this.effects.has(i) || !this.board.cells.has(i)) return;
            const ps = new B.ParticleSystem('fire', 40, this.scene);
            ps.particleTexture = this.flare;
            ps.emitter = this.cellPos(i).add(new B.Vector3(0, 0.38, 0));
            ps.createConeEmitter(0.08, Math.PI / 8);
            ps.color1 = new B.Color4(1, 0.75, 0.3, 1);
            ps.color2 = new B.Color4(1, 0.3, 0.1, 1);
            ps.colorDead = new B.Color4(0.2, 0.2, 0.2, 0);
            ps.minSize = 0.05; ps.maxSize = 0.16;
            ps.minLifeTime = 0.2; ps.maxLifeTime = 0.5;
            ps.emitRate = 30;
            ps.minEmitPower = 0.3; ps.maxEmitPower = 0.8;
            ps.gravity = new B.Vector3(0, 1.2, 0);
            ps.blendMode = B.ParticleSystem.BLENDMODE_ADD;
            ps.start();
            this.effects.set(i, ps);
        });
    }

    clearEffects() {
        for (const ps of this.effects.values()) ps.dispose(false);
        this.effects.clear();
    }

    // ── Result / end-of-game ────────────────────────────────────────

    updateResult(prev, state) {
        const over = state.result !== 'InProgress';
        const wasOver = prev ? prev.result !== 'InProgress' : false;
        const shield = this.board.shield;
        if (shield) {
            // Open when the game is over, or when the viewer is the code maker (setting or seeing the secret).
            const secretShown = [110, 111, 112, 113].some(i => state.pieces[i]) || state.clickable.some(i => i >= 110);
            const target = over || secretShown ? -1.9 : 0;
            if (Math.abs(shield.rotation.x - target) > 1e-3) {
                const from = shield.rotation.x;
                this.tweens.add({
                    owner: 'shield', duration: 700, easing: ease.outBack,
                    update: t => { shield.rotation.x = from + (target - from) * t; },
                });
            }
        }
        if (over && !wasOver && prev) {
            for (const i of state.winLine) {
                if (this.board.cells.has(i)) this.burst(this.cellPos(i).add(new this.B.Vector3(0, 0.5, 0)), COLOURS.win, '#f59e0b', 40, 2.6);
            }
        }
    }

    // ── Markers & highlights ────────────────────────────────────────

    clearMarkers() {
        this.highlight.removeAllMeshes();
        for (const { mesh } of this.markers) mesh.dispose(false, false);
        this.markers = [];
        for (const m of this.ownedMaterials) { m.diffuseTexture?.dispose(); m.emissiveTexture?.dispose(); m.dispose(); }
        this.ownedMaterials = [];
    }

    markerPos(i, lift = 0) {
        const cell = this.board.cells.get(i);
        const p = (cell.marker ?? cell.pos).clone();
        if (this.board.vertical) p.z -= 0.28;
        else p.y += this.board.markerLift + lift;
        return p;
    }

    addMarker(mesh, hex, alpha = 0.9, pulse = false) {
        const B = this.B;
        mesh.isPickable = false;
        mesh.parent = this.markerRoot;
        mesh.material = this.mats.glow(hex, alpha);
        const c = B.Color3.FromHexString(normaliseHex(hex));
        mesh.metadata = { glow: new B.Color4(c.r, c.g, c.b, 1) };
        this.markers.push({ mesh, pulse });
        return mesh;
    }

    ring(i, hex, diameter, thickness = 0.05, pulse = false, alpha = 0.9) {
        const B = this.B;
        if (this.gfx?.palette === 'highContrast') { thickness *= 1.7; alpha = 1; }
        const m = B.MeshBuilder.CreateTorus('ring', { diameter, thickness, tessellation: 48 }, this.scene);
        m.position.copyFrom(this.markerPos(i));
        if (this.board.vertical) m.rotation.x = Math.PI / 2;
        return this.addMarker(m, hex, alpha, pulse);
    }

    square(i, hex, pulse = true) {
        const B = this.B;
        const side = 0.9;
        const m = B.MeshBuilder.CreateTorus('square', { diameter: side * Math.SQRT2, thickness: 0.05, tessellation: 4 }, this.scene);
        m.rotation.y = Math.PI / 4;
        m.position.copyFrom(this.markerPos(i));
        if (this.board.vertical) { m.rotation.set(Math.PI / 2, 0, Math.PI / 4); }
        return this.addMarker(m, hex, 0.9, pulse);
    }

    /** A flat tinted square on the cell, under any piece (no bloom). */
    tile(i, hex, alpha) {
        const B = this.B;
        const m = B.MeshBuilder.CreateGround('tile', { width: 0.96, height: 0.96 }, this.scene);
        m.position.copyFrom(this.markerPos(i, 0.001));
        this.addMarker(m, hex, alpha, false);
        m.metadata = null; // keep it out of the glow layer
        return m;
    }

    dot(i, hex, diameter, alpha = 0.85, pulse = false) {
        const B = this.B;
        const m = B.MeshBuilder.CreateDisc('dot', { radius: diameter / 2, tessellation: 32, sideOrientation: B.Mesh.DOUBLESIDE }, this.scene);
        m.position.copyFrom(this.markerPos(i, 0.004));
        if (!this.board.vertical) m.rotation.x = Math.PI / 2;
        return this.addMarker(m, hex, alpha, pulse);
    }

    /** Translucent preview of a hovered placement (Battleship ships), shaped like the real hull. */
    ghostPreview(state) {
        if (!state.ghost?.length) return;
        const pieces = state.pieces.slice(), owners = state.owners.slice();
        for (const g of state.ghost) { pieces[g.index] = g.piece; owners[g.index] = g.owner; }
        for (const g of state.ghost) {
            if (!this.board.cells.has(g.index)) continue;
            const node = this.factory.create(state.game, g.piece, g.owner, shipVariant(pieces, owners, state.size, g.index));
            if (!node) continue;
            node.position.copyFrom(this.cellPos(g.index));
            node.getChildMeshes().forEach(m => { m.visibility = 0.5; m.isPickable = false; });
            node.parent = this.markerRoot;
            this.markers.push({ mesh: node, pulse: false });
        }
    }

    ghost(i) {
        const state = this.state;
        if (state.currentPlayer === 0) return;
        const node = this.factory.create(state.game, 'Mark', state.currentPlayer, variantFor(state, i, 'Mark'));
        if (!node) return;
        node.position.copyFrom(this.cellPos(i));
        node.getChildMeshes().forEach(m => { m.visibility = 0.45; m.isPickable = false; });
        node.parent = this.markerRoot;
        this.markers.push({ mesh: node, pulse: false });
    }

    updateMarkers(state) {
        if (!this.board) return;
        this.clearMarkers();
        const B = this.B;
        const game = state.game;
        const has = i => this.board.cells.has(i);

        // Last move: tint the squares it came from and went to (or ring the placed stone).
        const last = (state.lastMove ?? []).filter(has);
        if (LAST_MOVE_TILES.has(game) && !this.board.vertical) {
            last.forEach((i, k) => this.tile(i, COLOURS.lastMove, k === last.length - 1 ? 0.34 : 0.2));
        } else if (LAST_MOVE_RINGS.has(game)) {
            const i = last[last.length - 1];
            if (i !== undefined) this.ring(i, COLOURS.lastMove, game === 'ConnectFour' ? 0.98 : 1.12, 0.05, false, 0.85);
        }

        // Selected piece: lift it and outline it.
        for (const [i, e] of this.pieces) {
            const lifted = i === state.selected;
            const baseY = this.cellPos(i).y;
            const target = baseY + (lifted ? 0.15 : 0);
            if (!e.animating && Math.abs(e.node.position.y - target) > 1e-3) {
                const from = e.node.position.y;
                this.tweens.cancelOwner(e);
                this.tweens.add({ owner: e, duration: 160, easing: ease.outCubic, update: t => { e.node.position.y = from + (target - from) * t; } });
            }
            if (lifted) e.node.getChildMeshes().forEach(m => this.highlight.addMesh(m, B.Color3.FromHexString(COLOURS.selected)));
        }
        if (state.selected != null && has(state.selected)) this.ring(state.selected, COLOURS.selected, 0.9, 0.05);

        // Legal destinations
        for (const i of state.validDestinations) {
            if (!has(i)) continue;
            if (MOVEMENT_GAMES.has(game)) {
                const occupant = this.pieces.get(i);
                if (occupant && occupant.owner !== state.currentPlayer) {
                    this.ring(i, COLOURS.capture, 0.88, 0.06, true);
                    this.dot(i, COLOURS.capture, 0.9, 0.12);
                } else {
                    this.dot(i, COLOURS.valid, 0.52, 0.16); // soft halo
                    this.dot(i, COLOURS.valid, 0.26, 0.9, true);
                }
            } else if (GHOST_GAMES.has(game)) {
                if (!this.pieces.has(i)) this.ghost(i);
            } else if (game === 'Backgammon') {
                this.dot(i, COLOURS.valid, 0.42, 0.85, true);
            } else if (game === 'Battleship' && !state.ghost?.length) {
                this.ring(i, COLOURS.target, 0.6, 0.04, true);
                this.dot(i, COLOURS.target, 0.12);
            }
        }

        this.ghostPreview(state);

        // Nine Men's Morris: stack the men each side still has in hand beside the board,
        // and mark legal placements / removals.
        if (game === 'NineMensMorris' && this.board.hand) {
            for (const [owner, cell, side] of [[1, 1, 'X'], [2, 2, 'O']]) {
                const inHand = 9 - (state.counts[cell] ?? 0);
                for (let k = 0; k < inHand; k++) {
                    const man = this.factory.create(game, 'Pawn', owner, '');
                    if (!man) continue;
                    man.position.copyFrom(this.board.hand[side]);
                    man.position.z += (k - 4) * 0.78; // one row of up to nine along the board's side
                    man.getChildMeshes().forEach(m => { m.isPickable = false; });
                    man.parent = this.markerRoot;
                    this.markers.push({ mesh: man, pulse: false });
                }
            }
            for (const i of state.clickable) if (has(i) && !this.pieces.has(i)) this.dot(i, COLOURS.valid, 0.2, 0.5);
        }

        // Backgammon: ghost dice invite a roll; numbers on stacks taller than five.
        if (game === 'Backgammon') {
            if (state.selected == null) {
                for (const i of state.clickable) if (i !== 28 && has(i)) this.ring(i, COLOURS.valid, 0.8, 0.03, false, 0.5);
            }
            if (state.clickable.includes(28)) {
                const ghost = this.factory.create(game, 'Hit', state.currentPlayer, '5,2');
                if (ghost) {
                    ghost.position.copyFrom(this.cellPos(28));
                    ghost.getChildMeshes().forEach(m => { m.visibility = 0.55; m.isPickable = false; });
                    ghost.parent = this.markerRoot;
                    this.markers.push({ mesh: ghost, pulse: true });
                }
                this.ring(28, COLOURS.submit, 2.2, 0.05, true, 0.8);
            }
            for (let i = 0; i < 28; i++) {
                const n = state.counts[i] ?? 0;
                if (n <= 5 || !this.pieces.has(i)) continue;
                const c = backgammonCell(i);
                const label = B.MeshBuilder.CreateGround('stack-count', { width: 0.5, height: 0.3 }, this.scene);
                label.position.set(c.x, 0.5, c.z + (c.kind === 'pt' ? c.dir * 0.45 : 0));
                label.material = this.mats.canvas(`count-${n}`, 128, 80, ctx => {
                    ctx.clearRect(0, 0, 128, 80);
                    ctx.fillStyle = 'rgba(30, 14, 4, 0.7)';
                    ctx.beginPath(); ctx.roundRect(4, 4, 120, 72, 30); ctx.fill();
                    ctx.fillStyle = '#ffe7c2';
                    ctx.font = '700 52px "Segoe UI", system-ui, sans-serif';
                    ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
                    ctx.fillText(String(n), 64, 44);
                }, { alpha: true, emissive: 0.6 });
                label.isPickable = false;
                label.parent = this.markerRoot;
                this.markers.push({ mesh: label, pulse: false });
            }
        }

        // Mancala: ring the pits you may sow from, and label every pit with its seed count.
        if (game === 'Mancala') {
            for (const i of state.clickable) if (has(i)) this.ring(i, COLOURS.valid, 1.02, 0.035, state.validDestinations.includes(i), 0.6);
            for (let i = 0; i < 14; i++) {
                const cell = this.board.cells.get(i);
                if (!cell) continue;
                const n = state.counts[i] ?? 0;
                const label = B.MeshBuilder.CreateGround('count', { width: cell.store ? 0.7 : 0.5, height: cell.store ? 0.42 : 0.3 }, this.scene);
                label.position.copyFrom(cell.labelPos);
                label.material = this.mats.canvas(`count-${n}`, 128, 80, ctx => {
                    ctx.clearRect(0, 0, 128, 80);
                    ctx.fillStyle = 'rgba(30, 14, 4, 0.7)';
                    ctx.beginPath(); ctx.roundRect(4, 4, 120, 72, 30); ctx.fill();
                    ctx.fillStyle = '#ffe7c2';
                    ctx.font = '700 52px "Segoe UI", system-ui, sans-serif';
                    ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
                    ctx.fillText(String(n), 64, 44);
                }, { alpha: true, emissive: 0.6 });
                label.isPickable = false;
                label.parent = this.markerRoot;
                this.markers.push({ mesh: label, pulse: false });
            }
        }

        // Othello: show every legal move as a subtle dot.
        if (game === 'Othello') {
            for (const i of state.clickable) if (has(i) && !this.pieces.has(i)) this.dot(i, COLOURS.valid, 0.16, 0.55);
        }

        // Code Breaker: active row slots and the submit button.
        if (game === 'CodeBreaker') {
            for (const i of state.clickable) {
                const cell = this.board.cells.get(i);
                if (!cell) continue;
                if (i % 11 === 4) this.submitButton(cell.slotCentre ?? cell.pos);
                else this.ring(i, COLOURS.hint, 0.5, 0.03, true, 0.7);
            }
        }

        if (state.hint != null && has(state.hint)) this.ring(state.hint, COLOURS.hint, 0.95, 0.06, true);
        for (const i of state.fork) if (has(i)) this.square(i, COLOURS.fork);
        for (const i of state.block) if (has(i)) this.square(i, COLOURS.block);
        for (const i of state.draw) if (has(i)) this.square(i, COLOURS.draw);
        for (const i of state.spotlight ?? []) if (has(i)) this.ring(i, COLOURS.hint, 0.95, 0.06, true);
        if (this.focusCell >= 0 && has(this.focusCell)) this.square(this.focusCell, COLOURS.focus, false);

        // Winning pieces + line
        if (state.result !== 'InProgress' && state.winLine.length) {
            for (const i of state.winLine) {
                const e = this.pieces.get(i);
                e?.node.getChildMeshes().forEach(m => this.highlight.addMesh(m, B.Color3.FromHexString(COLOURS.win)));
            }
            if (LINE_GAMES.has(game) && state.winLine.length >= 3) this.winLine(state.winLine);
            if (game === 'Hex') this.winPath(state.winLine);
        }

        for (const h of state.heat) if (has(h.index)) this.heatLabel(h);

        // Go: at the end, mark each side's territory with small squares in their colour.
        if (state.territory?.length) {
            state.territory.forEach((owner, i) => {
                if (!owner || !has(i) || this.pieces.has(i)) return;
                const m = B.MeshBuilder.CreateBox('territory', { width: 0.32, height: 0.03, depth: 0.32 }, this.scene);
                m.position.copyFrom(this.markerPos(i, 0.01));
                m.material = this.mats.plastic(owner === 1 ? state.xColor : state.oColor, { gloss: 0.6 });
                m.isPickable = false;
                m.parent = this.markerRoot;
                this.markers.push({ mesh: m, pulse: false });
            });
        }
    }

    submitButton(pos) {
        const B = this.B;
        const btn = B.MeshBuilder.CreateCylinder('submit', { diameter: 0.62, height: 0.08, tessellation: 40 }, this.scene);
        btn.position.copyFrom(pos);
        btn.position.y += 0.05;
        this.addMarker(btn, COLOURS.submit, 0.95, true);
        const label = B.MeshBuilder.CreateGround('submit-label', { width: 0.5, height: 0.5 }, this.scene);
        label.position.copyFrom(pos);
        label.position.y += 0.095;
        const mat = this.mats.canvas('submit-check', 128, 128, ctx => {
            ctx.clearRect(0, 0, 128, 128);
            ctx.strokeStyle = '#ffffff';
            ctx.lineWidth = 16;
            ctx.lineCap = 'round';
            ctx.lineJoin = 'round';
            ctx.beginPath();
            ctx.moveTo(30, 66); ctx.lineTo(54, 90); ctx.lineTo(98, 40);
            ctx.stroke();
        }, { alpha: true, emissive: 1 });
        label.material = mat;
        label.isPickable = false;
        label.parent = this.markerRoot;
        this.markers.push({ mesh: label, pulse: false });
    }

    winLine(cells) {
        const B = this.B;
        let a = cells[0], b = cells[0], best = -1;
        for (const i of cells) for (const j of cells) {
            const d = B.Vector3.DistanceSquared(this.cellPos(i), this.cellPos(j));
            if (d > best) { best = d; a = i; b = j; }
        }
        const off = this.board.vertical ? new B.Vector3(0, 0, -0.3) : new B.Vector3(0, 0.3, 0);
        const tube = B.MeshBuilder.CreateTube('win-line', {
            path: [this.cellPos(a).add(off), this.cellPos(b).add(off)], radius: 0.06, tessellation: 16, cap: B.Mesh.CAP_ALL,
        }, this.scene);
        this.addMarker(tube, COLOURS.win, 0.95, true);
    }

    /** A glowing line that follows a (possibly winding) chain of cells, e.g. Hex's winning path. */
    winPath(cells) {
        const B = this.B;
        const pts = cells.filter(i => this.board.cells.has(i)).map(i => this.cellPos(i).add(new B.Vector3(0, 0.32, 0)));
        if (pts.length < 2) return;
        const tube = B.MeshBuilder.CreateTube('win-path', { path: pts, radius: 0.07, tessellation: 12, cap: B.Mesh.CAP_ALL }, this.scene);
        this.addMarker(tube, COLOURS.win, 0.95, true);
    }

    heatLabel(h) {
        const B = this.B;
        const tex = new B.DynamicTexture('heat', { width: 128, height: 128 }, this.scene, true);
        const ctx = tex.getContext();
        ctx.clearRect(0, 0, 128, 128);
        if (h.t != null) {
            const r = Math.round(0xe3 + h.t * (0xff - 0xe3));
            const g = Math.round(0xf2 + h.t * (0xe0 - 0xf2));
            const bl = Math.round(0xfd + h.t * (0x66 - 0xfd));
            ctx.fillStyle = `rgba(${r},${g},${bl},0.82)`;
            roundRect(ctx, 6, 6, 116, 116, 18);
            ctx.fill();
        }
        ctx.textAlign = 'center';
        ctx.textBaseline = 'middle';
        if (h.score != null) {
            ctx.fillStyle = '#1e3a8a';
            ctx.font = '700 44px "Segoe UI", system-ui, sans-serif';
            ctx.fillText(String(h.score), 64, h.label ? 52 : 64);
        }
        if (h.label) {
            ctx.fillStyle = '#92400e';
            ctx.font = '600 22px "Segoe UI", system-ui, sans-serif';
            ctx.fillText(h.label.slice(0, 10), 64, 96);
        }
        tex.hasAlpha = true;
        tex.update(true);
        const mat = new B.StandardMaterial('heat-mat', this.scene);
        mat.diffuseTexture = tex;
        mat.emissiveTexture = tex;
        mat.useAlphaFromDiffuseTexture = true;
        mat.disableLighting = true;
        mat.backFaceCulling = false;
        this.ownedMaterials.push(mat);
        const plane = B.MeshBuilder.CreatePlane('heat', { size: 0.9 }, this.scene);
        plane.position.copyFrom(this.markerPos(h.index, 0.006));
        if (!this.board.vertical) plane.rotation.x = Math.PI / 2;
        plane.material = mat;
        plane.isPickable = false;
        plane.parent = this.markerRoot;
        this.markers.push({ mesh: plane, pulse: false });
    }

    pulseMarkers() {
        if (!this.markers.length || !this.gfx?.animations || this.gfx.reduceMotion) return;
        const s = 1 + Math.sin(performance.now() / 260) * 0.07;
        for (const m of this.markers) if (m.pulse) m.mesh.scaling.setAll(s);
    }

    // ── Pointer interaction ─────────────────────────────────────────

    onPointer(pi) {
        const T = this.B.PointerEventTypes;
        if (pi.type === T.POINTERMOVE) {
            this.setHover(this.pickCell());
        } else if (pi.type === T.POINTERTAP) {
            if (pi.event.pointerType === 'mouse' && pi.event.button !== 0) return;
            const c = this.pickCell();
            if (c >= 0) this.invoke('OnSceneCellClick', this.resolveTarget(c));
        } else if (pi.type === T.POINTERDOUBLETAP) {
            if (this.pickCell() < 0) this.moveCamera(this.home, 450);
        }
    }

    pickCell() {
        const scene = this.scene;
        const pick = scene.pick(scene.pointerX, scene.pointerY,
            m => m.isPickable && m.isEnabled() && (m.metadata?.cell !== undefined || !!m.metadata?.pieceRoot));
        if (!pick?.hit) return -1;
        const md = pick.pickedMesh.metadata;
        if (md.cell !== undefined) return md.cell;
        return md.pieceRoot?.metadata?.cell ?? -1;
    }

    /** Connect Four: any cell in a column targets that column's playable slot. */
    resolveTarget(c) {
        if (this.state?.game !== 'ConnectFour' || c < 0) return c;
        const size = this.state.size;
        for (const i of this.clickable) if (i % size === c % size) return i;
        return c;
    }

    setHover(c) {
        if (c === this.hoverCell) return;
        this.hoverCell = c;
        this.updateHoverMesh();
        if (c < 0) this.invoke('OnSceneHoverEnd');
        else this.invoke('OnSceneCellHover', this.resolveTarget(c));
    }

    updateHoverMesh() {
        const c = this.hoverCell;
        const target = this.resolveTarget(c);
        const active = c >= 0 && (this.clickable.has(target) || this.pieces.has(c));
        this.canvas.style.cursor = c >= 0 && this.clickable.has(target) ? 'pointer' : 'grab';
        if (!this.hoverMesh) return;
        this.hoverMesh.setEnabled(active);
        if (!active) return;
        const p = this.cellPos(c);
        if (this.board.vertical) {
            const size = this.state.size;
            const top = this.cellPos(c % size), bottom = this.cellPos((size - 1) * size + (c % size));
            this.hoverMesh.position.set(p.x, (top.y + bottom.y) / 2, -0.3);
        } else {
            this.hoverMesh.position.set(p.x, p.y + 0.003, p.z);
        }
    }

    /** Plays a synthesised board sound; identical sounds within 25 ms collapse into one. */
    sfx(kind, delayMs = 0) {
        if (!kind || this.disposed) return;
        const now = performance.now() + delayMs;
        this._sfx ??= {};
        if (this._sfx[kind] && Math.abs(now - this._sfx[kind]) < 25) return;
        this._sfx[kind] = now;
        window.tttSound?.effect(kind, delayMs);
    }

    /** The sound a piece makes when it lands, per game. */
    landingSound(e) {
        switch (this.state.game) {
            case 'TicTacToe': return 'neon';
            case 'Gomoku': case 'Othello': case 'Hex': case 'Go': case 'ChineseCheckers': return 'stone';
            case 'ConnectFour': return 'plastic';
            case 'CodeBreaker': return 'peg';
            case 'DotsAndBoxes': return e.piece === 'Pawn' ? 'chime' : 'scribble';
            case 'Battleship': return e.piece === 'Hit' ? 'boom' : e.piece === 'Miss' ? 'splash' : 'peg';
            default: return 'wood';
        }
    }

    invoke(method, ...args) {
        if (this.disposed) return;
        this.dotnet.invokeMethodAsync(method, ...args).catch(() => { /* circuit gone */ });
    }

    // ── Camera ──────────────────────────────────────────────────────

    /** World-space bounding box of the board (excluding the Connect Four table top). */
    boardBounds() {
        const B = this.B;
        let min = new B.Vector3(Infinity, Infinity, Infinity);
        let max = new B.Vector3(-Infinity, -Infinity, -Infinity);
        for (const m of this.board.root.getChildMeshes()) {
            if (m.name === 'c4-table') continue;
            m.computeWorldMatrix(true);
            const bb = m.getBoundingInfo().boundingBox;
            min = B.Vector3.Minimize(min, bb.minimumWorld);
            max = B.Vector3.Maximize(max, bb.maximumWorld);
        }
        if (!Number.isFinite(min.x)) return null;
        return { min, max, center: B.Vector3.Center(min, max) };
    }

    /** The board's bounds plus headroom for tall pieces: what the camera must keep in view. */
    framingBox() {
        const box = this.boardBounds();
        if (!box) return null;
        const min = box.min.clone(), max = box.max.clone();
        if (!this.board.vertical) max.y += 0.8; // room for tall pieces
        return { min, max, center: this.B.Vector3.Center(min, max) };
    }

    /** Refits the distance of the camera move in progress for the canvas's current shape. */
    refitCameraGoal() {
        const goal = this.cameraGoal, frame = this.framingBox();
        if (!goal || !frame) return;
        const radius = this.fitDistance(frame.min, frame.max, frame.center, goal.alpha, goal.beta);
        if (this.home && Math.abs(this.home.alpha - goal.alpha) < 1e-6 && Math.abs(this.home.beta - goal.beta) < 1e-6)
            this.home = { ...this.home, radius, target: frame.center };
        this.camera.lowerRadiusLimit = Math.min(this.camera.lowerRadiusLimit ?? radius, radius * 0.45);
        this.camera.upperRadiusLimit = Math.max(this.camera.upperRadiusLimit ?? radius, radius * 1.8);
        this.moveCamera({ ...goal, radius, target: frame.center }, 350);
    }

    frameCamera(animate, keepAngles = false) {
        if (!this.board || !this.camera) return;
        const frame = this.framingBox();
        if (!frame) return;
        const { min, max, center } = frame;
        const cam = this.camera;
        // keepAngles (resize): refit distance for the new aspect ratio but leave the user's orbit alone.
        const angles = keepAngles ? { alpha: cam.alpha, beta: cam.beta } : this.board.camera;
        const dist = this.fitDistance(min, max, center, angles.alpha, angles.beta);
        const homeDist = keepAngles ? this.fitDistance(min, max, center, this.board.camera.alpha, this.board.camera.beta) : dist;
        cam.lowerRadiusLimit = Math.min(dist, homeDist) * 0.45;
        cam.upperRadiusLimit = Math.max(dist, homeDist) * 1.8;
        this.home = { alpha: this.board.camera.alpha, beta: this.board.camera.beta, radius: homeDist, target: center };
        const view = { ...angles, radius: dist, target: center };
        if (animate) this.moveCamera(view, 600);
        else {
            this.tweens.cancelOwner('camera');
            this.cameraGoal = null;
            cam.alpha = view.alpha; cam.beta = view.beta; cam.radius = view.radius;
            // cloneAlphaBetaRadius: keep the angles and distance just set (by default setTarget
            // keeps the old camera position and recomputes them, undoing the fit).
            cam.setTarget(view.target.clone(), false, false, true);
        }
    }

    /** A new game: fade the canvas in while the camera swoops down from high and wide to its home view. */
    flyIn() {
        this.frameCamera(false);
        if (!this.gfx.animations || this.gfx.reduceMotion || !this.home) return;
        const cam = this.camera, home = this.home;
        cam.alpha = home.alpha + 0.85;
        cam.beta = Math.max(0.12, home.beta - 0.45);
        cam.radius = Math.min(home.radius * 1.7, cam.upperRadiusLimit ?? Infinity);
        cam.setTarget(home.target.clone(), false, false, true);
        this.moveCamera({ ...home }, 1150, ease.outCubic);
        const style = this.canvas.style;
        style.transition = 'none';
        style.opacity = '0';
        requestAnimationFrame(() => requestAnimationFrame(() => {
            style.transition = 'opacity 450ms ease-out';
            style.opacity = '1';
        }));
    }

    /** Smallest orbit radius at which every corner of the box is inside the view frustum. */
    fitDistance(min, max, center, alpha, beta) {
        const B = this.B, cam = this.camera;
        const aspect = this.engine.getAspectRatio(cam) || 1;
        const tanV = Math.tan(cam.fov / 2);
        const tanH = tanV * aspect;
        const toCam = new B.Vector3(Math.cos(alpha) * Math.sin(beta), Math.cos(beta), Math.sin(alpha) * Math.sin(beta));
        const forward = toCam.scale(-1);
        const right = B.Vector3.Cross(B.Vector3.Up(), forward).normalize();
        const up = B.Vector3.Cross(forward, right).normalize();
        let d = 1;
        for (const x of [min.x, max.x]) for (const y of [min.y, max.y]) for (const z of [min.z, max.z]) {
            const p = new B.Vector3(x, y, z).subtractInPlace(center);
            const depth = B.Vector3.Dot(p, forward);
            d = Math.max(d,
                Math.abs(B.Vector3.Dot(p, right)) / tanH - depth,
                Math.abs(B.Vector3.Dot(p, up)) / tanV - depth);
        }
        return d * 1.06;
    }

    moveCamera(view, duration, easing = ease.inOutCubic) {
        if (!view) return;
        const B = this.B, cam = this.camera;
        if (!this.gfx?.animations) duration = 1;
        const from = { alpha: cam.alpha, beta: cam.beta, radius: cam.radius, target: cam.target.clone() };
        // take the short way round
        let dAlpha = view.alpha - from.alpha;
        dAlpha = Math.atan2(Math.sin(dAlpha), Math.cos(dAlpha));
        this.tweens.cancelOwner('camera');
        this.cameraGoal = view;
        this.tweens.add({
            owner: 'camera', duration, easing,
            done: () => { if (this.cameraGoal === view) this.cameraGoal = null; },
            update: t => {
                cam.alpha = from.alpha + dAlpha * t;
                cam.beta = from.beta + (view.beta - from.beta) * t;
                cam.radius = from.radius + (view.radius - from.radius) * t;
                cam.setTarget(B.Vector3.Lerp(from.target, view.target, t), false, false, true);
            },
        });
    }
}

function perspectiveAngles(state) {
    return {
        alpha: -Math.PI / 2 + (state.rotationZ * Math.PI) / 180,
        beta: Math.max(0.05, Math.min(1.45, (state.rotationX * Math.PI) / 180)),
    };
}

/** Per-cell shape variant a piece needs beyond its type (ship hull ends, seed counts, line direction). */
function variantFor(state, i, piece) {
    switch (state.game) {
        case 'Battleship': return shipVariant(state.pieces, state.owners, state.size, i);
        case 'Mancala': return `${state.counts[i]}${i === 6 || i === 13 ? 's' : ''}`;
        case 'DotsAndBoxes': return piece === 'Mark' ? (Math.floor(i / state.size) % 2 === 0 ? 'h' : 'v') : '';
        case 'Backgammon': {
            if (i === 28) { // remaining dice, stored as base-7 digits
                const dice = [];
                for (let n = state.counts[28] ?? 0; n > 0; n = Math.floor(n / 7)) dice.push(n % 7);
                return dice.sort().join(',');
            }
            const c = backgammonCell(i);
            return c ? `${state.counts[i] ?? 0}|${c.dir}|${c.kind}` : '';
        }
        default: return '';
    }
}

/** Hull-segment shape for a Battleship cell: orientation plus which ends are bow/stern. */
function shipVariant(pieces, owners, s, i) {
    const p = pieces[i], o = owners[i];
    if (p === 'Hit' || p === 'Miss') return '';
    const layerStart = Math.floor(i / (s * s)) * s * s;   // each player has their own 10×10 layer
    const local = i - layerStart, r = Math.floor(local / s), c = local % s;
    const at = (rr, cc) => layerStart + rr * s + cc;
    const same = (rr, cc) => rr >= 0 && rr < s && cc >= 0 && cc < s && pieces[at(rr, cc)] === p && owners[at(rr, cc)] === o;
    const horizontal = same(r, c - 1) || same(r, c + 1);
    const vertical = !horizontal && (same(r - 1, c) || same(r + 1, c));
    if (vertical) return `v${same(r - 1, c) ? 0 : 1}${same(r + 1, c) ? 0 : 1}`;
    return `h${same(r, c - 1) ? 0 : 1}${same(r, c + 1) ? 0 : 1}`;
}

function roundRect(ctx, x, y, w, h, r) {
    ctx.beginPath();
    ctx.moveTo(x + r, y);
    ctx.arcTo(x + w, y, x + w, y + h, r);
    ctx.arcTo(x + w, y + h, x, y + h, r);
    ctx.arcTo(x, y + h, x, y, r);
    ctx.arcTo(x, y, x + w, y, r);
    ctx.closePath();
}
