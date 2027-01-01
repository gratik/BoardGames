// Shell Shuffle (#248): Classic three-walnut-shell pearl-tracking midway game.
export const GAME = {
    id: 'shell-shuffle',
    name: 'Three Shells',
    like: { name: 'Shell Game (Thimblerig)', year: 1790 },
    tagline: 'Keep your eyes locked on the glowing golden pearl beneath three wooden shells!',
    games: { a: '5 Rounds', b: 'Quick Hands' },
    how: [
        'Each round lifts the winning shell to show the gleaming pearl inside.',
        'Watch carefully as the board swaps shell positions!',
        'Pick the shell hiding the pearl to win +200 tickets!',
    ],
    controls: 'Click Start Shuffle, watch the swaps, then click a shell.',
    about: 'An age-old carnival sleight-of-eye game turned into fair digital observation.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const swaps = mode === 'b' ? 7 : 4;
        return {
            pearlAt: Math.floor(rng() * 3),
            phase: 'peek', // peek | guess | reveal
            picked: -1, round: 1, maxRounds: 5, swaps, score: 0, over: false,
            message: 'Spot the pearl under shell ' + (Math.floor(rng() * 3) + 1) + ', then tap Shuffle!',
            get scoreLabel() { return 'Tickets'; },
            get roundLabel() { return `Round ${Math.min(this.round, this.maxRounds)}/${this.maxRounds}`; },
            shuffle() {
                if (this.over || this.phase !== 'peek') return;
                // Deterministic fair random swaps tracked accurately
                for (let s = 0; s < this.swaps; s++) {
                    const a = Math.floor(rng() * 3);
                    const b = (a + 1 + Math.floor(rng() * 2)) % 3;
                    if (this.pearlAt === a) this.pearlAt = b;
                    else if (this.pearlAt === b) this.pearlAt = a;
                }
                this.phase = 'guess';
                this.message = `Shuffled ${this.swaps} times! Pick the shell hiding the pearl!`;
            },
            pick(idx) {
                if (this.over || this.phase !== 'guess') return false;
                this.picked = idx;
                const ok = idx === this.pearlAt;
                if (ok) { this.score += 200; this.message = 'FOUND IT! +200 tickets!'; }
                else this.message = `Empty! The pearl was under shell ${this.pearlAt + 1}.`;
                this.round++;
                if (this.round > this.maxRounds) { this.over = true; this.phase = 'reveal'; }
                else this.phase = 'reveal';
                return ok;
            },
            nextRound() {
                if (this.over) return;
                this.pearlAt = Math.floor(rng() * 3);
                this.picked = -1;
                this.phase = 'peek';
                this.message = `New round! Pearl sits under shell ${this.pearlAt + 1}. Click Shuffle!`;
            },
            mount(el, { onChange, redraw, beep }) {
                el.innerHTML = '';
                const wrap = document.createElement('div');
                wrap.style.cssText = 'display:grid;place-items:center;gap:0.8rem;';
                const row = document.createElement('div'); row.className = 'cv-shells';
                for (let i = 0; i < 3; i++) {
                    const lift = (this.phase === 'peek' || this.phase === 'reveal') && (i === this.pearlAt || i === this.picked);
                    const btn = document.createElement('button');
                    btn.type = 'button';
                    btn.className = `cv-cup${lift ? ' is-lift' : ''}`;
                    btn.innerHTML = lift && i === this.pearlAt ? '●<br>PEARL' : `SHELL ${i + 1}`;
                    btn.addEventListener('click', () => {
                        if (this.phase === 'guess') {
                            beep(this.pick(i) ? 880 : 220, 0.06);
                            onChange(); redraw();
                        }
                    });
                    row.appendChild(btn);
                }
                const act = document.createElement('button');
                act.type = 'button'; act.className = 'cv-btn primary';
                if (this.over) { act.textContent = 'Finished!'; act.disabled = true; }
                else if (this.phase === 'peek') {
                    act.textContent = 'Shuffle Shells';
                    act.addEventListener('click', () => { this.shuffle(); beep(520, 0.05); onChange(); redraw(); });
                } else if (this.phase === 'reveal') {
                    act.textContent = 'Next Round';
                    act.addEventListener('click', () => { this.nextRound(); redraw(); });
                } else {
                    act.textContent = 'Pick a shell above ↑'; act.disabled = true;
                }
                wrap.append(row, act);
                el.appendChild(wrap);
            },
        };
    },
};
