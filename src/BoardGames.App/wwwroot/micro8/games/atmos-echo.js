// Atmos Echo (Oric Atmos, 1984 style) — 100% original AY-3-8912 tone memory trainer (B-550).
const TONES = [
    { name: 'C4', freq: 262, hex: '#e11d48' },
    { name: 'E4', freq: 330, hex: '#f59e0b' },
    { name: 'G4', freq: 392, hex: '#22c55e' },
    { name: 'C5', freq: 523, hex: '#38bdf8' },
];

export function createAtmosEcho({ mode = 'a' } = {}) {
    let seq = [0, 2, 1];
    let pos = 0, score = 0, over = false;
    let canvas = null, pen = null;
    let message = 'Tap matching AY-3-8912 colour pads to echo the glowing sequence!';

    function draw() {
        if (!pen) return;
        pen.fillStyle = '#09060e'; pen.fillRect(0, 0, 320, 200);
        pen.fillStyle = '#fbbf24'; pen.font = 'bold 12px ui-monospace,monospace';
        pen.fillText(`SEQUENCE: ${seq.map((s) => s + 1).join(' → ')}  (Step ${pos + 1}/${seq.length})`, 18, 28);
        TONES.forEach((t, i) => {
            const x = 18 + (i % 2) * 148;
            const y = 46 + Math.floor(i / 2) * 72;
            pen.fillStyle = t.hex;
            pen.globalAlpha = seq[pos] === i ? 1.0 : 0.48;
            pen.fillRect(x, y, 136, 58);
            pen.globalAlpha = 1;
            pen.fillStyle = '#ffffff'; pen.font = 'bold 18px ui-monospace,monospace';
            pen.fillText(`${i + 1} · ${t.name}`, x + 36, y + 36);
        });
    }

    function press(i, playBeep) {
        if (over) return false;
        playBeep?.(TONES[i].freq, 0.14, 'triangle');
        if (i === seq[pos]) {
            score += mode === 'b' ? 120 : 80;
            pos++;
            if (pos >= seq.length) {
                seq.push((seq.length * 3 + score) % 4);
                pos = 0;
                score += 100;
                message = `Harmony matched! Level ${seq.length - 2} · Score ${score}.`;
            } else {
                message = `Clean tone! Next pad (${pos + 1}/${seq.length}).`;
            }
            draw();
            return true;
        }
        over = true; message = `Off key! Final score ${score}.`;
        draw();
        return false;
    }

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Ended' : `Len ${seq.length}`; },
        get over() { return over; },
        get expected() { return seq[pos]; },
        get message() { return message; },
        press,
        key(k, playBeep) {
            const n = Number(k);
            if (n >= 1 && n <= 4) press(n - 1, playBeep);
        },
        draw,
        mount(host, { playBeep }) {
            canvas = document.createElement('canvas'); canvas.width = 320; canvas.height = 200;
            pen = canvas.getContext('2d');
            canvas.addEventListener('pointerdown', (e) => {
                const box = canvas.getBoundingClientRect();
                const px = ((e.clientX - box.left) / box.width) * 320;
                const py = ((e.clientY - box.top) / box.height) * 200;
                if (py < 42) return;
                const col = px < 160 ? 0 : 1;
                const row = py < 114 ? 0 : 1;
                press(row * 2 + col, playBeep);
            });
            host.appendChild(canvas); draw();
        },
    };
}

export const GAME = {
    id: 'atmos-echo',
    system: 'oric',
    name: 'Atmos Echo',
    tagline: 'Oric Atmos style: repeat bright AY-3-8912 three-channel chord sequences.',
    games: { a: 'Standard Tempo', b: 'Bonus Rounds' },
    how: [
        'Follow the glowing numbered sequence along the top bar.',
        'Click the matching coloured pads (or press keys 1–4) in exact order.',
        'Original open-source game crafted for the 1984 Oric Atmos exhibit.',
    ],
    controls: 'Keys 1–4 or click the four tone pads directly.',
    about: '100% original open-source tribute to 1984 Oric Atmos AY-3-8912 sound programming.',
    create: createAtmosEcho,
};
