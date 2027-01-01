// Balloon Wall (#246): Boardwalk dart-popping balloon gallery.
const COLORS = ['#ef4444', '#f59e0b', '#22c55e', '#38bdf8', '#ec4899'];

export const GAME = {
    id: 'balloon-dart',
    name: 'Balloon Wall',
    like: { name: 'Balloon Dart Midway', year: 1925 },
    tagline: 'Throw sharp midway darts at shimmering balloons across the wooden pegboard wall!',
    games: { a: '10 Darts', b: 'Windy Wall' },
    how: [
        'Aim your dart over any inflated balloon and click to throw.',
        'Popping gold bonus balloons awards +150 tickets; regular balloons pay +60.',
        'Clear as many balloons as possible before your 10 darts run out!',
    ],
    controls: 'Click directly on balloons to throw carnival darts.',
    about: 'A staple striped-awning booth from boardwalk amusement piers worldwide.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const balloons = [];
        for (let r = 0; r < 3; r++) {
            for (let c = 0; c < 6; c++) {
                balloons.push({
                    x: 84 + c * 62, y: 92 + r * 80, r: 22,
                    col: COLORS[(r * 6 + c) % COLORS.length],
                    gold: (r === 1 && c === 2) || (r === 0 && c === 4),
                    popped: false,
                });
            }
        }
        return {
            balloons, darts: 10, sway: mode === 'b' ? 22 : 0, t: 0, score: 0, over: false,
            message: 'Click balloons to throw your 10 midway darts!',
            get scoreLabel() { return 'Tickets'; },
            get roundLabel() { return `Darts ${this.darts}`; },
            throwAt(x, y) {
                if (this.over) return false;
                this.darts--;
                let hit = false;
                for (const b of this.balloons) {
                    const bx = b.x + Math.sin(this.t * 2 + b.y) * this.sway;
                    if (!b.popped && Math.hypot(x - bx, y - b.y) <= b.r + 4) {
                        b.popped = true; hit = true;
                        const pts = b.gold ? 150 : 60;
                        this.score += pts;
                        this.message = b.gold ? `GOLD POP! +${pts} tickets!` : `POP! +${pts} tickets!`;
                        break;
                    }
                }
                if (!hit) this.message = 'Missed the balloon!';
                if (this.darts <= 0 || this.balloons.every((b) => b.popped)) {
                    this.over = true; this.message = `Booth finished! Won ${this.score} tickets!`;
                }
                return hit;
            },
            click(x, y) { this.throwAt(x, y); },
            tick(dt) { if (!this.over) this.t += dt; },
            draw(ctx, w, h) {
                ctx.fillStyle = '#3b1d14'; ctx.fillRect(0, 0, w, h);
                // vertical slats
                ctx.fillStyle = '#4c261b';
                for (let x = 0; x < w; x += 32) ctx.fillRect(x, 0, 14, h);
                // balloons
                this.balloons.forEach((b) => {
                    if (b.popped) return;
                    const bx = b.x + Math.sin(this.t * 2 + b.y) * this.sway;
                    ctx.strokeStyle = '#e7e5e4'; ctx.lineWidth = 1.5;
                    ctx.beginPath(); ctx.moveTo(bx, b.y + b.r); ctx.lineTo(bx, b.y + b.r + 18); ctx.stroke();
                    ctx.fillStyle = b.gold ? '#fde047' : b.col;
                    ctx.beginPath(); ctx.ellipse(bx, b.y, b.r * 0.9, b.r, 0, 0, Math.PI * 2); ctx.fill();
                    ctx.fillStyle = 'rgba(255,255,255,0.4)';
                    ctx.beginPath(); ctx.ellipse(bx - 6, b.y - 7, 5, 8, -0.4, 0, Math.PI * 2); ctx.fill();
                });
                void rng;
            },
        };
    },
};
