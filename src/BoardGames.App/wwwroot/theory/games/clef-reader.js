// Clef Reader (#300): Read treble-clef sheet music notes off crisp SVG staves.
const NOTES = [
    { name: 'C', y: 92, freq: 261.63, ledger: true },
    { name: 'D', y: 83, freq: 293.66 },
    { name: 'E', y: 74, freq: 329.63 },
    { name: 'F', y: 65, freq: 349.23 },
    { name: 'G', y: 56, freq: 392.00 },
    { name: 'A', y: 47, freq: 440.00 },
    { name: 'B', y: 38, freq: 493.88 },
];

export const GAME = {
    id: 'clef-reader',
    name: 'Clef Reader',
    like: { name: 'Five-Line Musical Staff', year: 1200 },
    tagline: 'Sight-read glowing ink notes across a crisp parchment five-line treble staff!',
    games: { a: '6 Notes', b: '10 Notes' },
    how: ['Remember the spaces spell F–A–C–E from bottom to top.', 'Read the ink notehead position on the five-line staff.', 'Click the matching letter name to sound the note and score!'],
    controls: 'Click the note letter button matching the staff notehead.',
    about: 'Celebrating medieval five-line staff notation that unified Western sheet music.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const total = mode === 'b' ? 10 : 6;
        const roll = () => NOTES[Math.floor(rng() * NOTES.length)];
        return {
            cur: roll(), done: 0, total, score: 0, over: false,
            message: 'Name the note printed on the treble staff!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${this.done}/${this.total}`; },
            answer(name) {
                if (this.over) return false;
                const ok = name === this.cur.name;
                if (ok) { this.score += 125; this.message = `Correct! That’s ${this.cur.name}!`; }
                else this.message = `That note was ${this.cur.name}.`;
                this.done++;
                if (this.done >= this.total) { this.over = true; this.message = `Sight-reading done! Score ${this.score}`; }
                else this.cur = roll();
                return ok;
            },
            mount(el, { onChange, redraw, playFreq }) {
                el.innerHTML = '';
                const svg = `<svg class="th-staff" viewBox="0 0 300 110" aria-label="Treble staff">
                    ${[20, 38, 56, 74, 92].map((y) => `<line x1="18" y1="${y}" x2="282" y2="${y}" stroke="#272019" stroke-width="2"/>`).join('')}
                    <text x="24" y="84" font-size="68" fill="#1c1610" font-family="Georgia,serif">𝄞</text>
                    ${this.cur.ledger ? `<line x1="142" y1="92" x2="188" y2="92" stroke="#1c1610" stroke-width="2"/>` : ''}
                    <ellipse cx="165" cy="${this.cur.y}" rx="12" ry="8.5" transform="rotate(-14 165 ${this.cur.y})" fill="#9a3412"/>
                </svg>`;
                const wrap = document.createElement('div'); wrap.innerHTML = svg;
                const row = document.createElement('div'); row.className = 'th-keys';
                if (!this.over) {
                    NOTES.forEach((n) => {
                        const b = document.createElement('button'); b.type = 'button'; b.className = 'th-key';
                        b.textContent = n.name;
                        b.addEventListener('click', () => { playFreq(n.freq, 0, 0.25); this.answer(n.name); onChange(); redraw(); });
                        row.appendChild(b);
                    });
                }
                el.append(wrap.firstChild, row);
            },
        };
    },
};
