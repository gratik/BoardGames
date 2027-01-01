// Whirl Stop (#231): Classic rotating LED light-chaser cabinet (Cyclone-style).
const BULBS = 20;

export const GAME = {
    id: 'whirl-stop',
    name: 'Cyclone Stop',
    like: { name: 'Cyclone', year: 1988 },
    tagline: 'Stop the spinning amber LED dead-center inside the glowing green jackpot bulb!',
    games: { a: '5 Rounds', b: 'Turbo Ring' },
    how: [
        'Watch the bright amber LED race around the 20-bulb arcade ring.',
        'Click or press Space to lock it onto the green jackpot bulb at 12 o’clock!',
        'Exact hit = +300 · Adjacent bulb = +100 · Further away = +10.',
    ],
    controls: 'Click canvas or press Space to stop the spinning LED.',
    about: 'A glowing arcade homage to 1988 boardwalk ring-chaser cabinets.',
    create({ mode = 'a' } = {}) {
        const speed = mode === 'b' ? 14.5 : 9.5;
        return {
            pos: 0, round: 1, maxRounds: 5, score: 0, over: false, sounds: [],
            message: 'Stop the light on the top green bulb!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `Round ${Math.min(this.round, this.maxRounds)}/${this.maxRounds}`; },
            act() {
                if (this.over) return false;
                const idx = Math.floor(this.pos) % BULBS;
                const dist = Math.min(idx, BULBS - idx);
                if (dist === 0) { this.score += 300; this.message = 'JACKPOT! Dead center! +300'; this.sounds.push('hit'); }
                else if (dist === 1) { this.score += 100; this.message = 'So close! +100'; this.sounds.push('tick'); }
                else { this.score += 10; this.message = `Missed by ${dist} bulbs.`; this.sounds.push('miss'); }
                this.round++;
                if (this.round > this.maxRounds) { this.over = true; this.message = `Finished — Final score: ${this.score}!`; }
                return true;
            },
            tick(dt) {
                if (!this.over) this.pos = (this.pos + speed * dt) % BULBS;
            },
            draw(ctx, w, h) {
                ctx.fillStyle = '#0f0d12'; ctx.fillRect(0, 0, w, h);
                const cx = w / 2, cy = h / 2, r = 132;
                const active = Math.floor(this.pos) % BULBS;
                for (let i = 0; i < BULBS; i++) {
                    const a = -Math.PI / 2 + (i / BULBS) * Math.PI * 2;
                    const x = cx + Math.cos(a) * r, y = cy + Math.sin(a) * r;
                    const isTop = i === 0, isOn = i === active;
                    ctx.fillStyle = isOn ? '#fbbf24' : isTop ? '#22c55e' : '#2d2636';
                    ctx.beginPath(); ctx.arc(x, y, isOn ? 15 : 12, 0, Math.PI * 2); ctx.fill();
                    if (isOn || isTop) {
                        ctx.strokeStyle = isOn ? '#fef08a' : '#86efac'; ctx.lineWidth = 3; ctx.stroke();
                    }
                }
                ctx.fillStyle = '#fde68a'; ctx.font = 'bold 26px ui-monospace, monospace'; ctx.textAlign = 'center';
                ctx.fillText(String(this.score), cx, cy + 8);
            },
        };
    },
};
