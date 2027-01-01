// Meteor Shower Radiant (meteor-shower) — 1833 Leonid meteor storm discovery (B-085).
const SHOWERS = [
    { name: 'Perseids', peak: 'August', parent: 'Comet Swift–Tuttle', options: ['January', 'April', 'August', 'November'] },
    { name: 'Leonids', peak: 'November', parent: 'Comet Tempel–Tuttle', options: ['August', 'October', 'November', 'December'] },
    { name: 'Geminids', peak: 'December', parent: 'Asteroid 3200 Phaethon', options: ['May', 'August', 'November', 'December'] },
    { name: 'Quadrantids', peak: 'January', parent: 'Asteroid 2003 EH1', options: ['January', 'April', 'August', 'December'] },
    { name: 'Orionids', peak: 'October', parent: 'Halley’s Comet', options: ['May', 'August', 'October', 'January'] },
];

export function createMeteorShower({ mode = 'a' } = {}) {
    let idx = 0;
    let score = 0;
    let over = false;
    let message = 'Match each major annual meteor shower to its peak viewing month.';

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Observed' : `Shower ${idx + 1}/${SHOWERS.length}`; },
        get over() { return over; },
        get current() { return SHOWERS[idx]; },
        get message() { return message; },
        guess(month) {
            if (over) return false;
            const cur = SHOWERS[idx];
            const ok = month === cur.peak;
            if (ok) { score += mode === 'b' ? 175 : 125; message = `Clear skies! ${cur.name} peak every ${cur.peak}.`; }
            else { message = `${cur.name} peak in ${cur.peak} (from ${cur.parent}).`; }
            if (idx + 1 >= SHOWERS.length) { over = true; message += ` Final score ${score}.`; }
            else idx++;
            return ok;
        },
        mount(host, { redraw, playChime }) {
            host.innerHTML = '';
            const cur = SHOWERS[idx];
            const sky = document.createElement('canvas');
            sky.width = 280; sky.height = 96;
            sky.style.cssText = 'border-radius:8px;border:1px solid rgba(165,180,252,0.3);display:block;margin:0 auto 0.35rem;';
            const ctx = sky.getContext('2d');
            if (ctx) {
                ctx.fillStyle = '#060a1c'; ctx.fillRect(0, 0, 280, 96);
                for (let s = 0; s < 32; s++) {
                    ctx.fillStyle = s % 5 === 0 ? '#fde68a' : '#e0e7ff';
                    ctx.fillRect((s * 47 + idx * 19) % 276, (s * 23 + idx * 11) % 92, 1.5, 1.5);
                }
                for (let m = 0; m < 4; m++) {
                    const x0 = 40 + ((m * 67 + idx * 31) % 190), y0 = 12 + (m * 17) % 34;
                    const g = ctx.createLinearGradient(x0, y0, x0 + 52, y0 + 28);
                    g.addColorStop(0, 'rgba(254, 240, 138, 0)');
                    g.addColorStop(1, '#fef08a');
                    ctx.strokeStyle = g; ctx.lineWidth = 2;
                    ctx.beginPath(); ctx.moveTo(x0, y0); ctx.lineTo(x0 + 52, y0 + 28); ctx.stroke();
                }
            }
            const banner = document.createElement('div');
            banner.style.cssText = 'text-align:center;font-family:Georgia,serif;font-size:1.45rem;font-weight:700;color:#fde68a;';
            banner.textContent = `☄ ${cur.name}`;
            const sub = document.createElement('div');
            sub.style.cssText = 'font-size:0.84rem;color:#c7d2fe;text-align:center;';
            sub.textContent = mode === 'a' ? `Parent body: ${cur.parent}` : 'When does this radiant reach peak rate?';
            host.append(sky, banner, sub);
            if (over) return;
            const grid = document.createElement('div');
            grid.className = 'sk-choices';
            for (const opt of cur.options) {
                const b = document.createElement('button');
                b.type = 'button'; b.className = 'sk-btn'; b.textContent = opt;
                b.addEventListener('click', () => { playChime?.(740, 0.14); this.guess(opt); redraw(); });
                grid.appendChild(b);
            }
            host.appendChild(grid);
        },
    };
}

export const GAME = {
    id: 'meteor-shower',
    name: 'Meteor Calendar',
    tagline: 'Match iconic annual meteor showers and parent comets to their peak month.',
    games: { a: 'Comet Clue', b: 'Observer Quiz' },
    how: [
        'Each shower returns the same month yearly as Earth crosses a comet or asteroid trail.',
        'Comet Clue reveals the parent object name beneath the shower banner.',
        'Score all five annual radiants to complete your sky log.',
    ],
    controls: 'Click the peak viewing month matching the named meteor shower.',
    about: 'Inspired by the dramatic November 1833 Leonid meteor storm that founded modern meteor astronomy.',
    create: createMeteorShower,
};
