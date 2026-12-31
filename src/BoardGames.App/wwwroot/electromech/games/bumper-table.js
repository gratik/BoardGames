// Bumper Table (#176): 1960s electromechanical chime-reel pinball with twin flippers,
// three glowing pop bumpers, drop targets and bonus multiplier.
const W = 480;
const H = 600;

const BUMPERS = [
    { x: 165, y: 175, r: 28, pts: 100, color: '#e15740' },
    { x: 315, y: 175, r: 28, pts: 100, color: '#f0be4d' },
    { x: 240, y: 268, r: 30, pts: 150, color: '#39a977' },
];

export const GAME = {
    id: 'bumper-table',
    name: 'Bumper Table',
    tagline: 'Work twin electromechanical flippers, light pop bumpers, drop targets, and ring the brass chime reels.',
    games: { a: '3-Ball', b: '2x Bonus' },
    labels: { left: 'Left Flip', fire: 'Plunge', right: 'Right Flip' },
    how: [
        'Press Launch / Space to plunge the steel ball onto the table.',
        'Work Left (← / Z) and Right (→ / /) flippers to keep the ball alive.',
        'Knock down all three amber drop targets to multiply every bumper hit!',
    ],
    scores: 'Pop bumpers 100–150 × bonus · Drop targets 250 · Full bank +500 & raises multiplier.',
    controls: '← / Z left flipper · → / / right flipper · Space plunges · P pauses.',
    about: 'An original homage to 1960s chime-reel electromechanical pinball tables.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const g = {
            score: 0,
            over: false,
            ballsLeft: 3,
            mult: mode === 'b' ? 2 : 1,
            leftUp: false,
            rightUp: false,
            leftAngle: 0.42,
            rightAngle: Math.PI - 0.42,
            targets: [true, true, true],
            bumperFlash: [0, 0, 0],
            ball: null,
            sounds: [],
            get counterLabel() { return 'Balls'; },
            get counter() { return this.ballsLeft; },
            spawnBall() {
                this.ball = {
                    x: 240 + (rng() - 0.5) * 40,
                    y: 78,
                    vx: (rng() - 0.5) * 190,
                    vy: 90,
                    r: 10,
                };
            },
            hold(btn, down) {
                if (btn === 'left') {
                    if (down && !this.leftUp) this.sounds.push('flipper');
                    this.leftUp = down;
                }
                if (btn === 'right') {
                    if (down && !this.rightUp) this.sounds.push('flipper');
                    this.rightUp = down;
                }
                if (btn === 'fire' && down && !this.ball && !this.over) {
                    this.spawnBall();
                    this.sounds.push('solenoid');
                }
            },
            press(btn) {
                if (btn === 'fire' && !this.ball && !this.over) {
                    this.spawnBall();
                    this.sounds.push('solenoid');
                }
            },
            pointer(nx, _ny, _down, event) {
                if (event === 'down') {
                    if (!this.ball && !this.over) { this.spawnBall(); this.sounds.push('solenoid'); return; }
                    if (nx < 0.5) this.hold('left', true);
                    else this.hold('right', true);
                } else if (event === 'up') {
                    this.hold('left', false);
                    this.hold('right', false);
                }
            },
            collideFlipper(b, px, py, len, angle, active) {
                const ex = px + Math.cos(angle) * len;
                const ey = py + Math.sin(angle) * len;
                const abx = ex - px, aby = ey - py;
                const abLen2 = abx * abx + aby * aby;
                const t = Math.max(0, Math.min(1, ((b.x - px) * abx + (b.y - py) * aby) / abLen2));
                const cx = px + abx * t, cy = py + aby * t;
                const dx = b.x - cx, dy = b.y - cy;
                const dist = Math.hypot(dx, dy);
                const minD = b.r + 8;
                if (dist < minD && dist > 0.001) {
                    const nx = dx / dist, ny = dy / dist;
                    b.x = cx + nx * minD;
                    b.y = cy + ny * minD;
                    const vn = b.vx * nx + b.vy * ny;
                    if (vn < 0) {
                        b.vx -= 1.75 * vn * nx;
                        b.vy -= 1.75 * vn * ny;
                    }
                    if (active) {
                        b.vy -= 360;
                        b.vx += (px < W / 2 ? 1 : -1) * (1 - t * 0.35) * 90;
                        this.sounds.push('bumper');
                    } else {
                        this.sounds.push('clink');
                    }
                }
            },
            tick(dt) {
                if (this.over) return;
                for (let i = 0; i < 3; i++) this.bumperFlash[i] = Math.max(0, this.bumperFlash[i] - dt * 4);
                const targetL = this.leftUp ? -0.52 : 0.42;
                const targetR = this.rightUp ? Math.PI + 0.52 : Math.PI - 0.42;
                this.leftAngle += (targetL - this.leftAngle) * Math.min(1, dt * 24);
                this.rightAngle += (targetR - this.rightAngle) * Math.min(1, dt * 24);

                const b = this.ball;
                if (!b) return;
                const substeps = 2;
                const sDt = dt / substeps;
                for (let s = 0; s < substeps; s++) {
                    b.vy += 580 * sDt;
                    b.x += b.vx * sDt;
                    b.y += b.vy * sDt;
                    if (b.x < 34) { b.x = 34; b.vx = Math.abs(b.vx) * 0.85; this.sounds.push('clink'); }
                    if (b.x > W - 34) { b.x = W - 34; b.vx = -Math.abs(b.vx) * 0.85; this.sounds.push('clink'); }
                    if (b.y < 34) { b.y = 34; b.vy = Math.abs(b.vy) * 0.82; this.sounds.push('clink'); }

                    // Pop bumpers
                    for (let i = 0; i < BUMPERS.length; i++) {
                        const bmp = BUMPERS[i];
                        const dx = b.x - bmp.x, dy = b.y - bmp.y;
                        const dist = Math.hypot(dx, dy);
                        const minD = b.r + bmp.r;
                        if (dist < minD && dist > 0.001) {
                            const nx = dx / dist, ny = dy / dist;
                            b.x = bmp.x + nx * minD;
                            b.y = bmp.y + ny * minD;
                            b.vx = nx * 360 + (rng() - 0.5) * 40;
                            b.vy = ny * 360;
                            this.bumperFlash[i] = 1;
                            this.score += bmp.pts * this.mult;
                            this.sounds.push('bumper');
                        }
                    }

                    // Drop targets along left/right/top bank
                    const tY = 92;
                    for (let i = 0; i < 3; i++) {
                        if (!this.targets[i]) continue;
                        const tx = 148 + i * 92;
                        if (Math.abs(b.x - tx) < 26 && Math.abs(b.y - tY) < 16) {
                            this.targets[i] = false;
                            b.vy = Math.abs(b.vy) * 0.9 + 120;
                            this.score += 250 * this.mult;
                            this.sounds.push('chime');
                            if (this.targets.every((v) => !v)) {
                                this.mult = Math.min(5, this.mult + 1);
                                this.score += 500;
                                this.targets = [true, true, true];
                                this.sounds.push('jackpot');
                            }
                        }
                    }

                    // Angled side drain guides leading straight onto flippers
                    if (b.y > 410 && b.y < 515) {
                        if (b.x < 130 && b.y - 410 > (b.x - 30) * 0.95) {
                            b.vx = Math.max(b.vx, 120);
                            b.vy -= 30;
                        }
                        if (b.x > 350 && b.y - 410 > (450 - b.x) * 0.95) {
                            b.vx = Math.min(b.vx, -120);
                            b.vy -= 30;
                        }
                    }

                    this.collideFlipper(b, 134, 512, 92, this.leftAngle, this.leftUp);
                    this.collideFlipper(b, 346, 512, 92, this.rightAngle, this.rightUp);
                }

                // Speed cap
                const spd = Math.hypot(b.vx, b.vy);
                if (spd > 820) { b.vx *= 820 / spd; b.vy *= 820 / spd; }

                // Drain
                if (b.y > H + 20) {
                    this.ball = null;
                    this.ballsLeft--;
                    this.sounds.push('miss');
                    if (this.ballsLeft <= 0) {
                        this.over = true;
                        this.sounds.push('over');
                    }
                }
            },
            draw(ctx) {
                const bg = ctx.createLinearGradient(0, 0, 0, H);
                bg.addColorStop(0, '#1f3659');
                bg.addColorStop(0.55, '#192a47');
                bg.addColorStop(1, '#101b30');
                ctx.fillStyle = bg;
                ctx.fillRect(0, 0, W, H);

                // Playfield decorative stripes
                ctx.strokeStyle = 'rgba(243,210,128,0.16)';
                ctx.lineWidth = 3;
                ctx.strokeRect(24, 24, W - 48, H - 48);

                // Multiplier indicator lamp
                ctx.fillStyle = '#ffe9a8';
                ctx.font = 'bold 18px ui-monospace, monospace';
                ctx.textAlign = 'center';
                ctx.fillText(`BONUS ${this.mult}×`, 240, 390);

                // Drop targets
                for (let i = 0; i < 3; i++) {
                    const tx = 148 + i * 92;
                    ctx.fillStyle = this.targets[i] ? '#f3cb60' : 'rgba(255,255,255,0.12)';
                    ctx.fillRect(tx - 24, 82, 48, 18);
                    ctx.strokeStyle = '#fff5d4';
                    ctx.lineWidth = 2;
                    ctx.strokeRect(tx - 24, 82, 48, 18);
                }

                // Pop bumpers
                for (let i = 0; i < BUMPERS.length; i++) {
                    const bmp = BUMPERS[i];
                    const glow = this.bumperFlash[i];
                    ctx.fillStyle = glow > 0.1 ? '#fff4b8' : bmp.color;
                    ctx.beginPath();
                    ctx.arc(bmp.x, bmp.y, bmp.r + glow * 4, 0, Math.PI * 2);
                    ctx.fill();
                    ctx.strokeStyle = '#f8e6b8';
                    ctx.lineWidth = 5;
                    ctx.stroke();
                    ctx.fillStyle = '#1b110b';
                    ctx.font = 'bold 13px ui-monospace, monospace';
                    ctx.fillText(String(bmp.pts), bmp.x, bmp.y + 4);
                }

                // Drain guide rails
                ctx.strokeStyle = '#d4a64a';
                ctx.lineWidth = 10;
                ctx.lineCap = 'round';
                ctx.beginPath();
                ctx.moveTo(30, 412); ctx.lineTo(134, 512);
                ctx.moveTo(450, 412); ctx.lineTo(346, 512);
                ctx.stroke();

                // Flippers
                const drawFlip = (px, py, len, ang) => {
                    ctx.strokeStyle = '#f3e5c3';
                    ctx.lineWidth = 16;
                    ctx.lineCap = 'round';
                    ctx.beginPath();
                    ctx.moveTo(px, py);
                    ctx.lineTo(px + Math.cos(ang) * len, py + Math.sin(ang) * len);
                    ctx.stroke();
                    ctx.fillStyle = '#b42a22';
                    ctx.beginPath();
                    ctx.arc(px, py, 9, 0, Math.PI * 2);
                    ctx.fill();
                };
                drawFlip(134, 512, 92, this.leftAngle);
                drawFlip(346, 512, 92, this.rightAngle);

                // Steel pinball
                if (this.ball) {
                    const b = this.ball;
                    const grad = ctx.createRadialGradient(b.x - 3, b.y - 3, 1, b.x, b.y, b.r);
                    grad.addColorStop(0, '#ffffff');
                    grad.addColorStop(0.55, '#cbd5e1');
                    grad.addColorStop(1, '#1e293b');
                    ctx.fillStyle = grad;
                    ctx.beginPath();
                    ctx.arc(b.x, b.y, b.r, 0, Math.PI * 2);
                    ctx.fill();
                } else if (!this.over) {
                    ctx.fillStyle = '#ffe9a8';
                    ctx.font = 'bold 16px ui-monospace, monospace';
                    ctx.fillText('PRESS PLUNGE', 240, 445);
                }
            },
        };
        return g;
    },
};
