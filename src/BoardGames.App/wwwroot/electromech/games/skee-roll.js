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
                drawCabinetWell(ctx, W, H, '#3a2212', '#1f1209');
                // Varnished maple alley planks (with subtle 3D perspective side walls)
                drawWoodPlanks(ctx, 64, 360, W - 128, H - 360, '#85532a', '#4f2e14');

                // Side wooden rails with brass edge caps
                ctx.fillStyle = '#2d180b';
                ctx.fillRect(0, 0, 62, H);
                ctx.fillRect(W - 62, 0, 62, H);
                ctx.strokeStyle = '#e6be67';
                ctx.lineWidth = 4;
                ctx.beginPath();
                ctx.moveTo(62, 0); ctx.lineTo(62, H);
                ctx.moveTo(W - 62, 0); ctx.lineTo(W - 62, H);
                ctx.stroke();

                // Recessed corkboard target box with 3D inner lip
                ctx.fillStyle = '#130b07';
                ctx.beginPath();
                ctx.roundRect(70, 58, W - 140, 300, 26);
                ctx.fill();
                ctx.strokeStyle = '#d4a64a';
                ctx.lineWidth = 5;
                ctx.stroke();
                const pitGlow = ctx.createRadialGradient(240, 190, 24, 240, 210, 180);
                pitGlow.addColorStop(0, 'rgba(255,220,150,0.12)');
                pitGlow.addColorStop(1, 'rgba(0,0,0,0.65)');
                ctx.fillStyle = pitGlow;
                ctx.fill();

                for (const rad of [138, 104, 70, 38]) {
                    ctx.strokeStyle = 'rgba(243,210,128,0.34)';
                    ctx.lineWidth = 2;
                    ctx.beginPath();
                    ctx.arc(240, 224, rad, 0, Math.PI * 2);
                    ctx.stroke();
                }

                // 3D beveled brass cups
                for (const cup of CUPS) {
                    const hit = this.flashTimer > 0 && this.lastHit?.x === cup.x && this.lastHit?.y === cup.y;
                    ctx.fillStyle = 'rgba(0,0,0,0.7)';
                    ctx.beginPath();
                    ctx.arc(cup.x + 2, cup.y + 4, cup.r + 3, 0, Math.PI * 2);
                    ctx.fill();
                    ctx.fillStyle = hit ? '#fff4c2' : '#080503';
                    ctx.beginPath();
                    ctx.arc(cup.x, cup.y, cup.r, 0, Math.PI * 2);
                    ctx.fill();
                    ctx.strokeStyle = hit ? '#ffffff' : cup.color;
                    ctx.lineWidth = hit ? 6 : 4;
                    ctx.stroke();
                    ctx.fillStyle = hit ? '#2a180d' : cup.color;
                    ctx.font = 'bold 14px ui-monospace, monospace';
                    ctx.textAlign = 'center';
                    ctx.textBaseline = 'middle';
                    ctx.fillText(String(cup.pts), cup.x, cup.y);
                }

                // Bevelled brass jump ramp
                const ramp = ctx.createLinearGradient(0, 358, 0, 378);
                ramp.addColorStop(0, '#fff0ba');
                ramp.addColorStop(0.5, '#c89b44');
                ramp.addColorStop(1, '#5e410d');
                ctx.fillStyle = ramp;
                ctx.fillRect(62, 360, W - 124, 16);

                if (!this.ball && !this.over) {
                    ctx.strokeStyle = 'rgba(243,210,128,0.45)';
                    ctx.lineWidth = 2;
                    ctx.setLineDash([7, 7]);
                    ctx.beginPath();
                    ctx.moveTo(this.aimX, 536);
                    ctx.lineTo(this.aimX + (this.aimX - 240) * 0.6, 130);
                    ctx.stroke();
                    ctx.setLineDash([]);
                    drawSphere3D(ctx, this.aimX, 536, 14, '#fff5cf', '#c98e46', '#4a290c', 1.2);
                }

                if (this.ball) {
                    const b = this.ball;
                    const scale = 0.72 + (b.y / H) * 0.35;
                    drawSphere3D(ctx, b.x, b.y, 14 * scale, '#fff5cf', '#d49a4e', '#4a290c', 1.5);
                }

                ctx.fillStyle = 'rgba(0,0,0,0.6)';
                ctx.fillRect(88, 566, W - 176, 14);
                const pGrad = ctx.createLinearGradient(88, 0, W - 88, 0);
                pGrad.addColorStop(0, '#34b57c');
                pGrad.addColorStop(0.65, '#f0be4d');
                pGrad.addColorStop(1, '#d84b36');
                ctx.fillStyle = pGrad;
                ctx.fillRect(90, 568, (W - 180) * this.power, 10);

                if (this.flashTimer > 0 && this.lastHit) {
                    ctx.fillStyle = '#ffe9a8';
                    ctx.font = 'bold 28px Georgia, serif';
                    ctx.textAlign = 'center';
                    ctx.fillText(`+${this.lastHit.pts}!`, 240, 420);
                }
                drawCornerRivets(ctx, W, H, 18);
            },
        };
        return g;
    },
};
