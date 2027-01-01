// Analog Dial Quiz (analog-read) — c. 1580 turret clocks → modern enamel faces (#307).
const ROMAN = ['XII', 'I', 'II', 'III', 'IV', 'V', 'VI', 'VII', 'VIII', 'IX', 'X', 'XI'];

function fmt(h, m) { return `${h}:${String(m).padStart(2, '0')}`; }

export function createAnalogRead({ mode = 'a', rng = Math.random } = {}) {
    const total = 8;
    const stepMin = mode === 'b' ? 5 : 15;
    let score = 0;
    let round = 1;
    let over = false;
    let hour = 12;
    let minute = 0;
    let options = [];
    let message = 'Read the brass clock hands and pick the matching time.';

    function nextPuzzle() {
        hour = 1 + Math.floor(rng() * 12);
        minute = Math.floor(rng() * (60 / stepMin)) * stepMin;
        const correct = fmt(hour, minute);
        const set = [correct];
        let tries = 0;
        while (set.length < 4 && tries < 40) {
            tries++;
            const dh = (Math.floor(rng() * 5) - 2);
            const dm = (Math.floor(rng() * 5) - 2) * stepMin;
            const nh = ((hour - 1 + dh + 24) % 12) + 1;
            const nm = (minute + dm + 60) % 60;
            const cand = fmt(nh, nm);
            if (!set.includes(cand)) set.push(cand);
        }
        // Fallback fill to guarantee 4 unique options even under constant rng
        for (let i = 1; set.length < 4; i++) {
            const cand = fmt(((hour + i - 1) % 12) + 1, (minute + i * stepMin) % 60);
            if (!set.includes(cand)) set.push(cand);
        }
        // Deterministic shuffle using rng
        for (let i = set.length - 1; i > 0; i--) {
            const j = Math.floor(rng() * (i + 1));
            [set[i], set[j]] = [set[j], set[i]];
        }
        options = set;
    }
    nextPuzzle();

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Done' : `Dial ${round}/${total}`; },
        get over() { return over; },
        get hour() { return hour; },
        get minute() { return minute; },
        get options() { return options; },
        get answer() { return fmt(hour, minute); },
        get message() { return message; },
        guess(val) {
            if (over) return false;
            const ok = val === fmt(hour, minute);
            if (ok) { score += 100; message = `Exact! ${fmt(hour, minute)} matches the dial.`; }
            else { message = `That face reads ${fmt(hour, minute)}.`; }
            if (round >= total) { over = true; message += ` Final score ${score}.`; }
            else { round++; nextPuzzle(); }
            return ok;
        },
        mount(host, { redraw, playTick }) {
            host.innerHTML = '';
            const hAng = ((hour % 12) + minute / 60) * 30;
            const mAng = minute * 6;
            const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
            svg.setAttribute('viewBox', '0 0 220 220');
            svg.setAttribute('width', '220');
            svg.setAttribute('height', '220');
            svg.classList.add('ck-face');
            let marks = '';
            for (let i = 0; i < 12; i++) {
                const a = (i * 30 - 90) * Math.PI / 180;
                const x = 110 + Math.cos(a) * 76;
                const y = 110 + Math.sin(a) * 76 + 5;
                marks += `<text x="${x.toFixed(1)}" y="${y.toFixed(1)}" text-anchor="middle" fill="#1e150c" font-family="Georgia,serif" font-weight="700" font-size="14">${mode === 'b' ? ROMAN[i] : (i || 12)}</text>`;
            }
            svg.innerHTML = `
                <circle cx="110" cy="110" r="102" fill="#c99b44" stroke="#5c3f12" stroke-width="5"/>
                <circle cx="110" cy="110" r="92" fill="#f8f1e1" stroke="#8a6932" stroke-width="2"/>
                ${marks}
                <line x1="110" y1="110" x2="${(110 + Math.sin(hAng * Math.PI / 180) * 42).toFixed(1)}" y2="${(110 - Math.cos(hAng * Math.PI / 180) * 42).toFixed(1)}" stroke="#1c140c" stroke-width="7" stroke-linecap="round"/>
                <line x1="110" y1="110" x2="${(110 + Math.sin(mAng * Math.PI / 180) * 60).toFixed(1)}" y2="${(110 - Math.cos(mAng * Math.PI / 180) * 60).toFixed(1)}" stroke="#7c2d12" stroke-width="4" stroke-linecap="round"/>
                <circle cx="110" cy="110" r="6" fill="#c99b44" stroke="#1c140c" stroke-width="2"/>`;
            host.appendChild(svg);
            if (over) return;
            const grid = document.createElement('div');
            grid.className = 'ck-choices';
            for (const opt of options) {
                const b = document.createElement('button');
                b.type = 'button'; b.className = 'ck-btn'; b.textContent = opt;
                b.addEventListener('click', () => { playTick?.(880, 0.05); this.guess(opt); redraw(); });
                grid.appendChild(b);
            }
            host.appendChild(grid);
        },
    };
}

export const GAME = {
    id: 'analog-read',
    name: 'Analog Dial Quiz',
    tagline: 'Read brushed-brass hour and minute hands across Arabic and Roman clock faces.',
    games: { a: 'Quarter Hours', b: 'Roman 5-Min' },
    how: [
        'Inspect the short hour hand and long minute hand on the enamel face.',
        'Pick the exact matching time from the four brass choices below.',
        'Roman 5-Min switches the numerals to Roman script and 5-minute steps.',
    ],
    controls: 'Click a time button to answer, or press Reset to begin a fresh 8-dial set.',
    about: 'Inspired by c. 1580 European turret clocks and enamel railway dials.',
    create: createAnalogRead,
};
