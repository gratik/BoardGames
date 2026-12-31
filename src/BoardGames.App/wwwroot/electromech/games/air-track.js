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
    is3D: true,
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
                // Authentic 1972 Brunswick glacier-white laminated acrylic rink surface
                const bg = ctx.createLinearGradient(0, 0, 0, H);
                bg.addColorStop(0, '#ddebf9'); bg.addColorStop(0.5, '#f8fbff'); bg.addColorStop(1, '#ddebf9');
                ctx.fillStyle = bg; ctx.fillRect(0, 0, W, H);

                // Real perforated blower air-jet pinhole grid
                ctx.fillStyle = 'rgba(30,58,95,0.11)';
                for (let y = 40; y < H - 36; y += 18) {
                    for (let x = 40; x < W - 36; x += 18) ctx.fillRect(x, y, 1.8, 1.8);
                }

                // Classic crimson-red & royal-blue Brunswick rink markings & goal creases
                ctx.strokeStyle = 'rgba(185, 28, 28, 0.72)'; ctx.lineWidth = 4;
                ctx.beginPath(); ctx.moveTo(26, H / 2); ctx.lineTo(W - 26, H / 2); ctx.stroke();
                ctx.strokeStyle = 'rgba(29, 78, 216, 0.62)'; ctx.lineWidth = 3;
                ctx.beginPath(); ctx.moveTo(26, H * 0.28); ctx.lineTo(W - 26, H * 0.28); ctx.moveTo(26, H * 0.72); ctx.lineTo(W - 26, H * 0.72); ctx.stroke();
                ctx.strokeStyle = 'rgba(185, 28, 28, 0.6)'; ctx.lineWidth = 3.5;
                ctx.beginPath(); ctx.arc(240, H / 2, 58, 0, Math.PI * 2); ctx.stroke();
                // Goal creases
                ctx.beginPath(); ctx.arc(240, 26, GOAL_HALF - 4, 0, Math.PI, false); ctx.stroke();
                ctx.beginPath(); ctx.arc(240, H - 26, GOAL_HALF - 4, Math.PI, 0, false); ctx.stroke();

                // Anodized brushed aluminum side rails with matte-black corner bumper caps
                ctx.strokeStyle = '#94a3b8'; ctx.lineWidth = 18; ctx.strokeRect(18, 16, W - 36, H - 32);
                ctx.strokeStyle = '#f1f5f9'; ctx.lineWidth = 3; ctx.strokeRect(23, 21, W - 46, H - 42);
                ctx.fillStyle = '#0f172a';
                for (const [cx0, cy0] of [[6, 4], [W - 40, 4], [6, H - 34], [W - 40, H - 34]]) ctx.fillRect(cx0, cy0, 34, 30);

                // Recessed dark puck-return goal slots framed in red trim
                ctx.fillStyle = '#05080f';
                ctx.fillRect(240 - GOAL_HALF, 6, GOAL_HALF * 2, 22);
                ctx.fillRect(240 - GOAL_HALF, H - 28, GOAL_HALF * 2, 22);
                ctx.strokeStyle = '#dc2626'; ctx.lineWidth = 3;
                ctx.strokeRect(240 - GOAL_HALF, 6, GOAL_HALF * 2, 22);
                ctx.strokeRect(240 - GOAL_HALF, H - 28, GOAL_HALF * 2, 22);

                // Ergonomic ridged wide-brim arcade striker mallets
                const drawMallet = (x, y, bodyCol, hiCol, rimCol) => {
                    drawSphere3D(ctx, x, y, 28, hiCol, bodyCol, '#111827', 1.1);
                    ctx.strokeStyle = rimCol; ctx.lineWidth = 2.5;
                    ctx.beginPath(); ctx.arc(x, y, 20, 0, Math.PI * 2); ctx.stroke();
                    drawSphere3D(ctx, x, y, 11, '#fff9e6', '#e2e8f0', '#475569', 0.4);
                };
                drawMallet(this.p2x, 72, '#dc2626', '#fca5a5', '#fef2f2');
                drawMallet(this.p1x, H - 72, '#16a34a', '#86efac', '#f0fdf4');

                // Classic glossy crimson-red arcade air-hockey puck
                drawSphere3D(ctx, this.puck.x, this.puck.y, this.puck.r, '#fca5a5', '#dc2626', '#7f1d1d', 0.9);
                ctx.strokeStyle = 'rgba(255,255,255,0.45)'; ctx.lineWidth = 1.8;
                ctx.beginPath(); ctx.arc(this.puck.x, this.puck.y, this.puck.r - 4, 0, Math.PI * 2); ctx.stroke();

                if (this.flash > 0) {
                    ctx.fillStyle = '#b91c1c';
                    ctx.font = 'bold 24px ui-monospace, monospace';
                    ctx.textAlign = 'center';
                    ctx.fillText(this.flashText, 240, H / 2);
                }
                drawCornerRivets(ctx, W, H, 18);
            },
        };
        return g;
    },
};
