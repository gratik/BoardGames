// Claw Crane (#177): Two-axis timing gantry with swaying mechanical claw and plush/brass prizes.
import { drawCabinetWell, drawSphere3D, drawCornerRivets } from '../stage3d.js';
const W = 480;
const H = 600;

function spawnPrizes(rush, rng) {
    const types = [
        { label: 'BEAR', color: '#c48146', pts: 120, r: 22 },
        { label: 'STAR', color: '#f3cb60', pts: 250, r: 20 },
        { label: 'BOT', color: '#58a6c9', pts: 180, r: 22 },
        { label: 'RUBY', color: '#d84b36', pts: 300, r: 19 },
    ];
    const items = [];
    for (let i = 0; i < 8; i++) {
        const t = rush && i % 2 === 0 ? types[1] : types[Math.floor(rng() * types.length)];
        items.push({
            id: i,
            x: 155 + (i % 4) * 76 + (rng() - 0.5) * 20,
            y: 486 + Math.floor(i / 4) * 44,
            ...t,
        });
    }
    return items;
}

export const GAME = {
    id: 'claw-crane',
    name: 'Claw Crane',
    like: { name: 'Erie Digger Crane', year: 1931 },
    tagline: 'Line up the overhead brass gantry, drop the swinging claw, and carry prizes to the drop chute.',
    games: { a: '5 Tokens', b: 'Golden Rush' },
    labels: { left: '◀ Left', fire: 'Drop Claw', right: 'Right ▶' },
    how: [
        'Steer the crane carriage left and right over the prize pit.',
        'Press Drop Claw (Space) to lower the swaying mechanical tongs.',
        'Line up squarely on a prize to hold grip and deposit it in the left chute!',
    ],
    scores: 'Ruby 300 · Gold Star 250 · Robot 180 · Bear 120.',
    controls: '← / → move gantry · Space / Drop Claw lowers tongs · P pauses.',
    about: 'An original take on classic boardwalk mechanical claw cabinets.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const rush = mode === 'b';
        const g = {
            score: 0,
            over: false,
            tokens: rush ? 7 : 5,
            x: 240,
            y: 120,
            phase: 'aim', // aim | drop | grip | lift | return
            sway: 0,
            grabbed: null,
            moveLeft: false,
            moveRight: false,
            flash: 0,
            flashText: '',
            prizes: spawnPrizes(rush, rng),
            sounds: [],
            get counterLabel() { return 'Tokens'; },
            get counter() { return this.tokens; },
            hold(btn, down) {
                if (btn === 'left') this.moveLeft = down;
                if (btn === 'right') this.moveRight = down;
                if (btn === 'fire' && down) this.drop();
            },
            press(btn) {
                if (btn === 'fire') this.drop();
            },
            pointer(nx, _ny, _down, event) {
                if (this.phase === 'aim') this.x = Math.max(82, Math.min(W - 60, nx * W));
                if (event === 'down') this.drop();
            },
            drop() {
                if (this.over || this.phase !== 'aim' || this.tokens <= 0) return;
                this.tokens--;
                this.phase = 'drop';
                this.sounds.push('solenoid');
            },
            tick(dt) {
                if (this.over) return;
                if (this.flash > 0) this.flash = Math.max(0, this.flash - dt);
                this.sway = Math.sin(performance.now() * 0.005) * (this.phase === 'aim' ? 5 : 2);

                if (this.phase === 'aim') {
                    if (this.moveLeft) this.x = Math.max(82, this.x - 190 * dt);
                    if (this.moveRight) this.x = Math.min(W - 60, this.x + 190 * dt);
                } else if (this.phase === 'drop') {
                    this.y += 230 * dt;
                    if (this.y >= 496) {
                        this.y = 496;
                        this.phase = 'lift';
                        let best = null;
                        let bestDist = 34;
                        for (const p of this.prizes) {
                            const d = Math.hypot(p.x - this.x, p.y - (this.y + 18));
                            if (d < bestDist) { bestDist = d; best = p; }
                        }
                        if (best && bestDist <= 28) {
                            this.grabbed = best;
                            this.sounds.push('chime');
                        } else {
                            this.sounds.push('clink');
                        }
                    }
                } else if (this.phase === 'lift') {
                    this.y -= 200 * dt;
                    if (this.grabbed) {
                        this.grabbed.x = this.x;
                        this.grabbed.y = this.y + 24;
                    }
                    if (this.y <= 124) {
                        this.y = 124;
                        this.phase = this.grabbed ? 'return' : 'aim';
                        if (!this.grabbed && this.tokens <= 0) {
                            this.over = true;
                            this.sounds.push('over');
                        }
                    }
                } else if (this.phase === 'return') {
                    this.x -= 210 * dt;
                    if (this.grabbed) {
                        this.grabbed.x = this.x;
                        this.grabbed.y = this.y + 24;
                    }
                    if (this.x <= 82) {
                        this.x = 82;
                        if (this.grabbed) {
                            this.score += this.grabbed.pts;
                            this.flash = 1.1;
                            this.flashText = `WON ${this.grabbed.label}! +${this.grabbed.pts}`;
                            this.prizes = this.prizes.filter((p) => p.id !== this.grabbed.id);
                            this.grabbed = null;
                            this.sounds.push('jackpot');
                            if (this.prizes.length === 0) this.prizes = spawnPrizes(rush, rng);
                        }
                        this.phase = 'aim';
                        if (this.tokens <= 0) {
                            this.over = true;
                            this.sounds.push('over');
                        }
                    }
                }
            },
            draw(ctx) {
                // Brightly lit vintage glass-case carnival claw machine (red, aluminum & mirror-tile back)
                const wall = ctx.createLinearGradient(0, 0, 0, H);
                wall.addColorStop(0, '#eef4fb'); wall.addColorStop(0.7, '#b8cde0'); wall.addColorStop(1, '#4a647c');
                ctx.fillStyle = wall; ctx.fillRect(0, 0, W, H);

                // Subtle vertical mirror panels & bright cabinet interior ceiling bulbs
                for (let mx = 36; mx < W - 36; mx += 68) {
                    ctx.fillStyle = ((mx / 68) | 0) % 2 === 0 ? 'rgba(255,255,255,0.18)' : 'rgba(100,130,165,0.08)';
                    ctx.fillRect(mx, 56, 68, 430);
                }

                // Brushed aluminum vertical cabinet corner rails
                ctx.fillStyle = '#c82b23'; ctx.fillRect(0, 0, 20, H); ctx.fillRect(W - 20, 0, 20, H);
                ctx.fillStyle = '#d1d8e0'; ctx.fillRect(18, 0, 8, H); ctx.fillRect(W - 26, 0, 8, H);

                // Illuminated red carnival marquee header
                ctx.fillStyle = '#b42318'; ctx.fillRect(0, 0, W, 48);
                ctx.strokeStyle = '#ffe184'; ctx.lineWidth = 3; ctx.strokeRect(2, 2, W - 4, 44);
                ctx.fillStyle = '#fff5cf'; ctx.font = 'bold 16px Georgia, serif'; ctx.textAlign = 'center';
                ctx.fillText('★  PRIZE CRANE · EVERY PLAY WINS?  ★', W / 2, 29);

                // Industrial overhead I-beam X/Y gantry trolley with coiled power cable
                const rail = ctx.createLinearGradient(0, 56, 0, 74);
                rail.addColorStop(0, '#f1f5f9'); rail.addColorStop(0.5, '#94a3b8'); rail.addColorStop(1, '#334155');
                ctx.fillStyle = rail; ctx.fillRect(24, 58, W - 48, 14);
                // Coiled cable from left corner to trolley
                ctx.strokeStyle = '#1e293b'; ctx.lineWidth = 2;
                ctx.beginPath(); ctx.moveTo(32, 65);
                for (let cx0 = 36; cx0 < this.x - 18; cx0 += 12) ctx.quadraticCurveTo(cx0 + 6, 78, cx0 + 12, 65);
                ctx.stroke();

                // Winch carriage block
                ctx.fillStyle = '#dc2626'; ctx.fillRect(this.x - 22, 50, 44, 28);
                ctx.strokeStyle = '#f8fafc'; ctx.lineWidth = 2; ctx.strokeRect(this.x - 22, 50, 44, 28);
                ctx.fillStyle = '#facc15'; ctx.fillRect(this.x - 8, 56, 16, 12);

                // Clear glass-walled left drop chute box with red hinged flap door
                ctx.fillStyle = 'rgba(20, 28, 38, 0.85)'; ctx.fillRect(28, 434, 98, 148);
                ctx.strokeStyle = '#e2e8f0'; ctx.lineWidth = 4; ctx.strokeRect(28, 434, 98, 148);
                ctx.fillStyle = '#dc2626'; ctx.fillRect(36, 488, 82, 82);
                ctx.strokeStyle = '#fde68a'; ctx.lineWidth = 2; ctx.strokeRect(36, 488, 82, 82);
                ctx.fillStyle = '#fff5cf'; ctx.font = 'bold 12px ui-monospace, monospace';
                ctx.fillText('PRIZE', 77, 522); ctx.fillText('CHUTE', 77, 540);

                // Red & cream quilted prize pit floor deck
                const pit = ctx.createLinearGradient(0, 466, 0, 586);
                pit.addColorStop(0, '#c2925a'); pit.addColorStop(0.5, '#996b38'); pit.addColorStop(1, '#5e3b1b');
                ctx.fillStyle = pit; ctx.fillRect(128, 472, W - 154, 112);
                ctx.strokeStyle = '#fde68a'; ctx.lineWidth = 2; ctx.strokeRect(128, 472, W - 154, 112);

                // Braided steel drop cable
                const cx = this.x + this.sway * 0.4;
                ctx.strokeStyle = '#334155'; ctx.lineWidth = 3;
                ctx.beginPath(); ctx.moveTo(this.x, 78); ctx.lineTo(cx, this.y); ctx.stroke();

                // Articulated 3-prong chrome claw actuator
                const spread = this.phase === 'drop' ? 25 : this.grabbed ? 14 : 20;
                ctx.strokeStyle = '#475569'; ctx.lineWidth = 6; ctx.lineCap = 'round';
                ctx.beginPath();
                ctx.moveTo(cx, this.y + 4); ctx.lineTo(cx - spread, this.y + 24); ctx.lineTo(cx - spread * 0.52, this.y + 40);
                ctx.moveTo(cx, this.y + 4); ctx.lineTo(cx + spread, this.y + 24); ctx.lineTo(cx + spread * 0.52, this.y + 40);
                ctx.stroke();
                ctx.strokeStyle = '#f1f5f9'; ctx.lineWidth = 2.5;
                ctx.beginPath();
                ctx.moveTo(cx, this.y + 4); ctx.lineTo(cx - spread, this.y + 24); ctx.lineTo(cx - spread * 0.52, this.y + 40);
                ctx.moveTo(cx, this.y + 4); ctx.lineTo(cx + spread, this.y + 24); ctx.lineTo(cx + spread * 0.52, this.y + 40);
                ctx.stroke();
                drawSphere3D(ctx, cx, this.y, 9, '#ffffff', '#94a3b8', '#1e293b', 0.4);

                // Recognizable drawn miniature arcade prizes (teddy bear, gold star, tin robot, ruby gem)
                for (const p of this.prizes) {
                    ctx.fillStyle = 'rgba(0,0,0,0.28)';
                    ctx.beginPath(); ctx.ellipse(p.x, p.y + p.r - 2, p.r * 0.9, p.r * 0.35, 0, 0, Math.PI * 2); ctx.fill();
                    if (p.label === 'BEAR') {
                        ctx.fillStyle = '#9c5a2b';
                        ctx.beginPath(); ctx.arc(p.x - 13, p.y - 12, 8, 0, Math.PI * 2); ctx.arc(p.x + 13, p.y - 12, 8, 0, Math.PI * 2); ctx.fill();
                        drawSphere3D(ctx, p.x, p.y, 19, '#e0a976', '#b36b38', '#5e3112', 0);
                        ctx.fillStyle = '#f3d7b6'; ctx.beginPath(); ctx.ellipse(p.x, p.y + 5, 9, 7, 0, 0, Math.PI * 2); ctx.fill();
                        ctx.fillStyle = '#1e130c'; ctx.beginPath(); ctx.arc(p.x - 6, p.y - 4, 2.3, 0, Math.PI * 2); ctx.arc(p.x + 6, p.y - 4, 2.3, 0, Math.PI * 2); ctx.arc(p.x, p.y + 2, 2.6, 0, Math.PI * 2); ctx.fill();
                    } else if (p.label === 'STAR') {
                        ctx.fillStyle = '#f5c242'; ctx.strokeStyle = '#92400e'; ctx.lineWidth = 2;
                        ctx.beginPath();
                        for (let i = 0; i < 10; i++) {
                            const r0 = i % 2 === 0 ? 21 : 9;
                            const a0 = -Math.PI / 2 + (i * Math.PI) / 5;
                            if (i === 0) ctx.moveTo(p.x + Math.cos(a0) * r0, p.y + Math.sin(a0) * r0);
                            else ctx.lineTo(p.x + Math.cos(a0) * r0, p.y + Math.sin(a0) * r0);
                        }
                        ctx.closePath(); ctx.fill(); ctx.stroke();
                    } else if (p.label === 'BOT') {
                        ctx.fillStyle = '#3b82f6'; ctx.strokeStyle = '#1e3a8a'; ctx.lineWidth = 2;
                        ctx.beginPath(); ctx.roundRect(p.x - 16, p.y - 16, 32, 30, 5); ctx.fill(); ctx.stroke();
                        ctx.strokeStyle = '#334155'; ctx.beginPath(); ctx.moveTo(p.x, p.y - 16); ctx.lineTo(p.x, p.y - 25); ctx.stroke();
                        drawSphere3D(ctx, p.x, p.y - 26, 3.5, '#fecaca', '#ef4444', '#7f1d1d', 0);
                        ctx.fillStyle = '#e0f2fe'; ctx.fillRect(p.x - 10, p.y - 8, 20, 9);
                        ctx.fillStyle = '#0f172a'; ctx.fillRect(p.x - 7, p.y - 5, 4, 4); ctx.fillRect(p.x + 3, p.y - 5, 4, 4);
                    } else {
                        ctx.fillStyle = '#dc2626'; ctx.strokeStyle = '#7f1d1d'; ctx.lineWidth = 2;
                        ctx.beginPath();
                        ctx.moveTo(p.x, p.y - 19); ctx.lineTo(p.x + 16, p.y - 5); ctx.lineTo(p.x + 10, p.y + 15);
                        ctx.lineTo(p.x - 10, p.y + 15); ctx.lineTo(p.x - 16, p.y - 5); ctx.closePath(); ctx.fill(); ctx.stroke();
                        ctx.fillStyle = 'rgba(255,220,220,0.6)';
                        ctx.beginPath(); ctx.moveTo(p.x, p.y - 14); ctx.lineTo(p.x + 8, p.y - 4); ctx.lineTo(p.x - 4, p.y + 2); ctx.closePath(); ctx.fill();
                    }
                }

                if (this.flash > 0) {
                    ctx.fillStyle = '#7f1d1d';
                    ctx.font = 'bold 22px Georgia, serif';
                    ctx.fillText(this.flashText, 240, 150);
                }
                drawCornerRivets(ctx, W, H, 14);
            },
        };
        return g;
    },
};
