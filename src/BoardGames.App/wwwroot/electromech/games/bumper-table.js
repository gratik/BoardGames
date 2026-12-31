// Bumper Table (#176): 1960s electromechanical chime-reel pinball with twin flippers,
import { drawCabinetWell, drawBumper3D, drawBrassPost, drawSphere3D, drawCornerRivets } from '../stage3d.js';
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
    like: { name: 'Electromechanical Pinball', year: 1947 },
    tagline: 'Work twin electromechanical flippers, light pop bumpers, drop targets, and ring the brass chime reels.',
    games: { a: '3-Ball', b: '2x Bonus' },
    labels: { left: 'Left Flip', fire: 'Plunge', right: 'Right Flip' },
    is3D: true,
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
                // Silk-screened 1960s Gottlieb lacquered maple playfield (cream, royal blue, canary yellow & cherry red)
                const pf = ctx.createLinearGradient(0, 0, 0, H);
                pf.addColorStop(0, '#f5edd7');
                pf.addColorStop(0.55, '#ede0be');
                pf.addColorStop(1, '#d9c496');
                ctx.fillStyle = pf;
                ctx.fillRect(0, 0, W, H);

                // Bold Roy Parker mid-century starburst rays behind pop bumpers
                ctx.save();
                ctx.translate(240, 215);
                for (let i = 0; i < 12; i++) {
                    const a0 = (i / 12) * Math.PI * 2;
                    ctx.fillStyle = i % 2 === 0 ? 'rgba(29, 78, 158, 0.19)' : 'rgba(214, 48, 42, 0.15)';
                    ctx.beginPath(); ctx.moveTo(0, 0); ctx.arc(0, 0, 290, a0, a0 + Math.PI / 12); ctx.closePath(); ctx.fill();
                }
                ctx.restore();

                // Classic brushed stainless-steel side rails clamping the glass
                ctx.strokeStyle = '#9aa3ad'; ctx.lineWidth = 18;
                ctx.strokeRect(9, 9, W - 18, H - 18);
                ctx.strokeStyle = '#eef2f6'; ctx.lineWidth = 3;
                ctx.strokeRect(16, 16, W - 32, H - 32);

                // Painted blue & red arch framing upper drop-target bank
                ctx.strokeStyle = '#1d4ed8'; ctx.lineWidth = 6;
                ctx.beginPath(); ctx.arc(240, 215, 162, Math.PI * 1.15, Math.PI * 1.85); ctx.stroke();

                // Mid-century lit bonus multiplier inserts (2×–5×)
                ctx.textAlign = 'center';
                ctx.textBaseline = 'middle';
                for (const [idx, m] of [[0, 2], [1, 3], [2, 4], [3, 5]]) {
                    const ix = 165 + idx * 50;
                    const iy = 382;
                    const lit = this.mult >= m;
                    ctx.fillStyle = lit ? '#ffdf6b' : '#b8a98a';
                    ctx.beginPath();
                    ctx.moveTo(ix, iy - 16); ctx.lineTo(ix + 16, iy); ctx.lineTo(ix, iy + 16); ctx.lineTo(ix - 16, iy); ctx.closePath();
                    ctx.fill();
                    ctx.strokeStyle = '#1e293b'; ctx.lineWidth = 2; ctx.stroke();
                    ctx.fillStyle = lit ? '#7c1d12' : '#4a4031';
                    ctx.font = 'bold 12px ui-monospace, monospace';
                    ctx.fillText(`${m}×`, ix, iy + 1);
                }

                // Drop targets with crisp crimson frames & cast shadows
                for (let i = 0; i < 3; i++) {
                    const tx = 148 + i * 92;
                    ctx.fillStyle = 'rgba(0,0,0,0.32)';
                    ctx.fillRect(tx - 22, 87, 48, 18);
                    ctx.fillStyle = this.targets[i] ? '#f5b82e' : 'rgba(60,50,40,0.22)';
                    ctx.fillRect(tx - 24, 82, 48, 18);
                    ctx.strokeStyle = '#8f1d14'; ctx.lineWidth = 2.5;
                    ctx.strokeRect(tx - 24, 82, 48, 18);
                }

                // Active Gottlieb pop bumpers with chrome skirts & vibrant plastic caps
                for (let i = 0; i < BUMPERS.length; i++) {
                    const bmp = BUMPERS[i];
                    drawBumper3D(ctx, bmp.x, bmp.y, bmp.r, bmp.color, String(bmp.pts), this.bumperFlash[i]);
                }

                // Iconic triangular rubber-banded slingshots above both flippers
                for (const side of [-1, 1]) {
                    const sx = side < 0 ? 52 : W - 52;
                    ctx.fillStyle = '#c8342b';
                    ctx.strokeStyle = '#f8fafc'; ctx.lineWidth = 6; ctx.lineJoin = 'round';
                    ctx.beginPath();
                    ctx.moveTo(sx, 398);
                    ctx.lineTo(sx, 472);
                    ctx.lineTo(sx - side * 58, 466);
                    ctx.closePath(); ctx.fill(); ctx.stroke();
                    drawBrassPost(ctx, sx, 398, 5);
                    drawBrassPost(ctx, sx, 472, 5);
                    drawBrassPost(ctx, sx - side * 58, 466, 5);
                }

                // Classic stamped red-and-cream metal lower apron with instruction plates
                ctx.fillStyle = '#b42318';
                ctx.beginPath(); ctx.moveTo(18, 492); ctx.lineTo(148, 540); ctx.lineTo(148, 582); ctx.lineTo(18, 582); ctx.closePath(); ctx.fill();
                ctx.beginPath(); ctx.moveTo(W - 18, 492); ctx.lineTo(W - 148, 540); ctx.lineTo(W - 148, 582); ctx.lineTo(W - 18, 582); ctx.closePath(); ctx.fill();
                ctx.fillStyle = '#f8f0dc';
                ctx.fillRect(32, 534, 88, 34); ctx.fillRect(W - 120, 534, 88, 34);
                ctx.fillStyle = '#1f2937'; ctx.font = 'bold 9px ui-monospace, monospace';
                ctx.fillText('5¢ PER PLAY', 76, 547); ctx.fillText('3 BALLS', 76, 559);
                ctx.fillText('CLEAR BANK', W - 76, 547); ctx.fillText('+BONUS ×', W - 76, 559);

                // Bevelled steel & red-rubber drain guide rails
                ctx.lineCap = 'round';
                ctx.strokeStyle = 'rgba(0,0,0,0.32)'; ctx.lineWidth = 14;
                ctx.beginPath(); ctx.moveTo(32, 417); ctx.lineTo(136, 517); ctx.moveTo(452, 417); ctx.lineTo(348, 517); ctx.stroke();
                ctx.strokeStyle = '#cbd5e1'; ctx.lineWidth = 10;
                ctx.beginPath(); ctx.moveTo(30, 412); ctx.lineTo(134, 512); ctx.moveTo(450, 412); ctx.lineTo(346, 512); ctx.stroke();

                // Authentic cream plastic flippers wrapped in bright cherry-red rubber bands
                const drawFlip = (px, py, len, ang) => {
                    ctx.strokeStyle = 'rgba(0,0,0,0.35)'; ctx.lineWidth = 19; ctx.lineCap = 'round';
                    ctx.beginPath(); ctx.moveTo(px + 2, py + 5); ctx.lineTo(px + Math.cos(ang) * len + 2, py + Math.sin(ang) * len + 5); ctx.stroke();
                    ctx.strokeStyle = '#c82920'; ctx.lineWidth = 18;
                    ctx.beginPath(); ctx.moveTo(px, py); ctx.lineTo(px + Math.cos(ang) * len, py + Math.sin(ang) * len); ctx.stroke();
                    ctx.strokeStyle = '#fbf6e9'; ctx.lineWidth = 11;
                    ctx.beginPath(); ctx.moveTo(px, py); ctx.lineTo(px + Math.cos(ang) * len, py + Math.sin(ang) * len); ctx.stroke();
                    drawSphere3D(ctx, px, py, 8.5, '#ffd0c7', '#b42a22', '#4c0d09', 0.4);
                };
                drawFlip(134, 512, 92, this.leftAngle);
                drawFlip(346, 512, 92, this.rightAngle);

                if (this.ball) {
                    drawSphere3D(ctx, this.ball.x, this.ball.y, this.ball.r, '#ffffff', '#dbe4ee', '#1e293b', 1.4);
                } else if (!this.over) {
                    ctx.fillStyle = '#7c1d12';
                    ctx.font = 'bold 15px ui-monospace, monospace';
                    ctx.fillText('PRESS PLUNGE', 240, 452);
                }
                drawCornerRivets(ctx, W, H, 18);
            },
        };
        return g;
    },
};
