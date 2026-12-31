// Air Track (#188): Tabletop air-hockey striker duel (1P vs AI & 2P local) with brass score clock.
import { drawSphere3D, drawCornerRivets } from '../stage3d.js';
const W = 480;
const H = 600;
const GOAL_HALF = 84;

export const GAME = {
    id: 'air-track',
    name: 'Air Track',
    like: { name: 'Air Hockey', year: 1972 },
    tagline: 'Slide your brass mallet across the cushion table, bank shots past the AI or a friend, first to 7.',
    games: { a: 'vs AI', b: '2P Local' },
    labels: { left: '◀ Slide', fire: 'Serve', right: 'Slide ▶' },
    how: [
        'Defend the lower goal slot against the fast-gliding puck.',
        'Move with Left/Right (or mouse/touch) and smash bank shots past the upper striker!',
        'First player to 7 points wins the match.',
    ],
    scores: 'Goal +1 point · Match ends at 7 · Winning score multiplied by 100 on the score reel.',
    controls: '← / → or pointer moves P1 · In 2P mode, A/D moves P2 · Space serves · P pauses.',
    about: 'An original homage to classic coin-op tabletop air-hockey alleys.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const twoP = mode === 'b';
        const g = {
            score: 0,
            aiGoals: 0,
            p1Goals: 0,
            over: false,
            p1x: 240,
            p2x: 240,
            puck: { x: 240, y: 300, vx: 190, vy: 270, r: 14 },
            moveLeft: false,
            moveRight: false,
            p2Left: false,
            p2Right: false,
            flash: 0,
            flashText: '',
            sounds: [],
            get counterLabel() { return 'P1 - P2'; },
            get counter() { return `${this.p1Goals} - ${this.aiGoals}`; },
            resetPuck(dir = 1) {
                this.puck = {
                    x: 240,
                    y: 300,
                    vx: (rng() > 0.5 ? 1 : -1) * (170 + rng() * 80),
                    vy: dir * 280,
                    r: 14,
                };
            },
            hold(btn, down) {
                if (btn === 'left') this.moveLeft = down;
                if (btn === 'right') this.moveRight = down;
                if (btn === 'p2left') this.p2Left = down;
                if (btn === 'p2right') this.p2Right = down;
                if (btn === 'fire' && down && Math.hypot(this.puck.vx, this.puck.vy) < 20) this.resetPuck(-1);
            },
            press(btn) {
                if (btn === 'fire' && Math.hypot(this.puck.vx, this.puck.vy) < 20) this.resetPuck(-1);
            },
            pointer(nx, ny) {
                if (twoP && ny < 0.45) this.p2x = Math.max(62, Math.min(W - 62, nx * W));
                else this.p1x = Math.max(62, Math.min(W - 62, nx * W));
            },
            hitPaddle(px, py, paddleR) {
                const b = this.puck;
                const dx = b.x - px, dy = b.y - py;
                const dist = Math.hypot(dx, dy);
                const minD = b.r + paddleR;
                if (dist < minD && dist > 0.001) {
                    const nx = dx / dist, ny = dy / dist;
                    b.x = px + nx * minD;
                    b.y = py + ny * minD;
                    const speed = Math.min(620, Math.hypot(b.vx, b.vy) * 1.07 + 25);
                    b.vx = nx * speed + (dx / paddleR) * 45;
                    b.vy = ny * speed;
                    this.sounds.push('mallet');
                }
            },
            tick(dt) {
                if (this.over) return;
                if (this.flash > 0) this.flash = Math.max(0, this.flash - dt);

                if (this.moveLeft) this.p1x = Math.max(62, this.p1x - 320 * dt);
                if (this.moveRight) this.p1x = Math.min(W - 62, this.p1x + 320 * dt);

                if (twoP) {
                    if (this.p2Left) this.p2x = Math.max(62, this.p2x - 320 * dt);
                    if (this.p2Right) this.p2x = Math.min(W - 62, this.p2x + 320 * dt);
                } else {
                    const target = this.puck.vy < 0 ? this.puck.x : 240;
                    const delta = target - this.p2x;
                    this.p2x = Math.max(62, Math.min(W - 62, this.p2x + Math.sign(delta) * Math.min(Math.abs(delta), 235 * dt)));
                }

                const b = this.puck;
                b.x += b.vx * dt;
                b.y += b.vy * dt;

                if (b.x < 40) { b.x = 40; b.vx = Math.abs(b.vx); this.sounds.push('clink'); }
                if (b.x > W - 40) { b.x = W - 40; b.vx = -Math.abs(b.vx); this.sounds.push('clink'); }

                // Top wall or P1 goal
                if (b.y < 36) {
                    if (Math.abs(b.x - 240) <= GOAL_HALF) {
                        this.p1Goals++;
                        this.score = this.p1Goals * 100;
                        this.flash = 1.0;
                        this.flashText = 'GOAL! P1 SCORES';
                        this.sounds.push('bell');
                        if (this.p1Goals >= 7) {
                            this.over = true;
                            this.sounds.push('jackpot');
                            return;
                        }
                        this.resetPuck(1);
                    } else {
                        b.y = 36;
                        b.vy = Math.abs(b.vy);
                        this.sounds.push('clink');
                    }
                }

                // Bottom wall or P2/AI goal
                if (b.y > H - 36) {
                    if (Math.abs(b.x - 240) <= GOAL_HALF) {
                        this.aiGoals++;
                        this.flash = 1.0;
                        this.flashText = twoP ? 'GOAL! P2 SCORES' : 'GOAL! AI SCORES';
                        this.sounds.push('miss');
                        if (this.aiGoals >= 7) {
                            this.over = true;
                            this.sounds.push('over');
                            return;
                        }
                        this.resetPuck(-1);
                    } else {
                        b.y = H - 36;
                        b.vy = -Math.abs(b.vy);
                        this.sounds.push('clink');
                    }
                }

                this.hitPaddle(this.p1x, H - 72, 28);
                this.hitPaddle(this.p2x, 72, 28);
            },
            draw(ctx) {
                const bg = ctx.createLinearGradient(0, 0, 0, H);
                bg.addColorStop(0, '#c8dff9');
                bg.addColorStop(0.5, '#f2f8ff');
                bg.addColorStop(1, '#c8dff9');
                ctx.fillStyle = bg;
                ctx.fillRect(0, 0, W, H);

                // Subtle air-jet perforation dots
                ctx.fillStyle = 'rgba(30,58,95,0.08)';
                for (let y = 44; y < H - 40; y += 26) {
                    for (let x = 44; x < W - 40; x += 26) {
                        ctx.fillRect(x, y, 2, 2);
                    }
                }

                // Brushed aluminum/navy bevelled rails
                ctx.strokeStyle = '#1e3a5f';
                ctx.lineWidth = 14;
                ctx.strokeRect(20, 18, W - 40, H - 36);
                ctx.strokeStyle = 'rgba(255,255,255,0.4)';
                ctx.lineWidth = 2;
                ctx.strokeRect(27, 25, W - 54, H - 50);

                ctx.fillStyle = '#090f1d';
                ctx.fillRect(240 - GOAL_HALF, 10, GOAL_HALF * 2, 18);
                ctx.fillRect(240 - GOAL_HALF, H - 28, GOAL_HALF * 2, 18);

                ctx.strokeStyle = 'rgba(180,42,34,0.48)';
                ctx.lineWidth = 4;
                ctx.beginPath();
                ctx.moveTo(26, H / 2); ctx.lineTo(W - 26, H / 2);
                ctx.stroke();
                ctx.beginPath();
                ctx.arc(240, H / 2, 58, 0, Math.PI * 2);
                ctx.stroke();

                const drawMallet = (x, y, col, hi) => {
                    drawSphere3D(ctx, x, y, 28, hi, col, '#18100d', 1.1);
                    drawSphere3D(ctx, x, y, 12, '#fff9e6', '#f3e5c0', '#8c6d2c', 0.5);
                };
                drawMallet(this.p2x, 72, '#b42a22', '#ff8a7a');
                drawMallet(this.p1x, H - 72, '#1c6b4e', '#74d6ad');

                drawSphere3D(ctx, this.puck.x, this.puck.y, this.puck.r, '#475569', '#0f172a', '#020617', 0.9);
                ctx.strokeStyle = '#f3cb60';
                ctx.lineWidth = 3;
                ctx.beginPath();
                ctx.arc(this.puck.x, this.puck.y, this.puck.r, 0, Math.PI * 2);
                ctx.stroke();

                if (this.flash > 0) {
                    ctx.fillStyle = '#b42a22';
                    ctx.font = 'bold 22px ui-monospace, monospace';
                    ctx.textAlign = 'center';
                    ctx.fillText(this.flashText, 240, H / 2);
                }
                drawCornerRivets(ctx, W, H, 18);
            },
        };
        return g;
    },
};
