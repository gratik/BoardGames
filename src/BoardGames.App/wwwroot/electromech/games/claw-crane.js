// Claw Crane (#177): True 2-axis (X / Y-depth) electromechanical claw cabinet with real 3D plush
// prizes (teddy bears, bunnies, monkeys, chicks, gold stars & toy robots). Physics runs purely in
// headless JS for Node tests; when mounted in a browser with WebGL, claw3d.js renders the full
// Babylon.js 3D Marwey-style glass LED cabinet with a graceful 2D canvas fallback.
import { drawCabinetWell, drawSphere3D, drawCornerRivets } from '../stage3d.js';

const W = 480;
const H = 600;

// Logical cabinet playfield extents (X left↔right, Z back↔front in [-1..+1])
// Front-left corner is the prize chute at (x ≈ 92, z ≈ +0.58)
export const CAB = {
    xMin: 82,
    xMax: 408,
    zMin: -0.78, // back wall
    zMax: 0.78,  // front glass
    chuteX: 98,
    chuteZ: 0.56,
    yTop: 112,
    yFloor: 492,
};

const PRIZE_KINDS = [
    { kind: 'bear',   label: 'Teddy Bear',   color: '#c48349', accent: '#f5dec2', pts: 150, r: 24 },
    { kind: 'bunny',  label: 'Bunny Plush',  color: '#f4a7c2', accent: '#fff2f7', pts: 180, r: 23 },
    { kind: 'chick',  label: 'Sunny Chick',  color: '#facc15', accent: '#fef08a', pts: 160, r: 22 },
    { kind: 'monkey', label: 'Monkey Plush', color: '#7c4c29', accent: '#ead0b3', pts: 200, r: 23 },
    { kind: 'robot',  label: 'Tin Robot',    color: '#4ea4dc', accent: '#e0f2fe', pts: 220, r: 22 },
    { kind: 'star',   label: 'Gold Star',    color: '#f5c242', accent: '#fff7cc', pts: 300, r: 21 },
];

// Deterministic lush multi-layer pile of 16 real prizes avoiding the front-left drop chute
function spawnPrizes(rush, rng) {
    const slots = [
        // Front row (avoid chute at left-front)
        [182, 0.52], [250, 0.56], [318, 0.52], [380, 0.48],
        // Mid-front row
        [130, 0.16], [198, 0.18], [268, 0.14], [336, 0.18], [392, 0.12],
        // Mid-back row
        [126, -0.24], [192, -0.20], [260, -0.24], [328, -0.20], [388, -0.24],
        // Back row (elevated slightly on the pile!)
        [164, -0.60], [298, -0.58],
    ];
    return slots.map(([sx, sz], i) => {
        const pick = rush && i % 3 === 0
            ? PRIZE_KINDS[5]
            : PRIZE_KINDS[(i + Math.floor(rng() * PRIZE_KINDS.length)) % PRIZE_KINDS.length];
        return {
            id: i + 1,
            x: Math.max(CAB.xMin + 22, Math.min(CAB.xMax - 12, sx + (rng() - 0.5) * 18)),
            z: Math.max(CAB.zMin + 0.08, Math.min(CAB.zMax - 0.08, sz + (rng() - 0.5) * 0.10)),
            y: CAB.yFloor - (sz < -0.45 ? 12 : sz < -0.1 ? 6 : 0),
            rotY: (rng() - 0.5) * 0.9,
            tilt: (rng() - 0.5) * 0.25,
            layer: sz < -0.45 ? 1 : 0,
            ...pick,
        };
    });
}

// 2D fallback silhouette drawer (used only if WebGL is unavailable)
function drawPlush2D(ctx, p) {
    ctx.save();
    ctx.translate(p.x, p.y);
    const s = 0.8 + (p.z + 0.8) * 0.18;
    ctx.scale(s, s);
    ctx.fillStyle = 'rgba(0,0,0,0.28)';
    ctx.beginPath(); ctx.ellipse(0, 18, 20, 8, 0, 0, Math.PI * 2); ctx.fill();
    if (p.kind === 'bear' || p.kind === 'monkey') {
        ctx.fillStyle = p.color;
        ctx.beginPath(); ctx.arc(-13, -12, 8, 0, Math.PI * 2); ctx.arc(13, -12, 8, 0, Math.PI * 2); ctx.fill();
        drawSphere3D(ctx, 0, 0, 18, p.accent, p.color, '#2d1a0d', 0);
        ctx.fillStyle = p.accent; ctx.beginPath(); ctx.ellipse(0, 6, 9, 7, 0, 0, Math.PI * 2); ctx.fill();
        ctx.fillStyle = '#1b110b';
        ctx.beginPath(); ctx.arc(-6, -3, 2.3, 0, Math.PI * 2); ctx.arc(6, -3, 2.3, 0, Math.PI * 2); ctx.arc(0, 3, 2.7, 0, Math.PI * 2); ctx.fill();
    } else if (p.kind === 'bunny') {
        ctx.fillStyle = p.color;
        ctx.beginPath(); ctx.ellipse(-7, -20, 6, 15, -0.15, 0, Math.PI * 2); ctx.ellipse(7, -20, 6, 15, 0.15, 0, Math.PI * 2); ctx.fill();
        drawSphere3D(ctx, 0, 0, 17, p.accent, p.color, '#6b2944', 0);
        ctx.fillStyle = '#1b110b'; ctx.beginPath(); ctx.arc(-6, -2, 2.3, 0, Math.PI * 2); ctx.arc(6, -2, 2.3, 0, Math.PI * 2); ctx.fill();
    } else if (p.kind === 'chick') {
        drawSphere3D(ctx, 0, 2, 18, p.accent, p.color, '#8a5a05', 0);
        ctx.fillStyle = '#f97316'; ctx.beginPath(); ctx.moveTo(-5, 2); ctx.lineTo(5, 2); ctx.lineTo(0, 9); ctx.closePath(); ctx.fill();
        ctx.fillStyle = '#1b110b'; ctx.beginPath(); ctx.arc(-6, -4, 2.3, 0, Math.PI * 2); ctx.arc(6, -4, 2.3, 0, Math.PI * 2); ctx.fill();
    } else if (p.kind === 'star') {
        ctx.fillStyle = p.color; ctx.strokeStyle = '#92400e'; ctx.lineWidth = 2;
        ctx.beginPath();
        for (let i = 0; i < 10; i++) {
            const rr = i % 2 === 0 ? 22 : 9;
            const a = -Math.PI / 2 + (i * Math.PI) / 5;
            if (i === 0) ctx.moveTo(Math.cos(a) * rr, Math.sin(a) * rr);
            else ctx.lineTo(Math.cos(a) * rr, Math.sin(a) * rr);
        }
        ctx.closePath(); ctx.fill(); ctx.stroke();
    } else {
        ctx.fillStyle = p.color; ctx.strokeStyle = '#1e3a8a'; ctx.lineWidth = 2;
        ctx.beginPath(); ctx.roundRect(-16, -15, 32, 30, 6); ctx.fill(); ctx.stroke();
        ctx.fillStyle = '#e0f2fe'; ctx.fillRect(-10, -8, 20, 9);
        ctx.fillStyle = '#0f172a'; ctx.fillRect(-7, -5, 4, 4); ctx.fillRect(3, -5, 4, 4);
    }
    ctx.restore();
}

export const GAME = {
    id: 'claw-crane',
    name: 'Claw Crane',
    like: { name: 'Erie Digger Crane', year: 1931 },
    tagline: 'True 3D glass crane cabinet: steer X & Y rails, drop the articulated claw, and win 3D plush prizes!',
    games: { a: '6 Tokens', b: 'Golden Rush' },
    labels: { left: '◀ X', fire: 'DROP', right: 'X ▶' },
    hasXY: true,
    is3D: true,
    how: [
        'Use the X (◀ / ▶) and Y depth (▲ / ▼) crane controls to guide the overhead gantry above a prize.',
        'Switch between Front 3/4, Side Depth, and Top-Down views anytime to nail perfect alignment.',
        'Press the glowing red DROP button (or Space) to lower the 3-prong claw and carry your plush to the chute!',
    ],
    scores: 'Gold Star 300 · Tin Robot 220 · Monkey 200 · Bunny 180 · Sunny Chick 160 · Teddy Bear 150.',
    controls: '← / → (X) · ↑ / ↓ (Y depth) · Space drops claw · V cycles 3D camera · P pauses.',
    about: 'A full 3D WebGL homage to classic boardwalk Erie Diggers and modern illuminated glass prize cranes.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const rush = mode === 'b';
        const g = {
            score: 0,
            over: false,
            tokens: rush ? 8 : 6,
            x: 245,
            z: 0.10,
            y: CAB.yTop,
            phase: 'aim', // aim | drop | grip | lift | return | release
            gripTimer: 0,
            releaseTimer: 0,
            swayX: 0,
            swayZ: 0,
            clock: 0,
            clawOpen: 0.65, // 0 closed .. 1 wide open
            grabbed: null,
            moveLeft: false,
            moveRight: false,
            moveUp: false,   // toward back wall (-z)
            moveDown: false, // toward front glass (+z)
            flash: 0,
            flashText: '',
            prizes: spawnPrizes(rush, rng),
            wonPrizes: [],
            sounds: [],
            get counterLabel() { return 'Tokens'; },
            get counter() { return this.tokens; },
            hold(btn, down) {
                if (btn === 'left') this.moveLeft = down;
                if (btn === 'right') this.moveRight = down;
                if (btn === 'up') this.moveUp = down;
                if (btn === 'down') this.moveDown = down;
                if (btn === 'fire' && down) this.drop();
            },
            press(btn) {
                if (btn === 'fire') this.drop();
            },
            pointer(nx, ny, _down, event) {
                if (this.phase === 'aim' && (event === 'move' || event === 'down')) {
                    this.x = Math.max(CAB.xMin, Math.min(CAB.xMax, CAB.xMin + nx * (CAB.xMax - CAB.xMin)));
                    this.z = Math.max(CAB.zMin, Math.min(CAB.zMax, CAB.zMin + ny * (CAB.zMax - CAB.zMin)));
                }
                if (event === 'down') this.drop();
            },
            drop() {
                if (this.over || this.phase !== 'aim' || this.tokens <= 0) return;
                this.tokens--;
                this.phase = 'drop';
                this.clawOpen = 1.0;
                this.sounds.push('solenoid');
            },
            tick(dt) {
                if (this.over) return;
                const h = Math.min(dt, 0.05);
                this.clock += h;
                if (this.flash > 0) this.flash = Math.max(0, this.flash - h);

                // Subtle inertial claw sway when steering or moving
                let targetSwayX = 0;
                let targetSwayZ = 0;
                if (this.phase === 'aim') {
                    const spdX = 165;
                    const spdZ = 1.15;
                    if (this.moveLeft) { this.x = Math.max(CAB.xMin, this.x - spdX * h); targetSwayX = 0.22; }
                    if (this.moveRight) { this.x = Math.min(CAB.xMax, this.x + spdX * h); targetSwayX = -0.22; }
                    if (this.moveUp) { this.z = Math.max(CAB.zMin, this.z - spdZ * h); targetSwayZ = 0.18; }
                    if (this.moveDown) { this.z = Math.min(CAB.zMax, this.z + spdZ * h); targetSwayZ = -0.18; }
                } else if (this.phase === 'return') {
                    targetSwayX = 0.12;
                }
                const idleX = Math.sin(this.clock * 2.7) * 0.025;
                const idleZ = Math.cos(this.clock * 2.2) * 0.02;
                this.swayX += ((targetSwayX + idleX) - this.swayX) * Math.min(1, h * 7);
                this.swayZ += ((targetSwayZ + idleZ) - this.swayZ) * Math.min(1, h * 7);

                if (this.phase === 'drop') {
                    this.y += 235 * h;
                    if (this.y >= CAB.yFloor - 28) {
                        this.y = CAB.yFloor - 28;
                        this.phase = 'grip';
                        this.gripTimer = 0.28;
                        this.clawOpen = 0.22;
                        // Find closest prize in 2D (X + Z depth!)
                        let best = null;
                        let bestScore = 44;
                        for (const p of this.prizes) {
                            const dx = p.x - this.x;
                            const dz = (p.z - this.z) * 145;
                            const dist = Math.hypot(dx, dz);
                            if (dist < bestScore) { bestScore = dist; best = p; }
                        }
                        if (best && bestScore <= 38) {
                            this.grabbed = best;
                            this.sounds.push('chime');
                        } else {
                            this.sounds.push('clink');
                        }
                    }
                } else if (this.phase === 'grip') {
                    this.gripTimer -= h;
                    this.clawOpen = Math.max(0.14, this.clawOpen - h * 0.5);
                    if (this.gripTimer <= 0) this.phase = 'lift';
                } else if (this.phase === 'lift') {
                    this.y -= 195 * h;
                    if (this.grabbed) {
                        this.grabbed.x += (this.x - this.grabbed.x) * Math.min(1, h * 14);
                        this.grabbed.z += (this.z - this.grabbed.z) * Math.min(1, h * 14);
                        this.grabbed.y = this.y + 34;
                    }
                    if (this.y <= CAB.yTop) {
                        this.y = CAB.yTop;
                        if (this.grabbed) {
                            this.phase = 'return';
                        } else {
                            this.phase = 'aim';
                            this.clawOpen = 0.65;
                            if (this.tokens <= 0) {
                                this.over = true;
                                this.sounds.push('over');
                            }
                        }
                    }
                } else if (this.phase === 'return') {
                    // Slide gantry smoothly toward the front-left glass drop chute (X and Z!)
                    const dx = CAB.chuteX - this.x;
                    const dz = CAB.chuteZ - this.z;
                    const stepX = Math.sign(dx) * Math.min(Math.abs(dx), 180 * h);
                    const stepZ = Math.sign(dz) * Math.min(Math.abs(dz), 1.2 * h);
                    this.x += stepX;
                    this.z += stepZ;
                    if (this.grabbed) {
                        this.grabbed.x = this.x;
                        this.grabbed.z = this.z;
                        this.grabbed.y = this.y + 34;
                    }
                    if (Math.hypot(CAB.chuteX - this.x, (CAB.chuteZ - this.z) * 140) <= 6) {
                        this.x = CAB.chuteX;
                        this.z = CAB.chuteZ;
                        this.phase = 'release';
                        this.releaseTimer = 0.42;
                        this.clawOpen = 1.0;
                        this.sounds.push('clink');
                    }
                } else if (this.phase === 'release') {
                    this.releaseTimer -= h;
                    if (this.grabbed) {
                        this.grabbed.y += 420 * h;
                    }
                    if (this.releaseTimer <= 0) {
                        if (this.grabbed) {
                            this.score += this.grabbed.pts;
                            this.wonPrizes.push(this.grabbed.kind);
                            this.flash = 1.4;
                            this.flashText = `WON ${this.grabbed.label.toUpperCase()}! +${this.grabbed.pts}`;
                            this.prizes = this.prizes.filter((p) => p.id !== this.grabbed.id);
                            this.grabbed = null;
                            this.sounds.push('jackpot');
                            if (this.prizes.length === 0) this.prizes = spawnPrizes(rush, rng);
                        }
                        this.phase = 'aim';
                        this.clawOpen = 0.65;
                        if (this.tokens <= 0) {
                            this.over = true;
                            this.sounds.push('over');
                        }
                    }
                }
            },
            // Clean 2D fallback renderer (used only when WebGL is disabled/unavailable)
            draw(ctx) {
                drawCabinetWell(ctx, W, H, '#172554', '#0b1120');
                // Bright illuminated interior backdrop
                const back = ctx.createLinearGradient(0, 50, 0, 520);
                back.addColorStop(0, '#dbeafe'); back.addColorStop(0.65, '#93c5fd'); back.addColorStop(1, '#1e3a8a');
                ctx.fillStyle = back; ctx.fillRect(24, 54, W - 48, 498);

                // Marquee header
                ctx.fillStyle = '#1d4ed8'; ctx.fillRect(0, 0, W, 52);
                ctx.strokeStyle = '#93c5fd'; ctx.lineWidth = 3; ctx.strokeRect(2, 2, W - 4, 48);
                ctx.fillStyle = '#ffffff'; ctx.font = 'bold 17px ui-monospace, monospace'; ctx.textAlign = 'center';
                ctx.fillText('CLAW CRANE · X / Y CONTROL', W / 2, 32);

                // Overhead X/Y rail
                ctx.fillStyle = '#cbd5e1'; ctx.fillRect(28, 66, W - 56, 12);
                ctx.fillStyle = '#f8fafc'; ctx.fillRect(this.x - 22, 58, 44, 28);

                // Front-left drop chute
                ctx.fillStyle = 'rgba(15,23,42,0.72)'; ctx.fillRect(36, 446, 98, 108);
                ctx.strokeStyle = '#93c5fd'; ctx.lineWidth = 3; ctx.strokeRect(36, 446, 98, 108);
                ctx.fillStyle = '#e0f2fe'; ctx.font = 'bold 11px ui-monospace, monospace';
                ctx.fillText('CHUTE', 85, 506);

                // Prizes sorted back-to-front by Z
                const sorted = [...this.prizes].sort((a, b) => a.z - b.z);
                for (const p of sorted) drawPlush2D(ctx, p);

                // Claw & cable
                ctx.strokeStyle = '#1e293b'; ctx.lineWidth = 3;
                ctx.beginPath(); ctx.moveTo(this.x, 86); ctx.lineTo(this.x + this.swayX * 32, this.y); ctx.stroke();
                const cx = this.x + this.swayX * 32;
                const spread = 12 + this.clawOpen * 18;
                ctx.strokeStyle = '#f8fafc'; ctx.lineWidth = 5; ctx.lineCap = 'round';
                ctx.beginPath();
                ctx.moveTo(cx, this.y); ctx.lineTo(cx - spread, this.y + 20); ctx.lineTo(cx - spread * 0.5, this.y + 36);
                ctx.moveTo(cx, this.y); ctx.lineTo(cx + spread, this.y + 20); ctx.lineTo(cx + spread * 0.5, this.y + 36);
                ctx.stroke();

                if (this.flash > 0) {
                    ctx.fillStyle = '#1e3a8a'; ctx.font = 'bold 19px Georgia, serif';
                    ctx.fillText(this.flashText, W / 2, 134);
                }
                drawCornerRivets(ctx, W, H, 14);
            },
        };
        return g;
    },
};
