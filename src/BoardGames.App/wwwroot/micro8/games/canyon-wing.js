// Canyon Wing (Atari 800XL, 1983 style) — scrolling sunset valley river rescue flyer (B-558).
export function createCanyonWing({ mode = 'a' } = {}) {
    const W = 320, H = 200;
    let x = 160, scroll = 0, score = 0, over = false, pods = 0;
    let fuel = 100;
    let pen = null;
    let message = 'Pilot ←/→ down the sunset canyon river and rescue stranded beacons!';
    const hazards = [
        { lane: 0.32, y: -20, kind: 'rock' },
        { lane: 0.68, y: 65, kind: 'beacon' },
        { lane: 0.45, y: 120, kind: 'fuel' },
        { lane: 0.58, y: 15, kind: 'rock' },
    ];
    function riverBounds(py) {
        const wave = Math.sin((py + scroll) * 0.025) * 34;
        const half = mode === 'b' ? 68 : 82;
        return [160 + wave - half, 160 + wave + half];
    }
    function draw() {
        if (!pen) return;
        const grad = pen.createLinearGradient(0, 0, 0, H);
        grad.addColorStop(0, '#451a03');
        grad.addColorStop(1, '#78350f');
        pen.fillStyle = grad;
        pen.fillRect(0, 0, W, H);
        for (let y = 0; y < H; y += 8) {
            const [l, r] = riverBounds(y);
            pen.fillStyle = (Math.floor((y + scroll) / 16) % 2 === 0) ? '#0369a1' : '#0284c7';
            pen.fillRect(l, y, r - l, 8);
            pen.fillStyle = '#d97706';
            pen.fillRect(l - 4, y, 4, 8);
            pen.fillRect(r, y, 4, 8);
            pen.fillStyle = '#fef3c7';
            pen.fillRect(l - 6, y, 2, 8);
            pen.fillRect(r + 4, y, 2, 8);
        }
        for (const h of hazards) {
            const [l, r] = riverBounds(h.y);
            const hx = l + (r - l) * h.lane;
            if (h.kind === 'beacon') {
                pen.fillStyle = '#fde68a';
                pen.beginPath(); pen.arc(hx, h.y, 7, 0, Math.PI * 2); pen.fill();
                pen.fillStyle = '#f59e0b';
                pen.fillRect(hx - 2, h.y - 10, 4, 4);
            } else if (h.kind === 'fuel') {
                pen.fillStyle = '#22c55e';
                pen.fillRect(hx - 7, h.y - 7, 14, 14);
                pen.fillStyle = '#ecfccb';
                pen.fillRect(hx - 2, h.y - 5, 4, 10);
            } else {
                pen.fillStyle = '#92400e';
                pen.beginPath(); pen.moveTo(hx, h.y - 9); pen.lineTo(hx + 10, h.y + 8); pen.lineTo(hx - 10, h.y + 8); pen.closePath(); pen.fill();
                pen.strokeStyle = '#fdba74'; pen.lineWidth = 1; pen.stroke();
            }
        }
        // Delta rescue wing
        pen.fillStyle = '#fef3c7';
        pen.beginPath(); pen.moveTo(x, 152); pen.lineTo(x + 13, 174); pen.lineTo(x, 168); pen.lineTo(x - 13, 174); pen.closePath(); pen.fill();
        pen.fillStyle = '#ef4444';
        pen.fillRect(x - 3, 164, 6, 6);
        // HUD
        pen.fillStyle = '#1c1917';
        pen.fillRect(8, 8, 104, 10);
        pen.fillStyle = fuel > 30 ? '#fbbf24' : '#ef4444';
        pen.fillRect(10, 10, Math.max(0, Math.round(fuel)), 6);
        pen.fillStyle = '#1c1917';
        pen.fillRect(244, 7, 68, 13);
        pen.fillStyle = '#fef3c7';
        pen.font = 'bold 10px monospace';
        pen.fillText(`PODS ${pods}`, 250, 17);
    }
    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Down' : `Fuel ${Math.round(fuel)}`; },
        get over() { return over; },
        get message() { return message; },
        steer(dx) { if (!over) x = Math.max(24, Math.min(W - 24, x + dx)); },
        key(k) {
            if (k === 'ArrowLeft' || k === 'a') this.steer(-16);
            if (k === 'ArrowRight' || k === 'd') this.steer(16);
        },
        step(dt, playBeep) {
            if (over) return;
            const spd = mode === 'b' ? 76 : 56;
            scroll += spd * dt;
            fuel -= (mode === 'b' ? 3.8 : 2.4) * dt;
            const [l, r] = riverBounds(164);
            if (x < l + 8 || x > r - 8) {
                over = true;
                message = `Wing clipped the canyon wall! Score ${score}.`;
                playBeep?.(150, 0.2);
                draw();
                return;
            }
            for (const h of hazards) {
                h.y += spd * dt;
                const [hl, hr] = riverBounds(h.y);
                const hx = hl + (hr - hl) * h.lane;
                if (Math.hypot(hx - x, h.y - 164) < 16) {
                    if (h.kind === 'beacon') {
                        pods += 1; score += 150;
                        message = `Beacon rescued! Total ${pods}.`;
                        playBeep?.(720, 0.08);
                        h.y = -24; h.lane = 0.2 + ((score * 17) % 60) / 100;
                    } else if (h.kind === 'fuel') {
                        fuel = Math.min(100, fuel + 28); score += 60;
                        message = 'Fuel raft collected! +28% tank.';
                        playBeep?.(540, 0.06);
                        h.y = -32; h.lane = 0.25 + ((score * 23) % 50) / 100;
                    } else {
                        over = true;
                        message = `Struck canyon boulder! Score ${score}.`;
                        playBeep?.(140, 0.2);
                    }
                } else if (h.y > H + 18) {
                    h.y = -18;
                    h.lane = 0.2 + ((Math.floor(scroll) + score) % 60) / 100;
                }
            }
            score += Math.round(dt * 12);
            if (fuel <= 0) {
                over = true;
                message = `Fuel tank empty! Score ${score}.`;
                playBeep?.(160, 0.2);
            }
            draw();
        },
        draw,
        mount(host) {
            const c = document.createElement('canvas'); c.width = W; c.height = H; pen = c.getContext('2d');
            c.addEventListener('pointerdown', (e) => {
                const b = c.getBoundingClientRect();
                this.steer((e.clientX - b.left) < b.width / 2 ? -22 : 22);
            });
            host.appendChild(c); draw();
        },
    };
}

export const GAME = {
    id: 'canyon-wing', system: 'atari800xl', name: 'Canyon Wing',
    tagline: 'Atari 800XL style: bank down a scrolling sunset canyon river rescuing beacons.',
    games: { a: 'Valley Patrol', b: 'Swift Rapids' },
    how: ['Use ← / → (or tap left/right CRT) to stay inside the blue river channel.', 'Collect golden beacons (+150) and green fuel rafts (+60).', 'Original open-source Atari 800XL museum game.'],
    controls: '← / → arrows or tap left/right halves.',
    about: '100% original open-source tribute to 1983 Atari 800XL vertical scrolling river flyers.',
    create: createCanyonWing,
};
