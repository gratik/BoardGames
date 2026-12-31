// Skee-Roll (#174): 1909 curved-ramp alley roller with concentric scoring rings and twin 100 cups.
import { drawCabinetWell, drawWoodPlanks, drawSphere3D, drawCornerRivets } from '../stage3d.js';
const W = 480;
const H = 600;

const CUPS = [
    { x: 108, y: 112, r: 22, pts: 100, color: '#f5cb5c' },
    { x: 372, y: 112, r: 22, pts: 100, color: '#f5cb5c' },
    { x: 240, y: 138, r: 24, pts: 50, color: '#d84b36' },
    { x: 240, y: 196, r: 24, pts: 40, color: '#e59f34' },
    { x: 240, y: 256, r: 25, pts: 30, color: '#2b8a63' },
    { x: 240, y: 316, r: 26, pts: 20, color: '#3b73b5' },
];

export const GAME = {
    id: 'skee-roll',
    name: 'Skee-Roll',
    like: { name: 'Skee-Ball', year: 1909 },
    tagline: 'Roll wooden balls up the curved alley into concentric brass rings and corner 100 cups.',
    games: { a: '9-Ball', b: '60s Rush' },
    labels: { left: 'Aim ◀', fire: 'Hold & Roll', right: 'Aim ▶' },
    is3D: true,
    how: [
        'Aim across the lane with Left/Right or by moving over the alley.',
        'Hold Launch (or Space / mouse button) to build ramp power, then release to roll.',
        'Score the corner 100 cups for a brass chime jackpot!',
    ],
    scores: 'Corner cups 100 · Center rings 50 / 40 / 30 / 20 · Alley board 10.',
    controls: '← / → aim · Hold Space or Launch to charge & roll · P pauses.',
    about: 'An original homage to the 1909 boardwalk alley roller.',
    create({ mode = 'a' } = {}) {
        const rush = mode === 'b';
        const g = {
            score: 0,
            over: false,
            ballsLeft: rush ? 99 : 9,
            timeLeft: rush ? 60 : 0,
            aimX: 240,
            power: 0,
            charging: false,
            chargeDir: 1,
            ball: null,
            lastHit: null,
            flashTimer: 0,
            moveLeft: false,
            moveRight: false,
            sounds: [],
            get counterLabel() { return rush ? 'Time' : 'Balls'; },
            get counter() { return rush ? Math.ceil(Math.max(0, this.timeLeft)) : this.ballsLeft; },
            hold(btn, down) {
                if (btn === 'left') this.moveLeft = down;
                if (btn === 'right') this.moveRight = down;
                if (btn === 'fire' && !this.over && !this.ball) {
                    if (down && !this.charging) {
                        this.charging = true;
                        this.power = 0.18;
                        this.chargeDir = 1;
                    } else if (!down && this.charging) {
                        this.launch();
                    }
                }
            },
            press(btn) {
                if (btn === 'fire' && !this.over && !this.ball && !this.charging) {
                    this.power = 0.72;
                    this.launch();
                }
            },
            pointer(nx, _ny, down, event) {
                this.aimX = Math.max(96, Math.min(W - 96, nx * W));
                if (event === 'down' && !this.over && !this.ball) this.hold('fire', true);
                if (event === 'up' && this.charging) this.hold('fire', false);
            },
            launch() {
                this.charging = false;
                if (!rush && this.ballsLeft <= 0) return;
                if (!rush) this.ballsLeft--;
                const speed = 420 + this.power * 520;
                const angleSpread = (this.aimX - 240) * 0.0022;
                this.ball = {
                    x: this.aimX,
                    y: 536,
                    vx: Math.sin(angleSpread) * speed * 0.78,
                    vy: -Math.cos(angleSpread) * speed,
                    r: 13,
                    life: 0,
                    targetY: 360 - this.power * 265,
                };
                this.power = 0;
                this.sounds.push('solenoid');
            },
            settleBall(x, y) {
                let best = { pts: 10, color: '#9c7852', x, y };
                for (const cup of CUPS) {
                    if (Math.hypot(x - cup.x, y - cup.y) <= cup.r + 12) {
                        best = cup;
                        break;
                    }
                }
                this.score += best.pts;
                this.lastHit = { ...best, x: best.x, y: best.y };
                this.flashTimer = 0.9;
                this.sounds.push(best.pts >= 100 ? 'jackpot' : best.pts >= 40 ? 'chime' : 'drop');
                this.ball = null;
                if (!rush && this.ballsLeft <= 0) {
                    this.over = true;
                    this.sounds.push('over');
                }
            },
            tick(dt) {
                if (this.over) return;
                if (this.flashTimer > 0) this.flashTimer = Math.max(0, this.flashTimer - dt);
                if (rush) {
                    this.timeLeft -= dt;
                    if (this.timeLeft <= 0) {
                        this.timeLeft = 0;
                        this.over = true;
                        this.sounds.push('over');
                        return;
                    }
                }
                if (this.moveLeft) this.aimX = Math.max(96, this.aimX - 230 * dt);
                if (this.moveRight) this.aimX = Math.min(W - 96, this.aimX + 230 * dt);
                if (this.charging) {
                    this.power += this.chargeDir * 1.15 * dt;
                    if (this.power >= 1) { this.power = 1; this.chargeDir = -1; }
                    if (this.power <= 0.14) { this.power = 0.14; this.chargeDir = 1; }
                }
                const b = this.ball;
                if (!b) return;
                b.life += dt;
                b.x += b.vx * dt;
                b.y += b.vy * dt;
                b.vy += 420 * dt;
                if (b.x < 78) { b.x = 78; b.vx = Math.abs(b.vx) * 0.72; this.sounds.push('clink'); }
                if (b.x > W - 78) { b.x = W - 78; b.vx = -Math.abs(b.vx) * 0.72; this.sounds.push('clink'); }
                if (b.y < 76) { b.y = 76; b.vy = Math.abs(b.vy) * 0.35; }
                // Settle when the ball arcs down over the target deck or runs out of steam.
                if (b.y <= b.targetY || (b.vy > 0 && b.y <= 350) || b.life > 1.75) {
                    this.settleBall(b.x, Math.max(88, Math.min(340, b.y)));
                }
            },
            draw(ctx) {
                drawCabinetWell(ctx, W, H, '#2e1a0e', '#170d06');

                // Classic vintage varnished oak side cabinet cheeks
                const wallGrad = ctx.createLinearGradient(0, 0, 62, 0);
                wallGrad.addColorStop(0, '#361b0c'); wallGrad.addColorStop(0.65, '#633519'); wallGrad.addColorStop(1, '#261207');
                ctx.fillStyle = wallGrad; ctx.fillRect(0, 0, 62, H);
                ctx.fillStyle = wallGrad; ctx.fillRect(W - 62, 0, 62, H);

                // Side gravity ball-return track on the right rail showing dark resin balls waiting
                ctx.fillStyle = '#0e0704';
                ctx.fillRect(W - 44, 378, 28, 174);
                ctx.strokeStyle = '#c89b44'; ctx.lineWidth = 2;
                ctx.strokeRect(W - 44, 378, 28, 174);
                for (let i = 0; i < Math.min(5, Math.max(0, this.ballsLeft - 1)); i++) {
                    drawSphere3D(ctx, W - 30, 536 - i * 27, 10, '#784830', '#381e12', '#140905', 0.4);
                }

                // Brushed steel lane guard rails
                ctx.strokeStyle = '#c9d1da'; ctx.lineWidth = 5;
                ctx.beginPath(); ctx.moveTo(62, 358); ctx.lineTo(62, H); ctx.moveTo(W - 62, 358); ctx.lineTo(W - 62, H); ctx.stroke();

                // Perspective-tapered hard maple alley planks with inlaid dark-oak lane chevrons
                drawWoodPlanks(ctx, 64, 368, W - 128, H - 368, '#b57b42', '#7d4d22');
                ctx.strokeStyle = 'rgba(72,38,14,0.34)'; ctx.lineWidth = 3;
                for (const ay of [430, 470, 510]) {
                    ctx.beginPath(); ctx.moveTo(212, ay + 12); ctx.lineTo(240, ay - 6); ctx.lineTo(268, ay + 12); ctx.stroke();
                }

                // Speckled genuine cork jump ramp ("ski hump") right before target hood
                const cork = ctx.createLinearGradient(0, 344, 0, 378);
                cork.addColorStop(0, '#4f351f'); cork.addColorStop(0.35, '#9c6e42'); cork.addColorStop(0.75, '#7a512c'); cork.addColorStop(1, '#3b2412');
                ctx.fillStyle = cork;
                ctx.fillRect(62, 346, W - 124, 32);
                ctx.fillStyle = 'rgba(42,20,8,0.28)';
                for (let x = 70; x < W - 70; x += 11) {
                    for (let y = 350; y < 375; y += 7) ctx.fillRect(x + ((y * 3) % 5), y, 2, 2);
                }
                ctx.strokeStyle = '#e5be67'; ctx.lineWidth = 2;
                ctx.strokeRect(62, 346, W - 124, 32);

                // Vintage crimson & cream arched target hood scoreboard
                ctx.fillStyle = '#7c1c16';
                ctx.beginPath(); ctx.roundRect(68, 42, W - 136, 308, [120, 120, 8, 8]); ctx.fill();
                ctx.strokeStyle = '#e6be67'; ctx.lineWidth = 5; ctx.stroke();

                // Cream inner target face with classic concentric red & cream raised scoring rings
                ctx.fillStyle = '#f4ead2';
                ctx.beginPath(); ctx.roundRect(80, 74, W - 160, 268, [110, 110, 6, 6]); ctx.fill();
                ctx.strokeStyle = '#7c1c16'; ctx.lineWidth = 4; ctx.stroke();

                for (const [rad, col] of [[126, '#8f221b'], [94, '#b82d23'], [62, '#8f221b'], [32, '#b82d23']]) {
                    ctx.strokeStyle = col; ctx.lineWidth = 7;
                    ctx.beginPath(); ctx.arc(240, 224, rad, 0, Math.PI * 2); ctx.stroke();
                }

                // Classic arched marquee header on target hood
                ctx.fillStyle = '#ffe9a8';
                ctx.font = 'bold 14px Georgia, serif';
                ctx.textAlign = 'center';
                ctx.textBaseline = 'middle';
                ctx.fillText('★  BOARDWALK SKEE-ROLL  ★', 240, 60);

                // Recessed wooden/metal scoring pockets with funnel lips
                for (const cup of CUPS) {
                    const hit = this.flashTimer > 0 && this.lastHit?.x === cup.x && this.lastHit?.y === cup.y;
                    ctx.fillStyle = 'rgba(0,0,0,0.42)';
                    ctx.beginPath(); ctx.arc(cup.x + 2, cup.y + 4, cup.r + 5, 0, Math.PI * 2); ctx.fill();
                    // Cream painted collar
                    ctx.fillStyle = hit ? '#fff7c2' : '#d8c398';
                    ctx.beginPath(); ctx.arc(cup.x, cup.y, cup.r + 4, 0, Math.PI * 2); ctx.fill();
                    // Deep pocket well
                    ctx.fillStyle = hit ? '#ffe680' : '#120905';
                    ctx.beginPath(); ctx.arc(cup.x, cup.y, cup.r - 1, 0, Math.PI * 2); ctx.fill();
                    ctx.strokeStyle = hit ? '#fff' : cup.color; ctx.lineWidth = 3.5; ctx.stroke();
                    ctx.fillStyle = hit ? '#261408' : '#fff5d6';
                    ctx.font = 'bold 13px ui-monospace, monospace';
                    ctx.fillText(String(cup.pts), cup.x, cup.y);
                }

                // Iconic protective vintage wire-mesh cage bars arched over the target hood
                ctx.strokeStyle = 'rgba(20, 24, 30, 0.28)'; ctx.lineWidth = 2;
                for (let gx = 98; gx <= W - 98; gx += 36) {
                    ctx.beginPath(); ctx.moveTo(gx, 76); ctx.lineTo(gx, 344); ctx.stroke();
                }
                for (let gy = 112; gy <= 320; gy += 52) {
                    ctx.beginPath(); ctx.moveTo(80, gy); ctx.lineTo(W - 80, gy); ctx.stroke();
                }

                if (!this.ball && !this.over) {
                    ctx.strokeStyle = 'rgba(255,240,180,0.5)'; ctx.lineWidth = 2; ctx.setLineDash([7, 7]);
                    ctx.beginPath(); ctx.moveTo(this.aimX, 536); ctx.lineTo(this.aimX + (this.aimX - 240) * 0.6, 130); ctx.stroke();
                    ctx.setLineDash([]);
                    // Classic dark walnut-brown phenolic resin Skee-Ball
                    drawSphere3D(ctx, this.aimX, 536, 14, '#9b6344', '#4a2614', '#1a0a04', 1.2);
                }

                if (this.ball) {
                    const b = this.ball;
                    const scale = 0.72 + (b.y / H) * 0.35;
                    drawSphere3D(ctx, b.x, b.y, 14 * scale, '#9b6344', '#4a2614', '#1a0a04', 1.5);
                }

                // Brass power meter mounted in front apron
                ctx.fillStyle = 'rgba(0,0,0,0.68)'; ctx.fillRect(88, 566, W - 176, 14);
                ctx.strokeStyle = '#c89b44'; ctx.lineWidth = 1.5; ctx.strokeRect(88, 566, W - 176, 14);
                const pGrad = ctx.createLinearGradient(88, 0, W - 88, 0);
                pGrad.addColorStop(0, '#34b57c'); pGrad.addColorStop(0.65, '#f0be4d'); pGrad.addColorStop(1, '#d84b36');
                ctx.fillStyle = pGrad; ctx.fillRect(90, 568, (W - 180) * this.power, 10);

                if (this.flashTimer > 0 && this.lastHit) {
                    ctx.fillStyle = '#ffe9a8';
                    ctx.font = 'bold 28px Georgia, serif';
                    ctx.fillText(`+${this.lastHit.pts}!`, 240, 420);
                }
                drawCornerRivets(ctx, W, H, 16);
            },
        };
        return g;
    },
};
