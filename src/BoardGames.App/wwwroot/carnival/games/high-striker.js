// High Striker (#247): Classic carnival bell-tower mallet strength meter.
export const GAME = {
    id: 'high-striker',
    name: 'High Striker',
    like: { name: 'Carnival High Striker', year: 1890 },
    tagline: 'Slam the wooden mallet when the surge bar peaks to launch the puck into the brass bell!',
    games: { a: '3 Swings', b: 'Turbo Surge' },
    how: [
        'Watch the crimson strength meter pulse rapidly between 0% and 100%.',
        'Click the tower or press Space right near the top to slam the seesaw!',
        'Hit 92%+ to ring the top brass bell (+400 tickets)!',
    ],
    controls: 'Click canvas or press Space to swing the carnival mallet.',
    about: 'An iconic nineteenth-century midway strength-test tower with brass bell.',
    create({ mode = 'a' } = {}) {
        const speed = mode === 'b' ? 2.6 : 1.7;
        return {
            phase: 0, speed, swings: 3, puck: 0, bellRing: 0, score: 0, over: false,
            message: 'Swing when the crimson meter hits the top gold zone!',
            get meter() { return (Math.sin(this.phase) + 1) / 2; },
            get scoreLabel() { return 'Tickets'; },
            get roundLabel() { return `Swings ${this.swings}`; },
            act() {
                if (this.over) return 0;
                const p = Math.round(this.meter * 100);
                this.puck = p / 100;
                this.swings--;
                let pts = p * 2;
                if (p >= 92) { pts = 400; this.bellRing = 1; this.message = `DING!! BELL RUNG (${p}%) +400!`; }
                else this.message = `Struck ${p}% up the tower! +${pts}`;
                this.score += pts;
                if (this.swings <= 0) { this.over = true; this.message = `All swings used! Won ${this.score} tickets!`; }
                return p;
            },
            tick(dt) {
                if (!this.over) this.phase += this.speed * Math.PI * dt;
                if (this.bellRing > 0) this.bellRing = Math.max(0, this.bellRing - dt * 1.4);
            },
            draw(ctx, w, h) {
                ctx.fillStyle = '#1b090e'; ctx.fillRect(0, 0, w, h);
                // tower column
                ctx.fillStyle = '#fef3c7'; ctx.fillRect(204, 48, 72, 272);
                ctx.strokeStyle = '#92400e'; ctx.lineWidth = 5; ctx.strokeRect(204, 48, 72, 272);
                // top brass bell
                ctx.fillStyle = this.bellRing > 0 ? '#fef08a' : '#f59e0b';
                ctx.beginPath(); ctx.arc(240, 46, 26 + this.bellRing * 4, Math.PI, 0); ctx.fill();
                // track ticks
                for (let i = 0; i <= 10; i++) {
                    const y = 310 - i * 24;
                    ctx.fillStyle = i >= 9 ? '#dc2626' : '#78350f';
                    ctx.fillRect(216, y, 48, 3);
                }
                // rising puck
                const py = 310 - this.puck * 245;
                ctx.fillStyle = '#1e293b'; ctx.fillRect(222, py - 10, 36, 12);
                // live surge bar on side
                ctx.fillStyle = '#2b0d14'; ctx.fillRect(110, 70, 34, 240);
                const fh = this.meter * 240;
                ctx.fillStyle = this.meter > 0.9 ? '#fde047' : '#ef4444';
                ctx.fillRect(110, 310 - fh, 34, fh);
                ctx.strokeStyle = '#fde68a'; ctx.lineWidth = 2; ctx.strokeRect(110, 70, 34, 240);
            },
        };
    },
};
