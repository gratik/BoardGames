// Metronome Polyrhythm (metronome-beat) — 1815 Johann Maelzel spring-wound pyramid metronome (#311).
export function createMetronomeBeat({ mode = 'a' } = {}) {
    const targetBpm = mode === 'b' ? 108 : 84;
    const beatSec = 60 / targetBpm;
    const totalTaps = 8;
    let phase = 0;
    let score = 0;
    let taps = 0;
    let lastTap = null;
    let clock = 0;
    let over = false;
    let message = `Lock onto ${targetBpm} BPM! Tap the Beat button on every pendulum swing.`;

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Done' : `Beat ${taps}/${totalTaps}`; },
        get over() { return over; },
        get bpm() { return targetBpm; },
        get angle() { return Math.sin(phase * Math.PI) * 28; },
        get message() { return message; },
        tap() {
            if (over) return;
            taps++;
            if (lastTap === null) {
                lastTap = clock;
                score += 100;
                message = `Downbeat locked! Keep tapping at ${targetBpm} BPM.`;
            } else {
                const gap = clock - lastTap;
                lastTap = clock;
                const err = Math.abs(gap - beatSec);
                const pts = Math.max(0, Math.round(150 - err * 320));
                score += pts;
                message = `Gap ${(gap * 1000).toFixed(0)}ms (target ${(beatSec * 1000).toFixed(0)}ms) · +${pts}`;
            }
            if (taps >= totalTaps) { over = true; message += ` Final score ${score}.`; }
        },
        step(dt, playTick) {
            if (over) return false;
            const prevBeat = Math.floor(phase);
            clock += dt;
            phase += dt / beatSec;
            if (Math.floor(phase) !== prevBeat) {
                const accent = Math.floor(phase) % (mode === 'b' ? 3 : 4) === 0;
                playTick?.(accent ? 1050 : 680, 0.035);
            }
            return false;
        },
        mount(host, { redraw, playTick }) {
            host.innerHTML = '';
            const label = document.createElement('div');
            label.style.cssText = 'font-family:ui-monospace,monospace;color:#f6d57a;font-size:0.95rem;font-weight:700;';
            label.textContent = `${targetBpm} BPM · ${mode === 'b' ? '3/4 Waltz' : '4/4 March'}`;
            const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
            svg.setAttribute('viewBox', '0 0 180 180');
            svg.setAttribute('width', '180'); svg.setAttribute('height', '180');
            svg.innerHTML = `
                <polygon points="90,14 28,166 152,166" fill="#4a2e16" stroke="#c99b44" stroke-width="4"/>
                <polygon points="90,34 48,154 132,154" fill="#1b120b"/>
                <line id="ck-pend" x1="90" y1="152" x2="90" y2="44" stroke="#f6d57a" stroke-width="5" stroke-linecap="round"/>
                <rect id="ck-wt" x="81" y="72" width="18" height="14" rx="2" fill="#c99b44"/>
                <circle cx="90" cy="152" r="7" fill="#c99b44"/>`;
            const btn = document.createElement('button');
            btn.type = 'button'; btn.className = 'ck-btn primary'; btn.textContent = over ? 'Complete' : '● Tap Beat';
            btn.disabled = over;
            btn.addEventListener('click', () => { playTick?.(940, 0.04); this.tap(); redraw(); });
            host.append(label, svg, btn);
        },
    };
}

export const GAME = {
    id: 'metronome-beat',
    name: 'Metronome Polyrhythm',
    tagline: 'Match the swinging pyramid pendulum weight across 4/4 march and 3/4 waltz meters.',
    games: { a: '84 BPM · 4/4', b: '108 BPM · 3/4' },
    how: [
        'Listen for the accented bell click at the start of every measure.',
        'Tap the Beat button steadily eight times to lock onto the exact BPM gap.',
        'Tight millisecond spacing awards maximum tempo accuracy points.',
    ],
    controls: 'Click Tap Beat on each swing, or press Reset to restart the phrase.',
    about: 'Inspired by Johann Maelzel’s 1815 patented wooden pyramid spring-wound metronome.',
    create: createMetronomeBeat,
};
