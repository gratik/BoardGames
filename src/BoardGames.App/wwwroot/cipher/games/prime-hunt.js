// Factor Grid (#238): Highlight all prime numbers across a glowing 4x4 matrix.
function isPrime(n) {
    if (n < 2) return false;
    for (let i = 2; i * i <= n; i++) if (n % i === 0) return false;
    return true;
}

export const GAME = {
    id: 'prime-hunt',
    name: 'Factor Grid',
    like: { name: 'Sieve of Eratosthenes', year: -240 },
    tagline: 'Spot and highlight every hidden prime number across the phosphor 4×4 matrix!',
    games: { a: 'Under 50', b: 'Under 100' },
    how: [
        'Click every prime number (divisible only by 1 and itself) on the grid.',
        'Avoid composite numbers — they flash red and reset your streak!',
        'Clear every prime to finish the scan.',
    ],
    controls: 'Click prime numbers on the 4×4 phosphor grid.',
    about: 'An interactive tribute to Eratosthenes’ ancient prime sieve.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const cap = mode === 'b' ? 99 : 49;
        const nums = new Set();
        // Guarantee at least 4 primes
        const primesBase = [2, 3, 5, 7, 11, 13, 17, 19, 23, 29, 31, 37, 41, 43, 47, 53, 59, 61, 67, 71, 73, 79, 83, 89, 97].filter((x) => x <= cap);
        while (nums.size < 4) nums.add(primesBase[Math.floor(rng() * primesBase.length)]);
        while (nums.size < 16) nums.add(2 + Math.floor(rng() * (cap - 1)));
        const grid = [...nums].sort(() => rng() - 0.5);
        const primeSet = new Set(grid.filter(isPrime));

        return {
            grid, primeSet, picked: new Set(), wrong: new Set(), score: 0, over: false,
            message: `Find all ${primeSet.size} prime numbers!`,
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${this.picked.size}/${this.primeSet.size}`; },
            pick(n) {
                if (this.over || this.picked.has(n) || this.wrong.has(n)) return false;
                if (isPrime(n)) {
                    this.picked.add(n); this.score += 100;
                    if (this.picked.size === this.primeSet.size) {
                        this.over = true; this.message = `All primes found! Score ${this.score}`;
                    } else this.message = `${n} is prime! +100`;
                    return true;
                }
                this.wrong.add(n); this.message = `${n} is composite!`; return false;
            },
            mount(el, { onChange, redraw, beep }) {
                el.innerHTML = '';
                const g = document.createElement('div'); g.className = 'ci-grid';
                this.grid.forEach((n) => {
                    const b = document.createElement('button');
                    b.type = 'button';
                    b.className = `ci-num${this.picked.has(n) ? ' is-prime' : this.wrong.has(n) ? ' is-bad' : ''}`;
                    b.textContent = String(n);
                    b.addEventListener('click', () => { beep(this.pick(n) ? 800 : 220, 0.05); onChange(); redraw(); });
                    g.appendChild(b);
                });
                el.appendChild(g);
            },
        };
    },
};
