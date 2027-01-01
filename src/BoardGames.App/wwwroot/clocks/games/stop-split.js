// Stopwatch Split (stop-split) — 1821 Nicolas Rieussec mechanical ink chronograph (#309).
export function createStopSplit({ mode = 'a', rng = Math.random } = {}) {
    const total = 5;
    let target = +(2 + Math.floor(rng() * 35) / 10).toFixed(1);
    let elapsed = 0;
    let running = false;
    let round = 1;
    let score = 0;
    let over = false;
    let message = `Press Start, then hit Stop right at ${target.toFixed(1)}s!`;

    function nextTarget() {
        target = +(mode === 'b' ? 3 + Math.floor(rng() * 45) / 10 : 1.5 + Math.floor(rng() * 25) / 10).toFixed(1);
    }

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Done' : `Lap ${round}/${total}`; },
        get over() { return over; },
        get target() { return target; },
        get elapsed() { return elapsed; },
        get running() { return running; },
        get message() { return message; },
        toggle() {
            if (over) return;
            if (!running) { elapsed = 0; running = true; message = `Stop the flyback needle at ${target.toFixed(1)}s!`; return; }
            running = false;
            const err = Math.abs(elapsed - target);
            const pts = Math.max(0, Math.round(200 - err * 250));
            score += pts;
            message = `Stopped at ${elapsed.toFixed(2)}s (off by ${err.toFixed(2)}s) · +${pts}`;
            if (round >= total) { over = true; message += ` Final ${score}.`; }
            else { round++; nextTarget(); }
        },
        step(dt) {
            if (!running || over) return false;
            elapsed += dt;
            if (mode === 'b' && elapsed > target + 2.5) { this.toggle(); return true; }
            return false;
        },
        mount(host, { redraw, playTick }) {
            host.innerHTML = '';
            const readout = document.createElement('div');
            readout.className = 'ck-readout';
            const blind = running && mode === 'b' && elapsed > target * 0.45;
            readout.textContent = blind ? '?.??s' : `${elapsed.toFixed(2)}s`;
            const hint = document.createElement('div');
            hint.style.cssText = 'font-family:ui-monospace,monospace;color:#f6d57a;font-size:0.9rem;';
            hint.textContent = `Target split: ${target.toFixed(1)}s`;
            const btn = document.createElement('button');
            btn.type = 'button';
            btn.className = 'ck-btn primary';
            btn.textContent = over ? 'Finished' : running ? '■ Stop Flyback' : '▶ Start Split';
            btn.disabled = over;
            btn.addEventListener('click', () => { playTick?.(running ? 1120 : 620, 0.05); this.toggle(); redraw(); });
            host.append(hint, readout, btn);
        },
    };
}

export const GAME = {
    id: 'stop-split',
    name: 'Stopwatch Split',
    tagline: 'Trigger the mechanical flyback needle on exact tenths-of-a-second splits.',
    games: { a: 'Visible Dial', b: 'Blind Finish' },
    how: [
        'Check the target split shown above the chronograph readout.',
        'Click Start Split, watch the seconds climb, and hit Stop Flyback right on target.',
        'Blind Finish hides the digits halfway through so you must count by internal tempo.',
    ],
    controls: 'Click Start / Stop Flyback or press Reset for a new 5-lap series.',
    about: 'Inspired by Nicolas Rieussec’s 1821 mechanical ink chronograph built for horse timing.',
    create: createStopSplit,
};
