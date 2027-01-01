// Chord Spell (#299): Recognize triads & seventh chords played with warm synthesis.
const CHORDS = [
    { name: 'Major Triad', semis: [0, 4, 7] },
    { name: 'Minor Triad', semis: [0, 3, 7] },
    { name: 'Diminished', semis: [0, 3, 6] },
    { name: 'Dominant 7th', semis: [0, 4, 7, 10] },
];
const freqOf = (s) => 261.63 * Math.pow(2, s / 12);

export const GAME = {
    id: 'chord-spell',
    name: 'Chord Spell',
    like: { name: 'Rameau Harmony Theory', year: 1722 },
    tagline: 'Audition glowing three- and four-note synth chords and identify their harmonic colour!',
    games: { a: '4 Chords', b: '8 Chords' },
    how: ['Click ▶ Strum Chord to hear all notes simultaneously.', 'Choose whether it sounds Major, Minor, Diminished, or Dominant 7th.', 'Train your harmonic ear across bright and dark sonorities!'],
    controls: 'Click ▶ Strum Chord · select the matching chord quality.',
    about: 'Inspired by Jean-Philippe Rameau’s foundational 1722 Treatise on Harmony.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const total = mode === 'b' ? 8 : 4;
        const roll = () => CHORDS[Math.floor(rng() * CHORDS.length)];
        return {
            cur: roll(), done: 0, total, score: 0, over: false,
            message: 'Press Strum Chord to hear the harmony!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${this.done}/${this.total}`; },
            answer(name) {
                if (this.over) return false;
                const ok = name === this.cur.name;
                if (ok) { this.score += 175; this.message = `Correct! ${this.cur.name}!`; }
                else this.message = `That was ${this.cur.name}.`;
                this.done++;
                if (this.done >= this.total) { this.over = true; this.message = `Harmony set complete! Score ${this.score}`; }
                else this.cur = roll();
                return ok;
            },
            mount(el, { onChange, redraw, playFreq }) {
                el.innerHTML = '';
                const p = document.createElement('div'); p.className = 'th-prompt';
                p.textContent = this.over ? 'HARMONY COMPLETE' : `Chord #${this.done + 1} · Root C4`;
                const hear = document.createElement('button'); hear.type = 'button'; hear.className = 'th-btn primary';
                hear.textContent = '▶ Strum Chord'; hear.disabled = this.over;
                hear.addEventListener('click', () => { this.cur.semis.forEach((s, i) => playFreq(freqOf(s), i * 0.04, 0.55)); });
                const g = document.createElement('div'); g.className = 'th-choices';
                if (!this.over) {
                    CHORDS.forEach((c) => {
                        const b = document.createElement('button'); b.type = 'button'; b.className = 'th-btn'; b.textContent = c.name;
                        b.addEventListener('click', () => { const ok = this.answer(c.name); playFreq(ok ? 523.25 : 196, 0, 0.16); onChange(); redraw(); });
                        g.appendChild(b);
                    });
                }
                el.append(p, hear, g);
            },
        };
    },
};
