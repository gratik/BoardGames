// Teletext Quiz (BBC Micro Model B, 1981 Mode-7 style) — 100% original teletext trivia round (B-544).
const QUES = [
    { q: 'CPU powering the 1981 BBC Micro Model B?', opts: ['MOS 6502A', 'Z80A', 'MC68000', 'Intel 8086'], a: 'MOS 6502A' },
    { q: 'Which iconic graphics mode powered Ceefax pages?', opts: ['Mode 7', 'Mode 0', 'Mode 4', 'Mode 2'], a: 'Mode 7' },
    { q: 'Colour of the BBC Micro top function keys f0–f9?', opts: ['Bright Red', 'Emerald', 'Cobalt', 'Cream'], a: 'Bright Red' },
    { q: 'What famous processor grew out of Acorn R&D?', opts: ['ARM', 'SPARC', 'MIPS', 'PowerPC'], a: 'ARM' },
    { q: 'Standard RAM fitted inside the BBC Micro Model B?', opts: ['32 KB', '4 KB', '128 KB', '256 KB'], a: '32 KB' },
];

export function createTeletextQuiz({ mode = 'a' } = {}) {
    let idx = 0, score = 0, over = false;
    let canvas = null, pen = null;
    let message = 'Answer Mode-7 teletext trivia! Tap 1–4 or click an answer box.';

    function draw() {
        if (!pen) return;
        const W = 320, H = 200;
        const cur = QUES[idx] ?? QUES[0];
        pen.fillStyle = '#000000'; pen.fillRect(0, 0, W, H);
        pen.fillStyle = '#2563eb'; pen.fillRect(8, 8, W - 16, 26);
        pen.fillStyle = '#facc15'; pen.font = 'bold 14px ui-monospace,monospace';
        pen.fillText(`P.${101 + idx}  TELETEXT QUIZ`, 18, 26);
        pen.fillStyle = '#22d3ee'; pen.font = 'bold 11px ui-monospace,monospace';
        const words = cur.q.split(' ');
        let line = '', y = 58;
        for (const w of words) {
            if ((line + w).length > 34) { pen.fillText(line, 16, y); line = w + ' '; y += 16; }
            else line += w + ' ';
        }
        pen.fillText(line, 16, y);
        cur.opts.forEach((opt, i) => {
            const by = 98 + i * 24;
            pen.fillStyle = i % 2 === 0 ? '#1e293b' : '#0f172a';
            pen.fillRect(14, by - 14, W - 28, 20);
            pen.fillStyle = '#4ade80';
            pen.fillText(`${i + 1}. ${opt}`, 22, by);
        });
    }

    function answer(choice, playBeep) {
        if (over) return false;
        const cur = QUES[idx];
        const ok = choice === cur.a;
        if (ok) { score += mode === 'b' ? 200 : 120; message = `CORRECT! ${cur.a}.`; playBeep?.(780, 0.08); }
        else { message = `Answer was ${cur.a}.`; playBeep?.(220, 0.12); }
        if (idx + 1 >= QUES.length) { over = true; message += ` Final ${score}.`; }
        else idx++;
        draw();
        return ok;
    }

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Off Air' : `P.${101 + idx}`; },
        get over() { return over; },
        get current() { return QUES[idx]; },
        get message() { return message; },
        answer,
        key(k, playBeep) {
            const n = Number(k);
            if (n >= 1 && n <= 4) answer(QUES[idx].opts[n - 1], playBeep);
        },
        draw,
        mount(host, { playBeep }) {
            canvas = document.createElement('canvas'); canvas.width = 320; canvas.height = 200;
            pen = canvas.getContext('2d');
            canvas.addEventListener('pointerdown', (e) => {
                const box = canvas.getBoundingClientRect();
                const py = ((e.clientY - box.top) / box.height) * 200;
                const row = Math.floor((py - 84) / 24);
                if (row >= 0 && row < 4) answer(QUES[idx].opts[row], playBeep);
            });
            host.appendChild(canvas); draw();
        },
    };
}

export const GAME = {
    id: 'teletext-quiz',
    system: 'bbc',
    name: 'Teletext Quiz',
    tagline: 'BBC Micro Mode-7 style: blocky primary-colour teletext trivia speed round.',
    games: { a: 'Standard', b: 'Bonus Points' },
    how: [
        'Read each cyan question rendered inside the classic 40×25 teletext frame.',
        'Click any answer bar (or press keys 1–4) to lock your reply.',
        'Original open-source game crafted for the 1981 BBC Micro exhibit.',
    ],
    controls: 'Keys 1–4 or click an answer row on the teletext screen.',
    about: '100% original open-source tribute to 1981 BBC Micro Mode 7 teletext broadcasts.',
    create: createTeletextQuiz,
};
