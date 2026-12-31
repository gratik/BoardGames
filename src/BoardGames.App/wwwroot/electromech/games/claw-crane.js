// Claw Crane (#177): Two-axis timing gantry with swaying mechanical claw and plush/brass prizes.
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
                const bg = ctx.createLinearGradient(0, 0, 0, H);
                bg.addColorStop(0, '#2a2235');
                bg.addColorStop(0.75, '#191421');
                bg.addColorStop(1, '#3a2216');
                ctx.fillStyle = bg;
                ctx.fillRect(0, 0, W, H);

                // Overhead brass gantry rail
                ctx.fillStyle = '#c89b44';
                ctx.fillRect(24, 62, W - 48, 14);
                ctx.fillStyle = '#f3d280';
                ctx.fillRect(this.x - 18, 56, 36, 26);

                // Left drop chute box
                ctx.fillStyle = '#0f0b08';
                ctx.fillRect(28, 438, 96, 140);
                ctx.strokeStyle = '#d4a64a';
                ctx.lineWidth = 4;
                ctx.strokeRect(28, 438, 96, 140);
                ctx.fillStyle = '#ffe9a8';
                ctx.font = 'bold 12px ui-monospace, monospace';
                ctx.textAlign = 'center';
                ctx.fillText('CHUTE', 76, 464);

                // Prize pit bed
                ctx.fillStyle = '#5c311b';
                ctx.fillRect(128, 536, W - 150, 44);

                // Claw cable & prongs
                ctx.strokeStyle = '#cbd5e1';
                ctx.lineWidth = 3;
                ctx.beginPath();
                ctx.moveTo(this.x, 78);
                ctx.lineTo(this.x + this.sway * 0.4, this.y);
                ctx.stroke();

                const cx = this.x + this.sway * 0.4;
                const spread = this.phase === 'drop' ? 24 : this.grabbed ? 14 : 20;
                ctx.strokeStyle = '#f3d280';
                ctx.lineWidth = 5;
                ctx.lineCap = 'round';
                ctx.beginPath();
                ctx.moveTo(cx, this.y);
                ctx.lineTo(cx - spread, this.y + 22);
                ctx.lineTo(cx - spread * 0.55, this.y + 38);
                ctx.moveTo(cx, this.y);
                ctx.lineTo(cx + spread, this.y + 22);
                ctx.lineTo(cx + spread * 0.55, this.y + 38);
                ctx.stroke();

                // Prizes
                for (const p of this.prizes) {
                    ctx.fillStyle = p.color;
                    ctx.beginPath();
                    ctx.arc(p.x, p.y, p.r, 0, Math.PI * 2);
                    ctx.fill();
                    ctx.strokeStyle = '#fff5d8';
                    ctx.lineWidth = 2;
                    ctx.stroke();
                    ctx.fillStyle = '#1b110b';
                    ctx.font = 'bold 10px ui-monospace, monospace';
                    ctx.fillText(p.label, p.x, p.y + 3);
                }

                if (this.flash > 0) {
                    ctx.fillStyle = '#ffe9a8';
                    ctx.font = 'bold 22px Georgia, serif';
                    ctx.fillText(this.flashText, 240, 150);
                }
            },
        };
        return g;
    },
};
