// Chess Clock Duel (chess-tempo) — 1883 Thomas Bright Wilson tumbling twin clock (#310).
export function createChessTempo({ mode = 'a' } = {}) {
    const startSec = mode === 'b' ? 15 : 25;
    let times = [startSec, startSec];
    let turn = -1; // -1 idle, 0 white, 1 black
    let moves = 0;
    let over = false;
    let message = 'Hit White’s button to start alternating twin clock levers.';

    function fmt(s) { return `${Math.max(0, s).toFixed(1)}s`; }

    return {
        get score() { return moves * 50; },
        get scoreLabel() { return 'Plies'; },
        get roundLabel() { return over ? 'Flag fell' : turn === -1 ? 'Ready' : turn === 0 ? 'White tick' : 'Black tick'; },
        get over() { return over; },
        get times() { return times; },
        get turn() { return turn; },
        get message() { return message; },
        press(side) {
            if (over) return;
            if (turn === -1) { turn = side === 0 ? 1 : 0; moves++; message = 'Keep both flags up! Tap the active brass button.'; return; }
            if (side !== turn) return;
            moves++;
            if (mode === 'a') times[side] = Math.min(startSec + 5, times[side] + 1.0);
            turn = 1 - turn;
            message = `Ply ${moves} — ${turn === 0 ? 'White' : 'Black'} clock running!`;
        },
        step(dt) {
            if (over || turn === -1) return false;
            times[turn] -= dt;
            if (times[turn] <= 0) {
                times[turn] = 0;
                over = true;
                message = `${turn === 0 ? 'White' : 'Black'} flag fell after ${moves} plies!`;
                return true;
            }
            return false;
        },
        mount(host, { redraw, playTick }) {
            host.innerHTML = '';
            const grid = document.createElement('div');
            grid.className = 'ck-dual';
            ['White', 'Black'].forEach((label, idx) => {
                const box = document.createElement('button');
                box.type = 'button';
                box.className = `ck-clock-box${turn === idx ? ' is-turn' : ''}`;
                box.innerHTML = `<div style="font-size:0.78rem;color:#c99b44;font-weight:700;letter-spacing:0.1em;">${label.toUpperCase()}</div>
                    <div class="ck-readout" style="font-size:1.75rem;">${fmt(times[idx])}</div>`;
                box.addEventListener('click', () => { playTick?.(idx === 0 ? 740 : 540, 0.04); this.press(idx); redraw(); });
                grid.appendChild(box);
            });
            host.appendChild(grid);
        },
    };
}

export const GAME = {
    id: 'chess-tempo',
    name: 'Chess Clock Duel',
    tagline: 'Alternate twin mechanical brass levers before either side’s red flag falls.',
    games: { a: '+1s Increment', b: 'Sudden Death' },
    how: [
        'Tap either side to begin, then alternate tapping the glowing active clock box.',
        'Increment mode adds +1.0 second to your own dial on every legal lever press.',
        'Play solo rhythmically or duel a friend beside you on opposite sides of the keyboard.',
    ],
    controls: 'Click the highlighted clock box (or press Reset to wind both springs).',
    about: 'Inspired by Thomas Bright Wilson’s 1883 Manchester tumbling mechanical chess clock.',
    create: createChessTempo,
};
