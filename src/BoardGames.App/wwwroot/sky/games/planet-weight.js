// Surface Gravity Scale (planet-weight) — 1687 Isaac Newton Principia gravitation (B-086).
const WORLDS = [
    { name: 'Moon', g: 0.165, base: 60 },
    { name: 'Mars', g: 0.379, base: 100 },
    { name: 'Jupiter', g: 2.528, base: 50 },
    { name: 'Mercury', g: 0.378, base: 80 },
];

export function createPlanetWeight({ mode = 'a' } = {}) {
    let idx = 0;
    let guess = 50;
    let score = 0;
    let over = false;
    let message = 'Estimate how much the brass weight registers on each world’s gravity scale.';

    function truth(w) { return Math.round(w.base * w.g); }

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Weighed' : `World ${idx + 1}/${WORLDS.length}`; },
        get over() { return over; },
        get current() { return WORLDS[idx]; },
        get answer() { return truth(WORLDS[idx]); },
        get guess() { return guess; },
        set guess(v) { guess = Number(v); },
        get message() { return message; },
        lock() {
            if (over) return 0;
            const cur = WORLDS[idx];
            const ans = truth(cur);
            const err = Math.abs(guess - ans);
            const pts = Math.max(0, Math.round(250 - err * (mode === 'b' ? 6 : 4)));
            score += pts;
            message = `${cur.name}: ${ans} kg (you guessed ${guess} kg) · +${pts}`;
            if (idx + 1 >= WORLDS.length) { over = true; message += ` Final score ${score}.`; }
            else { idx++; guess = 50; }
            return pts;
        },
        mount(host, { redraw, playChime }) {
            host.innerHTML = '';
            const cur = WORLDS[idx];
            const title = document.createElement('div');
            title.style.cssText = 'text-align:center;font-family:Georgia,serif;font-size:1.3rem;color:#fde68a;font-weight:700;';
            title.textContent = `${cur.base} kg on Earth → ? kg on ${cur.name}`;
            const sub = document.createElement('div');
            sub.style.cssText = 'font-size:0.82rem;color:#c7d2fe;';
            sub.textContent = mode === 'a' ? `Surface gravity: ${cur.g.toFixed(2)} g` : 'Estimate using your intuition!';
            const wrap = document.createElement('label');
            wrap.className = 'sk-slider';
            const out = document.createElement('span');
            out.textContent = `${guess} kg`;
            const rng = document.createElement('input');
            rng.type = 'range'; rng.min = '5'; rng.max = '150'; rng.value = String(guess);
            const scaleSvg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
            scaleSvg.setAttribute('viewBox', '0 0 220 74'); scaleSvg.setAttribute('width', '220'); scaleSvg.setAttribute('height', '74');
            const drawBeam = () => {
                const tilt = Math.max(-18, Math.min(18, ((guess - cur.base) / cur.base) * 20));
                scaleSvg.innerHTML = `<polygon points="100,66 120,66 110,40" fill="#b4832c"/>
                    <g transform="translate(110 40) rotate(${tilt.toFixed(1)})">
                        <rect x="-76" y="-3" width="152" height="6" rx="3" fill="#eab308"/>
                        <circle cx="-68" cy="-10" r="9" fill="#93c5fd"/><text x="-68" y="-22" text-anchor="middle" font-size="9" fill="#cbd5e1">Earth</text>
                        <circle cx="68" cy="-10" r="9" fill="#fde68a"/><text x="68" y="-22" text-anchor="middle" font-size="9" fill="#fde68a">${cur.name}</text>
                    </g>`;
            };
            drawBeam();
            rng.addEventListener('input', () => { guess = Number(rng.value); out.textContent = `${guess} kg`; drawBeam(); });
            wrap.append(rng, out);
            const btn = document.createElement('button');
            btn.type = 'button'; btn.className = 'sk-btn primary'; btn.textContent = '⚖ Weigh Sample';
            btn.disabled = over;
            btn.addEventListener('click', () => { playChime?.(500, 0.14); this.lock(); redraw(); });
            host.append(title, scaleSvg, sub, wrap, btn);
        },
    };
}

export const GAME = {
    id: 'planet-weight',
    name: 'Gravity Scale',
    tagline: 'Slide the brass balance pointer to weigh Earth samples under alien surface gravity.',
    games: { a: 'Show g-Factor', b: 'Blind Estimate' },
    how: [
        'Each round places a standard Earth kilogram mass onto another solar system world.',
        'Drag the slider to estimate its new apparent weight, then click Weigh Sample.',
        'Show g-Factor reveals the gravity multiplier; Blind Estimate tests intuition.',
    ],
    controls: 'Drag the kilogram slider and click Weigh Sample.',
    about: 'Inspired by Isaac Newton’s 1687 *Principia* law of universal gravitation.',
    create: createPlanetWeight,
};
