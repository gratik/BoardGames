// Owl Cipher (BBC Micro Model B, 1981 style) — educational BASIC loop puzzle (B-545).
const LOOPS = [
    { code: 'FOR I=1 TO 4: X=X+2: NEXT I', ans: 8, opts: [4, 6, 8, 10] },
    { code: 'FOR I=1 TO 3: X=X*2: NEXT I  (X=1)', ans: 8, opts: [3, 6, 8, 9] },
    { code: 'FOR I=0 TO 4: S=S+I: NEXT I', ans: 10, opts: [6, 8, 10, 15] },
    { code: 'FOR I=1 TO 5 STEP 2: C=C+1: NEXT', ans: 3, opts: [2, 3, 4, 5] },
];
export function createOwlCipher({ mode = 'a' } = {}) {
    let idx = 0, score = 0, over = false, pen = null;
    let message = 'Trace the BBC BASIC loop and pick its final output!';
    function draw() {
        if (!pen) return;
        const cur = LOOPS[idx] ?? LOOPS[0];
        pen.fillStyle = '#050808'; pen.fillRect(0, 0, 320, 200);
        pen.fillStyle = '#f8fafc'; pen.font = 'bold 11px ui-monospace,monospace';
        pen.fillText('>LIST  BBC BASIC V', 14, 24);
        pen.fillStyle = '#fde047'; pen.font = 'bold 12px ui-monospace,monospace';
        pen.fillText(`10 ${cur.code.slice(0, 28)}`, 14, 52);
        if (cur.code.length > 28) pen.fillText(`   ${cur.code.slice(28)}`, 14, 68);
        cur.opts.forEach((v, i) => {
            const by = 98 + i * 24;
            pen.fillStyle = '#1e293b'; pen.fillRect(14, by - 14, 292, 20);
            pen.fillStyle = '#4ade80'; pen.fillText(`${i + 1}. Output = ${v}`, 24, by);
        });
    }
    function pick(val, playBeep) {
        if (over) return false;
        const cur = LOOPS[idx];
        const ok = val === cur.ans;
        if (ok) { score += mode === 'b' ? 200 : 125; message = `RUN OK! Output = ${cur.ans}.`; playBeep?.(720, 0.07); }
        else { message = `Trace gave ${cur.ans}.`; playBeep?.(200, 0.1); }
        if (idx + 1 >= LOOPS.length) { over = true; message += ` Final ${score}.`; } else idx++;
        draw(); return ok;
    }
    return {
        get score() { return score; }, get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Done' : `Line ${idx + 1}/${LOOPS.length}`; },
        get over() { return over; }, get current() { return LOOPS[idx]; }, get message() { return message; },
        pick, key(k, pb) { const n = Number(k); if (n >= 1 && n <= 4) pick(LOOPS[idx].opts[n - 1], pb); }, draw,
        mount(host, { playBeep }) {
            const c = document.createElement('canvas'); c.width = 320; c.height = 200; pen = c.getContext('2d');
            c.addEventListener('pointerdown', (e) => { const b = c.getBoundingClientRect(); const r = Math.floor((((e.clientY - b.top) / b.height) * 200 - 84) / 24); if (r >= 0 && r < 4) pick(LOOPS[idx].opts[r], playBeep); });
            host.appendChild(c); draw();
        },
    };
}
export const GAME = {
    id: 'owl-cipher', system: 'bbc', name: 'Owl Cipher',
    tagline: 'BBC Micro style: trace classic BBC BASIC FOR/NEXT loops to solve the output.',
    games: { a: 'Standard', b: 'Bonus' },
    how: ['Read the numbered BBC BASIC loop at the top of the screen.', 'Keys 1–4 or click the matching final output value.', 'Original open-source BBC Micro museum game.'],
    controls: 'Keys 1–4 or click an output bar.',
    about: '100% original open-source tribute to 1981 British school BBC BASIC education.',
    create: createOwlCipher,
};
