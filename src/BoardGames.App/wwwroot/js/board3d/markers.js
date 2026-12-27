// BoardRenderer mixin: move markers, highlights, win lines and heat labels.

/** The morris board's 24 points, in the order of NineMensMorrisRules.Points. */
const MORRIS_POINT_LIST = [0, 3, 6, 8, 10, 12, 16, 17, 18, 21, 22, 23, 25, 26, 27, 30, 31, 32, 36, 38, 40, 42, 45, 48];

import { ease } from './tween.js';
import { normaliseHex } from './materials.js';
import { backgammonCell, mancalaLayout } from './boards.js';
import { MOVEMENT_GAMES, LINE_GAMES, LAST_MOVE_TILES, LAST_MOVE_RINGS, GHOST_GAMES, COLOURS } from './palette.js';
import { MODERN } from './modern/index.js';
import { variantFor, shipVariant } from './pieceVariants.js';
import { CARROM, firstContact } from './carromPhysics.js';

export const markerMethods = {
    /** The active palette's marker colours, for the modern games' own marks. */
    get colours() { return COLOURS; },

    // ── Markers & highlights ────────────────────────────────────────

    clearMarkers() {
        this.highlight.removeAllMeshes();
        for (const { mesh } of this.markers) mesh.dispose(false, false);
        this.markers = [];
        for (const m of this.ownedMaterials) { m.diffuseTexture?.dispose(); m.emissiveTexture?.dispose(); m.dispose(); }
        this.ownedMaterials = [];
    },

    markerPos(i, lift = 0) {
        const cell = this.board.cells.get(i);
        const p = (cell.marker ?? cell.pos).clone();
        if (this.board.vertical) p.z -= 0.28;
        else p.y += this.board.markerLift + lift;
        return p;
    },

    addMarker(mesh, hex, alpha = 0.9, pulse = false) {
        const B = this.B;
        mesh.isPickable = false;
        mesh.parent = this.markerRoot;
        mesh.material = this.mats.glow(hex, alpha);
        const c = B.Color3.FromHexString(normaliseHex(hex));
        mesh.metadata = { glow: new B.Color4(c.r, c.g, c.b, 1) };
        this.markers.push({ mesh, pulse });
        return mesh;
    },

    ring(i, hex, diameter, thickness = 0.05, pulse = false, alpha = 0.9) {
        const B = this.B;
        if (this.gfx?.palette === 'highContrast') { thickness *= 1.7; alpha = 1; }
        const m = B.MeshBuilder.CreateTorus('ring', { diameter, thickness, tessellation: 48 }, this.scene);
        m.position.copyFrom(this.markerPos(i));
        if (this.board.vertical || this.board.upright) m.rotation.x = Math.PI / 2;
        return this.addMarker(m, hex, alpha, pulse);
    },

    square(i, hex, pulse = true) {
        const B = this.B;
        const side = 0.9;
        const m = B.MeshBuilder.CreateTorus('square', { diameter: side * Math.SQRT2, thickness: 0.05, tessellation: 4 }, this.scene);
        m.rotation.y = Math.PI / 4;
        m.position.copyFrom(this.markerPos(i));
        if (this.board.vertical) { m.rotation.set(Math.PI / 2, 0, Math.PI / 4); }
        return this.addMarker(m, hex, 0.9, pulse);
    },

    /** A flat tinted square on the cell, under any piece (no bloom). */
    tile(i, hex, alpha) {
        const B = this.B;
        const m = B.MeshBuilder.CreateGround('tile', { width: 0.96, height: 0.96 }, this.scene);
        m.position.copyFrom(this.markerPos(i, 0.001));
        this.addMarker(m, hex, alpha, false);
        m.metadata = null; // keep it out of the glow layer
        return m;
    },

    dot(i, hex, diameter, alpha = 0.85, pulse = false) {
        const B = this.B;
        const m = B.MeshBuilder.CreateDisc('dot', { radius: diameter / 2, tessellation: 32, sideOrientation: B.Mesh.DOUBLESIDE }, this.scene);
        m.position.copyFrom(this.markerPos(i, 0.004));
        if (!this.board.vertical) m.rotation.x = Math.PI / 2;
        return this.addMarker(m, hex, alpha, pulse);
    },

    /** Translucent preview of a hovered placement (Battleship ships), shaped like the real hull. */
    ghostPreview(state) {
        if (!state.ghost?.length) return;
        const pieces = state.pieces.slice(), owners = state.owners.slice(), counts = (state.counts ?? []).slice();
        const modern = MODERN[state.game];
        for (const g of state.ghost) { pieces[g.index] = g.piece; owners[g.index] = g.owner; counts[g.index] = g.count; }
        for (const g of state.ghost) {
            if (!this.board.cells.has(g.index)) continue;
            const node = this.factory.create(state.game, g.piece, g.owner,
                modern ? modern.variant({ ...state, pieces, owners, counts }, g.index, g.piece) : shipVariant(pieces, owners, state.size, g.index));
            if (!node) continue;
            node.position.copyFrom(this.cellPos(g.index));
            node.getChildMeshes().forEach(m => { m.visibility = 0.5; m.isPickable = false; });
            node.parent = this.markerRoot;
            this.markers.push({ mesh: node, pulse: false });
        }
    },

    ghost(i) {
        const state = this.state;
        if (state.currentPlayer === 0) return;
        const node = this.factory.create(state.game, 'Mark', state.currentPlayer, variantFor(state, i, 'Mark'));
        if (!node) return;
        node.position.copyFrom(this.cellPos(i));
        node.getChildMeshes().forEach(m => { m.visibility = 0.45; m.isPickable = false; });
        node.parent = this.markerRoot;
        this.markers.push({ mesh: node, pulse: false });
    },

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
            if (i !== undefined) this.ring(i, COLOURS.lastMove, (game === 'ConnectFour' ? 0.98 : 1.12) * (this.board.markScale ?? 1), 0.05, false, 0.85);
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

        // Timberstack: a pale block in each place on top where the pulled block may go.
        if (game === 'Timberstack') {
            for (const i of state.clickable) {
                if (i >= 144 || !has(i) || this.pieces.has(i)) continue;
                const node = this.factory.create(game, 'Pawn', 0, `${Math.floor(i / 3) % 2 === 0 ? 1 : 0}|0|5|0`);
                if (!node) continue;
                node.position.copyFrom(this.cellPos(i));
                node.getChildMeshes().forEach(m => { m.visibility = 0.4; m.isPickable = false; });
                node.parent = this.markerRoot;
                this.markers.push({ mesh: node, pulse: true });
            }
        }

        if (MODERN[game]?.invite) for (const i of state.clickable) if (has(i)) MODERN[game].invite(this, i, state);

        // Legal destinations
        for (const i of state.validDestinations) {
            if (!has(i)) continue;
            if (MODERN[game]?.mark) {
                MODERN[game].mark(this, i, state);
            } else if (MOVEMENT_GAMES.has(game)) {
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
            } else if (game === 'TurnToStone') {
                this.markStoneMove(i, state.selected ?? this.hoverCell);
            } else if (game === 'SixFeathers') {
                const big = i % 6 === 0 && i < 36 || i === 54;
                this.ring(i, COLOURS.valid, big ? 1.5 : 1.0, 0.07, true);
            } else if (game === 'Shires') {
                this.ring(i, COLOURS.valid, 0.9, 0.05, true); // every place the tile in hand fits
                this.dot(i, COLOURS.valid, 0.7, 0.18);
            } else if (game === 'Backgammon') {
                this.dot(i, COLOURS.valid, 0.42, 0.85, true);
            } else if (MODERN[game]) {
                this.dot(i, COLOURS.valid, 0.3, 0.7, true);
            } else if (game === 'Battleship' && !state.ghost?.length) {
                this.ring(i, COLOURS.target, 0.6, 0.04, true);
                this.dot(i, COLOURS.target, 0.12);
            }
        }

        this.ghostPreview(state);
        if (game === 'TurnToStone') this.markStoneRest(state);

        // Nine Men's Morris: stack the men each side still has in hand beside the board,
        // and mark legal placements / removals.
        if ((game === 'NineMensMorris' || game === 'Morabaraba' || game === 'Chamgonu' || game === 'Shax') && this.board.hand) {
            const men = game === 'NineMensMorris' ? 9 : 12;
            for (const [owner, cell, side] of [[1, 1, 'X'], [2, 2, 'O']]) {
                const inHand = men - (state.counts[cell] ?? 0);
                for (let k = 0; k < inHand; k++) {
                    const man = this.factory.create(game, 'Pawn', owner, '');
                    if (!man) continue;
                    man.position.copyFrom(this.board.hand[side]);
                    man.position.z += men === 9 ? (k - 4) * 0.78 : (k - 5.5) * 0.6; // one row along the board's side
                    man.getChildMeshes().forEach(m => { m.isPickable = false; });
                    man.parent = this.markerRoot;
                    this.markers.push({ mesh: man, pulse: false });
                }
            }
            for (const i of state.clickable) if (has(i) && !this.pieces.has(i)) this.dot(i, COLOURS.valid, 0.2, 0.5);
            // Chamgonu: while placing, a cross on each point a piece was taken from (a bitmask of the points, cell 13).
            const placing = (state.counts[1] ?? 0) < men || (state.counts[2] ?? 0) < men;
            const marked = game === 'Chamgonu' && placing ? state.counts[13] ?? 0 : 0;
            MORRIS_POINT_LIST.forEach((p, k) => {
                if (!(marked >> k & 1) || !has(p)) return;
                for (const a of [Math.PI / 4, -Math.PI / 4]) {
                    const bar = B.MeshBuilder.CreateBox('gonu-mark', { width: 0.7, height: 0.02, depth: 0.1 }, this.scene);
                    bar.rotation.y = a; bar.position.copyFrom(this.board.cells.get(p).pos); bar.position.y += 0.02;
                    bar.material = this.mats.plastic('#b3261e', { gloss: 0.2 }); bar.isPickable = false; bar.parent = this.markerRoot;
                    this.markers.push({ mesh: bar, pulse: false });
                }
            });
        }

        // Kōnane: while the board has fewer than two holes, it's the opening, and the clickable cells are the stones that may be lifted.
        if (game === 'Konane' && this.board.cells.size - this.pieces.size < 2)
            for (const i of state.clickable) if (has(i) && this.pieces.has(i)) this.ring(i, COLOURS.capture, 1.0, 0.09, true);

        // Fanorona: when a step takes both ways, the clickable cells are the nearest enemy piece of each line: ring them.
        if (game === 'Fanorona')
            for (const i of state.clickable) if (has(i) && this.pieces.get(i)?.owner !== undefined && this.pieces.get(i).owner !== state.currentPlayer) this.ring(i, COLOURS.capture, 1.0, 0.09, true);

        // Bagh Chal: goats still to place wait beside the board, taken goats on the other side; dots show where a goat can go.
        if ((game === 'BaghChal' || game === 'AaduPuli') && this.board.hand) {
            const placed = state.counts?.[0] ?? 0, taken = state.counts?.[1] ?? 0;
            const piles = [[(game === 'BaghChal' ? 20 : 15) - placed, this.board.hand.goats], [taken, this.board.hand.taken]];
            for (const [n, at] of piles) {
                for (let k = 0; k < n; k++) {
                    const goat = this.factory.create(game, 'Pawn', 1, '');
                    if (!goat) continue;
                    goat.position.copyFrom(at);
                    goat.position.x += (k % 2) * 0.62 - 0.31;
                    goat.position.z += (Math.floor(k / 2) - 4.5) * 0.48;
                    goat.scaling.setAll(0.8);
                    goat.getChildMeshes().forEach(m => { m.isPickable = false; });
                    goat.parent = this.markerRoot;
                    this.markers.push({ mesh: goat, pulse: false });
                }
            }
            for (const i of state.clickable) if (has(i) && !this.pieces.has(i)) this.dot(i, COLOURS.valid, 0.2, 0.5);
        }

        // Game of Goose: no choices, so ring the square of the token about to roll (clicking it rolls).
        if (game === 'Goose') {
            for (const i of state.clickable) if (has(i) && i !== 72) this.ring(i, COLOURS.submit, 0.9, 0.05, true, 0.8);
        }

        // The Landlord's Game: likewise the space of the player to act (clicking it rolls, or buys the lot).
        if (game === 'SwingsAndRoundabouts') {
            for (const i of state.clickable) if (has(i)) this.ring(i, COLOURS.submit, 1.3, 0.07, true, 0.8);
        }
        if (game === 'LandlordsGame') {
            for (const i of state.clickable) if (has(i)) this.ring(i, COLOURS.submit, 0.9, 0.05, true, 0.8);
        }

        // Peg Solitaire: the marbles taken off lie in the groove round the edge.
        if (game === 'PegSolitaire' && this.board.groove) {
            const holes = state.variant === 1 ? 37 : 33;
            const taken = Math.max(0, holes - 1 - state.pieces.filter(p => p).length);
            for (let k = 0; k < taken; k++) {
                const m = this.factory.create(game, 'Pawn', 1, '');
                if (!m) continue;
                const a = -Math.PI / 2 - 0.35 - k * 0.165;
                m.position.set(Math.cos(a) * this.board.groove, -0.12, Math.sin(a) * this.board.groove);
                m.getChildMeshes().forEach(c => { c.isPickable = false; });
                m.parent = this.markerRoot;
                this.markers.push({ mesh: m, pulse: false });
            }
        }

        // Shut the Box: dots under the tiles that can be picked, a ring round the cup when it can roll.
        if (game === 'ShutTheBox') {
            for (const i of state.clickable) {
                if (!has(i)) continue;
                if (i < state.size - 1) {
                    const p = this.markerPos(i, 0.002);
                    const m = this.B.MeshBuilder.CreateGround('stb-pick', { width: 0.86, height: 0.36 }, this.scene);
                    m.position.set(p.x, p.y, p.z - 0.55);
                    this.addMarker(m, COLOURS.valid, 0.55, true);
                } else if (i === state.size + 2) this.ring(i, COLOURS.submit, 1.5, 0.05, true, 0.8);
            }
        }

        // Carrom: the aim, from the striker to where it first meets a coin (with a ghost of the
        // striker there) or a cushion, and a faint ring round the striker to be shot.
        if (game === 'Carrom') {
            const B = this.B, counts = state.counts ?? [];
            const sc = counts[CARROM.strikerCell] ?? 0;
            const aim = CARROM.decodeAim(counts[CARROM.aimCell] ?? 0);
            if (sc && sc < CARROM.pocketed && state.owners[CARROM.strikerCell]) {
                const s = CARROM.decodePos(sc);
                const ring = B.MeshBuilder.CreateTorus('carrom-ring', { diameter: 0.5, thickness: 0.025, tessellation: 40 }, this.scene);
                ring.position.set(s.x / 100, 0.02, s.y / 100);
                this.addMarker(ring, COLOURS.valid, 0.7, !aim);
                if (aim) {
                    const coins = [];
                    for (let k = 0; k < CARROM.coins; k++) {
                        const c = counts[CARROM.coinCell(k)] ?? 0;
                        if (c && c < CARROM.pocketed) coins.push(CARROM.decodePos(c));
                    }
                    const hit = firstContact(s.x, s.y, aim.x, aim.y, coins);
                    if (hit) {
                        const len = Math.hypot(hit.x - s.x, hit.y - s.y) / 100;
                        const line = B.MeshBuilder.CreateBox('carrom-aim', { width: len, height: 0.006, depth: 0.03 }, this.scene);
                        line.position.set((s.x + hit.x) / 200, 0.02, (s.y + hit.y) / 200);
                        line.rotation.y = -Math.atan2(hit.y - s.y, hit.x - s.x);
                        this.addMarker(line, COLOURS.hint, 0.85, false);
                        const ghost = B.MeshBuilder.CreateTorus('carrom-ghost', { diameter: 0.413, thickness: 0.02, tessellation: 40 }, this.scene);
                        ghost.position.set(hit.x / 100, 0.02, hit.y / 100);
                        this.addMarker(ghost, COLOURS.hint, 0.8, false);
                        if (hit.coin) {
                            // Which way the coin will go: from the striker's centre at contact through the coin's.
                            const dx = hit.coin.x - hit.x, dy = hit.coin.y - hit.y, dl = Math.hypot(dx, dy) || 1;
                            const tail = B.MeshBuilder.CreateBox('carrom-coin-path', { width: 1.2, height: 0.006, depth: 0.02 }, this.scene);
                            tail.position.set((hit.coin.x + dx / dl * 60) / 100, 0.02, (hit.coin.y + dy / dl * 60) / 100);
                            tail.rotation.y = -Math.atan2(dy, dx);
                            this.addMarker(tail, COLOURS.valid, 0.45, false);
                        }
                    }
                }
            }
        }

        // Goofspiel: lift a glow under each card that can be bid, and ring the prize when it's time to shuffle.
        if (game === 'Goofspiel') {
            for (const i of state.clickable) {
                if (!has(i)) continue;
                if (i === 1) { this.ring(i, COLOURS.submit, 1.9, 0.05, true, 0.8); continue; }
                const p = this.markerPos(i, -0.004);
                const glow = this.B.MeshBuilder.CreateGround('goof-open', { width: 1.22, height: 1.62 }, this.scene);
                glow.position.copyFrom(p);
                this.addMarker(glow, COLOURS.valid, 0.22, false);
                glow.metadata = null;
            }
        }

        // Liar's Dice: frame the bids that can be made on the pad, and ring the cup when it's time to shake.
        if (game === 'LiarsDice') {
            for (const i of state.clickable) {
                if (!has(i)) continue;
                if (i >= 70) {
                    const p = this.markerPos(i, 0.002);
                    const box = this.B.MeshBuilder.CreateGround('liar-pad-open', { width: 1.18, height: 0.82 }, this.scene);
                    box.position.copyFrom(p);
                    this.addMarker(box, COLOURS.valid, 0.14, false);
                    box.metadata = null;
                } else if (i % 10 === 5) this.ring(i, COLOURS.submit, 1.7, 0.05, true, 0.8);
            }
        }

        // Farkle: ring the dice that can be picked or put back, and the cup when it can roll.
        if (game === 'Farkle') {
            for (const i of state.clickable) {
                if (!has(i)) continue;
                if (i < 6) this.ring(i, COLOURS.valid, 1.02, 0.035, false, 0.6);
                else if (i === 6) this.ring(i, COLOURS.submit, 1.5, 0.05, true, 0.8);
            }
        }

        // Yacht: ring the dice that can be kept or freed, the cup when it can roll, and outline the open boxes on the card.
        if (game === 'Yacht') {
            for (const i of state.clickable) {
                if (!has(i)) continue;
                if (i < 5) {
                    const kept = (state.counts[i] ?? 0) >= 10;
                    const p = this.markerPos(i);
                    const m = this.B.MeshBuilder.CreateTorus('ring', { diameter: 1.02, thickness: 0.035, tessellation: 40 }, this.scene);
                    m.position.set(p.x, p.y, p.z + (kept ? -2.0 : 0));
                    this.addMarker(m, COLOURS.valid, 0.6, false);
                } else if (i === 5) this.ring(i, COLOURS.submit, 1.5, 0.05, true, 0.8);
                else {
                    const p = this.markerPos(i, 0.002);
                    const box = this.B.MeshBuilder.CreateGround('yacht-box', { width: 1.22, height: 0.56 }, this.scene);
                    box.position.copyFrom(p);
                    this.addMarker(box, COLOURS.valid, 0.16, false);
                    box.metadata = null;
                }
            }
        }

        // Senet: the same, with its throwing sticks.
        if (game === 'Senet') {
            const sticks = 4;
            if (state.selected == null) {
                for (const i of state.clickable) if (i !== sticks && has(i)) this.ring(i, COLOURS.valid, 0.86, 0.035, false, 0.55);
            }
            for (const i of state.validDestinations) {
                if (i === sticks || !has(i)) continue;
                const occupant = this.pieces.get(i);
                if (occupant && occupant.owner !== state.currentPlayer) this.ring(i, COLOURS.capture, 0.88, 0.06, true);
                else this.dot(i, COLOURS.valid, 0.3, 0.85, true);
            }
            if (state.clickable.includes(sticks) && has(sticks)) {
                if (!this.pieces.has(sticks)) {
                    const ghost = this.factory.create(game, 'Hit', state.currentPlayer, '6');
                    if (ghost) {
                        ghost.position.copyFrom(this.cellPos(sticks));
                        ghost.getChildMeshes().forEach(m => { m.visibility = 0.55; m.isPickable = false; });
                        ghost.parent = this.markerRoot;
                        this.markers.push({ mesh: ghost, pulse: true });
                    }
                }
                this.ring(sticks, COLOURS.submit, 2.2, 0.05, true, 0.8);
            }
        }

        // Ur: ring the pieces that can move and mark where the selected one would land; ghost dice invite a throw.
        if (game === 'Ur') {
            const dice = 3;
            if (state.selected == null) {
                for (const i of state.clickable) if (i !== dice && has(i)) this.ring(i, COLOURS.valid, 0.86, 0.035, false, 0.55);
            }
            for (const i of state.validDestinations) {
                if (i === dice || !has(i)) continue;
                const occupant = this.pieces.get(i);
                if (occupant && occupant.owner !== state.currentPlayer) this.ring(i, COLOURS.capture, 0.88, 0.06, true);
                else this.dot(i, COLOURS.valid, 0.3, 0.85, true);
            }
            if (state.clickable.includes(dice) && has(dice)) {
                if (!this.pieces.has(dice)) {
                    const ghost = this.factory.create(game, 'Hit', state.currentPlayer, '11');
                    if (ghost) {
                        ghost.position.copyFrom(this.cellPos(dice));
                        ghost.getChildMeshes().forEach(m => { m.visibility = 0.55; m.isPickable = false; });
                        ghost.parent = this.markerRoot;
                        this.markers.push({ mesh: ghost, pulse: true });
                    }
                }
                this.ring(dice, COLOURS.submit, 2.4, 0.05, true, 0.8);
            }
        }

        // Patolli and Puluc: as Ur, with ghost beans or kernels inviting a throw.
        if (game === 'Patolli' || game === 'Puluc') {
            const beans = game === 'Patolli' ? 150 : 12;
            if (state.selected == null) {
                for (const i of state.clickable) if (i !== beans && has(i)) this.ring(i, COLOURS.valid, 0.5, 0.03, false, 0.55);
            }
            for (const i of state.validDestinations) {
                if (i === beans || !has(i)) continue;
                const occupant = this.pieces.get(i);
                if (occupant && occupant.owner !== state.currentPlayer) this.ring(i, COLOURS.capture, 0.5, 0.05, true);
                else this.dot(i, COLOURS.valid, 0.18, 0.85, true);
            }
            if (state.clickable.includes(beans) && has(beans)) {
                if (!this.pieces.has(beans)) {
                    const ghost = this.factory.create(game, 'Hit', state.currentPlayer, game === 'Patolli' ? '22' : '7');
                    if (ghost) {
                        ghost.position.copyFrom(this.cellPos(beans));
                        ghost.getChildMeshes().forEach(m => { m.visibility = 0.55; m.isPickable = false; });
                        ghost.parent = this.markerRoot;
                        this.markers.push({ mesh: ghost, pulse: true });
                    }
                }
                this.ring(beans, COLOURS.submit, game === 'Patolli' ? 1.6 : 0.9, 0.05, true, 0.8);
            }
        }

        // Backgammon: ghost dice invite a roll; numbers on stacks taller than five.
        if (game === 'Backgammon') {
            if (state.selected == null) {
                for (const i of state.clickable) if (i !== 28 && i !== 33 && has(i)) this.ring(i, COLOURS.valid, 0.8, 0.03, false, 0.5);
            }
            if (state.clickable.includes(33)) this.ring(33, COLOURS.valid, 1.3, 0.04, true, 0.6); // offer to double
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

        // Mancala and Bao: ring the pits you may sow from (in Bao, also the pits to pick a direction or
        // kichwa by), and label every pit with its seed count.
        if (game === 'Mancala' || game === 'ToguzKorgool' || game === 'Bao' || game === 'Omweso') {
            // Toguz Korgool: each tuzdyk (kept after the stores as its pit + 1) gets a ring in its owner's colour.
            if (game === 'ToguzKorgool') {
                const { ring } = mancalaLayout(state.size);
                [[ring + 1, state.xColor], [ring + 2, state.oColor]].forEach(([cell, colour]) => {
                    const pit = (state.counts[cell] ?? 0) - 1;
                    if (pit >= 0 && has(pit)) this.ring(pit, colour, 1.06, 0.07, false, 0.95);
                });
            }
            // Ohvalhu: a leaf over every pit its owner couldn't fill this round.
            if (game === 'Mancala' && state.size >= 7 && state.size <= 10) {
                const { ring } = mancalaLayout(state.size);
                for (const [i, cell] of this.board.cells) {
                    if (cell.store || !((state.counts[ring + 1] ?? 0) >> i & 1)) continue;
                    const leaf = B.MeshBuilder.CreateGround('leaf', { width: 0.95, height: 0.95 }, this.scene);
                    leaf.position.set(cell.pos.x, 0.012, cell.pos.z);
                    leaf.material = this.mats.canvas('ohvalhu-leaf', 128, 128, ctx => {
                        ctx.clearRect(0, 0, 128, 128);
                        ctx.fillStyle = '#4f8a3a';
                        ctx.beginPath(); ctx.moveTo(10, 118); ctx.quadraticCurveTo(0, 20, 118, 10); ctx.quadraticCurveTo(116, 116, 10, 118); ctx.fill();
                        ctx.strokeStyle = '#b9d98a'; ctx.lineWidth = 4;
                        ctx.beginPath(); ctx.moveTo(10, 118); ctx.lineTo(100, 28);
                        for (const t of [0.3, 0.5, 0.7]) { const x = 10 + 90 * t, y = 118 - 90 * t; ctx.moveTo(x, y); ctx.lineTo(x + 4, y - 26); ctx.moveTo(x, y); ctx.lineTo(x + 26, y - 4); }
                        ctx.stroke();
                    }, { alpha: true });
                    leaf.isPickable = false;
                    leaf.parent = this.markerRoot;
                    this.markers.push({ mesh: leaf, pulse: false });
                }
            }
            for (const i of state.clickable) if (has(i)) this.ring(i, COLOURS.valid, 1.02, 0.035, state.validDestinations.includes(i), 0.6);
            for (const [i, cell] of this.board.cells) {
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

        // Othello and Ultimate Tic-Tac-Toe: show every legal move as a subtle dot (in Ultimate, the board you were sent to).
        if (game === 'Othello' || game === 'UltimateTicTacToe') {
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
    },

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
    },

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
    },

    /** A glowing line that follows a (possibly winding) chain of cells, e.g. Hex's winning path. */
    winPath(cells) {
        const B = this.B;
        const pts = cells.filter(i => this.board.cells.has(i)).map(i => this.cellPos(i).add(new B.Vector3(0, 0.32, 0)));
        if (pts.length < 2) return;
        const tube = B.MeshBuilder.CreateTube('win-path', { path: pts, radius: 0.07, tessellation: 12, cap: B.Mesh.CAP_ALL }, this.scene);
        this.addMarker(tube, COLOURS.win, 0.95, true);
    },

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
    },

    pulseMarkers() {
        if (!this.markers.length || !this.gfx?.animations || this.gfx.reduceMotion) return;
        const s = 1 + Math.sin(performance.now() / 260) * 0.07;
        for (const m of this.markers) if (m.pulse) m.mesh.scaling.setAll(s);
    },
};

function roundRect(ctx, x, y, w, h, r) {
    ctx.beginPath();
    ctx.moveTo(x + r, y);
    ctx.arcTo(x + w, y, x + w, y + h, r);
    ctx.arcTo(x + w, y + h, x, y + h, r);
    ctx.arcTo(x, y + h, x, y, r);
    ctx.arcTo(x, y, x + w, y, r);
    ctx.closePath();
}
