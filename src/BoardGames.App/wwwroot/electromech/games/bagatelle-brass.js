// Bagatelle Brass (#185): Tabletop spring-plunger marble board with brass arches and nail forest.
const W = 480;
const H = 600;

const NAILS = [
    { x: 140, y: 185 }, { x: 240, y: 170 }, { x: 340, y: 185 },
    { x: 108, y: 255 }, { x: 192, y: 245 }, { x: 288, y: 245 }, { x: 372, y: 255 },
    { x: 148, y: 325 }, { x: 240, y: 318 }, { x: 332, y: 325 },
    { x: 112, y: 400 }, { x: 200, y: 392 }, { x: 280, y: 392 }, { x: 368, y: 400 },
    { x: 162, y: 465 }, { x: 240, y: 465 }, { x: 318, y: 465 },
];

const CUPS = [
    { x: 240, y: 138, r: 22, pts: 200, label: '200', color: '#f3cb60' },
    { x: 148, y: 214, r: 20, pts: 100, label: '100', color: '#e15740' },
    { x: 332, y: 214, r: 20, pts: 100, label: '100', color: '#e15740' },
    { x: 240, y: 284, r: 22, pts: 60, label: '60', color: '#2b8a63' },
    { x: 148, y: 362, r: 21, pts: 40, label: '40', color: '#3b73b5' },
    { x: 332, y: 362, r: 21, pts: 40, label: '40', color: '#3b73b5' },
    { x: 240, y: 428, r: 22, pts: 20, label: '20', color: '#c49b57' },
];

export const GAME = {
    id: 'bagatelle-brass',
    name: 'Bagatelle Brass',
    tagline: 'Pull the spring plunger and bank glass marbles around the arch into numbered brass scoring cups.',
    games: { a: '9 Marbles', b: 'Double Cup' },
    labels: { left: 'Softer ◀', fire: 'Plunge!', right: 'Harder ▶' },
    how: [
        'Dial plunger tension with Left/Right or hold Launch/Space to pull back the spring.',
        'Release to send the marble around the brass curve into the nail forest.',
        'Settle inside high-value brass cups—top 200 cup triggers a chime fanfare!',
    ],
    scores: 'Top cup 200 · Upper sides 100 · Middle 60 · Lower sides 40 · Bottom 20.',
    controls: '← / → aim power · Space / Launch plunges · P pauses.',
    about: 'An original homage to 19th-century parlour bagatelle nail boards.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const mult = mode === 'b' ? 2 : 1;
        const g = {
            score: 0,
            over: false,
            marblesLeft: 9,
            power: 0.72,
            charging: false,
            chargeDir: 1,
            ball: null,
            flash: 0,
            flashText: '',
            moveLeft: false,
            moveRight: false,
            sounds: [],
            get counterLabel() { return 'Marbles'; },
            get counter() { return this.marblesLeft; },
            hold(btn, down) {
                if (btn === 'left') this.moveLeft = down;
                if (btn === 'right') this.moveRight = down;
                if (btn === 'fire' && !this.over && !this.ball) {
                    if (down && !this.charging) { this.charging = true; this.chargeDir = 1; }
                    else if (!down && this.charging) this.plunge();
                }
            },
            press(btn) {
                if (btn === 'fire' && !this.over && !this.ball) this.plunge();
            },
            pointer(nx, _ny, _down, event) {
                this.power = Math.max(0.32, Math.min(0.98, 0.32 + nx * 0.66));
                if (event === 'down' && !this.over && !this.ball) this.plunge();
            },
            plunge() {
                this.charging = false;
                if (this.over || this.ball || this.marblesLeft <= 0) return;
                this.marblesLeft--;
                const spd = 440 + this.power * 430;
                this.ball = {
                    x: W - 46,
                    y: 525,
                    vx: -spd * 0.14 + (rng() - 0.5) * 26,
                    vy: -spd,
                    r: 10,
                    life: 0,
                };
                this.sounds.push('solenoid');
            },
            settle(pts) {
                const earned = pts * mult;
                this.score += earned;
                this.flash = 0.9;
                this.flashText = `+${earned}!`;
                this.sounds.push(pts >= 200 ? 'jackpot' : pts >= 60 ? 'chime' : 'drop');
                this.ball = null;
                if (this.marblesLeft <= 0) {
                    this.over = true;
                    this.sounds.push('over');
                }
            },
            tick(dt) {
                if (this.over) return;
                if (this.flash > 0) this.flash = Math.max(0, this.flash - dt);
                if (this.moveLeft) this.power = Math.max(0.32, this.power - 0.6 * dt);
                if (this.moveRight) this.power = Math.min(0.98, this.power + 0.6 * dt);
                if (this.charging) {
                    this.power += this.chargeDir * 0.9 * dt;
                    if (this.power >= 0.98) { this.power = 0.98; this.chargeDir = -1; }
                    if (this.power <= 0.32) { this.power = 0.32; this.chargeDir = 1; }
                }

                const b = this.ball;
                if (!b) return;
                b.life += dt;
                b.vy += 410 * dt;
                b.x += b.vx * dt;
                b.y += b.vy * dt;

                if (b.x < 48) { b.x = 48; b.vx = Math.abs(b.vx) * 0.72; this.sounds.push('clink'); }
                if (b.x > W - 36) { b.x = W - 36; b.vx = -Math.abs(b.vx) * 0.72; this.sounds.push('clink'); }
                if (b.y < 84) { b.y = 84; b.vy = Math.abs(b.vy) * 0.65; b.vx -= 45; this.sounds.push('clink'); }

                // Arch deflector at top
                if (b.y < 210) {
                    const dx = b.x - 240, dy = b.y - 230;
                    const dist = Math.hypot(dx, dy);
                    if (dist > 192) {
                        const nx = dx / dist, ny = dy / dist;
                        b.x = 240 + nx * 192;
                        b.y = 230 + ny * 192;
                        const vn = b.vx * nx + b.vy * ny;
                        b.vx -= 1.66 * vn * nx;
                        b.vy -= 1.66 * vn * ny;
                        this.sounds.push('clink');
                    }
                }

                for (const n of NAILS) {
                    const dx = b.x - n.x, dy = b.y - n.y;
                    const dist = Math.hypot(dx, dy);
                    const minD = b.r + 5;
                    if (dist < minD && dist > 0.001) {
                        const nx = dx / dist, ny = dy / dist;
                        b.x = n.x + nx * minD;
                        b.y = n.y + ny * minD;
                        const vn = b.vx * nx + b.vy * ny;
                        if (vn < 0) {
                            b.vx -= 1.6 * vn * nx;
                            b.vy -= 1.6 * vn * ny;
                            b.vx += (rng() - 0.5) * 30;
                            this.sounds.push('clink');
                        }
                    }
                }

                // Pocket capture once moving past initial launch
                if (b.life > 0.45) {
                    for (const cup of CUPS) {
                        if (Math.hypot(b.x - cup.x, b.y - cup.y) <= cup.r) {
                            this.settle(cup.pts);
                            return;
                        }
                    }
                }
                if (b.y > 548 || b.life > 4.5) {
                    this.settle(10);
                }
            },
            draw(ctx) {
                const bg = ctx.createLinearGradient(0, 0, 0, H);
                bg.addColorStop(0, '#5a241b');
                bg.addColorStop(0.5, '#7a3327');
                bg.addColorStop(1, '#3d1610');
                ctx.fillStyle = bg;
                ctx.fillRect(0, 0, W, H);

                // Brass curved rim
                ctx.strokeStyle = '#d4a64a';
                ctx.lineWidth = 6;
                ctx.beginPath();
                ctx.arc(240, 230, 198, Math.PI, 0, false);
                ctx.lineTo(W - 26, 560);
                ctx.lineTo(38, 560);
                ctx.closePath();
                ctx.stroke();

                // Scoring cups with brass arches
                for (const cup of CUPS) {
                    ctx.fillStyle = '#180b07';
                    ctx.beginPath();
                    ctx.arc(cup.x, cup.y, cup.r, 0, Math.PI * 2);
                    ctx.fill();
                    ctx.strokeStyle = cup.color;
                    ctx.lineWidth = 4;
                    ctx.stroke();
                    ctx.fillStyle = cup.color;
                    ctx.font = 'bold 12px ui-monospace, monospace';
                    ctx.textAlign = 'center';
                    ctx.textBaseline = 'middle';
                    ctx.fillText(cup.label, cup.x, cup.y);
                }

                // Brass nails
                for (const n of NAILS) {
                    const ng = ctx.createRadialGradient(n.x - 2, n.y - 2, 1, n.x, n.y, 6);
                    ng.addColorStop(0, '#fff7cc');
                    ng.addColorStop(1, '#8c6115');
                    ctx.fillStyle = ng;
                    ctx.beginPath();
                    ctx.arc(n.x, n.y, 5.5, 0, Math.PI * 2);
                    ctx.fill();
                }

                // Plunger bar
                ctx.fillStyle = 'rgba(0,0,0,0.5)';
                ctx.fillRect(88, 566, W - 176, 14);
                ctx.fillStyle = '#f3cb60';
                ctx.fillRect(90, 568, (W - 180) * this.power, 10);

                // Waiting / rolling marble
                const mx = this.ball ? this.ball.x : W - 46;
                const my = this.ball ? this.ball.y : 525;
                const mg = ctx.createRadialGradient(mx - 3, my - 3, 1, mx, my, 10);
                mg.addColorStop(0, '#e0f2fe');
                mg.addColorStop(0.55, '#60a5fa');
                mg.addColorStop(1, '#1e3a8a');
                ctx.fillStyle = mg;
                ctx.beginPath();
                ctx.arc(mx, my, 10, 0, Math.PI * 2);
                ctx.fill();

                if (this.flash > 0) {
                    ctx.fillStyle = '#ffe9a8';
                    ctx.font = 'bold 26px Georgia, serif';
                    ctx.fillText(this.flashText, 240, 88);
                }
            },
        };
        return g;
    },
};
