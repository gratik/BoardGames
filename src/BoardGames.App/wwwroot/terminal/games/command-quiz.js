// Command Quiz (#267): Classic UNIX / DOS shell verb recall terminal.
const CMDS = [
    { q: 'List files in current directory (UNIX)', a: 'ls' },
    { q: 'Print working directory path', a: 'pwd' },
    { q: 'Display file contents on stdout', a: 'cat' },
    { q: 'Search lines matching a text pattern', a: 'grep' },
    { q: 'Create a new directory', a: 'mkdir' },
    { q: 'Clear the terminal screen', a: 'clear' },
    { q: 'Show current logged-in username', a: 'whoami' },
    { q: 'Compare two text files line by line', a: 'diff' },
];

export const GAME = {
    id: 'command-quiz',
    name: 'Command Quiz',
    like: { name: 'Classic Shell Reference', year: 1971 },
    tagline: 'Match concise sysadmin tasks to the iconic classic UNIX shell command!',
    games: { a: '5 Prompts', b: 'All 8 Prompts' },
    how: [
        'Read the short system prompt displayed inside the amber terminal box.',
        'Pick the exact classic shell verb from the four command chips below.',
        'Clear every prompt to earn your operator badge!',
    ],
    controls: 'Click one of the four command buttons.',
    about: 'A quick retro salute to classic 1970s command-line shells.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const shuffled = [...CMDS].sort(() => rng() - 0.5);
        const deck = mode === 'b' ? shuffled : shuffled.slice(0, 5);
        const makeChoices = (c) => {
            const others = CMDS.filter((x) => x.a !== c.a).sort(() => rng() - 0.5).slice(0, 3);
            return [c.a, ...others.map((x) => x.a)].sort(() => rng() - 0.5);
        };
        return {
            deck, idx: 0, score: 0, over: false,
            choices: makeChoices(deck[0]),
            message: 'Select the matching shell command!',
            get cur() { return this.deck[this.idx]; },
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${Math.min(this.idx + 1, this.deck.length)}/${this.deck.length}`; },
            answer(cmd) {
                if (this.over) return false;
                const ok = cmd === this.cur.a;
                if (ok) { this.score += 150; this.message = `$ ${cmd} — OK! +150`; }
                else this.message = `Expected "$ ${this.cur.a}".`;
                this.idx++;
                if (this.idx >= this.deck.length) { this.over = true; this.message = `Session complete! Score ${this.score}`; }
                else this.choices = makeChoices(this.deck[this.idx]);
                return ok;
            },
            mount(el, { onChange, redraw, beep }) {
                el.innerHTML = '';
                const scr = document.createElement('div'); scr.className = 'tm-screen';
                scr.textContent = this.over ? 'LOGOUT COMPLETE' : `$ # ${this.cur.q}`;
                const grid = document.createElement('div'); grid.className = 'tm-choices';
                if (!this.over) {
                    this.choices.forEach((c) => {
                        const b = document.createElement('button'); b.type = 'button'; b.className = 'tm-btn';
                        b.textContent = c;
                        b.addEventListener('click', () => { beep(this.answer(c) ? 840 : 210, 0.05); onChange(); redraw(); });
                        grid.appendChild(b);
                    });
                }
                el.append(scr, grid);
            },
        };
    },
};
