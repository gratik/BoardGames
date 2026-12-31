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
    is3D: true,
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
                // Bright vintage TOGO Whac-A-Mole green laminate deck framed in carnival yellow/red T-molding
                const deck = ctx.createLinearGradient(0, 100, 0, H);
                deck.addColorStop(0, '#4ca14e'); deck.addColorStop(0.55, '#337a3b'); deck.addColorStop(1, '#1d4d24');
                ctx.fillStyle = deck; ctx.fillRect(0, 0, W, H);
                // Subtle molded wood-laminate T-molding rim
                ctx.strokeStyle = '#facc15'; ctx.lineWidth = 14; ctx.strokeRect(7, 7, W - 14, H - 14);
                ctx.strokeStyle = '#b91c1c'; ctx.lineWidth = 4; ctx.strokeRect(14, 14, W - 28, H - 28);

                // Raised vintage red/yellow carnival marquee headboard
                ctx.fillStyle = '#b91c1c'; ctx.fillRect(22, 24, W - 44, 72);
                ctx.strokeStyle = '#fde047'; ctx.lineWidth = 4; ctx.strokeRect(22, 24, W - 44, 72);
                for (let lx = 36; lx <= W - 36; lx += 34) {
                    ctx.fillStyle = '#fef08a';
                    ctx.beginPath(); ctx.arc(lx, 34, 4, 0, Math.PI * 2); ctx.arc(lx, 86, 4, 0, Math.PI * 2); ctx.fill();
                }
                ctx.fillStyle = '#fff5cf'; ctx.font = 'bold 20px Georgia, serif'; ctx.textAlign = 'center';
                ctx.fillText(this.combo >= 2 ? `COMBO ×${this.combo}!` : 'MOLE PATROL', 240, 67);

                for (let i = 0; i < HOLES.length; i++) {
                    const pos = HOLES[i];
                    const h = this.holes[i];

                    // Thick molded black rubber pop-up collar & recessed hole shaft
                    ctx.fillStyle = 'rgba(0,0,0,0.44)';
                    ctx.beginPath(); ctx.ellipse(pos.x + 2, pos.y + 24, 51, 27, 0, 0, Math.PI * 2); ctx.fill();
                    ctx.fillStyle = '#27272a';
                    ctx.beginPath(); ctx.ellipse(pos.x, pos.y + 18, 49, 26, 0, 0, Math.PI * 2); ctx.fill();
                    ctx.strokeStyle = i === this.cursor ? '#fde047' : '#52525b';
                    ctx.lineWidth = i === this.cursor ? 4 : 3; ctx.stroke();
                    ctx.fillStyle = '#09090b';
                    ctx.beginPath(); ctx.ellipse(pos.x, pos.y + 18, 39, 19, 0, 0, Math.PI * 2); ctx.fill();

                    if (h.kind !== 'none' && !h.hit) {
                        const isGold = h.kind === 'gold';
                        const isDecoy = h.kind === 'decoy';
                        // Cute rounded cartoonish mole popping out of collar
                        const mg = ctx.createLinearGradient(pos.x - 28, pos.y - 34, pos.x + 28, pos.y + 24);
                        mg.addColorStop(0, isGold ? '#fff3a1' : isDecoy ? '#fca5a5' : '#c48349');
                        mg.addColorStop(1, isGold ? '#c98a0c' : isDecoy ? '#991b1b' : '#5c3416');
                        ctx.fillStyle = mg;
                        ctx.beginPath(); ctx.roundRect(pos.x - 29, pos.y - 32, 58, 56, [30, 30, 10, 10]); ctx.fill();
                        ctx.strokeStyle = isGold ? '#fef08a' : '#2a1608'; ctx.lineWidth = 2.5; ctx.stroke();

                        // Helmet / Crown / Red Decoy Cap
                        if (isGold) {
                            ctx.fillStyle = '#facc15'; ctx.strokeStyle = '#92400e'; ctx.lineWidth = 2;
                            ctx.beginPath(); ctx.moveTo(pos.x - 16, pos.y - 26); ctx.lineTo(pos.x - 12, pos.y - 44);
                            ctx.lineTo(pos.x, pos.y - 32); ctx.lineTo(pos.x + 12, pos.y - 44); ctx.lineTo(pos.x + 16, pos.y - 26); ctx.closePath();
                            ctx.fill(); ctx.stroke();
                        } else if (!isDecoy) {
                            // Classic yellow carnival hard-hat!
                            ctx.fillStyle = '#facc15';
                            ctx.beginPath(); ctx.arc(pos.x, pos.y - 24, 24, Math.PI, 0, false); ctx.closePath(); ctx.fill();
                            ctx.fillRect(pos.x - 28, pos.y - 26, 56, 6);
                        }

                        // Expressive face (X eyes on decoy, bright eyes + snout + teeth on moles)
                        if (isDecoy) {
                            ctx.strokeStyle = '#fff'; ctx.lineWidth = 3;
                            ctx.beginPath();
                            ctx.moveTo(pos.x - 14, pos.y - 14); ctx.lineTo(pos.x - 6, pos.y - 6);
                            ctx.moveTo(pos.x - 6, pos.y - 14); ctx.lineTo(pos.x - 14, pos.y - 6);
                            ctx.moveTo(pos.x + 6, pos.y - 14); ctx.lineTo(pos.x + 14, pos.y - 6);
                            ctx.moveTo(pos.x + 14, pos.y - 14); ctx.lineTo(pos.x + 6, pos.y - 6);
                            ctx.stroke();
                            ctx.fillStyle = '#fff'; ctx.font = 'bold 11px ui-monospace, monospace'; ctx.fillText('SKIP!', pos.x, pos.y + 10);
                        } else {
                            ctx.fillStyle = '#1b110b';
                            ctx.beginPath(); ctx.arc(pos.x - 11, pos.y - 10, 4, 0, Math.PI * 2); ctx.arc(pos.x + 11, pos.y - 10, 4, 0, Math.PI * 2); ctx.fill();
                            ctx.fillStyle = '#f9a8d4';
                            ctx.beginPath(); ctx.ellipse(pos.x, pos.y + 1, 9, 6, 0, 0, Math.PI * 2); ctx.fill();
                            ctx.fillStyle = '#fff';
                            ctx.fillRect(pos.x - 5, pos.y + 8, 4, 5); ctx.fillRect(pos.x + 1, pos.y + 8, 4, 5);
                        }
                    }

                    // Small brass number plate below each hole
                    ctx.fillStyle = '#27272a'; ctx.fillRect(pos.x - 12, pos.y + 49, 24, 17);
                    ctx.fillStyle = '#fde047'; ctx.font = 'bold 11px ui-monospace, monospace';
                    ctx.fillText(String(i + 1), pos.x, pos.y + 61);
                }

                // Cushioned red rubber carnival mallet impact!
                if (this.malletFlash) {
                    const p = HOLES[this.malletFlash.index];
                    ctx.save(); ctx.translate(p.x, p.y - 6); ctx.rotate(-0.35);
                    ctx.fillStyle = '#d97706'; ctx.fillRect(-5, 0, 10, 56);
                    ctx.fillStyle = '#dc2626'; ctx.strokeStyle = '#fef08a'; ctx.lineWidth = 2.5;
                    ctx.beginPath(); ctx.roundRect(-28, -22, 56, 30, 8); ctx.fill(); ctx.stroke();
                    ctx.restore();
                }
                drawCornerRivets(ctx, W, H, 18);
            },
        };
        return g;
    },
};
