// Hangman (#169): Classic word-guessing with 5 curated topic packs, hints, and streaks.
const PACKS = {
    Animals: ['BADGER', 'OTTER', 'PENGUIN', 'GIRAFFE', 'DOLPHIN', 'LEOPARD', 'FALCON', 'WOMBAT', 'SQUIRREL', 'PANTHER', 'HERON', 'RABBIT'],
    Arcade:  ['FLIPPER', 'PACHINKO', 'CABINET', 'VECTOR', 'PLUNGER', 'TOKEN', 'JOYSTICK', 'BUMPER', 'CHIME', 'MARQUEE', 'PINBALL', 'SKEE'],
    World:   ['LONDON', 'KYOTO', 'LISBON', 'CAIRO', 'PRAGUE', 'ATHENS', 'DUBLIN', 'VIENNA', 'NAIROBI', 'OTTAWA', 'SYDNEY', 'OSLO'],
    Kitchen: ['KETTLE', 'BISCUIT', 'PRETZEL', 'WAFFLE', 'SAFFRON', 'GINGER', 'PASTRY', 'GARLIC', 'PEPPER', 'CINNAMON', 'NOODLE', 'MUFFIN'],
    Nature:  ['MEADOW', 'GLACIER', 'CANYON', 'FOREST', 'THUNDER', 'WILLOW', 'CLOVER', 'ORCHID', 'PEBBLE', 'STREAM', 'COMET', 'LAGOON'],
};

const MAX_MISS = 6;

export const GAME = {
    id: 'hangman',
    name: 'Hangman',
    like: { name: 'Hangman', year: 1894 },
    tagline: 'Guess the hidden word before the chalk figure completes across five curated topic packs.',
    games: { a: 'Standard', b: 'Arcade Hard' },
    how: [
        'Pick letters on the A–Z keyboard (or type them directly on your keyboard).',
        'Correct guesses reveal every matching letter slot.',
        'Wrong guesses draw one piece of the figure — solve before six misses!',
    ],
    controls: 'Type A–Z or tap letter keys · Hint reveals one hidden letter.',
    about: 'A crisp retro-terminal edition of the classic 19th-century parlour word game.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const topics = Object.keys(PACKS);
        const topic = topics[Math.floor(rng() * topics.length)];
        const pool = PACKS[topic];
        const word = pool[Math.floor(rng() * pool.length)];
        const maxMiss = mode === 'b' ? 4 : MAX_MISS;

        return {
            word,
            topic,
            maxMiss,
            guessed: new Set(),
            misses: 0,
            won: false,
            lost: false,
            score: 0,
            get over() { return this.won || this.lost; },
            guess(letter) {
                const ch = String(letter || '').toUpperCase();
                if (!/^[A-Z]$/.test(ch) || this.over || this.guessed.has(ch)) return false;
                this.guessed.add(ch);
                if (this.word.includes(ch)) {
                    const allFound = [...this.word].every((c) => this.guessed.has(c));
                    if (allFound) {
                        this.won = true;
                        this.score = (this.maxMiss - this.misses) * 25 + this.word.length * 10;
                    }
                    return true;
                }
                this.misses++;
                if (this.misses >= this.maxMiss) this.lost = true;
                return false;
            },
            hint() {
                if (this.over) return null;
                const hidden = [...new Set([...this.word].filter((c) => !this.guessed.has(c)))];
                if (!hidden.length) return null;
                const pick = hidden[Math.floor(rng() * hidden.length)];
                this.guess(pick);
                return pick;
            },
            render(stage, { onChange, say }) {
                stage.innerHTML = '';
                const badge = document.createElement('div');
                badge.className = 'lg-pill';
                badge.textContent = `Topic: ${this.topic} · Misses: ${this.misses}/${this.maxMiss}`;
                stage.appendChild(badge);

                // Crisp inline SVG gallows figure
                const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
                svg.setAttribute('viewBox', '0 0 180 150');
                svg.setAttribute('width', '180');
                svg.setAttribute('height', '150');
                svg.innerHTML = `
                    <path d="M20 140 H120 M45 140 V16 H118 V36" stroke="#94a3b8" stroke-width="5" fill="none" stroke-linecap="round"/>
                    ${this.misses >= 1 ? '<circle cx="118" cy="52" r="15" stroke="#5ff5e4" stroke-width="4" fill="none"/>' : ''}
                    ${this.misses >= 2 ? '<line x1="118" y1="67" x2="118" y2="104" stroke="#5ff5e4" stroke-width="4"/>' : ''}
                    ${this.misses >= 3 ? '<line x1="118" y1="76" x2="96" y2="92" stroke="#5ff5e4" stroke-width="4"/>' : ''}
                    ${this.misses >= 4 ? '<line x1="118" y1="76" x2="140" y2="92" stroke="#5ff5e4" stroke-width="4"/>' : ''}
                    ${this.misses >= 5 ? '<line x1="118" y1="104" x2="98" y2="128" stroke="#f87171" stroke-width="4"/>' : ''}
                    ${this.misses >= 6 ? '<line x1="118" y1="104" x2="138" y2="128" stroke="#f87171" stroke-width="4"/>' : ''}
                `;
                stage.appendChild(svg);

                const slots = document.createElement('div');
                slots.className = 'lg-word-slots';
                for (const c of this.word) {
                    const s = document.createElement('span');
                    s.className = 'lg-slot';
                    s.textContent = this.guessed.has(c) || this.lost ? c : '';
                    slots.appendChild(s);
                }
                stage.appendChild(slots);

                const kbd = document.createElement('div');
                kbd.className = 'lg-kbd';
                for (let code = 65; code <= 90; code++) {
                    const ch = String.fromCharCode(code);
                    const b = document.createElement('button');
                    b.type = 'button';
                    b.className = 'lg-key';
                    if (this.guessed.has(ch)) b.classList.add(this.word.includes(ch) ? 'hit' : 'miss');
                    b.textContent = ch;
                    b.disabled = this.guessed.has(ch) || this.over;
                    b.addEventListener('click', () => {
                        const hit = this.guess(ch);
                        if (this.won) say(`Solved "${this.word}"! +${this.score} pts.`);
                        else if (this.lost) say(`Out of tries — the word was "${this.word}".`);
                        else say(hit ? `Nice! "${ch}" is in the word.` : `No "${ch}".`);
                        onChange();
                    });
                    kbd.appendChild(b);
                }
                stage.appendChild(kbd);
            },
            onKey(k, { onChange, say }) {
                if (/^[a-z]$/i.test(k) && !this.over && !this.guessed.has(k.toUpperCase())) {
                    this.guess(k);
                    if (this.won) say(`Solved "${this.word}"! +${this.score} pts.`);
                    else if (this.lost) say(`Out of tries — the word was "${this.word}".`);
                    onChange();
                }
            },
        };
    },
};
