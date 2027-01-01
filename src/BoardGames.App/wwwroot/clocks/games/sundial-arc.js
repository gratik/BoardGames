// Sundial Shadow (sundial-arc) — c. 1500 BCE Egyptian shadow clocks + full 3D Babylon.js dial (#308).
function hourLabel(h) {
    if (h === 12) return '12:00 PM';
    return h < 12 ? `${h}:00 AM` : `${h - 12}:00 PM`;
}

export function createSundialArc({ mode = 'a', rng = Math.random } = {}) {
    const total = 6;
    const minH = mode === 'b' ? 6 : 8;
    const maxH = mode === 'b' ? 18 : 16;
    let score = 0;
    let round = 1;
    let over = false;
    let hour = 10;
    let choices = [];
    let message = 'Rotate the 3D brass sundial and read the solar hour cast by the gnomon.';

    function next() {
        hour = minH + Math.floor(rng() * (maxH - minH + 1));
        const list = [hour];
        for (const offset of [-2, 2, -3, 3, -1, 1, -4, 4]) {
            if (list.length >= 4) break;
            const c = hour + offset;
            if (c >= 6 && c <= 18 && !list.includes(c)) list.push(c);
        }
        for (let i = list.length - 1; i > 0; i--) {
            const j = Math.floor(rng() * (i + 1));
            [list[i], list[j]] = [list[j], list[i]];
        }
        choices = list.sort((a, b) => a - b);
    }
    next();

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Done' : `Sun ${round}/${total}`; },
        get over() { return over; },
        get hour() { return hour; },
        get choices() { return choices; },
        get message() { return message; },
        guess(h) {
            if (over) return false;
            const diff = Math.abs(h - hour);
            const ok = diff === 0;
            if (ok) { score += 150; message = `Exact solar noon angle: ${hourLabel(hour)}!`; }
            else if (diff === 1) { score += 60; message = `Close! True solar hour was ${hourLabel(hour)}.`; }
            else { message = `Shadow points to ${hourLabel(hour)}.`; }
            if (round >= total) { over = true; message += ` Final score ${score}.`; }
            else { round++; next(); }
            return ok;
        },
        mount(host, { redraw, playTick }) {
            host.innerHTML = '';
            if (over) return;
            const grid = document.createElement('div');
            grid.className = 'ck-choices';
            for (const c of choices) {
                const b = document.createElement('button');
                b.type = 'button'; b.className = 'ck-btn'; b.textContent = hourLabel(c);
                b.addEventListener('click', () => { playTick?.(640, 0.06); this.guess(c); redraw(); });
                grid.appendChild(b);
            }
            host.appendChild(grid);
        },
    };
}

export const GAME = {
    id: 'sundial-arc',
    name: 'Sundial Shadow',
    tagline: 'Read the moving gnomon shadow across a rotatable 3D brass horizontal sundial.',
    games: { a: 'Daytime (8–4)', b: 'Full Arc (6–6)' },
    how: [
        'Inspect the glowing sun orb and the dark shadow ray sweeping across the engraved dial.',
        'Right-drag or toggle Rotate to orbit the plinth and check the exact hour ticks.',
        'Pick the solar hour from the four buttons; within 1 hour earns partial credit.',
    ],
    controls: 'Click an hour button, press V to cycle cameras, right-drag to orbit, or R to reset view.',
    about: 'Inspired by c. 1500 BCE Egyptian shadow clocks and Renaissance garden brass sundials.',
    create: createSundialArc,
};
