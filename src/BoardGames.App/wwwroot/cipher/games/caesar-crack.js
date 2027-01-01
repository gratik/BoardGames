// Caesar Crack (#235): Shift the brass cipher wheel to decrypt classic quotes.
const QUOTES = [
    ['KNOWLEDGE IS POWER', 3],
    ['FORTUNE FAVORS THE BOLD', 5],
    ['TIME AND TIDE WAIT', 7],
    ['PLAY TO LEARN ALWAYS', 11],
    ['STARS GUIDE THE SHIP', 13],
];

function shiftText(text, k) {
    const s = ((k % 26) + 26) % 26;
    return [...text].map((ch) => {
        const c = ch.charCodeAt(0);
        if (c >= 65 && c <= 90) return String.fromCharCode(((c - 65 + s) % 26) + 65);
        return ch;
    }).join('');
}

export const GAME = {
    id: 'caesar-crack',
    name: 'Caesar Crack',
    like: { name: 'Caesar Cipher', year: 58 },
    tagline: 'Dial the brass shift wheel until the scrambled quote clicks into crisp English!',
    games: { a: 'Short Shift', b: 'Deep Shift' },
    how: [
        'Each quote is encoded by shifting every alphabet letter forward by a secret key.',
        'Tap − or + to rotate the shift wheel and inspect the decoded preview live.',
        'Press Unlock when the English quote reads clearly!',
    ],
    controls: 'Click − / + to dial the shift wheel · Check submits your crack.',
    about: 'A vintage crypto desk paying homage to Julius Caesar’s substitution cipher.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const pool = mode === 'b' ? QUOTES.slice(2) : QUOTES;
        const [plain, key] = pool[Math.floor(rng() * pool.length)];
        const cipher = shiftText(plain, key);
        return {
            plain, key, cipher, guess: 0, score: 0, tries: 0, over: false,
            message: 'Rotate the shift key to crack the encoded phrase!',
            get decoded() { return shiftText(this.cipher, -this.guess); },
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `Shift -${this.guess}`; },
            setShift(k) { this.guess = ((k % 26) + 26) % 26; },
            check() {
                if (this.over) return false;
                this.tries++;
                if (this.decoded === this.plain) {
                    this.over = true;
                    this.score = Math.max(100, 350 - this.tries * 20);
                    this.message = `CRACKED! Shift was ${this.key} (+${this.score})`;
                    return true;
                }
                this.message = 'Still scrambled — keep dialing!';
                return false;
            },
            mount(el, { onChange, redraw, beep }) {
                el.innerHTML = '';
                const d = document.createElement('div'); d.className = 'ci-display'; d.textContent = this.decoded;
                const sub = document.createElement('div'); sub.className = 'ci-sub'; sub.textContent = `Cipher: ${this.cipher}`;
                const row = document.createElement('div'); row.className = 'ci-row';
                const minus = document.createElement('button'); minus.type = 'button'; minus.className = 'ci-btn'; minus.textContent = '◀ −1';
                minus.addEventListener('click', () => { this.setShift(this.guess - 1); beep(420, 0.03); redraw(); });
                const plus = document.createElement('button'); plus.type = 'button'; plus.className = 'ci-btn'; plus.textContent = '+1 ▶';
                plus.addEventListener('click', () => { this.setShift(this.guess + 1); beep(480, 0.03); redraw(); });
                const ok = document.createElement('button'); ok.type = 'button'; ok.className = 'ci-btn primary'; ok.textContent = 'Unlock';
                ok.addEventListener('click', () => { beep(this.check() ? 880 : 220, 0.06); onChange(); redraw(); });
                row.append(minus, plus, ok);
                el.append(d, sub, row);
            },
        };
    },
};
