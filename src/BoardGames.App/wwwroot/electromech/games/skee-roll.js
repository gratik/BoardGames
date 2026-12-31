// Skee-Roll (#174): 1909 curved-ramp alley roller with concentric scoring rings and twin 100 cups.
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
                // Warm maple lane planks
                const bg = ctx.createLinearGradient(0, 0, 0, H);
                bg.addColorStop(0, '#2a180d');
                bg.addColorStop(0.55, '#5e3b1f');
                bg.addColorStop(1, '#8c5d32');
                ctx.fillStyle = bg;
                ctx.fillRect(0, 0, W, H);

                // Side wooden rails
                ctx.fillStyle = '#331c0e';
                ctx.fillRect(0, 0, 62, H);
                ctx.fillRect(W - 62, 0, 62, H);
                ctx.strokeStyle = '#d4a64a';
                ctx.lineWidth = 4;
                ctx.beginPath();
                ctx.moveTo(62, 0); ctx.lineTo(62, H);
                ctx.moveTo(W - 62, 0); ctx.lineTo(W - 62, H);
                ctx.stroke();

                // Lane grain lines
                ctx.strokeStyle = 'rgba(255,220,165,0.1)';
                ctx.lineWidth = 1;
                for (let x = 90; x < W - 80; x += 26) {
                    ctx.beginPath(); ctx.moveTo(x, 360); ctx.lineTo(x, H); ctx.stroke();
                }

                // Target corkboard & concentric brass rings
                ctx.fillStyle = '#1b110b';
                ctx.beginPath();
                ctx.roundRect(70, 62, W - 140, 294, 24);
                ctx.fill();
                ctx.strokeStyle = '#d4a64a';
                ctx.lineWidth = 4;
                ctx.stroke();

                // Concentric visual rings
                for (const rad of [138, 104, 70, 38]) {
                    ctx.strokeStyle = 'rgba(212,166,74,0.35)';
                    ctx.lineWidth = 2;
                    ctx.beginPath();
                    ctx.arc(240, 224, rad, 0, Math.PI * 2);
                    ctx.stroke();
                }

                // Scoring cups
                for (const cup of CUPS) {
                    const hit = this.flashTimer > 0 && this.lastHit?.x === cup.x && this.lastHit?.y === cup.y;
                    ctx.fillStyle = hit ? '#fff1b8' : '#090604';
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

                // Curved ramp divider bar
                ctx.fillStyle = '#c89b44';
                ctx.fillRect(62, 364, W - 124, 12);

                // Aim guide & ball waiting on alley
                if (!this.ball && !this.over) {
                    ctx.strokeStyle = 'rgba(243,210,128,0.45)';
                    ctx.lineWidth = 2;
                    ctx.setLineDash([7, 7]);
                    ctx.beginPath();
                    ctx.moveTo(this.aimX, 536);
                    ctx.lineTo(this.aimX + (this.aimX - 240) * 0.6, 130);
                    ctx.stroke();
                    ctx.setLineDash([]);

                    // Glossy wooden ball
                    const bx = this.aimX, by = 536;
                    const grad = ctx.createRadialGradient(bx - 4, by - 5, 2, bx, by, 14);
                    grad.addColorStop(0, '#fff4cf');
                    grad.addColorStop(0.55, '#c98e46');
                    grad.addColorStop(1, '#543211');
                    ctx.fillStyle = grad;
                    ctx.beginPath();
                    ctx.arc(bx, by, 14, 0, Math.PI * 2);
                    ctx.fill();
                }

                // Active rolling ball
                if (this.ball) {
                    const b = this.ball;
                    const scale = 0.72 + (b.y / H) * 0.35;
                    const r = 14 * scale;
                    ctx.fillStyle = 'rgba(0,0,0,0.4)';
                    ctx.beginPath();
                    ctx.arc(b.x + 3, b.y + 7, r, 0, Math.PI * 2);
                    ctx.fill();
                    const grad = ctx.createRadialGradient(b.x - r * 0.3, b.y - r * 0.3, 1, b.x, b.y, r);
                    grad.addColorStop(0, '#fff4cf');
                    grad.addColorStop(0.55, '#d49a4e');
                    grad.addColorStop(1, '#543211');
                    ctx.fillStyle = grad;
                    ctx.beginPath();
                    ctx.arc(b.x, b.y, r, 0, Math.PI * 2);
                    ctx.fill();
                }

                // Power gauge bar along bottom edge
                ctx.fillStyle = 'rgba(0,0,0,0.55)';
                ctx.fillRect(88, 566, W - 176, 14);
                const pGrad = ctx.createLinearGradient(88, 0, W - 88, 0);
                pGrad.addColorStop(0, '#34b57c');
                pGrad.addColorStop(0.65, '#f0be4d');
                pGrad.addColorStop(1, '#d84b36');
                ctx.fillStyle = pGrad;
                ctx.fillRect(90, 568, (W - 180) * this.power, 10);

                // Score popup banner
                if (this.flashTimer > 0 && this.lastHit) {
                    ctx.fillStyle = '#ffe9a8';
                    ctx.font = 'bold 28px Georgia, serif';
                    ctx.textAlign = 'center';
                    ctx.fillText(`+${this.lastHit.pts}!`, 240, 420);
                }
            },
        };
        return g;
    },
};
