// Messier Catalog Log (messier-log) — 1774 Charles Messier deep-sky objects (B-098).
const OBJECTS = [
    { code: 'M1', name: 'Crab Nebula', kind: 'Supernova Remnant', constellation: 'Taurus', options: ['Supernova Remnant', 'Spiral Galaxy', 'Globular Cluster', 'Open Cluster'] },
    { code: 'M31', name: 'Andromeda', kind: 'Spiral Galaxy', constellation: 'Andromeda', options: ['Planetary Nebula', 'Spiral Galaxy', 'Globular Cluster', 'Diffuse Nebula'] },
    { code: 'M42', name: 'Orion Nebula', kind: 'Diffuse Nebula', constellation: 'Orion', options: ['Spiral Galaxy', 'Open Cluster', 'Diffuse Nebula', 'Supernova Remnant'] },
    { code: 'M45', name: 'Pleiades', kind: 'Open Cluster', constellation: 'Taurus', options: ['Open Cluster', 'Globular Cluster', 'Planetary Nebula', 'Spiral Galaxy'] },
    { code: 'M57', name: 'Ring Nebula', kind: 'Planetary Nebula', constellation: 'Lyra', options: ['Supernova Remnant', 'Planetary Nebula', 'Diffuse Nebula', 'Spiral Galaxy'] },
    { code: 'M13', name: 'Hercules Cluster', kind: 'Globular Cluster', constellation: 'Hercules', options: ['Globular Cluster', 'Open Cluster', 'Spiral Galaxy', 'Planetary Nebula'] },
];

export function createMessierLog({ mode = 'a' } = {}) {
    let idx = 0, score = 0, over = false;
    let message = 'Classify each famous deep-sky object from Charles Messier’s 1774 catalog.';
    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Logged' : `Object ${idx + 1}/${OBJECTS.length}`; },
        get over() { return over; },
        get current() { return OBJECTS[idx]; },
        get message() { return message; },
        guess(kind) {
            if (over) return false;
            const cur = OBJECTS[idx];
            const ok = kind === cur.kind;
            if (ok) { score += mode === 'b' ? 180 : 125; message = `Logged! ${cur.code} (${cur.name}) is a ${cur.kind}.`; }
            else { message = `${cur.code} (${cur.name}) is a ${cur.kind} in ${cur.constellation}.`; }
            if (idx + 1 >= OBJECTS.length) { over = true; message += ` Final score ${score}.`; }
            else idx++;
            return ok;
        },
        mount(host, { redraw, playChime }) {
            host.innerHTML = '';
            const cur = OBJECTS[idx];
            const scope = document.createElement('canvas');
            scope.width = 240; scope.height = 120;
            scope.style.cssText = 'border-radius:10px;border:2px solid rgba(129,140,248,0.45);display:block;margin:0 auto 0.35rem;';
            const ctx = scope.getContext('2d');
            if (ctx) {
                ctx.fillStyle = '#040717'; ctx.fillRect(0, 0, 240, 120);
                for (let s = 0; s < 26; s++) {
                    ctx.fillStyle = 'rgba(224,231,255,0.65)';
                    ctx.fillRect((s * 43 + idx * 29) % 236, (s * 19 + idx * 13) % 116, 1.5, 1.5);
                }
                if (cur.kind === 'Spiral Galaxy') {
                    ctx.save(); ctx.translate(120, 60); ctx.rotate(-0.35);
                    ctx.fillStyle = 'rgba(253,230,138,0.3)'; ctx.beginPath(); ctx.ellipse(0, 0, 56, 18, 0, 0, Math.PI * 2); ctx.fill();
                    ctx.fillStyle = '#fef3c7'; ctx.beginPath(); ctx.arc(0, 0, 9, 0, Math.PI * 2); ctx.fill();
                    ctx.restore();
                } else if (cur.kind === 'Planetary Nebula') {
                    ctx.strokeStyle = '#38bdf8'; ctx.lineWidth = 8; ctx.beginPath(); ctx.arc(120, 60, 24, 0, Math.PI * 2); ctx.stroke();
                    ctx.fillStyle = '#fff'; ctx.beginPath(); ctx.arc(120, 60, 3, 0, Math.PI * 2); ctx.fill();
                } else if (cur.kind === 'Open Cluster') {
                    for (const [x, y, r] of [[96, 52, 4], [116, 42, 3.5], [134, 58, 4.5], [110, 74, 3], [148, 48, 3], [126, 66, 3.5]]) {
                        ctx.fillStyle = '#bae6fd'; ctx.beginPath(); ctx.arc(x, y, r, 0, Math.PI * 2); ctx.fill();
                    }
                } else if (cur.kind === 'Globular Cluster') {
                    for (let i = 0; i < 42; i++) {
                        const a = i * 2.399, rr = Math.sqrt(i) * 5.2;
                        ctx.fillStyle = i < 12 ? '#fef9c3' : '#fde68a';
                        ctx.beginPath(); ctx.arc(120 + Math.cos(a) * rr, 60 + Math.sin(a) * rr, i < 8 ? 2.2 : 1.4, 0, Math.PI * 2); ctx.fill();
                    }
                } else {
                    const g = ctx.createRadialGradient(120, 60, 4, 120, 60, 42);
                    g.addColorStop(0, cur.code === 'M1' ? '#fb923c' : '#e879f9');
                    g.addColorStop(1, 'rgba(30,27,75,0)');
                    ctx.fillStyle = g; ctx.beginPath(); ctx.arc(120, 60, 42, 0, Math.PI * 2); ctx.fill();
                }
            }
            const title = document.createElement('div');
            title.style.cssText = 'text-align:center;font-family:Georgia,serif;font-size:1.3rem;font-weight:700;color:#fde68a;';
            title.textContent = mode === 'a' ? `${cur.code} · ${cur.name}` : cur.code;
            const sub = document.createElement('div');
            sub.style.cssText = 'font-size:0.8rem;color:#c7d2fe;text-align:center;';
            sub.textContent = `Constellation: ${cur.constellation}`;
            host.append(scope, title, sub);
            if (over) return;
            const grid = document.createElement('div');
            grid.className = 'sk-choices';
            for (const opt of cur.options) {
                const b = document.createElement('button');
                b.type = 'button'; b.className = 'sk-btn'; b.textContent = opt;
                b.addEventListener('click', () => { playChime?.(660, 0.12); this.guess(opt); redraw(); });
                grid.appendChild(b);
            }
            host.appendChild(grid);
        },
    };
}

export const GAME = {
    id: 'messier-log',
    name: 'Messier Catalog',
    tagline: 'Identify iconic nebulae, clusters, and galaxies from Charles Messier’s 1774 deep-sky list.',
    games: { a: 'Named Objects', b: 'Catalog Number' },
    how: [
        'Inspect the glowing eyepiece illustration alongside the constellation clue.',
        'Classify each famous Messier object by its true astrophysical type.',
        'Log all six showcase objects to finish your observatory notebook.',
    ],
    controls: 'Click the deep-sky object type matching the telescope eyepiece.',
    about: 'Inspired by French comet hunter Charles Messier’s 1774 catalog of 110 deep-sky wonders.',
    create: createMessierLog,
};
