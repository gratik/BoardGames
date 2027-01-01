// Jet Packyard (ZX Spectrum 48K, 1982 style) — fuel-cell rocket pad assembly (B-553).
export function createJetPackyard({ mode = 'a' } = {}) {
    const W = 320, H = 200;
    let cells = 0, px = 80, py = 120, score = 0, over = false, pen = null;
    const goal = mode === 'b' ? 5 : 4;
    let fx = 240, fy = 72;
    let message = 'Carry cyan fuel cells back to the central yellow rocket pad!';
    function draw() {
        if (!pen) return;
        pen.fillStyle = '#06b6d4'; pen.fillRect(0, 0, W, H);
        pen.fillStyle = '#090e1c'; pen.fillRect(8, 8, W - 16, H - 16);
        pen.fillStyle = '#facc15'; pen.fillRect(148, 128 - cells * 12, 24, 36 + cells * 12);
        pen.fillStyle = '#22d3ee'; pen.fillRect(fx - 8, fy - 8, 16, 16);
        pen.fillStyle = '#22c55e'; pen.fillRect(px - 8, py - 8, 16, 16);
    }
    function fly(dx, dy, playBeep) {
        if (over) return;
        px = Math.max(18, Math.min(W - 18, px + dx)); py = Math.max(18, Math.min(H - 18, py + dy));
        if (Math.hypot(px - fx, py - fy) < 22) {
            cells++; score += 150; playBeep?.(780, 0.06);
            fx = 36 + ((score * 47) % (W - 72)); fy = 36 + ((score * 29) % 90);
            message = `Fuel cell loaded (${cells}/${goal})!`;
            if (cells >= goal) { over = true; score += 300; message = `Blast off! Rocket launched · Score ${score}.`; }
        }
        draw();
    }
    return {
        get score() { return score; }, get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Launch!' : `Cells ${cells}/${goal}`; },
        get over() { return over; }, get message() { return message; },
        fly,
        key(k, pb) { if (k === 'ArrowLeft') fly(-20, 0, pb); if (k === 'ArrowRight') fly(20, 0, pb); if (k === 'ArrowUp') fly(0, -20, pb); if (k === 'ArrowDown') fly(0, 20, pb); },
        draw,
        mount(host, { playBeep }) {
            const c = document.createElement('canvas'); c.width = W; c.height = H; pen = c.getContext('2d');
            c.addEventListener('pointerdown', (e) => { const b = c.getBoundingClientRect(); fly(Math.sign(((e.clientX - b.left) / b.width) * W - px) * 20, Math.sign(((e.clientY - b.top) / b.height) * H - py) * 20, playBeep); });
            host.appendChild(c); draw();
        },
    };
}
export const GAME = {
    id: 'jet-packyard', system: 'spectrum', name: 'Jet Packyard',
    tagline: 'ZX Spectrum style: jet around the bright border yard assembling fuel cells on the launchpad.',
    games: { a: '4 Cells', b: '5 Cells' },
    how: ['Fly your green pilot toward each cyan fuel cell.', 'Fill every stage of the yellow rocket to blast off.', 'Original open-source ZX Spectrum museum game.'],
    controls: 'Arrow keys or tap inside the cyan frame.',
    about: '100% original open-source tribute to 1982 ZX Spectrum jetpack assemblers.',
    create: createJetPackyard,
};
