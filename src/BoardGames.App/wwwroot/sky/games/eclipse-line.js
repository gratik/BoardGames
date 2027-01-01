// Eclipse Alignment (eclipse-line) — syzygy shadow geometry (B-104).
const CASES = [
    { order: 'Sun — Moon — Earth', ans: 'Solar Eclipse', phase: 'New Moon' },
    { order: 'Sun — Earth — Moon', ans: 'Lunar Eclipse', phase: 'Full Moon' },
    { order: 'Sun ⟂ Earth — Moon', ans: 'No Eclipse (Quarter)', phase: 'Quarter Moon' },
    { order: 'Moon in Earth’s Umbra', ans: 'Lunar Eclipse', phase: 'Full Moon' },
];
export function createEclipseLine({ mode = 'a' } = {}) {
    let idx = 0, score = 0, over = false, message = 'Identify which eclipse occurs from the Sun–Earth–Moon alignment.';
    return {
        get score() { return score; }, get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Aligned' : `Syzygy ${idx + 1}/${CASES.length}`; },
        get over() { return over; }, get current() { return CASES[idx]; }, get message() { return message; },
        guess(a) {
            if (over) return false;
            const c = CASES[idx], ok = a === c.ans;
            if (ok) { score += mode === 'b' ? 180 : 125; message = `Exact syzygy! ${c.ans} (${c.phase}).`; }
            else message = `${c.order} creates ${c.ans}.`;
            if (++idx >= CASES.length) { over = true; idx = CASES.length - 1; message += ` Final score ${score}.`; }
            return ok;
        },
        mount(host, { redraw, playChime }) {
            host.innerHTML = ''; const c = CASES[idx];
            const banner = document.createElement('div');
            banner.style.cssText = 'padding:0.8rem 1rem;border-radius:10px;border:1px solid #818cf8;background:#0a1026;color:#fde68a;font:700 1.15rem Georgia,serif;text-align:center;';
            banner.textContent = mode === 'a' ? `${c.order} (${c.phase})` : c.order;
            host.append(banner); if (over) return;
            const g = document.createElement('div'); g.className = 'sk-choices';
            for (const o of ['Solar Eclipse', 'Lunar Eclipse', 'No Eclipse (Quarter)', 'Ring Transit']) {
                const b = document.createElement('button'); b.type = 'button'; b.className = 'sk-btn'; b.textContent = o;
                b.addEventListener('click', () => { playChime?.(560, 0.12); this.guess(o); redraw(); }); g.appendChild(b);
            }
            host.appendChild(g);
        },
    };
}
export const GAME = {
    id: 'eclipse-line', name: 'Eclipse Line',
    tagline: 'Spot solar eclipses, lunar eclipses, and quarter alignments in Sun–Earth–Moon geometry.',
    games: { a: 'Phase Hint', b: 'Geometry Only' },
    how: ['Solar eclipses require the Moon directly between Sun and Earth (New Moon).', 'Lunar eclipses occur when Earth casts its shadow on a Full Moon.'],
    controls: 'Click the eclipse type matching the alignment.',
    about: 'Rooted in ancient Greek and Babylonian eclipse syzygy shadow geometry.',
    create: createEclipseLine,
};
