// Semaphore Flags (semaphore-arms) — 1792 Chappe & Royal Navy optical flag telegraph (B-056).
const SIGNALS = [
    { ch: 'A', left: 135, right: 180, desc: 'Left low-down, right straight down' },
    { ch: 'B', left: 90, right: 180, desc: 'Left horizontal, right straight down' },
    { ch: 'D', left: 0, right: 180, desc: 'Left straight up, right straight down' },
    { ch: 'N', left: 135, right: 225, desc: 'Both flags angled symmetrically low' },
    { ch: 'R', left: 90, right: 270, desc: 'Both arms held straight horizontal (T-bar)' },
];

export function createSemaphoreArms({ mode = 'a' } = {}) {
    let idx = 0;
    let score = 0;
    let over = false;
    let message = 'Read the twin optical semaphore flag angles to decode each letter.';

    function drawArm(deg, color) {
        const rad = ((deg - 90) * Math.PI) / 180;
        const x2 = 100 + Math.cos(rad) * 58;
        const y2 = 90 + Math.sin(rad) * 58;
        return `<line x1="100" y1="90" x2="${x2.toFixed(1)}" y2="${y2.toFixed(1)}" stroke="#fed7aa" stroke-width="4" stroke-linecap="round"/>
                <circle cx="${x2.toFixed(1)}" cy="${y2.toFixed(1)}" r="10" fill="${color}" stroke="#1c140c" stroke-width="2"/>`;
    }

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Decoded' : `Hoist ${idx + 1}/${SIGNALS.length}`; },
        get over() { return over; },
        get current() { return SIGNALS[idx]; },
        get message() { return message; },
        guess(ch) {
            if (over) return false;
            const cur = SIGNALS[idx];
            const ok = ch === cur.ch;
            if (ok) { score += mode === 'b' ? 160 : 120; message = `Roger! Signal reads "${cur.ch}".`; }
            else { message = `That flag position stands for "${cur.ch}".`; }
            if (idx + 1 >= SIGNALS.length) { over = true; message += ` Final score ${score}.`; }
            else idx++;
            return ok;
        },
        mount(host, { redraw, playTone }) {
            host.innerHTML = '';
            const cur = SIGNALS[idx];
            const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
            svg.setAttribute('viewBox', '0 0 200 175');
            svg.setAttribute('width', '200'); svg.setAttribute('height', '175');
            const isChappe = mode === 'b';
            svg.innerHTML = isChappe
                ? `<rect x="94" y="54" width="12" height="106" fill="#5c3728"/>
                   <rect x="38" y="84" width="124" height="10" rx="3" fill="#78350f"/>
                   <circle cx="100" cy="89" r="8" fill="#d4a64a"/>
                   ${drawArm(cur.left, '#111827')}
                   ${drawArm(cur.right, '#111827')}`
                : `<rect x="92" y="65" width="16" height="86" rx="4" fill="#5c3728"/>
                   <circle cx="100" cy="54" r="11" fill="#f6b99c"/>
                   ${drawArm(cur.left, '#ef4444')}
                   ${drawArm(cur.right, '#f59e0b')}`;
            host.appendChild(svg);
            if (mode === 'a') {
                const desc = document.createElement('div');
                desc.style.cssText = 'font-size:0.8rem;color:#fed7aa;text-align:center;';
                desc.textContent = cur.desc;
                host.appendChild(desc);
            }
            if (over) return;
            const grid = document.createElement('div');
            grid.className = 'sc-choices';
            for (const opt of ['A', 'B', 'D', 'N', 'R'].slice(0, 4).includes(cur.ch) ? ['A', 'B', 'D', 'N'] : ['A', 'D', 'N', 'R']) {
                const b = document.createElement('button');
                b.type = 'button'; b.className = 'sc-btn'; b.textContent = `Signal ${opt}`;
                b.addEventListener('click', () => { playTone?.(560, 0.06); this.guess(opt); redraw(); });
                grid.appendChild(b);
            }
            host.appendChild(grid);
        },
    };
}

export const GAME = {
    id: 'semaphore-arms',
    name: 'Semaphore Flags',
    tagline: 'Read classic twin-arm maritime optical telegraph flag angles.',
    games: { a: 'Signal Hints', b: 'Fleet Recall' },
    how: [
        'Each letter corresponds to the clock-face angles of the left and right flag arms.',
        'Signal Hints describes the angle below the mast; Fleet Recall hides the cue.',
        'Decode all five flag hoists accurately to clear the yardarm.',
    ],
    controls: 'Click the letter matching the twin flag arm positions.',
    about: 'Inspired by Claude Chappe’s 1792 optical telegraph and 1860s naval flag semaphore.',
    create: createSemaphoreArms,
};
