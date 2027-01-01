// Pokey Drop (Atari 800XL, 1983 style) — four-voice falling-note catcher (B-560).
export function createPokeyDrop({ mode = 'a' } = {}) {
    const W = 320, H = 200;
    const COLS = ['#ef4444', '#f59e0b', '#22c55e', '#38bdf8'];
    const FREQS = [261.6, 329.6, 392.0, 523.3];
    let lane = 1, score = 0, misses = 0, over = false, noteCount = 0;
    let noteLane = 2, noteY = 24;
    let pen = null;
    let message = 'Catch falling 4-channel POKEY notes across lanes 1–4!';
    function draw() {
        if (!pen) return;
        pen.fillStyle = '#120b05';
        pen.fillRect(0, 0, W, H);
        // Four warm vertical synth lanes
        for (let i = 0; i < 4; i++) {
            const x = 40 + i * 62;
            pen.fillStyle = i === lane ? 'rgba(251, 191, 36, 0.16)' : 'rgba(255,255,255,0.04)';
            pen.fillRect(x, 20, 54, H - 36);
            pen.strokeStyle = COLS[i];
            pen.lineWidth = i === lane ? 2.5 : 1;
            pen.strokeRect(x, 20, 54, H - 36);
            // Key label
            pen.fillStyle = '#fde68a';
            pen.font = 'bold 10px monospace';
            pen.fillText(`CH ${i + 1}`, x + 15, 34);
        }
        // Falling note brick
        const nx = 40 + noteLane * 62;
        pen.fillStyle = COLS[noteLane];
        pen.fillRect(nx + 6, noteY, 42, 18);
        pen.fillStyle = '#fffbeb';
        pen.fillRect(nx + 12, noteY + 4, 30, 4);
        // Catcher bar
        const cx = 40 + lane * 62;
        pen.fillStyle = '#fde68a';
        pen.fillRect(cx + 2, 166, 50, 10);
        pen.fillStyle = '#fb923c';
        pen.fillRect(cx + 6, 168, 42, 6);
        pen.fillStyle = '#fef3c7';
        pen.font = 'bold 10px monospace';
        pen.fillText(`SCORE ${score}`, 10, 14);
        pen.fillText(`MISS ${misses}/3`, 250, 14);
    }
    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Done' : `Miss ${misses}/3`; },
        get over() { return over; },
        get message() { return message; },
        setLane(i, playBeep) {
            if (over) return;
            lane = Math.max(0, Math.min(3, i));
            playBeep?.(FREQS[lane] * 0.5, 0.03);
            draw();
        },
        key(k, playBeep) {
            if (k === 'ArrowLeft') this.setLane(lane - 1, playBeep);
            if (k === 'ArrowRight') this.setLane(lane + 1, playBeep);
            if (['1', '2', '3', '4'].includes(k)) this.setLane(Number(k) - 1, playBeep);
        },
        step(dt, playBeep) {
            if (over) return;
            const spd = (mode === 'b' ? 115 : 80) + noteCount * 3;
            noteY += spd * dt;
            if (noteY >= 158) {
                if (lane === noteLane) {
                    noteCount += 1; score += 80;
                    playBeep?.(FREQS[noteLane], 0.09);
                    message = `Voice CH${noteLane + 1} caught! Score ${score}.`;
                } else {
                    misses += 1;
                    playBeep?.(150, 0.14);
                    message = `Missed note (${misses}/3).`;
                    if (misses >= 3) {
                        over = true;
                        message = `Session over! Caught ${noteCount} notes (${score} pts).`;
                    }
                }
                noteY = 24;
                noteLane = (noteLane + 1 + (noteCount % 3)) % 4;
            }
            draw();
        },
        draw,
        mount(host) {
            const c = document.createElement('canvas'); c.width = W; c.height = H; pen = c.getContext('2d');
            c.addEventListener('pointerdown', (e) => {
                const b = c.getBoundingClientRect();
                const px = (e.clientX - b.left) / b.width * W;
                this.setLane(Math.floor((px - 40) / 62));
            });
            host.appendChild(c); draw();
        },
    };
}

export const GAME = {
    id: 'pokey-drop', system: 'atari800xl', name: 'Pokey Drop',
    tagline: 'Atari 800XL style: catch falling four-channel POKEY synthesizer notes.',
    games: { a: '100 BPM', b: '140 BPM' },
    how: ['Press keys 1–4, ←/→, or tap a channel lane to slide the brass catcher.', 'Match each descending chord tone before it drops off the register.', 'Original open-source Atari 800XL museum game.'],
    controls: 'Keys 1–4, ← / → arrows, or tap any lane.',
    about: '100% original open-source tribute to the Atari 800XL’s four-voice POKEY sound chip.',
    create: createPokeyDrop,
};
