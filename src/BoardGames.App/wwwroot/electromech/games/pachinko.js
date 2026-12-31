// Pachinko (#175): Vertical brass-pin cabinet with tulip catchers and center jackpot chute.
const W = 480;
const H = 600;

function makePins() {
    const pins = [];
    for (let row = 0; row < 8; row++) {
        const y = 148 + row * 46;
        const count = row % 2 === 0 ? 7 : 6;
        const startX = row % 2 === 0 ? 78 : 108;
        for (let i = 0; i < count; i++) {
            pins.push({ x: startX + i * 54, y, r: 6 });
        }
    }
    return pins;
}

const PINS = makePins();
const POCKETS = [
    { x: 96, y: 540, w: 64, pts: 30, label: '30', color: '#3b73b5' },
    { x: 184, y: 540, w: 68, pts: 60, label: '60', color: '#2b8a63' },
    { x: 240, y: 318, w: 54, pts: 250, label: 'JACKPOT', color: '#f3cb60', tulip: true },
    { x: 296, y: 540, w: 68, pts: 60, label: '60', color: '#2b8a63' },
    { x: 384, y: 540, w: 64, pts: 30, label: '30', color: '#3b73b5' },
];

export const GAME = {
    id: 'pachinko',
    name: 'Pachinko',
    tagline: 'Dial the spring tension and fire steel marbles through a forest of brass pins into the tulip jackpot.',
    games: { a: '15 Balls', b: '25 Balls' },
    labels: { left: 'Less ◀', fire: 'Launch', right: 'More ▶' },
    how: [
        'Adjust launch spring tension with Left/Right (aims higher or lower across the upper arch).',
        'Press Launch or Space to fire a steel ball into the brass nail forest.',
        'Land inside the glowing center tulip chute for 250 points and 2 bonus balls!',
    ],
    scores: 'Center Tulip Jackpot 250 (+2 balls) · Green chutes 60 · Blue chutes 30 · Bottom return 10.',
    controls: '← / → spring tension · Space / Launch fires · P pauses.',
    about: 'An original homage to classic mechanical vertical pin-parlour cabinets.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const g = {
            score: 0,
            over: false,
            ballsLeft: mode === 'b' ? 25 : 15,
            tension: 0.62,
            balls: [],
            tulipOpen: true,
            tulipTimer: 0,
            flash: 0,
            flashText: '',
            moveLeft: false,
            moveRight: false,
            sounds: [],
            get counterLabel() { return 'Balls'; },
            get counter() { return this.ballsLeft; },
            hold(btn, down) {
                if (btn === 'left') this.moveLeft = down;
                if (btn === 'right') this.moveRight = down;
                if (btn === 'fire' && down) this.fire();
            },
            press(btn) {
                if (btn === 'fire') this.fire();
            },
            pointer(nx, _ny, _down, event) {
                this.tension = Math.max(0.28, Math.min(0.98, 0.28 + nx * 0.70));
                if (event === 'down') this.fire();
            },
            fire() {
                if (this.over || this.ballsLeft <= 0 || this.balls.length >= 6) return;
                this.ballsLeft--;
                const speed = 430 + this.tension * 420;
                this.balls.push({
                    x: W - 26,
                    y: 480,
                    vx: -speed * 0.20 + (rng() - 0.5) * 18,
                    vy: -speed,
                    r: 9,
                });
                this.sounds.push('solenoid');
            },
            tick(dt) {
                if (this.over) return;
                if (this.flash > 0) this.flash = Math.max(0, this.flash - dt);
                this.tulipTimer += dt;
                if (this.tulipTimer >= 2.2) {
                    this.tulipTimer = 0;
                    this.tulipOpen = !this.tulipOpen;
                }
                if (this.moveLeft) this.tension = Math.max(0.28, this.tension - 0.65 * dt);
                if (this.moveRight) this.tension = Math.min(0.98, this.tension + 0.65 * dt);

                const alive = [];
                for (const b of this.balls) {
                    b.vy += 680 * dt;
                    b.x += b.vx * dt;
                    b.y += b.vy * dt;

                    // Outer glass & brass walls
                    if (b.x < 34) { b.x = 34; b.vx = Math.abs(b.vx) * 0.72; }
                    if (b.x > W - 20) { b.x = W - 20; b.vx = -Math.abs(b.vx) * 0.72; }
                    // Top curved deflector arch
                    if (b.y < 110) {
                        const dx = b.x - 240;
                        const dy = b.y - 250;
                        const dist = Math.hypot(dx, dy);
                        const archR = 205;
                        if (dist > archR && dist > 0) {
                            const nx = dx / dist, ny = dy / dist;
                            b.x = 240 + nx * archR;
                            b.y = 250 + ny * archR;
                            const vn = b.vx * nx + b.vy * ny;
                            b.vx -= 1.68 * vn * nx;
                            b.vy -= 1.68 * vn * ny;
                            this.sounds.push('clink');
                        }
                    }

                    // Brass pin collisions
                    for (const pin of PINS) {
                        const dx = b.x - pin.x;
                        const dy = b.y - pin.y;
                        const dist = Math.hypot(dx, dy);
                        const minD = b.r + pin.r;
                        if (dist < minD && dist > 0.001) {
                            const nx = dx / dist, ny = dy / dist;
                            b.x = pin.x + nx * minD;
                            b.y = pin.y + ny * minD;
                            const vn = b.vx * nx + b.vy * ny;
                            if (vn < 0) {
                                b.vx -= 1.62 * vn * nx;
                                b.vy -= 1.62 * vn * ny;
                                b.vx += (rng() - 0.5) * 28;
                                this.sounds.push('clink');
                            }
                        }
                    }

                    // Center tulip jackpot catcher
                    const tulip = POCKETS[2];
                    const tulipR = this.tulipOpen ? 28 : 16;
                    if (Math.hypot(b.x - tulip.x, b.y - tulip.y) <= tulipR) {
                        this.score += tulip.pts;
                        this.ballsLeft += 2;
                        this.flash = 1.2;
                        this.flashText = 'JACKPOT +250!';
                        this.sounds.push('jackpot');
                        continue;
                    }

                    if (b.y >= 546) {
                        let awarded = 10;
                        for (const p of POCKETS) {
                            if (p.tulip) continue;
                            if (Math.abs(b.x - p.x) <= p.w / 2) {
                                awarded = p.pts;
                                break;
                            }
                        }
                        this.score += awarded;
                        this.flash = 0.7;
                        this.flashText = `+${awarded}`;
                        this.sounds.push(awarded >= 60 ? 'chime' : 'drop');
                        continue;
                    }
                    alive.push(b);
                }
                this.balls = alive;
                if (this.ballsLeft <= 0 && this.balls.length === 0) {
                    this.over = true;
                    this.sounds.push('over');
                }
            },
            draw(ctx) {
                const bg = ctx.createLinearGradient(0, 0, 0, H);
                bg.addColorStop(0, '#133b2e');
                bg.addColorStop(0.55, '#19503d');
                bg.addColorStop(1, '#0d261e');
                ctx.fillStyle = bg;
                ctx.fillRect(0, 0, W, H);

                // Ornate brass arch frame
                ctx.strokeStyle = '#d4a64a';
                ctx.lineWidth = 6;
                ctx.beginPath();
                ctx.arc(240, 250, 212, Math.PI, 0, false);
                ctx.lineTo(W - 14, 570);
                ctx.lineTo(28, 570);
                ctx.closePath();
                ctx.stroke();

                // Decorative sunburst rays behind tulip
                ctx.save();
                ctx.translate(240, 318);
                ctx.strokeStyle = 'rgba(243,210,128,0.12)';
                ctx.lineWidth = 8;
                for (let i = 0; i < 12; i++) {
                    const a = (i / 12) * Math.PI * 2;
                    ctx.beginPath();
                    ctx.moveTo(0, 0);
                    ctx.lineTo(Math.cos(a) * 190, Math.sin(a) * 190);
                    ctx.stroke();
                }
                ctx.restore();

                // Brass pins
                for (const pin of PINS) {
                    const grad = ctx.createRadialGradient(pin.x - 2, pin.y - 2, 1, pin.x, pin.y, pin.r);
                    grad.addColorStop(0, '#fff4be');
                    grad.addColorStop(1, '#9b6e19');
                    ctx.fillStyle = grad;
                    ctx.beginPath();
                    ctx.arc(pin.x, pin.y, pin.r, 0, Math.PI * 2);
                    ctx.fill();
                }

                // Center tulip jackpot catcher
                const tulip = POCKETS[2];
                const wing = this.tulipOpen ? 24 : 11;
                ctx.fillStyle = this.tulipOpen ? '#f3cb60' : '#b42a22';
                ctx.beginPath();
                ctx.moveTo(tulip.x - wing, tulip.y - 18);
                ctx.lineTo(tulip.x - 10, tulip.y + 18);
                ctx.lineTo(tulip.x + 10, tulip.y + 18);
                ctx.lineTo(tulip.x + wing, tulip.y - 18);
                ctx.closePath();
                ctx.fill();
                ctx.strokeStyle = '#fff3c4';
                ctx.lineWidth = 2;
                ctx.stroke();
                ctx.fillStyle = '#21130b';
                ctx.font = 'bold 10px ui-monospace, monospace';
                ctx.textAlign = 'center';
                ctx.fillText('250', tulip.x, tulip.y + 4);

                // Lower pockets
                for (const p of POCKETS) {
                    if (p.tulip) continue;
                    ctx.fillStyle = p.color;
                    ctx.fillRect(p.x - p.w / 2, p.y - 10, p.w, 34);
                    ctx.strokeStyle = '#f3d280';
                    ctx.lineWidth = 2;
                    ctx.strokeRect(p.x - p.w / 2, p.y - 10, p.w, 34);
                    ctx.fillStyle = '#fff8e2';
                    ctx.font = 'bold 14px ui-monospace, monospace';
                    ctx.fillText(p.label, p.x, p.y + 12);
                }

                // Tension gauge rail on right side
                ctx.fillStyle = 'rgba(0,0,0,0.45)';
                ctx.fillRect(W - 36, 460, 16, 100);
                ctx.fillStyle = '#f3cb60';
                const h = this.tension * 96;
                ctx.fillRect(W - 34, 558 - h, 12, h);

                // Steel marbles
                for (const b of this.balls) {
                    const grad = ctx.createRadialGradient(b.x - 3, b.y - 3, 1, b.x, b.y, b.r);
                    grad.addColorStop(0, '#ffffff');
                    grad.addColorStop(0.5, '#cbd5e1');
                    grad.addColorStop(1, '#334155');
                    ctx.fillStyle = grad;
                    ctx.beginPath();
                    ctx.arc(b.x, b.y, b.r, 0, Math.PI * 2);
                    ctx.fill();
                }

                if (this.flash > 0) {
                    ctx.fillStyle = '#ffe9a8';
                    ctx.font = 'bold 26px Georgia, serif';
                    ctx.textAlign = 'center';
                    ctx.fillText(this.flashText, 240, 102);
                }
            },
        };
        return g;
    },
};
