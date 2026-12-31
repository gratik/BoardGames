// Congkak (#181): Traditional Malay/Indonesian boat-shaped relay-sowing mancala.
// Indices 0..6 = P1 pits, 7 = P1 store, 8..14 = P2 pits, 15 = P2 store.
export const GAME = {
    id: 'congkak',
    name: 'Congkak',
    like: { name: 'Congkak', year: 1500 },
    tagline: 'Sow cowrie shells along a carved teak boat with continuous relay laps into your store.',
    games: { a: 'vs AI', b: '2P Local' },
    how: [
        'Pick any non-empty pit on your bottom row to scoop and sow one shell per house clockwise.',
        'Land in your own store for a free turn; land in a non-empty pit to keep relay-sowing!',
        'Collect the most shells inside your store once a row runs dry.',
    ],
    controls: 'Click any pit on the bottom row (7 shells each to start).',
    about: 'An original homage to traditional Southeast Asian wooden boat mancala boards.',
    create({ mode = 'a' } = {}) {
        const vsAi = mode === 'a';
        const pits = Array(16).fill(7);
        pits[7] = 0; pits[15] = 0;

        const state = {
            pits, vsAi, turn: 1, over: false,
            message: 'Bottom row (P1): pick a pit to begin relay sowing!',
            get score() { return this.pits[7]; },
            get scoreLabel() { return 'Store'; },
            get roundLabel() { return this.turn === 1 ? 'P1' : 'P2'; },
            sow(idx) {
                if (this.over) return false;
                if (this.turn === 1 && (idx < 0 || idx > 6)) return false;
                if (this.turn === 2 && (idx < 8 || idx > 14)) return false;
                if (this.pits[idx] <= 0) return false;

                const myStore = this.turn === 1 ? 7 : 15;
                const oppStore = this.turn === 1 ? 15 : 7;
                let cur = idx;
                let hand = this.pits[cur];
                this.pits[cur] = 0;
                let guard = 180;
                while (hand > 0 && guard-- > 0) {
                    cur = (cur + 1) % 16;
                    if (cur === oppStore) continue;
                    this.pits[cur]++;
                    hand--;
                    if (hand === 0 && cur !== myStore && this.pits[cur] > 1) {
                        hand = this.pits[cur];
                        this.pits[cur] = 0;
                    }
                }
                const extra = cur === myStore;
                if (!extra) this.turn = this.turn === 1 ? 2 : 1;

                const p1Empty = this.pits.slice(0, 7).every((x) => x === 0);
                const p2Empty = this.pits.slice(8, 15).every((x) => x === 0);
                if (p1Empty || p2Empty) {
                    this.over = true;
                    this.message = `Match over — P1: ${this.pits[7]}, P2: ${this.pits[15]}!`;
                } else {
                    this.message = extra ? `Free turn in the store! Go again.` : `Turn: Player ${this.turn}`;
                }
                return true;
            },
            aiMove() {
                if (!this.vsAi || this.over || this.turn !== 2) return false;
                const opts = [];
                for (let i = 8; i <= 14; i++) if (this.pits[i] > 0) opts.push(i);
                if (!opts.length) return false;
                return this.sow(opts[opts.length - 1]);
            },
            mount(el, { onChange, beep }) {
                el.innerHTML = '';
                const wrap = document.createElement('div');
                wrap.className = 'ck-wrap';

                const leftStore = document.createElement('div');
                leftStore.className = 'ck-store';
                leftStore.textContent = String(this.pits[15]);

                const rows = document.createElement('div');
                rows.className = 'ck-rows';

                const top = document.createElement('div');
                top.className = 'ck-row';
                for (let i = 14; i >= 8; i--) {
                    const b = document.createElement('button');
                    b.type = 'button'; b.className = 'ck-pit';
                    b.textContent = String(this.pits[i]);
                    b.disabled = this.turn !== 2 || this.vsAi || this.pits[i] === 0 || this.over;
                    b.addEventListener('click', () => { if (this.sow(i)) { beep(560, 0.05); onChange(); } });
                    top.appendChild(b);
                }

                const bot = document.createElement('div');
                bot.className = 'ck-row';
                for (let i = 0; i <= 6; i++) {
                    const b = document.createElement('button');
                    b.type = 'button'; b.className = 'ck-pit';
                    b.textContent = String(this.pits[i]);
                    b.disabled = this.turn !== 1 || this.pits[i] === 0 || this.over;
                    b.addEventListener('click', () => {
                        if (this.sow(i)) {
                            beep(620, 0.05);
                            onChange();
                            if (this.vsAi && !this.over && this.turn === 2) {
                                setTimeout(() => { this.aiMove(); onChange(); }, 340);
                            }
                        }
                    });
                    bot.appendChild(b);
                }

                rows.append(top, bot);
                const rightStore = document.createElement('div');
                rightStore.className = 'ck-store';
                rightStore.textContent = String(this.pits[7]);

                wrap.append(leftStore, rows, rightStore);
                el.appendChild(wrap);
            },
        };
        return state;
    },
};
