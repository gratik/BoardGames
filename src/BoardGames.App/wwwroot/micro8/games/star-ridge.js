// Star Ridge (Atari 800XL, 1983 style) — horizon-tilting perspective trench dodge (B-559).
export function createStarRidge({ mode = 'a' } = {}) {
    const W = 320, H = 200;
    let lane = 1, score = 0, over = false, depth = 0, passed = 0;
    let gateLane = 1, gateZ = 0.2;
    let pen = null;
    let message = 'Shift ←/→ across the three ridge lanes to thread glowing horizon gates!';
    function laneX(l, z) {
        const spread = 18 + z * 110;
        return 160 + (l - 1) * spread;
    }
    function draw() {
        if (!pen) return;
        const sky = pen.createLinearGradient(0, 0, 0, 86);
        sky.addColorStop(0, '#09060f');
        sky.addColorStop(1, '#431407');
        pen.fillStyle = sky;
        pen.fillRect(0, 0, W, 86);
        // Starfield
        pen.fillStyle = '#fef3c7';
        for (let i = 0; i < 24; i++) {
            pen.fillRect((i * 53 + Math.floor(depth * 4)) % W, (i * 29) % 72, 2, 2);
        }
        // Ground horizon
        const gnd = pen.createLinearGradient(0, 86, 0, H);
        gnd.addColorStop(0, '#7c2d12');
        gnd.addColorStop(1, '#1c1008');
        pen.fillStyle = gnd;
        pen.fillRect(0, 86, W, H - 86);
        // Perspective ridge lines
        pen.strokeStyle = '#fb923c';
        pen.lineWidth = 1.5;
        const tilt = (lane - 1) * -10;
        for (let i = -2; i <= 2; i++) {
            pen.beginPath();
            pen.moveTo(160 + tilt + i * 16, 86);
            pen.lineTo(160 + i * 96, H);
            pen.stroke();
        }
        // Scrolling scan horizon ribs
        for (let r = 0; r < 6; r++) {
            const z = ((r / 6) + depth * 0.6) % 1;
            const y = 86 + z * z * (H - 86);
            pen.strokeStyle = `rgba(253, 186, 116, ${0.25 + z * 0.5})`;
            pen.beginPath(); pen.moveTo(0, y); pen.lineTo(W, y); pen.stroke();
        }
        // Incoming barrier leaving open gate at gateLane
        const gy = 86 + gateZ * gateZ * (H - 86);
        const bw = 20 + gateZ * 90;
        const bh = 10 + gateZ * 26;
        for (let l = 0; l < 3; l++) {
            const bx = laneX(l, gateZ) + tilt * (1 - gateZ);
            if (l === gateLane) {
                pen.strokeStyle = '#4ade80';
                pen.lineWidth = 2;
                pen.strokeRect(bx - bw / 2, gy - bh, bw, bh);
            } else {
                pen.fillStyle = '#f59e0b';
                pen.fillRect(bx - bw / 2, gy - bh, bw, bh);
                pen.strokeStyle = '#fef3c7';
                pen.lineWidth = 1.5;
                pen.strokeRect(bx - bw / 2, gy - bh, bw, bh);
            }
        }
        // Player craft
        const px = laneX(lane, 0.92);
        pen.fillStyle = '#fef3c7';
        pen.beginPath(); pen.moveTo(px, 166); pen.lineTo(px + 20, 188); pen.lineTo(px - 20, 188); pen.closePath(); pen.fill();
        pen.fillStyle = '#38bdf8';
        pen.fillRect(px - 6, 178, 12, 5);
        pen.fillStyle = '#fde68a';
        pen.font = 'bold 11px monospace';
        pen.fillText(`GATES ${passed}`, 10, 18);
    }
    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Impact' : `Gates ${passed}`; },
        get over() { return over; },
        get message() { return message; },
        shift(d) {
            if (over) return;
            lane = Math.max(0, Math.min(2, lane + d));
            draw();
        },
        key(k) {
            if (k === 'ArrowLeft' || k === 'a') this.shift(-1);
            if (k === 'ArrowRight' || k === 'd') this.shift(1);
        },
        step(dt, playBeep) {
            if (over) return;
            const spd = mode === 'b' ? 0.62 : 0.44;
            depth += dt * 1.4;
            gateZ += spd * dt;
            if (gateZ >= 0.95) {
                if (lane === gateLane) {
                    passed += 1; score += 100;
                    gateZ = 0.08;
                    gateLane = (gateLane + 1 + (passed % 2)) % 3;
                    message = `Gate ${passed} cleared!`;
                    playBeep?.(660, 0.07);
                } else {
                    over = true;
                    message = `Crashed into ridge barrier! Cleared ${passed} gates.`;
                    playBeep?.(140, 0.22);
                }
            }
            draw();
        },
        draw,
        mount(host) {
            const c = document.createElement('canvas'); c.width = W; c.height = H; pen = c.getContext('2d');
            c.addEventListener('pointerdown', (e) => {
                const b = c.getBoundingClientRect();
                this.shift((e.clientX - b.left) < b.width / 2 ? -1 : 1);
            });
            host.appendChild(c); draw();
        },
    };
}

export const GAME = {
    id: 'star-ridge', system: 'atari800xl', name: 'Star Ridge',
    tagline: 'Atari 800XL style: thread glowing horizon gates down a tilting amber trench.',
    games: { a: 'Ridge Run', b: 'Overdrive' },
    how: ['Shift ← / → (or tap left/right CRT) into the green open gate frame.', 'Avoid solid amber ridge barriers closing from the horizon.', 'Original open-source Atari 800XL museum game.'],
    controls: '← / → arrows or tap left/right halves.',
    about: '100% original open-source tribute to 1983 Atari 800XL GTIA perspective horizon racers.',
    create: createStarRidge,
};
