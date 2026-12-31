// Penny Pusher (#184): Realistic two-tier British "2p / Penny Falls" pusher cabinet.
// Features an angled pegboard drop chute, stationary clear acrylic backstop bar, reciprocating
// upper coin shelf, stationary lower bed, strict contact-only rigid disk physics (zero ghost
// pushing), open side loss chutes, and a limited starting cash bag with a cash target.
import { drawCabinetWell, drawCornerRivets } from '../stage3d.js';

const W = 480;
const H = 600;

// Cabinet & two-tier geometry
const CHUTE_TOP_Y = 52;
const BACKSTOP_Y = 148;
const SHELF_MIN_Y = 232; // Fully retracted upper shelf front lip
const SHELF_MAX_Y = 312; // Fully extended upper shelf front lip
const SHELF_HALF_AMP = (SHELF_MAX_Y - SHELF_MIN_Y) / 2;
const SHELF_MID_Y = (SHELF_MIN_Y + SHELF_MAX_Y) / 2;
const SHELF_OMEGA = 1.42; // Deliberate heavy seaside cam rhythm
const SHELF_HEIGHT_DROP = 16; // Visual step drop between upper and lower bed

const RAIL_SPLIT_Y = 352; // Below this Y the acrylic side rails open into house loss chutes
const PAYOUT_Y = 502; // Front cliff edge into payout tray

const COIN_R = 13.5;
const PRIZE_R = 16;

// Slight perspective trapezoid matching a real British pusher cabinet
function leftWallX(y) {
    const t = Math.max(0, Math.min(1, (y - BACKSTOP_Y) / (PAYOUT_Y - BACKSTOP_Y)));
    return 76 - t * 24;
}
function rightWallX(y) {
    return W - leftWallX(y);
}
function coinValue(kind) {
    if (kind === 'prize') return 50;
    if (kind === 'brass') return 15;
    return 5;
}
function coinRadius(kind) {
    return kind === 'prize' ? PRIZE_R : COIN_R;
}

// Pegboard nails inside the top glass drop chute
const PEGS = (() => {
    const list = [];
    for (let row = 0; row < 2; row++) {
        const y = 84 + row * 28;
        const count = row === 0 ? 7 : 6;
        const span = 270;
        const startX = (W - span) / 2 + (row === 0 ? 0 : 22);
        const step = row === 0 ? span / (count - 1) : (span - 44) / (count - 1);
        for (let i = 0; i < count; i++) list.push({ x: startX + i * step, y, r: 4.5 });
    }
    return list;
})();

function makeCoin(id, x, y, tier, kind, rng, extra = {}) {
    return {
        id,
        x,
        y,
        r: coinRadius(kind),
        kind, // 'copper' | 'brass' | 'prize'
        pts: coinValue(kind),
        tier, // 'fall' | 'upper' | 'drop' | 'lower'
        vx: 0,
        vy: 0,
        z: tier === 'upper' ? 1 : 0,
        dropT: 0,
        angle: rng() * Math.PI * 2,
        tone: (rng() - 0.5) * 0.28, // Slight natural patina variation
        ...extra,
    };
}

function seedTwoTiers(rng, highStakes) {
    const coins = [];
    let nextId = 1;

    // Upper reciprocating tier: tightly packed carpet ready to spill when new coins land behind
    const upperRows = [170, 196, 222, 248, 268];
    for (const y of upperRows) {
        const lw = leftWallX(y) + COIN_R + 4;
        const rw = rightWallX(y) - COIN_R - 4;
        const offset = (upperRows.indexOf(y) % 2) * (COIN_R * 0.92);
        for (let x = lw + offset; x <= rw; x += COIN_R * 2.08) {
            const jx = (rng() - 0.5) * 3.5;
            const jy = (rng() - 0.5) * 2.5;
            const roll = rng();
            const kind = roll < 0.14 ? 'brass' : 'copper';
            coins.push(makeCoin(nextId++, x + jx, Math.min(SHELF_MID_Y - COIN_R + 2, y + jy), 'upper', kind, rng));
        }
    }

    // Lower stationary tier: rich seaside carpet poised near the lip (0 free wins while idle)
    const lowerRows = [328, 353, 378, 403, 428, 453, 478];
    let prizesPlaced = 0;
    const targetPrizes = highStakes ? 5 : 3;
    for (let rIdx = 0; rIdx < lowerRows.length; rIdx++) {
        const y = lowerRows[rIdx];
        const lw = leftWallX(y) + COIN_R + 10;
        const rw = rightWallX(y) - COIN_R - 10;
        const offset = (rIdx % 2) * (COIN_R * 0.9);
        for (let x = lw + offset; x <= rw; x += COIN_R * 2.08) {
            if (rIdx === 0 && rng() < 0.2) continue;
            if ((x < lw + 18 || x > rw - 18) && rng() < 0.3) continue;
            let kind = rng() < (highStakes ? 0.24 : 0.16) ? 'brass' : 'copper';
            if (prizesPlaced < targetPrizes && rIdx >= 2 && rIdx <= 5 && x > 140 && x < 340 && rng() < 0.16) {
                kind = 'prize';
                prizesPlaced++;
            }
            coins.push(makeCoin(nextId++, x + (rng() - 0.5) * 4, y + (rng() - 0.5) * 3, 'lower', kind, rng));
        }
    }
    // Ensure promised ruby prize discs always exist
    while (prizesPlaced < targetPrizes) {
        const px = 155 + (prizesPlaced * 45) % 170;
        const py = 398 + (prizesPlaced % 2) * 36;
        coins.push(makeCoin(nextId++, px, py, 'lower', 'prize', rng));
        prizesPlaced++;
    }

    return { coins, nextId };
}

function formatPounds(pence) {
    return `£${(pence / 100).toFixed(2)}`;
}

// Strict iterative contact solver for non-overlapping circular coins on one tier.
// Re-enforces wall, backstop, and moving pusher lip constraints INSIDE every pass so
// chains of touching coins transfer pushes rigidly without overlap OR ghost forces.
function solveTier(list, { minY, shelfFrontY, pushActive }) {
    const ITERS = 6;
    for (let iter = 0; iter < ITERS; iter++) {
        // Pairwise coin-to-coin positional separation
        for (let i = 0; i < list.length; i++) {
            const a = list[i];
            for (let j = i + 1; j < list.length; j++) {
                const b = list[j];
                const dx = b.x - a.x;
                const dy = b.y - a.y;
                const minD = a.r + b.r;
                const d2 = dx * dx + dy * dy;
                if (d2 >= minD * minD) continue;
                const dist = Math.sqrt(d2) || 0.001;
                const nx = dx / dist;
                const ny = dy / dist;
                const overlap = (minD - dist) * 0.52;

                // If one coin is pinned directly behind by backstop or pusher lip, push the front coin more
                const aPinned = minY !== null && a.y - a.r <= minY + 0.5;
                const bPinned = minY !== null && b.y - b.r <= minY + 0.5;
                if (aPinned && !bPinned) {
                    b.x += nx * overlap * 1.9;
                    b.y += ny * overlap * 1.9;
                } else if (bPinned && !aPinned) {
                    a.x -= nx * overlap * 1.9;
                    a.y -= ny * overlap * 1.9;
                } else {
                    a.x -= nx * overlap;
                    a.y -= ny * overlap;
                    b.x += nx * overlap;
                    b.y += ny * overlap;
                }
            }
        }

        // Rigid shelf / backstop / side acrylic rail constraints
        for (const c of list) {
            if (minY !== null && c.y - c.r < minY) {
                c.y = minY + c.r;
                if (c.vy < 0) c.vy = 0;
            }
            // Lower tier: strict physical contact with the advancing shelf lip ONLY when touching!
            if (pushActive && shelfFrontY !== null && c.y - c.r < shelfFrontY) {
                c.y = shelfFrontY + c.r;
                if (c.vy < 0) c.vy = 0;
            }
            // Solid frosted-acrylic side rails only above RAIL_SPLIT_Y; below that are open loss chutes!
            if (c.y < RAIL_SPLIT_Y) {
                const lw = leftWallX(c.y);
                const rw = rightWallX(c.y);
                if (c.x - c.r < lw) {
                    c.x = lw + c.r;
                    if (c.vx < 0) c.vx = 0;
                }
                if (c.x + c.r > rw) {
                    c.x = rw - c.r;
                    if (c.vx > 0) c.vx = 0;
                }
            }
        }
    }
}

// Draw a realistic embossed British coin (2p copper, 10p brass, or ruby prize disc)
function drawCoin(ctx, c, shelfShadowY = null, alpha = 1) {
    ctx.save();
    ctx.globalAlpha = alpha;
    const x = c.x;
    const y = c.y;
    const r = c.r;
    const isUpper = c.tier === 'upper' || c.tier === 'fall';

    // Directional cast shadow (deeper when coin hangs near a cliff or falls through air)
    const shOff = c.tier === 'fall' ? 6 : c.tier === 'drop' ? 8 : isUpper ? 3.2 : 2.2;
    ctx.fillStyle = `rgba(10, 4, 2, ${isUpper ? 0.44 : 0.38})`;
    ctx.beginPath();
    ctx.ellipse(x + shOff * 0.4, y + shOff, r * 0.99, r * 0.88, 0, 0, Math.PI * 2);
    ctx.fill();

    // Slightly darken lower coins nestled directly under the overhanging upper shelf
    let shade = 0;
    if (shelfShadowY !== null && !isUpper && y < shelfShadowY + 26) {
        shade = Math.max(0, 1 - Math.max(0, y - shelfShadowY) / 26) * 0.38;
    }

    // Coin alloy palette
    let edgeCol, hi, mid, lo, rimCol, label;
    if (c.kind === 'prize') {
        edgeCol = '#5c140e';
        hi = '#ffbab0';
        mid = '#d93829';
        lo = '#6e0d08';
        rimCol = '#f8d27a';
        label = '★';
    } else if (c.kind === 'brass') {
        edgeCol = '#593b0a';
        hi = '#fff7c4';
        mid = '#e2b243';
        lo = '#8a5d10';
        rimCol = '#ffe994';
        label = '10p';
    } else {
        // Authentic mix of bright copper & slightly tarnished bronze 2p coins
        const t = c.tone;
        edgeCol = '#47210e';
        hi = t > 0 ? '#ffd9b3' : '#f2c199';
        mid = t > 0 ? '#c97642' : '#ad6134';
        lo = t > 0 ? '#6e3415' : '#572811';
        rimCol = t > 0 ? '#e8a26d' : '#cf8a58';
        label = '2p';
    }

    // Milled coin rim thickness (gives real physical 3D coin stack height)
    ctx.fillStyle = edgeCol;
    ctx.beginPath();
    ctx.ellipse(x, y + 2.4, r, r * 0.92, 0, 0, Math.PI * 2);
    ctx.fill();

    // Face gradient
    const g = ctx.createRadialGradient(x - r * 0.32, y - r * 0.35, r * 0.1, x, y, r);
    g.addColorStop(0, hi);
    g.addColorStop(0.55, mid);
    g.addColorStop(1, lo);
    ctx.fillStyle = g;
    ctx.beginPath();
    ctx.ellipse(x, y, r, r * 0.92, 0, 0, Math.PI * 2);
    ctx.fill();

    // Subtle embossed inner ridge
    ctx.strokeStyle = rimCol;
    ctx.lineWidth = c.kind === 'prize' ? 1.8 : 1.1;
    ctx.beginPath();
    ctx.ellipse(x, y, r * 0.78, r * 0.71, 0, 0, Math.PI * 2);
    ctx.stroke();

    // Embossed denomination / star crest rotated lightly with coin angle
    ctx.save();
    ctx.translate(x, y + 0.5);
    ctx.rotate(c.angle * 0.25);
    ctx.fillStyle = c.kind === 'prize' ? '#fff4c2' : 'rgba(58, 26, 8, 0.55)';
    ctx.font = c.kind === 'prize' ? 'bold 12px Georgia, serif' : 'bold 8.5px ui-monospace, monospace';
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.fillText(label, 0, 0);
    ctx.restore();

    // Specular edge glint
    ctx.fillStyle = 'rgba(255, 250, 232, 0.32)';
    ctx.beginPath();
    ctx.ellipse(x - r * 0.3, y - r * 0.32, r * 0.3, r * 0.14, -0.5, 0, Math.PI * 2);
    ctx.fill();

    // Cast shadow wash from upper shelf overhang
    if (shade > 0.01) {
        ctx.fillStyle = `rgba(10, 4, 0, ${shade})`;
        ctx.beginPath();
        ctx.ellipse(x, y, r, r * 0.92, 0, 0, Math.PI * 2);
        ctx.fill();
    }

    ctx.restore();
}

export const GAME = {
    id: 'penny-pusher',
    name: 'Penny Pusher',
    like: { name: 'Coin Pusher / Penny Falls', year: 1964 },
    tagline: 'Two-tier British 2p falls: beat the cash target before your starting bag runs out.',
    games: { a: '£1.00 Target', b: '£2.00 High Stakes' },
    labels: { left: '◀ Slot', fire: 'Drop 2p', right: 'Slot ▶' },
    is3D: true,
    how: [
        'Slide the overhead brass slot left and right across the pegboard drop chute.',
        'Drop coins as the upper shelf retracts so they pack forward past the acrylic backstop.',
        'Upper coins spill onto the lower tier and physically push touching coins toward the cliff.',
        'Avoid pushing sideways into the dark side loss chutes — hit the cash target before your bag hits 0!',
    ],
    scores: 'Copper 2p = 5p · Brass 10p = 15p · Ruby Prize = 50p (+3 bag coins).',
    controls: '← / → move drop slot · Space / click drops 2p · P pauses.',
    about: 'A realistic two-tier homage to classic seaside British Harry Levy penny falls cabinets.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const highStakes = mode === 'b';
        const seeded = seedTwoTiers(rng, highStakes);
        let nextId = seeded.nextId;

        const g = {
            score: 0, // Won pence (also shown as £X.XX Bank)
            wonPence: 0,
            targetPence: highStakes ? 200 : 100,
            targetMet: false,
            bag: highStakes ? 35 : 25,
            lostCount: 0,
            over: false,
            dropX: W / 2,
            shelfPhase: Math.PI * 1.15, // Start retracting so player sees the drop window immediately
            shelfY: SHELF_MID_Y + Math.sin(Math.PI * 1.15) * SHELF_HALF_AMP,
            prevShelfY: SHELF_MID_Y + Math.sin(Math.PI * 1.15) * SHELF_HALF_AMP,
            moveLeft: false,
            moveRight: false,
            cooldown: 0,
            endCountdown: null,
            flash: 0,
            flashText: '',
            deck: seeded.coins,
            tumbles: [], // Visual falling coins into payout tray or side loss slots
            sounds: [],
            get coinsLeft() { return this.bag; },
            get counterLabel() { return 'Bag'; },
            get counter() { return this.bag; },
            hold(btn, down) {
                if (btn === 'left') this.moveLeft = down;
                if (btn === 'right') this.moveRight = down;
                if (btn === 'fire' && down) this.drop();
            },
            press(btn) {
                if (btn === 'fire') this.drop();
            },
            pointer(nx, _ny, _down, event) {
                this.dropX = Math.max(96, Math.min(W - 96, nx * W));
                if (event === 'down') this.drop();
            },
            drop() {
                if (this.over || this.bag <= 0 || this.cooldown > 0) return;
                this.bag--;
                this.cooldown = 0.28;
                this.endCountdown = null; // Give fresh push cycle after last coin drops
                const isBrass = highStakes && this.bag % 6 === 0;
                this.deck.push(makeCoin(
                    nextId++,
                    this.dropX + (rng() - 0.5) * 4,
                    CHUTE_TOP_Y + 12,
                    'fall',
                    isBrass ? 'brass' : 'copper',
                    rng,
                    { vx: (rng() - 0.5) * 14, vy: 85 }
                ));
                this.sounds.push('clink');
            },
            tick(dt) {
                if (this.over) return;
                const clampedDt = Math.min(dt, 0.05);
                if (this.flash > 0) this.flash = Math.max(0, this.flash - clampedDt);
                if (this.cooldown > 0) this.cooldown = Math.max(0, this.cooldown - clampedDt);
                if (this.moveLeft) this.dropX = Math.max(96, this.dropX - 210 * clampedDt);
                if (this.moveRight) this.dropX = Math.min(W - 96, this.dropX + 210 * clampedDt);

                // Animate tumbling coins dropping off the payout cliff or into side house slots
                const nextTumbles = [];
                for (const t of this.tumbles) {
                    t.age += clampedDt;
                    t.x += t.vx * clampedDt;
                    t.y += t.vy * clampedDt;
                    t.vy += 420 * clampedDt;
                    t.scale = Math.max(0.18, 1 - t.age * 2.1);
                    if (t.age < 0.45) nextTumbles.push(t);
                }
                this.tumbles = nextTumbles;

                // Two physics sub-steps per frame keep dense coin stacks rock solid with zero tunneling
                const SUBSTEPS = 2;
                const h = clampedDt / SUBSTEPS;
                for (let s = 0; s < SUBSTEPS; s++) {
                    this.prevShelfY = this.shelfY;
                    this.shelfPhase += h * SHELF_OMEGA;
                    this.shelfY = SHELF_MID_Y + Math.sin(this.shelfPhase) * SHELF_HALF_AMP;
                    const shelfDy = this.shelfY - this.prevShelfY;

                    const upper = [];
                    const lower = [];

                    for (const c of this.deck) {
                        if (c.tier === 'fall') {
                            // Gravity + pegboard bounces inside top angled glass chute
                            c.vy += 540 * h;
                            c.x += c.vx * h;
                            c.y += c.vy * h;
                            for (const p of PEGS) {
                                const dx = c.x - p.x;
                                const dy = c.y - p.y;
                                const minD = c.r * 0.78 + p.r;
                                const d = Math.hypot(dx, dy);
                                if (d < minD && d > 0.001) {
                                    const nx = dx / d, ny = dy / d;
                                    c.x = p.x + nx * minD;
                                    c.y = p.y + ny * minD;
                                    const dot = c.vx * nx + c.vy * ny;
                                    c.vx = (c.vx - 1.55 * dot * nx) * 0.72;
                                    c.vy = (c.vy - 1.55 * dot * ny) * 0.65;
                                    this.sounds.push('clink');
                                }
                            }
                            const lw = leftWallX(BACKSTOP_Y) + c.r;
                            const rw = rightWallX(BACKSTOP_Y) - c.r;
                            if (c.x < lw) { c.x = lw; c.vx = Math.abs(c.vx) * 0.5; }
                            if (c.x > rw) { c.x = rw; c.vx = -Math.abs(c.vx) * 0.5; }

                            // Land flat on the upper moving shelf right in front of the clear acrylic backstop!
                            if (c.y >= BACKSTOP_Y + c.r + 3) {
                                c.tier = 'upper';
                                c.y = Math.min(this.shelfY - c.r * 0.5, BACKSTOP_Y + c.r + 4);
                                c.vx *= 0.2;
                                c.vy = 0;
                                this.sounds.push('clink');
                            }
                        } else if (c.tier === 'drop') {
                            // Brief physical tumble from upper shelf front lip down onto the lower bed
                            c.dropT += h;
                            c.x += c.vx * h;
                            c.y += c.vy * h;
                            c.vy += 240 * h;
                            if (c.dropT >= 0.16) {
                                c.tier = 'lower';
                                c.vx *= 0.25;
                                c.vy = 0;
                                this.sounds.push('clink');
                            }
                        } else if (c.tier === 'upper') {
                            // Coins resting on the moving upper shelf ride with it via surface friction
                            c.y += shelfDy;
                            c.x += c.vx * h;
                            c.y += c.vy * h;
                            c.vx *= 0.72;
                            c.vy *= 0.72;
                            upper.push(c);
                        } else {
                            // Lower tier: stationary bed; ONLY moves via contact solver below!
                            c.x += c.vx * h;
                            c.y += c.vy * h;
                            c.vx *= 0.72;
                            c.vy *= 0.72;
                            lower.push(c);
                        }
                    }

                    // Solve upper shelf: fixed rear acrylic backstop pushes retracting coins forward!
                    solveTier(upper, {
                        minY: BACKSTOP_Y,
                        shelfFrontY: null,
                        pushActive: false,
                    });

                    // Solve lower bed: advancing upper shelf lip collides ONLY with touching coins!
                    solveTier(lower, {
                        minY: null,
                        shelfFrontY: this.shelfY,
                        pushActive: true,
                    });

                    // Check upper tier coins tipping past the moving front step edge onto lower tier
                    for (const c of upper) {
                        if (c.y > this.shelfY + 2) {
                            c.tier = 'drop';
                            c.dropT = 0;
                            c.vy = 95;
                            c.vx = (rng() - 0.5) * 24;
                        }
                    }

                    // Check lower tier coins tumbling into side loss chutes or over the front payout cliff
                    const survivors = [];
                    for (const c of this.deck) {
                        if (c.tier === 'lower') {
                            const lw = leftWallX(c.y);
                            const rw = rightWallX(c.y);
                            // Open side house drop-slots below RAIL_SPLIT_Y
                            if (c.y >= RAIL_SPLIT_Y && (c.x < lw + 2 || c.x > rw - 2)) {
                                this.lostCount++;
                                this.tumbles.push({
                                    ...c,
                                    vx: c.x < W / 2 ? -55 : 55,
                                    vy: 30,
                                    age: 0,
                                    scale: 1,
                                });
                                this.sounds.push('drop');
                                continue;
                            }
                            // Front payout cliff!
                            if (c.y >= PAYOUT_Y + 2) {
                                this.wonPence += c.pts;
                                this.score = this.wonPence;
                                this.tumbles.push({
                                    ...c,
                                    vx: c.vx * 0.4,
                                    vy: 120,
                                    age: 0,
                                    scale: 1,
                                });
                                if (c.kind === 'prize') {
                                    this.bag += 3;
                                    this.flash = 1.4;
                                    this.flashText = 'PRIZE +50p (+3 COINS)!';
                                    this.sounds.push('jackpot');
                                } else {
                                    this.sounds.push('chime');
                                }
                                if (!this.targetMet && this.wonPence >= this.targetPence) {
                                    this.targetMet = true;
                                    this.flash = 1.8;
                                    this.flashText = `TARGET CLEARED! ${formatPounds(this.wonPence)}`;
                                    this.sounds.push('jackpot');
                                }
                                continue;
                            }
                        }
                        survivors.push(c);
                    }
                    this.deck = survivors;
                }

                // End cleanly after the bag is empty and one final forward shelf stroke finishes
                const airBusy = this.deck.some((c) => c.tier === 'fall' || c.tier === 'drop');
                if (this.bag <= 0 && !airBusy) {
                    if (this.endCountdown === null) this.endCountdown = (Math.PI * 2) / SHELF_OMEGA + 0.6;
                    this.endCountdown -= clampedDt;
                    if (this.endCountdown <= 0) {
                        this.over = true;
                        this.sounds.push('over');
                    }
                }
            },
            draw(ctx) {
                drawCabinetWell(ctx, W, H, '#24140a', '#120904');

                // ── Top Illuminated Marquee & Bag/Bank/Target HUD ──
                const mq = ctx.createLinearGradient(0, 0, 0, 48);
                mq.addColorStop(0, '#5a1610');
                mq.addColorStop(0.5, '#8c2818');
                mq.addColorStop(1, '#36100a');
                ctx.fillStyle = mq;
                ctx.fillRect(0, 0, W, 48);
                ctx.strokeStyle = '#d9ad4f';
                ctx.lineWidth = 2;
                ctx.beginPath(); ctx.moveTo(0, 48); ctx.lineTo(W, 48); ctx.stroke();

                ctx.textAlign = 'left';
                ctx.textBaseline = 'middle';
                ctx.fillStyle = '#ffe9a8';
                ctx.font = 'bold 11px ui-monospace, monospace';
                ctx.fillText(`BAG: ${this.bag}`, 28, 17);
                ctx.fillStyle = '#ff9d8a';
                ctx.fillText(`LOST: ${this.lostCount}`, 28, 34);

                ctx.textAlign = 'right';
                ctx.fillStyle = this.targetMet ? '#7bf1a8' : '#ffe9a8';
                ctx.font = 'bold 12px ui-monospace, monospace';
                ctx.fillText(`${formatPounds(this.wonPence)} / ${formatPounds(this.targetPence)}`, W - 28, 17);

                // Target progress bar
                const pct = Math.min(1, this.wonPence / Math.max(1, this.targetPence));
                ctx.fillStyle = 'rgba(0,0,0,0.55)';
                ctx.fillRect(W - 158, 28, 130, 9);
                ctx.fillStyle = this.targetMet ? '#38d97c' : '#f2c14e';
                ctx.fillRect(W - 157, 29, 128 * pct, 7);

                ctx.textAlign = 'center';
                ctx.fillStyle = '#fff5cf';
                ctx.font = 'bold 15px Georgia, serif';
                ctx.fillText('PENNY FALLS', W / 2, 24);

                // ── Deep Dark Side House Loss Chutes Backdrop ──
                ctx.fillStyle = '#090402';
                ctx.fillRect(0, 48, W, H - 48);
                // Subtle red house-chute warning stripes along lower open slots
                for (const isLeft of [true, false]) {
                    const gx = isLeft ? 0 : W - 52;
                    const grad = ctx.createLinearGradient(gx, 0, gx + 52, 0);
                    grad.addColorStop(0, isLeft ? '#290d0a' : '#050201');
                    grad.addColorStop(1, isLeft ? '#050201' : '#290d0a');
                    ctx.fillStyle = grad;
                    ctx.fillRect(gx, RAIL_SPLIT_Y, 52, PAYOUT_Y - RAIL_SPLIT_Y);
                    ctx.fillStyle = 'rgba(235, 87, 67, 0.78)';
                    ctx.font = 'bold 10px ui-monospace, monospace';
                    ctx.textAlign = 'center';
                    ctx.save();
                    ctx.translate(isLeft ? 22 : W - 22, 428);
                    ctx.rotate(isLeft ? -Math.PI / 2 : Math.PI / 2);
                    ctx.fillText('HOUSE LOSS SLOT', 0, 0);
                    ctx.restore();
                }

                // ── Top Angled Fairground Pegboard Drop Chute ──
                const bgTop = ctx.createLinearGradient(0, 48, 0, BACKSTOP_Y);
                bgTop.addColorStop(0, '#a66d20');
                bgTop.addColorStop(0.5, '#d99e3a');
                bgTop.addColorStop(1, '#5e3b0f');
                ctx.fillStyle = bgTop;
                ctx.fillRect(62, 48, W - 124, BACKSTOP_Y - 48);
                // Fairground sunburst stripes behind pegs
                ctx.save();
                ctx.beginPath(); ctx.rect(62, 48, W - 124, BACKSTOP_Y - 48); ctx.clip();
                ctx.strokeStyle = 'rgba(255,244,200,0.22)';
                ctx.lineWidth = 14;
                for (let sx = -100; sx < W + 100; sx += 44) {
                    ctx.beginPath(); ctx.moveTo(sx, 48); ctx.lineTo(sx + 60, BACKSTOP_Y); ctx.stroke();
                }
                ctx.restore();

                // Brass pegs inside drop chute
                for (const p of PEGS) {
                    ctx.fillStyle = 'rgba(0,0,0,0.45)';
                    ctx.beginPath(); ctx.arc(p.x + 1.5, p.y + 2, p.r, 0, Math.PI * 2); ctx.fill();
                    const pg = ctx.createRadialGradient(p.x - 1.5, p.y - 1.5, 1, p.x, p.y, p.r);
                    pg.addColorStop(0, '#fffce0'); pg.addColorStop(0.6, '#d9ad4f'); pg.addColorStop(1, '#5c3c09');
                    ctx.fillStyle = pg;
                    ctx.beginPath(); ctx.arc(p.x, p.y, p.r, 0, Math.PI * 2); ctx.fill();
                }

                // ── Trapezoidal Main Lower Bed (Tier 0 — warm brushed copper/enamel playfield) ──
                ctx.save();
                ctx.beginPath();
                ctx.moveTo(leftWallX(BACKSTOP_Y), BACKSTOP_Y);
                ctx.lineTo(rightWallX(BACKSTOP_Y), BACKSTOP_Y);
                ctx.lineTo(rightWallX(PAYOUT_Y), PAYOUT_Y);
                ctx.lineTo(leftWallX(PAYOUT_Y), PAYOUT_Y);
                ctx.closePath();
                const bedGrad = ctx.createLinearGradient(0, BACKSTOP_Y, 0, PAYOUT_Y);
                bedGrad.addColorStop(0, '#1f120b');
                bedGrad.addColorStop(0.55, '#472512');
                bedGrad.addColorStop(1, '#6b361a');
                ctx.fillStyle = bedGrad;
                ctx.fill();
                ctx.restore();

                // Side drop-off bevels where lower bed falls away into the dark house slots
                ctx.strokeStyle = '#d9ad4f';
                ctx.lineWidth = 2;
                ctx.beginPath();
                ctx.moveTo(leftWallX(RAIL_SPLIT_Y), RAIL_SPLIT_Y);
                ctx.lineTo(leftWallX(PAYOUT_Y), PAYOUT_Y);
                ctx.moveTo(rightWallX(RAIL_SPLIT_Y), RAIL_SPLIT_Y);
                ctx.lineTo(rightWallX(PAYOUT_Y), PAYOUT_Y);
                ctx.stroke();

                // Draw lower-tier coins sorted back-to-front so overlapping edges stack naturally
                const lower = this.deck.filter((c) => c.tier === 'lower').sort((a, b) => a.y - b.y);
                for (const c of lower) drawCoin(ctx, c, this.shelfY);

                // ── Tier 1 — Reciprocating Upper Pusher Shelf (real 3D front cliff + shadow!) ──
                const slLeftTop = leftWallX(BACKSTOP_Y) + 1;
                const slRightTop = rightWallX(BACKSTOP_Y) - 1;
                const slLeftBot = leftWallX(this.shelfY) + 1;
                const slRightBot = rightWallX(this.shelfY) - 1;

                // Dark shadow cast by overhanging upper shelf onto lower tier coins
                const shG = ctx.createLinearGradient(0, this.shelfY, 0, this.shelfY + 26);
                shG.addColorStop(0, 'rgba(0,0,0,0.72)');
                shG.addColorStop(1, 'rgba(0,0,0,0)');
                ctx.fillStyle = shG;
                ctx.fillRect(slLeftBot, this.shelfY, slRightBot - slLeftBot, 26);

                // Moving shelf top deck surface
                ctx.beginPath();
                ctx.moveTo(slLeftTop, BACKSTOP_Y - 12);
                ctx.lineTo(slRightTop, BACKSTOP_Y - 12);
                ctx.lineTo(slRightBot, this.shelfY - SHELF_HEIGHT_DROP);
                ctx.lineTo(slLeftBot, this.shelfY - SHELF_HEIGHT_DROP);
                ctx.closePath();
                const deckGrad = ctx.createLinearGradient(0, BACKSTOP_Y, 0, this.shelfY);
                deckGrad.addColorStop(0, '#4f463e');
                deckGrad.addColorStop(0.55, '#8c8176');
                deckGrad.addColorStop(1, '#cfc2b0');
                ctx.fillStyle = deckGrad;
                ctx.fill();

                // Vertical metallic pusher front face (the exact lip that contacts lower-tier coins!)
                const faceGrad = ctx.createLinearGradient(0, this.shelfY - SHELF_HEIGHT_DROP, 0, this.shelfY);
                faceGrad.addColorStop(0, '#fff3c4');
                faceGrad.addColorStop(0.3, '#cfa34e');
                faceGrad.addColorStop(0.85, '#6b4710');
                faceGrad.addColorStop(1, '#362105');
                ctx.fillStyle = faceGrad;
                ctx.fillRect(slLeftBot, this.shelfY - SHELF_HEIGHT_DROP, slRightBot - slLeftBot, SHELF_HEIGHT_DROP);
                ctx.strokeStyle = '#291704';
                ctx.lineWidth = 1.5;
                ctx.strokeRect(slLeftBot, this.shelfY - SHELF_HEIGHT_DROP, slRightBot - slLeftBot, SHELF_HEIGHT_DROP);

                // Draw upper-tier coins riding atop the moving shelf, sorted back-to-front
                const upper = this.deck.filter((c) => c.tier === 'upper').sort((a, b) => a.y - b.y);
                for (const c of upper) drawCoin(ctx, c, null);

                // Draw coins currently tumbling off the upper lip down onto the lower tier
                for (const c of this.deck) {
                    if (c.tier === 'drop') drawCoin(ctx, c, null);
                }

                // ── Stationary Clear Acrylic Rear Backstop Bar with Two Chrome Bolts ──
                ctx.fillStyle = 'rgba(225, 240, 255, 0.24)';
                ctx.fillRect(leftWallX(BACKSTOP_Y) - 2, BACKSTOP_Y - 14, rightWallX(BACKSTOP_Y) - leftWallX(BACKSTOP_Y) + 4, 14);
                ctx.strokeStyle = 'rgba(255, 255, 255, 0.55)';
                ctx.lineWidth = 1.5;
                ctx.strokeRect(leftWallX(BACKSTOP_Y) - 2, BACKSTOP_Y - 14, rightWallX(BACKSTOP_Y) - leftWallX(BACKSTOP_Y) + 4, 14);
                for (const bx of [175, 305]) {
                    ctx.fillStyle = '#d9dee6';
                    ctx.beginPath(); ctx.arc(bx, BACKSTOP_Y - 7, 5, 0, Math.PI * 2); ctx.fill();
                    ctx.strokeStyle = '#4f5761';
                    ctx.lineWidth = 1.5;
                    ctx.stroke();
                }

                // ── Frosted White/Clear Acrylic Side Guide Rails (like the Harry Levy machine!) ──
                for (const isLeft of [true, false]) {
                    const topX = isLeft ? leftWallX(BACKSTOP_Y) : rightWallX(BACKSTOP_Y);
                    const botX = isLeft ? leftWallX(RAIL_SPLIT_Y) : rightWallX(RAIL_SPLIT_Y);
                    const dir = isLeft ? -1 : 1;
                    ctx.beginPath();
                    ctx.moveTo(topX, BACKSTOP_Y - 14);
                    ctx.lineTo(topX + dir * 16, BACKSTOP_Y - 14);
                    ctx.lineTo(botX + dir * 16, RAIL_SPLIT_Y);
                    ctx.lineTo(botX, RAIL_SPLIT_Y);
                    ctx.closePath();
                    ctx.fillStyle = 'rgba(240, 244, 248, 0.72)';
                    ctx.fill();
                    ctx.strokeStyle = 'rgba(255,255,255,0.85)';
                    ctx.lineWidth = 1.5;
                    ctx.stroke();
                }

                // Coins currently falling down the top glass pegboard chute
                for (const c of this.deck) {
                    if (c.tier === 'fall') drawCoin(ctx, c, null);
                }

                // Coins tumbling into the payout tray or down the dark side loss chutes
                for (const t of this.tumbles) {
                    ctx.save();
                    ctx.translate(t.x, t.y);
                    ctx.scale(t.scale, t.scale);
                    ctx.translate(-t.x, -t.y);
                    drawCoin(ctx, t, null, Math.max(0.1, 1 - t.age * 2));
                    ctx.restore();
                }

                // ── Front Brass Payout Cliff Lip & Collection Tray ──
                const lipL = leftWallX(PAYOUT_Y);
                const lipR = rightWallX(PAYOUT_Y);
                const lipGrad = ctx.createLinearGradient(0, PAYOUT_Y, 0, PAYOUT_Y + 14);
                lipGrad.addColorStop(0, '#fff4c4');
                lipGrad.addColorStop(0.5, '#c89b44');
                lipGrad.addColorStop(1, '#54380a');
                ctx.fillStyle = lipGrad;
                ctx.fillRect(lipL - 6, PAYOUT_Y, lipR - lipL + 12, 14);

                ctx.fillStyle = '#0d0704';
                ctx.fillRect(0, PAYOUT_Y + 14, W, H - (PAYOUT_Y + 14));
                ctx.fillStyle = this.targetMet ? '#7bf1a8' : '#ffe9a8';
                ctx.textAlign = 'center';
                ctx.font = 'bold 14px ui-monospace, monospace';
                ctx.fillText(
                    this.targetMet ? `PAYOUT TRAY · TARGET MET (${formatPounds(this.wonPence)})` : 'PAYOUT TRAY · TIP COINS OVER LIP',
                    W / 2,
                    552
                );

                // ── Overhead Sliding Brass Coin Drop Slot ──
                ctx.fillStyle = '#996f22';
                ctx.fillRect(72, 48, W - 144, 10);
                const slotGrad = ctx.createLinearGradient(this.dropX - 18, 48, this.dropX + 18, 82);
                slotGrad.addColorStop(0, '#fff6cc');
                slotGrad.addColorStop(0.6, '#d9ad4f');
                slotGrad.addColorStop(1, '#7a520e');
                ctx.fillStyle = slotGrad;
                ctx.beginPath();
                ctx.moveTo(this.dropX - 17, 48);
                ctx.lineTo(this.dropX + 17, 48);
                ctx.lineTo(this.dropX + 6, 76);
                ctx.lineTo(this.dropX - 6, 76);
                ctx.closePath();
                ctx.fill();
                ctx.strokeStyle = '#3d2405';
                ctx.lineWidth = 1.5;
                ctx.stroke();

                // Flashing callout banner
                if (this.flash > 0) {
                    ctx.fillStyle = 'rgba(20, 8, 2, 0.8)';
                    ctx.fillRect(92, 166, W - 184, 34);
                    ctx.strokeStyle = '#ffe9a8';
                    ctx.lineWidth = 1.5;
                    ctx.strokeRect(92, 166, W - 184, 34);
                    ctx.fillStyle = this.targetMet ? '#7bf1a8' : '#ffe9a8';
                    ctx.font = 'bold 15px Georgia, serif';
                    ctx.fillText(this.flashText, W / 2, 184);
                }

                drawCornerRivets(ctx, W, H, 14);
            },
        };
        return g;
    },
};
