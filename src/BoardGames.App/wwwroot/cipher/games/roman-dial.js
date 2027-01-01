// Roman Dial (#239): Convert historic years between Roman numerals and Arabic digits.
const YEARS = [
    [1066, 'MLXVI'], [1492, 'MCDXCII'], [1776, 'MDCCLXXVI'], [1889, 'MDCCCLXXXIX'],
    [1969, 'MCMLXIX'], [1984, 'MCMLXXXIV'], [1999, 'MCMXCIX'], [2027, 'MMXXVII'],
];

export const GAME = {
    id: 'roman-dial',
    name: 'Roman Dial',
    like: { name: 'Roman Numerals', year: -100 },
    tagline: 'Decode carved Roman numeral dates from iconic historic milestones!',
    games: { a: '5 Years', b: 'All 8 Years' },
    how: [
        'Each carved inscription displays a famous year in Roman numerals.',
        'Type the matching 4-digit Arabic year and click Decode!',
        'I=1 · V=5 · X=10 · L=50 · C=100 · D=500 · M=1000.',
    ],
    controls: 'Type the Arabic year (e.g. 1984) and press Enter.',
    about: 'A pocket epigraphy trainer celebrating classical numeral inscriptions.',
    create({ mode = 'a' } = {}) {
        const list = mode === 'b' ? YEARS : YEARS.slice(0, 5);
        return {
            list, idx: 0, score: 0, over: false,
            message: 'Decode the carved Roman numeral year!',
            get cur() { return this.list[this.idx]; },
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${Math.min(this.idx + 1, this.list.length)}/${this.list.length}`; },
            submit(raw) {
                if (this.over) return false;
                const val = Number(raw);
                const ok = val === this.cur[0];
                if (ok) { this.score += 150; this.message = `Correct! ${this.cur[1]} = ${this.cur[0]}`; }
                else this.message = `Close — ${this.cur[1]} was ${this.cur[0]}.`;
                this.idx++;
                if (this.idx >= this.list.length) { this.over = true; this.message = `Finished — Score ${this.score}!`; }
                return ok;
            },
            mount(el, { onChange, redraw, beep }) {
                el.innerHTML = '';
                const d = document.createElement('div'); d.className = 'ci-display'; d.textContent = this.over ? 'DONE!' : this.cur[1];
                const row = document.createElement('div'); row.className = 'ci-row';
                const inp = document.createElement('input'); inp.type = 'number'; inp.className = 'ci-input'; inp.placeholder = 'e.g. 1984'; inp.disabled = this.over;
                const btn = document.createElement('button'); btn.type = 'button'; btn.className = 'ci-btn primary'; btn.textContent = 'Decode'; btn.disabled = this.over;
                const go = () => { if (!inp.value) return; beep(this.submit(inp.value) ? 840 : 220, 0.05); onChange(); redraw(); };
                btn.addEventListener('click', go); inp.addEventListener('keydown', (e) => { if (e.key === 'Enter') go(); });
                row.append(inp, btn); el.append(d, row);
            },
        };
    },
};
