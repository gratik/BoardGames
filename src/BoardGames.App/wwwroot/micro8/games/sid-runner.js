// Sid Runner (Commodore 64, 1982 style) — multi-lane raster-bar rhythm dodger (B-563).
export function createSidRunner({ mode = 'a' } = {}) {
    const W = 320, H = 200;
    let lane = 1, scroll = 0, score = 0, over = false;
    let barX = 290, gapLane = 2;
    let pen = null;
    let message = 'Hop ↑/↓ across glowing C64 raster lanes to thread every shimmering gate!';
    const RASTERS = ['#4f46e5', '#6366f1', '#818cf8', '#a5b4fc'];
    function draw() {
        if (!pen) return;
        // Classic C64 indigo border + playfield
        pen.fillStyle = '#312e81';
        pen.fillRect(0, 0, W, H);
        pen.fillStyle = '#1e1b4b';
        pen.fillRect(14, 14, W - 28, H - 28);
        // Raster stripe bars scrolling gently behind
        for (let i = 0; i < 4; i++) {
            const y = 30 + i * 38;
            pen.fillStyle = i === lane ? 'rgba(165, 180, 252, 0.25)' : 'rgba(79, 70, 229, 0.14)';
            pen.fillRect(14, y, W - 28, 30);
            pen.fillStyle = RASTERS[i];
            pen.fillRect(14, y + 28, W - 28, 2);
        }
        // Moving raster wall with open gap
        for (let i = 0; i < 4; i++) {
            const y = 30 + i * 38;
            if (i === gapLane) {
                pen.strokeStyle = '#4ade80';
                pen.lineWidth = 2;
                pen.strokeRect(barX, y + 2, 16, 24);
            } else {
                pen.fillStyle = '#f43f5e';
                pen.fillRect(barX, y + 2, 16, 24);
                pen.fillStyle = '#fecdd3';
                pen.fillRect(barX + 2, y + 6, 12, 4);
            }
        }
        // Player sprite
        const py = 30 + lane * 38 + 7;
        pen.fillStyle = '#38bdf8';
        pen.fillRect(46, py, 22, 14);
        pen.fillStyle = '#e0f2fe';
        pen.fillRect(58, py + 3, 8, 5);
        pen.fillStyle = '#a5b4fc';
        pen.font = 'bold 10px monospace';
        pen.fillText(`SID SCORE ${score}`, 20, 26);
    }
    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Crashed' : `Lane ${lane + 1}`; },
        get over() { return over; },
        get message() { return message; },
        shift(d) {
            if (over) return;
            lane = Math.max(0, Math.min(3, lane + d));
            draw();
        },
        key(k) {
            if (k === 'ArrowUp' || k === 'w') this.shift(-1);
            if (k === 'ArrowDown' || k === 's') this.shift(1);
        },
        step(dt, playBeep) {
            if (over) return;
            const spd = (mode === 'b' ? 140 : 100) + Math.min(90, score * 0.05);
            scroll += dt * 40;
            barX -= spd * dt;
            if (barX < 68 && barX > 36) {
                if (lane !== gapLane) {
                    over = true;
                    message = `Hit the raster barrier! Score ${score}.`;
                    playBeep?.(140, 0.22);
                    draw();
                    return;
                }
            }
            if (barX < 20) {
                score += 100;
                barX = W - 26;
                gapLane = (gapLane + 1 + (Math.floor(scroll) % 3)) % 4;
                playBeep?.(440 + gapLane * 80, 0.06);
                message = `Raster bar cleared! Score ${score}.`;
            }
            draw();
        },
        draw,
        mount(host) {
            const c = document.createElement('canvas'); c.width = W; c.height = H; pen = c.getContext('2d');
            c.addEventListener('pointerdown', (e) => {
                const b = c.getBoundingClientRect();
                this.shift((e.clientY - b.top) < b.height / 2 ? -1 : 1);
            });
            host.appendChild(c); draw();
        },
    };
}

export const GAME = {
    id: 'sid-runner', system: 'c64', name: 'Sid Runner',
    tagline: 'Commodore 64 style: hop four indigo raster lanes to thread shimmering bars.',
    games: { a: 'Standard', b: 'Turbo PAL' },
    how: ['Press ↑ / ↓ (or tap upper/lower CRT) to align with the green gap.', 'Each cleared raster wall awards +100 and a rising SID tone.', 'Original open-source Commodore 64 museum game.'],
    controls: '↑ / ↓ arrows or tap upper/lower halves.',
    about: '100% original open-source tribute to 1982 Commodore 64 VIC-II raster bars.',
    create: createSidRunner,
};
