// Scale Builder (#298): Build classic scales on a rotatable 3D ebony-and-ivory keyboard.
const WHITE_NOTES = [
    { name: 'C', freq: 261.63 }, { name: 'D', freq: 293.66 }, { name: 'E', freq: 329.63 },
    { name: 'F', freq: 349.23 }, { name: 'G', freq: 392.00 }, { name: 'A', freq: 440.00 },
    { name: 'B', freq: 493.88 }, { name: 'C5', freq: 523.25 },
];
const SCALES = [
    { name: 'C Major Triad', notes: ['C', 'E', 'G'] },
    { name: 'D Minor Triad', notes: ['D', 'F', 'A'] },
    { name: 'C Pentatonic', notes: ['C', 'D', 'E', 'G', 'A'] },
];

export const GAME = {
    id: 'scale-builder',
    name: 'Scale Builder',
    like: { name: 'Cristofori Pianoforte', year: 1700 },
    tagline: 'Light up the matching ebony-and-ivory keys on a rotatable 3D piano to spell classic scales & triads!',
    games: { a: 'Triads', b: 'Pentatonic' },
    how: ['Click keys directly on the rotatable 3D piano (or below) to toggle them ON.', 'Right-drag or click 🔄 Rotate anytime to spin the conservatory keyboard!', 'Match every note in the requested triad or scale to advance.'],
    controls: 'Click piano keys to toggle notes · Right-drag or 🔄 Rotate spins the 3D piano.',
    about: 'Honoring Bartolomeo Cristofori’s 1700 invention of the hammered pianoforte.',
    create({ mode = 'a' } = {}) {
        const list = mode === 'b' ? [SCALES[2], SCALES[0]] : SCALES.slice(0, 2);
        return {
            list, idx: 0, picked: new Set(), score: 0, over: false,
            message: `Select all notes of: ${list[0].name}`,
            get cur() { return this.list[Math.min(this.idx, this.list.length - 1)]; },
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${Math.min(this.idx + 1, this.list.length)}/${this.list.length}`; },
            toggle(name) {
                if (this.over) return false;
                if (this.picked.has(name)) this.picked.delete(name); else this.picked.add(name);
                const req = this.cur.notes;
                const match = this.picked.size === req.length && req.every((n) => this.picked.has(n));
                if (match) {
                    this.score += 250; this.idx++; this.picked = new Set();
                    if (this.idx >= this.list.length) {
                        this.over = true; this.message = `Recital complete! Score ${this.score}`;
                    } else this.message = `Bravo! Now spell: ${this.cur.name}`;
                    return true;
                }
                return false;
            },
            mount(el, { onChange, redraw, playFreq }) {
                el.innerHTML = '';
                const p = document.createElement('div'); p.className = 'th-prompt';
                p.textContent = this.over ? 'RECITAL COMPLETE' : `Spell: ${this.cur.name}`;
                const row = document.createElement('div'); row.className = 'th-keys';
                WHITE_NOTES.forEach((n) => {
                    const b = document.createElement('button'); b.type = 'button';
                    b.className = `th-key${this.picked.has(n.name) ? ' is-on' : ''}`;
                    b.textContent = n.name;
                    b.addEventListener('click', () => { playFreq(n.freq, 0, 0.25); this.toggle(n.name); onChange(); redraw(); });
                    row.appendChild(b);
                });
                el.append(p, row);
            },
        };
    },
};
