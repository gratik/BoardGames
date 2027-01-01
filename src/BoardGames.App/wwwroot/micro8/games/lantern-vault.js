// Lantern Vault (Oric Atmos, 1984 style) — single-screen key & switch castle puzzle (B-549).
export function createLanternVault({ mode = 'a' } = {}) {
    const W = 320, H = 200;
    let switches = mode === 'b' ? [false, true, false, true] : [false, false, false, false];
    let score = 0, over = false, pen = null;
    let message = 'Toggle all four vault torches amber to unlock the Oric castle gate!';
    function draw() {
        if (!pen) return;
        pen.fillStyle = '#0c0612'; pen.fillRect(0, 0, W, H);
        switches.forEach((on, i) => {
            const sx = 34 + i * 68;
            pen.fillStyle = on ? '#fbbf24' : '#334155'; pen.fillRect(sx, 72, 48, 56);
            pen.fillStyle = on ? '#110715' : '#e2e8f0'; pen.font = 'bold 16px ui-monospace,monospace';
            pen.fillText(on ? 'ON' : 'OFF', sx + 10, 106);
        });
    }
    function flip(i, playBeep) {
        if (over || i < 0 || i >= 4) return false;
        switches[i] = !switches[i];
        if (mode === 'b' && i + 1 < 4) switches[i + 1] = !switches[i + 1];
        score += 40; playBeep?.(switches[i] ? 700 : 400, 0.06);
        if (switches.every(Boolean)) { over = true; score += 250; message = `Vault unlocked! Score ${score}.`; }
        draw(); return true;
    }
    return {
        get score() { return score; }, get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Open' : `${switches.filter(Boolean).length}/4 lit`; },
        get over() { return over; }, get message() { return message; },
        flip, key(k, pb) { const n = Number(k); if (n >= 1 && n <= 4) flip(n - 1, pb); }, draw,
        mount(host, { playBeep }) {
            const c = document.createElement('canvas'); c.width = W; c.height = H; pen = c.getContext('2d');
            c.addEventListener('pointerdown', (e) => { const b = c.getBoundingClientRect(); flip(Math.floor((((e.clientX - b.left) / b.width) * W - 34) / 68), playBeep); });
            host.appendChild(c); draw();
        },
    };
}
export const GAME = {
    id: 'lantern-vault', system: 'oric', name: 'Lantern Vault',
    tagline: 'Oric Atmos style: flip all four torch switches to open the crimson castle gate.',
    games: { a: 'Single Flip', b: 'Linked Pair' },
    how: ['Click any torch switch (or press 1–4) to flip it ON/OFF.', 'Light all four amber switches simultaneously to unbolt the gate.', 'Original open-source Oric Atmos museum game.'],
    controls: 'Keys 1–4 or click switches directly.',
    about: '100% original open-source tribute to 1984 Oric Atmos switch-room adventures.',
    create: createLanternVault,
};
