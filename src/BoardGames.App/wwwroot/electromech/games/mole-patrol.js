// Mole Patrol (#178): 3x3 riveted brass-collar mechanical mallet cabinet.
import { drawBaize, drawCornerRivets } from '../stage3d.js';
const W = 480;
const H = 600;

const HOLES = Array.from({ length: 9 }, (_, i) => ({
    col: i % 3,
    row: Math.floor(i / 3),
    x: 112 + (i % 3) * 128,
    y: 196 + Math.floor(i / 3) * 136,
}));

export const GAME = {
    id: 'mole-patrol',
    name: 'Mole Patrol',
    like: { name: 'Whac-A-Mole', year: 1975 },
    tagline: 'Whack brass-collar moles as the cam speeds up—bonk golden moles and dodge red bobbers!',
    games: { a: '45s Rush', b: '3-Miss' },
    labels: { left: 'Row ◀', fire: 'Whack!', right: 'Row ▶' },
    how: [
        'Tap/click any hole directly (or press keys 1–9) to swing the wooden mallet.',
        'Whack brown moles (+100) and gleaming golden moles (+300).',
        'Avoid red decoy bobbers—they break your combo and cost a heart in 3-Miss mode!',
    ],
    scores: 'Golden mole 300 · Brown mole 100 · Combo bonus +20 per streak · Red decoy -1 miss.',
    controls: 'Click/tap holes directly or press 1–9 · ←/→/Space also swings · P pauses.',
    about: 'An original homage to mechanical cam-driven carnival mallet decks.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const endless = mode === 'b';
        const g = {
            score: 0,
            over: false,
            timeLeft: endless ? 0 : 45,
            misses: 0,
            combo: 0,
            spawnTimer: 0.4,
            cursor: 4,
            malletFlash: null,
            holes: HOLES.map(() => ({ kind: 'none', ttl: 0, hit: false })),
            sounds: [],
            get counterLabel() { return endless ? 'Lives' : 'Time'; },
            get counter() { return endless ? Math.max(0, 3 - this.misses) : Math.ceil(Math.max(0, this.timeLeft)); },
            hold(btn, down) {
                if (!down) return;
                if (btn === 'left') this.cursor = (this.cursor + 8) % 9;
                if (btn === 'right') this.cursor = (this.cursor + 1) % 9;
                if (btn === 'fire') this.whack(this.cursor);
            },
            press(btn) {
                if (btn === 'fire') this.whack(this.cursor);
            },
            pointer(nx, ny, _down, event) {
                if (event !== 'down' || this.over) return;
                const px = nx * W, py = ny * H;
                for (let i = 0; i < HOLES.length; i++) {
                    if (Math.hypot(px - HOLES[i].x, py - HOLES[i].y) <= 52) {
                        this.cursor = i;
                        this.whack(i);
                        return;
                    }
                }
            },
            whack(index) {
                if (this.over || index < 0 || index >= 9) return;
                this.malletFlash = { index, timer: 0.16 };
                const h = this.holes[index];
                if (h.kind === 'none' || h.hit) {
                    this.sounds.push('mallet');
                    return;
                }
                h.hit = true;
                h.ttl = 0.15;
                if (h.kind === 'decoy') {
                    this.combo = 0;
                    this.misses++;
                    this.sounds.push('miss');
                    if (endless && this.misses >= 3) {
                        this.over = true;
                        this.sounds.push('over');
                    }
                    return;
                }
                this.combo++;
                const base = h.kind === 'gold' ? 300 : 100;
                this.score += base + Math.min(100, (this.combo - 1) * 20);
                this.sounds.push(h.kind === 'gold' ? 'jackpot' : 'mallet');
            },
            tick(dt) {
                if (this.over) return;
                if (!endless) {
                    this.timeLeft -= dt;
                    if (this.timeLeft <= 0) {
                        this.timeLeft = 0;
                        this.over = true;
                        this.sounds.push('over');
                        return;
                    }
                }
                if (this.malletFlash) {
                    this.malletFlash.timer -= dt;
                    if (this.malletFlash.timer <= 0) this.malletFlash = null;
                }
                for (const h of this.holes) {
                    if (h.kind === 'none') continue;
                    h.ttl -= dt;
                    if (h.ttl <= 0) {
                        if (endless && !h.hit && h.kind !== 'decoy') {
                            this.combo = 0;
                            this.misses++;
                            this.sounds.push('miss');
                            if (this.misses >= 3) {
                                this.over = true;
                                this.sounds.push('over');
                                return;
                            }
                        }
                        h.kind = 'none';
                        h.hit = false;
                    }
                }
                this.spawnTimer -= dt;
                if (this.spawnTimer <= 0) {
                    const pace = endless ? Math.max(0.42, 0.95 - this.score * 0.00018) : Math.max(0.40, 0.90 - (45 - this.timeLeft) * 0.011);
                    this.spawnTimer = pace;
                    const free = [];
                    for (let i = 0; i < 9; i++) if (this.holes[i].kind === 'none') free.push(i);
                    if (free.length > 0) {
                        const idx = free[Math.floor(rng() * free.length)];
                        const r = rng();
                        const kind = r < 0.16 ? 'gold' : r < 0.34 ? 'decoy' : 'mole';
                        this.holes[idx] = { kind, ttl: pace * 1.65, hit: false };
                        this.sounds.push('ratchet');
                    }
                }
            },
            draw(ctx) {
                drawBaize(ctx, 0, 0, W, H, '#326d3d', '#142d1a');

                ctx.fillStyle = '#3b2314';
                ctx.fillRect(28, 34, W - 56, 62);
                ctx.strokeStyle = '#e5be65';
                ctx.lineWidth = 3;
                ctx.strokeRect(28, 34, W - 56, 62);
                ctx.fillStyle = '#ffe9a8';
                ctx.font = 'bold 20px ui-monospace, monospace';
                ctx.textAlign = 'center';
                ctx.fillText(this.combo >= 2 ? `COMBO ×${this.combo}!` : 'TAP HOLES OR KEYS 1–9', 240, 72);

                for (let i = 0; i < HOLES.length; i++) {
                    const pos = HOLES[i];
                    const h = this.holes[i];

                    ctx.fillStyle = 'rgba(0,0,0,0.42)';
                    ctx.beginPath();
                    ctx.ellipse(pos.x + 3, pos.y + 24, 48, 25, 0, 0, Math.PI * 2);
                    ctx.fill();
                    ctx.fillStyle = '#0c0805';
                    ctx.beginPath();
                    ctx.ellipse(pos.x, pos.y + 18, 44, 24, 0, 0, Math.PI * 2);
                    ctx.fill();
                    ctx.strokeStyle = i === this.cursor ? '#fff0b8' : '#d4a64a';
                    ctx.lineWidth = i === this.cursor ? 5 : 4;
                    ctx.stroke();

                    if (h.kind !== 'none' && !h.hit) {
                        const topCol = h.kind === 'gold' ? '#fff3b8' : h.kind === 'decoy' ? '#ffb3a6' : '#c99057';
                        const botCol = h.kind === 'gold' ? '#c99219' : h.kind === 'decoy' ? '#8c1d13' : '#523015';
                        const mg = ctx.createLinearGradient(pos.x - 28, pos.y - 30, pos.x + 28, pos.y + 26);
                        mg.addColorStop(0, topCol);
                        mg.addColorStop(1, botCol);
                        ctx.fillStyle = mg;
                        ctx.beginPath();
                        ctx.roundRect(pos.x - 28, pos.y - 30, 56, 56, [28, 28, 8, 8]);
                        ctx.fill();
                        ctx.strokeStyle = '#fff3cf';
                        ctx.lineWidth = 2;
                        ctx.stroke();
                        ctx.fillStyle = '#1b110b';
                        ctx.beginPath();
                        ctx.arc(pos.x - 10, pos.y - 10, 4, 0, Math.PI * 2);
                        ctx.arc(pos.x + 10, pos.y - 10, 4, 0, Math.PI * 2);
                        ctx.fill();
                        ctx.fillStyle = h.kind === 'decoy' ? '#ffe0d9' : '#f3b6b6';
                        ctx.beginPath();
                        ctx.ellipse(pos.x, pos.y + 3, 7, 5, 0, 0, Math.PI * 2);
                        ctx.fill();
                    }

                    ctx.fillStyle = 'rgba(255,233,168,0.7)';
                    ctx.font = 'bold 12px ui-monospace, monospace';
                    ctx.fillText(String(i + 1), pos.x, pos.y + 58);
                }

                if (this.malletFlash) {
                    const p = HOLES[this.malletFlash.index];
                    ctx.strokeStyle = '#fff5b8';
                    ctx.lineWidth = 6;
                    ctx.beginPath();
                    ctx.arc(p.x, p.y, 44, 0, Math.PI * 2);
                    ctx.stroke();
                }
                drawCornerRivets(ctx, W, H, 18);
            },
        };
        return g;
    },
};
