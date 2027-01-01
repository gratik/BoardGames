// Sonar Ping (#261): Rotating phosphor-green submarine sonar sweep contact tracker.
export const GAME = {
    id: 'sonar-ping',
    name: 'Sonar Ping',
    like: { name: 'CRT Radar / Sonar Scope', year: 1940 },
    tagline: 'Watch the rotating green phosphor sweep light up hidden contacts and ping every blip!',
    games: { a: '5 Contacts', b: 'Deep Fleet' },
    how: [
        'A rotating emerald sonar beam reveals blips hidden in dark ocean waters.',
        'Click directly on each glowing contact before your sweep watch expires!',
        'Mode B hides extra deep contacts at faster sweep speed.',
    ],
    controls: 'Click revealed green sonar blips on the circular scope.',
    about: 'An atmospheric tribute to 1940s circular cathode-ray sonar scopes.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const count = mode === 'b' ? 8 : 5;
        const contacts = Array.from({ length: count }, () => {
            const a = rng() * Math.PI * 2;
            const d = 32 + rng() * 96;
            return { x: 240 + Math.cos(a) * d, y: 180 + Math.sin(a) * d, found: false, glow: 0.35 };
        });
        return {
            angle: 0, contacts, speed: mode === 'b' ? 2.1 : 1.35, score: 0, over: false,
            message: `Find all ${count} hidden sonar contacts!`,
            get foundCount() { return this.contacts.filter((c) => c.found).length; },
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${this.foundCount}/${this.contacts.length}`; },
            click(x, y) {
                if (this.over) return false;
                for (const c of this.contacts) {
                    if (!c.found && Math.hypot(x - c.x, y - c.y) < 22) {
                        c.found = true; this.score += 150;
                        this.message = 'CONTACT CONFIRMED! +150';
                        if (this.foundCount === this.contacts.length) {
                            this.over = true; this.message = `All ${this.contacts.length} contacts logged! Score ${this.score}`;
                        }
                        return true;
                    }
                }
                this.message = 'Open water — wait for the green blip!';
                return false;
            },
            tick(dt) {
                if (this.over) return;
                this.angle = (this.angle + this.speed * dt) % (Math.PI * 2);
                this.contacts.forEach((c) => {
                    const ca = (Math.atan2(c.y - 180, c.x - 240) + Math.PI * 2) % (Math.PI * 2);
                    const diff = Math.abs(ca - this.angle);
                    if (diff < 0.22 || diff > Math.PI * 2 - 0.22) c.glow = 1;
                    else c.glow = Math.max(0.18, c.glow - dt * 0.45);
                });
            },
            draw(ctx, w, h) {
                ctx.fillStyle = '#020b08'; ctx.fillRect(0, 0, w, h);
                const cx = 240, cy = 180, r = 142;
                ctx.strokeStyle = 'rgba(52,211,153,0.28)'; ctx.lineWidth = 1.5;
                [48, 96, 142].forEach((rr) => { ctx.beginPath(); ctx.arc(cx, cy, rr, 0, Math.PI * 2); ctx.stroke(); });
                ctx.beginPath(); ctx.moveTo(cx - r, cy); ctx.lineTo(cx + r, cy); ctx.moveTo(cx, cy - r); ctx.lineTo(cx, cy + r); ctx.stroke();
                // sweep beam
                ctx.strokeStyle = '#34d399'; ctx.lineWidth = 3;
                ctx.beginPath(); ctx.moveTo(cx, cy); ctx.lineTo(cx + Math.cos(this.angle) * r, cy + Math.sin(this.angle) * r); ctx.stroke();
                // contacts
                this.contacts.forEach((c) => {
                    ctx.fillStyle = c.found ? '#fde047' : `rgba(52,211,153,${c.glow.toFixed(2)})`;
                    ctx.beginPath(); ctx.arc(c.x, c.y, c.found ? 8 : 7, 0, Math.PI * 2); ctx.fill();
                });
                ctx.strokeStyle = '#d4a64a'; ctx.lineWidth = 5;
                ctx.beginPath(); ctx.arc(cx, cy, r + 4, 0, Math.PI * 2); ctx.stroke();
            },
        };
    },
};
