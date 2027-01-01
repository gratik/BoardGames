// Brass Orrery (orrery-planets) — 1713 George Graham mechanical solar system orrery (B-082).
const PLANETS = [
    { name: 'Mercury', fact: 'Fastest innermost orbit · 88 Earth days', options: ['Mercury', 'Venus', 'Mars', 'Jupiter'] },
    { name: 'Venus', fact: 'Second brass ring · retrograde cloud world', options: ['Mercury', 'Venus', 'Earth', 'Mars'] },
    { name: 'Earth', fact: 'Third ring · blue marble at 1.00 AU', options: ['Venus', 'Earth', 'Mars', 'Jupiter'] },
    { name: 'Mars', fact: 'Fourth ring · rusty iron-oxide desert', options: ['Mercury', 'Earth', 'Mars', 'Jupiter'] },
    { name: 'Jupiter', fact: 'Largest fifth brass ring · gas giant', options: ['Venus', 'Earth', 'Mars', 'Jupiter'] },
];

export function createOrreryPlanets({ mode = 'a' } = {}) {
    let idx = 0;
    let score = 0;
    let over = false;
    let message = 'Rotate the 3D brass orrery and name the highlighted orbiting planet.';

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Charted' : `Ring ${idx + 1}/${PLANETS.length}`; },
        get over() { return over; },
        get current() { return PLANETS[idx]; },
        get message() { return message; },
        guess(name) {
            if (over) return false;
            const cur = PLANETS[idx];
            const ok = name === cur.name;
            if (ok) { score += mode === 'b' ? 180 : 120; message = `Exact orbit: ${cur.name}!`; }
            else { message = `That brass ring carries ${cur.name}.`; }
            if (idx + 1 >= PLANETS.length) { over = true; message += ` Final score ${score}.`; }
            else idx++;
            return ok;
        },
        mount(host, { redraw, playChime }) {
            host.innerHTML = '';
            const cur = PLANETS[idx];
            if (mode === 'a') {
                const fact = document.createElement('div');
                fact.style.cssText = 'font-size:0.84rem;color:#c7d2fe;text-align:center;';
                fact.textContent = cur.fact;
                host.appendChild(fact);
            }
            if (over) return;
            const grid = document.createElement('div');
            grid.className = 'sk-choices';
            for (const opt of cur.options) {
                const b = document.createElement('button');
                b.type = 'button'; b.className = 'sk-btn'; b.textContent = opt;
                b.addEventListener('click', () => { playChime?.(520 + idx * 55, 0.14); this.guess(opt); redraw(); });
                grid.appendChild(b);
            }
            host.appendChild(grid);
        },
    };
}

export const GAME = {
    id: 'orrery-planets',
    name: 'Brass Orrery',
    tagline: 'Orbit a rotatable 3D mechanical solar system and name each highlighted planet.',
    games: { a: 'Orbital Clues', b: 'Pure Ring' },
    how: [
        'Track the glowing golden marker ring circling one planet on our 3D brass orrery.',
        'Right-drag or toggle Rotate to spin the ecliptic plane; V cycles camera presets.',
        'Identify all five planets from Mercury out to Jupiter.',
    ],
    controls: 'Click a planet name button, press V to cycle views, or R to reset camera.',
    about: 'Inspired by George Graham’s 1713 clockwork brass orrery built in London.',
    create: createOrreryPlanets,
};
