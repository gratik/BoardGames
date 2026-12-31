// Anagrams & Jumble (#170): Unscramble letter tiles across ascending word ladders.
const WORDS = [
    ['CRANE', 'Bird or arcade prize grabber'],
    ['BOARD', 'Flat table for classic games'],
    ['CHIME', 'Bell sound inside old pinball'],
    ['TIMER', 'Counts down each rapid round'],
    ['MAPLE', 'Hardwood for Skee-Ball alleys'],
    ['BRASS', 'Shiny metal used for pins & cups'],
    ['LANTERN', 'Glowing harbour beacon'],
    ['CABINET', 'Wood & glass arcade housing'],
    ['FLIPPER', 'Pivoting pinball bat'],
    ['MARBLE', 'Glass shooter for bagatelle'],
    ['COMPASS', 'Points north on the map'],
    ['ANCHOR', 'Keeps the ship steady'],
    ['HARBOUR', 'Sheltered coastal port'],
    ['PUZZLE', 'A brain-teasing solitaire'],
    ['TROPHY', 'Prize cup for high scores'],
];

function scramble(word, rng) {
    const arr = [...word];
    for (let attempt = 0; attempt < 10; attempt++) {
        for (let i = arr.length - 1; i > 0; i--) {
            const j = Math.floor(rng() * (i + 1));
            [arr[i], arr[j]] = [arr[j], arr[i]];
        }
        if (arr.join('') !== word) return arr.join('');
    }
    return arr.reverse().join('');
}

export const GAME = {
    id: 'anagrams',
    name: 'Anagrams & Jumble',
    like: { name: 'Word Jumble', year: 1954 },
    tagline: 'Unscramble brass letter tiles to solve quick word clues and build your streak.',
    games: { a: 'Zen', b: 'Streak Run' },
    how: [
        'Tap scrambled tiles or type your guess straight into the input box.',
        'Hit Check (or Enter) when ready — Shuffle rearranges tiles anytime.',
        'Use Hint to peek at the clue and opening letter!',
    ],
    controls: 'Type letters + Enter · Click tiles to build · Hint reveals clue.',
    about: 'An original desk-utility take on classic 1950s newspaper word jumbles.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const [answer, clue] = WORDS[Math.floor(rng() * WORDS.length)];
        return {
            answer,
            clue,
            scrambled: scramble(answer, rng),
            entry: '',
            score: 0,
            won: false,
            hinted: mode === 'a',
            get over() { return this.won; },
            submit(guess) {
                const clean = String(guess || '').trim().toUpperCase();
                if (clean === this.answer) {
                    this.won = true;
                    this.score = this.answer.length * 20 + (this.hinted ? 0 : 40);
                    return true;
                }
                return false;
            },
            hint() {
                this.hinted = true;
                if (this.entry.length === 0) this.entry = this.answer[0];
                return this.clue;
            },
            render(stage, { onChange, say }) {
                stage.innerHTML = '';
                if (this.hinted) {
                    const cl = document.createElement('div');
                    cl.className = 'lg-pill';
                    cl.textContent = `Clue: ${this.clue}`;
                    stage.appendChild(cl);
                }

                const tiles = document.createElement('div');
                tiles.className = 'lg-tile-row';
                for (const ch of this.scrambled) {
                    const b = document.createElement('button');
                    b.type = 'button';
                    b.className = 'lg-tile';
                    b.textContent = ch;
                    b.addEventListener('click', () => {
                        if (this.over) return;
                        this.entry += ch;
                        onChange();
                    });
                    tiles.appendChild(b);
                }
                stage.appendChild(tiles);

                const input = document.createElement('input');
                input.className = 'lg-input';
                input.value = this.entry;
                input.maxLength = this.answer.length;
                input.placeholder = '_'.repeat(this.answer.length);
                input.addEventListener('input', () => { this.entry = input.value.toUpperCase(); });
                input.addEventListener('keydown', (e) => {
                    if (e.key === 'Enter') {
                        if (this.submit(this.entry)) say(`Solved "${this.answer}"! +${this.score} pts.`);
                        else say('Not quite — try shuffling the tiles!');
                        onChange();
                    }
                });
                stage.appendChild(input);

                const bar = document.createElement('div');
                bar.className = 'lg-numpad';
                const check = document.createElement('button');
                check.textContent = 'Check';
                check.className = 'lg-btn primary';
                check.addEventListener('click', () => {
                    if (this.submit(this.entry)) say(`Solved "${this.answer}"! +${this.score} pts.`);
                    else say('Not quite — keep rearranging!');
                    onChange();
                });
                const shuf = document.createElement('button');
                shuf.textContent = 'Shuffle';
                shuf.addEventListener('click', () => { this.scrambled = scramble(this.answer, rng); onChange(); });
                const clr = document.createElement('button');
                clr.textContent = 'Clear';
                clr.addEventListener('click', () => { this.entry = ''; onChange(); });
                bar.append(check, shuf, clr);
                stage.appendChild(bar);
            },
        };
    },
};
