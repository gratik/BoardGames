// Stack Tower (#232): Sliding-block precision tower builder where overhang gets sliced off.
export const GAME = {
    id: 'stack-tower',
    name: 'Stack Tower',
    like: { name: 'Stacker', year: 1991 },
    tagline: 'Drop sliding neon tiers squarely over the previous block — overhangs get sliced off!',
    games: { a: 'Standard', b: 'Fast Climb' },
    how: [
        'Watch each coloured slab glide left and right above your tower.',
        'Click or press Space to drop it squarely on top of the stack.',
        'Exact alignments earn bonus points; zero overlap ends the climb!',
    ],
    controls: 'Click canvas or press Space to drop each sliding block.',
    about: 'A crisp arcade homage to 1990s precision block-stacking cabinets.',
    create({ mode = 'a' } = {}) {
        const baseSpd = mode === 'b' ? 235 : 165;
        return {
            blocks: [{ x: 160, w: 160, col: '#fbbf24' }],
            cur: { x: 40, w: 160, dir: 1, spd: baseSpd },
            score: 0, over: false, sounds: [],
            message: 'Click or press Space to drop the sliding slab!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `Floor ${this.blocks.length}`; },
            act() {
                if (this.over) return false;
                const prev = this.blocks[this.blocks.length - 1];
                const left = Math.max(prev.x, this.cur.x);
                const right = Math.min(prev.x + prev.w, this.cur.x + this.cur.w);
                const ov = right - left;
                if (ov <= 4) {
                    this.over = true;
                    this.message = `Missed! Tower reached floor ${this.blocks.length}!`;
                    this.sounds.push('miss');
                    return false;
                }
                const col = ['#38bdf8', '#22c55e', '#f59e0b', '#c084fc', '#f472b6'][this.blocks.length % 5];
                this.blocks.push({ x: left, w: ov, col });
                this.score += Math.abs(ov - prev.w) < 6 ? 150 : 100;
                this.cur = { x: 30, w: ov, dir: 1, spd: baseSpd + this.blocks.length * 10 };
                this.sounds.push('hit');
                return true;
            },
            tick(dt) {
                if (this.over) return;
                this.cur.x += this.cur.dir * this.cur.spd * dt;
                if (this.cur.x <= 20) { this.cur.x = 20; this.cur.dir = 1; }
                if (this.cur.x + this.cur.w >= 460) { this.cur.x = 460 - this.cur.w; this.cur.dir = -1; }
            },
            draw(ctx, w, h) {
                ctx.fillStyle = '#0f0d12'; ctx.fillRect(0, 0, w, h);
                const bh = 22;
                const offset = Math.max(0, (this.blocks.length - 9) * bh);
                this.blocks.forEach((b, i) => {
                    const y = h - 34 - i * bh + offset;
                    ctx.fillStyle = b.col;
                    ctx.fillRect(b.x, y, b.w, bh - 2);
                });
                if (!this.over) {
                    const y = h - 34 - this.blocks.length * bh + offset;
                    ctx.fillStyle = '#fde047';
                    ctx.fillRect(this.cur.x, y, this.cur.w, bh - 2);
                }
            },
        };
    },
};
