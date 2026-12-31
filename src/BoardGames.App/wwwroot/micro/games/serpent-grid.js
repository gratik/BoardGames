// Serpent Grid (#221): Classic growing-serpent phosphor CRT game.
const COLS = 20, ROWS = 16;

export const GAME = {
    id: 'serpent-grid',
    name: 'Serpent Grid',
    like: { name: 'Blockade / Snake', year: 1976 },
    tagline: 'Guide the glowing green serpent to apples without striking the walls or your own tail.',
    games: { a: 'Classic Pace', b: 'Turbo' },
    how: [
        'Use arrow keys or pad buttons to steer up, down, left, or right.',
        'Each golden apple adds +50 points and lengthens your serpent.',
        'Don’t hit the CRT border or bite your own glowing trail!',
    ],
    controls: '← / ↑ / ↓ / → (or WASD / pad buttons) steers.',
    about: 'A glowing green-phosphor homage to 1976 growing-trail arcades.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const stepEvery = mode === 'b' ? 0.11 : 0.16;
        const spawn = (body) => {
            for (let i = 0; i < 40; i++) {
                const p = [Math.floor(rng() * COLS), Math.floor(rng() * ROWS)];
                if (!body.some(([bx, by]) => bx === p[0] && by === p[1])) return p;
            }
            return [2, 2];
        };
        const body = [[10, 8], [9, 8], [8, 8]];
        return {
            body, dir: [1, 0], nextDir: [1, 0], apple: spawn(body),
            acc: 0, score: 0, over: false, sounds: [],
            message: 'Eat apples to grow your serpent!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `Len ${this.body.length}`; },
            hold(d, down) {
                if (!down) return;
                const map = { left: [-1, 0], right: [1, 0], up: [0, -1], down: [0, 1] };
                const nd = map[d];
                if (nd && !(nd[0] === -this.dir[0] && nd[1] === -this.dir[1])) this.nextDir = nd;
            },
            step() {
                if (this.over) return;
                this.dir = this.nextDir;
                const head = [this.body[0][0] + this.dir[0], this.body[0][1] + this.dir[1]];
                if (head[0] < 0 || head[0] >= COLS || head[1] < 0 || head[1] >= ROWS || this.body.some(([x, y]) => x === head[0] && y === head[1])) {
                    this.over = true; this.message = `Crashed! Score ${this.score}`; this.sounds.push('miss'); return;
                }
                this.body.unshift(head);
                if (head[0] === this.apple[0] && head[1] === this.apple[1]) {
                    this.score += 50; this.apple = spawn(this.body); this.sounds.push('score');
                } else {
                    this.body.pop();
                }
            },
            tick(dt) {
                this.acc += dt;
                if (this.acc >= stepEvery) { this.acc -= stepEvery; this.step(); }
            },
            draw(ctx, w, h) {
                ctx.fillStyle = '#0b140d'; ctx.fillRect(0, 0, w, h);
                const cw = w / COLS, ch = h / ROWS;
                ctx.strokeStyle = 'rgba(74,222,128,0.08)';
                for (let x = 0; x <= COLS; x++) { ctx.beginPath(); ctx.moveTo(x * cw, 0); ctx.lineTo(x * cw, h); ctx.stroke(); }
                for (let y = 0; y <= ROWS; y++) { ctx.beginPath(); ctx.moveTo(0, y * ch); ctx.lineTo(w, y * ch); ctx.stroke(); }
                ctx.fillStyle = '#f59e0b';
                ctx.beginPath(); ctx.arc((this.apple[0] + 0.5) * cw, (this.apple[1] + 0.5) * ch, Math.min(cw, ch) * 0.36, 0, Math.PI * 2); ctx.fill();
                this.body.forEach(([x, y], i) => {
                    ctx.fillStyle = i === 0 ? '#bbf7d0' : '#4ade80';
                    ctx.fillRect(x * cw + 2, y * ch + 2, cw - 4, ch - 4);
                });
            },
        };
    },
};
