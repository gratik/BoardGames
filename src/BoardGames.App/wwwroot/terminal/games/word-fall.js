// Word Fall (#265): Type descending phosphor words before they reach the mainframe floor.
const WORDS = ['BYTE', 'LOOP', 'NODE', 'PORT', 'DISK', 'TAPE', 'CHIP', 'ECHO', 'PING', 'UNIX', 'CORE', 'HASH'];

export const GAME = {
    id: 'word-fall',
    name: 'Word Fall',
    like: { name: 'Typing Invaders', year: 1982 },
    tagline: 'Intercept descending amber CRT words before they crash onto the mainframe floor!',
    games: { a: 'Steady Drop', b: 'Fast Baud' },
    how: [
        'Watch glowing 4-letter computer words drift down the amber CRT.',
        'Type any falling word and hit Enter to zap it out of the sky!',
        'Stop three words from dropping past the bottom line — keep your streak climbing!',
    ],
    controls: 'Type a falling word in the prompt box and press Enter.',
    about: 'Inspired by 1980s home-computer typing-defense tutors.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const spd = mode === 'b' ? 44 : 28;
        const spawn = () => ({
            text: WORDS[Math.floor(rng() * WORDS.length)],
            x: 64 + Math.floor(rng() * 340),
            y: 28,
        });
        return {
            words: [spawn()], spd, timer: 0, lives: 3, score: 0, over: false,
            message: 'Type the falling word and press Enter!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `Lives ${this.lives}`; },
            fire(raw) {
                if (this.over) return false;
                const w = String(raw).trim().toUpperCase();
                const idx = this.words.findIndex((item) => item.text === w);
                if (idx >= 0) {
                    this.words.splice(idx, 1);
                    this.score += 120;
                    this.message = `ZAPPED ${w}! +120`;
                    if (this.words.length === 0) this.words.push(spawn());
                    return true;
                }
                this.message = `No match for "${w}".`;
                return false;
            },
            tick(dt) {
                if (this.over) return;
                this.timer += dt;
                if (this.timer > (mode === 'b' ? 2.4 : 3.4) && this.words.length < 4) {
                    this.timer = 0; this.words.push(spawn());
                }
                for (let i = this.words.length - 1; i >= 0; i--) {
                    this.words[i].y += this.spd * dt;
                    if (this.words[i].y > 278) {
                        this.words.splice(i, 1); this.lives--;
                        this.message = 'WORD CRASHED!';
                        if (this.lives <= 0) { this.over = true; this.message = `SYSTEM HALT — Final score: ${this.score}`; }
                    }
                }
            },
            draw(ctx, w, h) {
                ctx.fillStyle = '#0a0602'; ctx.fillRect(0, 0, w, h);
                ctx.strokeStyle = 'rgba(245,158,11,0.35)'; ctx.lineWidth = 2;
                ctx.beginPath(); ctx.moveTo(0, h - 18); ctx.lineTo(w, h - 18); ctx.stroke();
                ctx.font = 'bold 20px ui-monospace, monospace'; ctx.textAlign = 'center';
                this.words.forEach((wd) => {
                    ctx.fillStyle = '#291a08'; ctx.fillRect(wd.x - 36, wd.y - 20, 72, 28);
                    ctx.strokeStyle = '#fbbf24'; ctx.lineWidth = 1.5; ctx.strokeRect(wd.x - 36, wd.y - 20, 72, 28);
                    ctx.fillStyle = '#fef08a'; ctx.fillText(wd.text, wd.x, wd.y);
                });
            },
            mountControls(container, { onChange, beep }) {
                const inp = document.createElement('input'); inp.type = 'text'; inp.className = 'tm-input';
                inp.placeholder = 'type falling word + Enter';
                inp.addEventListener('keydown', (e) => {
                    if (e.key === 'Enter' && inp.value) {
                        beep(this.fire(inp.value) ? 880 : 200, 0.04);
                        inp.value = ''; onChange();
                    }
                });
                container.appendChild(inp);
            },
        };
    },
};
