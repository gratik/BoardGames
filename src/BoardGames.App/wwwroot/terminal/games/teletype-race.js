// Teletype Race (#264): Amber-CRT vintage computing typing sprint.
const LINES = [
    'READY.',
    'LOAD "ARCADE",8,1',
    '10 PRINT "HELLO WORLD"',
    'RUN DIAGNOSTIC CHECK',
    'SYSTEM BOOT COMPLETE',
];

export const GAME = {
    id: 'teletype-race',
    name: 'Teletype Race',
    like: { name: 'VT100 Terminal Trainer', year: 1978 },
    tagline: 'Type crisp vintage computing lines straight into the amber phosphor teletype prompt!',
    games: { a: 'Classic Lines', b: 'Full Sprint' },
    how: [
        'Each amber line echoes a classic home-computer or mainframe prompt.',
        'Type it verbatim (case-insensitive) and press Enter or Submit!',
        'Clear every prompt cleanly to complete the diagnostic run.',
    ],
    controls: 'Type the displayed command and press Enter.',
    about: 'A warm amber tribute to DEC VT100 terminals and 1970s teletype consoles.',
    create({ mode = 'a' } = {}) {
        const list = mode === 'b' ? LINES : LINES.slice(0, 3);
        return {
            list, idx: 0, score: 0, over: false,
            message: 'Type the exact prompt shown above!',
            get cur() { return this.list[this.idx]; },
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${Math.min(this.idx + 1, this.list.length)}/${this.list.length}`; },
            submit(raw) {
                if (this.over) return false;
                const clean = String(raw).trim().toUpperCase();
                const ok = clean === this.cur.toUpperCase();
                if (ok) {
                    this.score += 100 + this.cur.length * 10;
                    this.message = 'LINE OK! +100';
                    this.idx++;
                    if (this.idx >= this.list.length) { this.over = true; this.message = `ALL LINES PASSED! Score ${this.score}`; }
                } else {
                    this.message = 'SYNTAX ERROR — check spelling and spacing!';
                }
                return ok;
            },
            mount(el, { onChange, redraw, beep }) {
                el.innerHTML = '';
                const scr = document.createElement('div'); scr.className = 'tm-screen';
                scr.textContent = this.over ? '*** DIAGNOSTIC OK ***' : `> ${this.cur}`;
                const inp = document.createElement('input'); inp.type = 'text'; inp.className = 'tm-input';
                inp.placeholder = 'type command…'; inp.disabled = this.over;
                const btn = document.createElement('button'); btn.type = 'button'; btn.className = 'tm-btn primary';
                btn.textContent = 'RETURN'; btn.disabled = this.over;
                const go = () => { if (!inp.value) return; beep(this.submit(inp.value) ? 840 : 200, 0.04); onChange(); redraw(); };
                btn.addEventListener('click', go); inp.addEventListener('keydown', (e) => { if (e.key === 'Enter') go(); });
                el.append(scr, inp, btn);
            },
        };
    },
};
