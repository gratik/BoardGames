// Bagatelle Brass (#185): Tabletop spring-plunger marble board with brass arches and nail forest.
import { drawCabinetWell, drawBrassPost, drawSphere3D, drawCornerRivets } from '../stage3d.js';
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
    is3D: true,
    name: 'Bagatelle Brass',
    like: { name: 'Bagatelle', year: 1777 },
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
                // Heirloom 19th-century oak bentwood Corinthian Bagatelle frame over antique green baize
                const oak = ctx.createLinearGradient(0, 0, W, H);
                oak.addColorStop(0, '#8f592c'); oak.addColorStop(0.5, '#663a19'); oak.addColorStop(1, '#3e200b');
                ctx.fillStyle = oak; ctx.fillRect(0, 0, W, H);

                // Green billiard-felt playing bed inside bentwood arch
                ctx.save();
                ctx.beginPath();
                ctx.arc(240, 230, 198, Math.PI, 0, false);
                ctx.lineTo(W - 28, 558); ctx.lineTo(38, 558); ctx.closePath();
                const felt = ctx.createRadialGradient(240, 240, 28, 240, 320, 320);
                felt.addColorStop(0, '#2a6f49'); felt.addColorStop(0.7, '#194a30'); felt.addColorStop(1, '#0e2c1c');
                ctx.fillStyle = felt; ctx.fill();
                ctx.clip();
                // Fine inlaid gold parlour border lines
                ctx.strokeStyle = 'rgba(243, 210, 128, 0.34)'; ctx.lineWidth = 2;
                ctx.beginPath(); ctx.arc(240, 230, 178, Math.PI, 0, false); ctx.stroke();
                ctx.restore();

                // Outer double bent-brass arch rail
                ctx.strokeStyle = '#d9ad4f'; ctx.lineWidth = 7;
                ctx.beginPath(); ctx.arc(240, 230, 198, Math.PI, 0, false);
                ctx.lineTo(W - 28, 558); ctx.lineTo(38, 558); ctx.closePath(); ctx.stroke();

                // Right-side launch alley divider with coiled brass plunger spring
                ctx.strokeStyle = '#e5be67'; ctx.lineWidth = 3;
                ctx.beginPath(); ctx.moveTo(W - 64, 240); ctx.lineTo(W - 64, 558); ctx.stroke();
                ctx.strokeStyle = '#c89b44'; ctx.lineWidth = 2;
                for (let sy = 532; sy < 562; sy += 6) {
                    ctx.beginPath(); ctx.moveTo(W - 55, sy); ctx.lineTo(W - 37, sy + 3); ctx.stroke();
                }
                ctx.fillStyle = '#5c2a12'; ctx.fillRect(W - 56, 560, 20, 14);

                // Ivory-inlaid numbered scoring cups with curved brass horseshoe wire guards
                for (const cup of CUPS) {
                    ctx.strokeStyle = '#d9ad4f'; ctx.lineWidth = 3;
                    ctx.beginPath(); ctx.arc(cup.x, cup.y, cup.r + 7, 0.15, Math.PI - 0.15, false); ctx.stroke();
                    ctx.fillStyle = 'rgba(0,0,0,0.48)';
                    ctx.beginPath(); ctx.arc(cup.x + 2, cup.y + 4, cup.r + 2, 0, Math.PI * 2); ctx.fill();
                    ctx.fillStyle = '#0c1f14';
                    ctx.beginPath(); ctx.arc(cup.x, cup.y, cup.r, 0, Math.PI * 2); ctx.fill();
                    ctx.strokeStyle = '#f5edd6'; ctx.lineWidth = 3; ctx.stroke();
                    ctx.fillStyle = '#fde68a';
                    ctx.font = 'bold 12px Georgia, serif'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
                    ctx.fillText(cup.label, cup.x, cup.y);
                }

                // Hand-set brass pin forest
                for (const n of NAILS) drawBrassPost(ctx, n.x, n.y, 6);

                // Plunger tension bar embedded in oak frame
                ctx.fillStyle = 'rgba(0,0,0,0.6)'; ctx.fillRect(88, 568, W - 188, 14);
                ctx.fillStyle = '#f3cb60'; ctx.fillRect(90, 570, (W - 192) * this.power, 10);

                // Cobalt-swirl glass shooter marble / steel bearing
                const mx = this.ball ? this.ball.x : W - 46;
                const my = this.ball ? this.ball.y : 520;
                drawSphere3D(ctx, mx, my, 10.5, '#f0f9ff', '#3b82f6', '#1e3a8a', 1.3);

                if (this.flash > 0) {
                    ctx.fillStyle = '#ffe9a8';
                    ctx.font = 'bold 26px Georgia, serif';
                    ctx.fillText(this.flashText, 240, 88);
                }
                drawCornerRivets(ctx, W, H, 18);
            },
        };
        return g;
    },
};
