// Pachinko (#175): Vertical brass-pin cabinet with tulip catchers and center jackpot chute.
import { drawBaize, drawBrassPost, drawSphere3D, drawCornerRivets } from '../stage3d.js';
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
    is3D: true,
    name: 'Pachinko',
    like: { name: 'Pachinko', year: 1925 },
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
                // Authentic 1960s/70s Japanese Showa lithographed wood cel playfield (cream, vermilion, jade & gold)
                const cel = ctx.createLinearGradient(0, 0, 0, H);
                cel.addColorStop(0, '#f4ebd4');
                cel.addColorStop(0.45, '#e8d7b3');
                cel.addColorStop(1, '#d4b886');
                ctx.fillStyle = cel;
                ctx.fillRect(0, 0, W, H);

                // Vintage lacquered dark wood outer cabinet bezel
                ctx.strokeStyle = '#3d1e12'; ctx.lineWidth = 24;
                ctx.strokeRect(0, 0, W, H);

                // Decorative mid-century Showa rising sunburst & circular flower medallion behind the center tulip
                ctx.save();
                ctx.beginPath();
                ctx.arc(240, 250, 208, Math.PI, 0, false);
                ctx.lineTo(W - 16, 568); ctx.lineTo(28, 568); ctx.closePath();
                ctx.clip();
                ctx.save();
                ctx.translate(240, 318);
                for (let i = 0; i < 16; i++) {
                    const a0 = (i / 16) * Math.PI * 2;
                    ctx.fillStyle = i % 2 === 0 ? 'rgba(196, 46, 38, 0.22)' : 'rgba(28, 118, 98, 0.14)';
                    ctx.beginPath(); ctx.moveTo(0, 0); ctx.arc(0, 0, 320, a0, a0 + Math.PI / 16); ctx.closePath(); ctx.fill();
                }
                // Stylized concentric gold medallion rings
                ctx.strokeStyle = '#b9362c'; ctx.lineWidth = 6; ctx.beginPath(); ctx.arc(0, 0, 128, 0, Math.PI * 2); ctx.stroke();
                ctx.strokeStyle = '#1e7660'; ctx.lineWidth = 4; ctx.beginPath(); ctx.arc(0, 0, 74, 0, Math.PI * 2); ctx.stroke();
                ctx.restore();
                // Stylized wave arcs near bottom pockets
                for (let wx = 40; wx < W; wx += 72) {
                    ctx.strokeStyle = 'rgba(28, 92, 110, 0.25)'; ctx.lineWidth = 4;
                    ctx.beginPath(); ctx.arc(wx, 540, 44, Math.PI, 0, false); ctx.stroke();
                }
                ctx.restore();

                // Iconic brushed chrome arched ball-shooter rail framing the playfield
                ctx.strokeStyle = '#8b95a1'; ctx.lineWidth = 9;
                ctx.beginPath();
                ctx.arc(240, 250, 212, Math.PI, 0, false);
                ctx.lineTo(W - 14, 570); ctx.lineTo(28, 570); ctx.closePath(); ctx.stroke();
                ctx.strokeStyle = '#eef2f7'; ctx.lineWidth = 2.5;
                ctx.beginPath();
                ctx.arc(240, 250, 212, Math.PI, 0, false);
                ctx.lineTo(W - 14, 570); ctx.lineTo(28, 570); ctx.closePath(); ctx.stroke();

                // Hand-hammered brass nail forest with contact shadows
                for (const pin of PINS) {
                    ctx.fillStyle = 'rgba(58,28,12,0.34)';
                    ctx.beginPath(); ctx.ellipse(pin.x + 2, pin.y + 4, pin.r, pin.r * 0.72, 0, 0, Math.PI * 2); ctx.fill();
                    drawBrassPost(ctx, pin.x, pin.y, pin.r);
                }

                // Authentic chrome-and-enamel mechanical Tulip Catcher (petals hinge open/shut!)
                const tulip = POCKETS[2];
                const wing = this.tulipOpen ? 26 : 11;
                ctx.fillStyle = 'rgba(0,0,0,0.42)';
                ctx.beginPath(); ctx.arc(tulip.x + 2, tulip.y + 8, 22, 0, Math.PI * 2); ctx.fill();
                // Hinged chrome outer flower petals
                ctx.fillStyle = '#d5dce3';
                ctx.strokeStyle = '#475569'; ctx.lineWidth = 2;
                ctx.beginPath();
                ctx.moveTo(tulip.x - wing, tulip.y - 20);
                ctx.quadraticCurveTo(tulip.x - wing - 6, tulip.y + 6, tulip.x - 10, tulip.y + 22);
                ctx.lineTo(tulip.x + 10, tulip.y + 22);
                ctx.quadraticCurveTo(tulip.x + wing + 6, tulip.y + 6, tulip.x + wing, tulip.y - 20);
                ctx.closePath(); ctx.fill(); ctx.stroke();
                // Red enamel inner cup
                ctx.fillStyle = this.tulipOpen ? '#d63329' : '#7f1d1d';
                ctx.beginPath();
                ctx.moveTo(tulip.x - wing * 0.72, tulip.y - 16);
                ctx.lineTo(tulip.x - 7, tulip.y + 16);
                ctx.lineTo(tulip.x + 7, tulip.y + 16);
                ctx.lineTo(tulip.x + wing * 0.72, tulip.y - 16);
                ctx.closePath(); ctx.fill();
                ctx.fillStyle = '#fff5cc';
                ctx.font = 'bold 11px ui-monospace, monospace'; ctx.textAlign = 'center';
                ctx.fillText('250', tulip.x, tulip.y + 2);

                // Vintage stamped chrome & enamel lower scoring pockets
                for (const p of POCKETS) {
                    if (p.tulip) continue;
                    ctx.fillStyle = 'rgba(0,0,0,0.4)';
                    ctx.beginPath(); ctx.roundRect(p.x - p.w / 2 + 2, p.y - 6, p.w, 34, 8); ctx.fill();
                    ctx.fillStyle = p.color;
                    ctx.beginPath(); ctx.roundRect(p.x - p.w / 2, p.y - 10, p.w, 34, 8); ctx.fill();
                    ctx.strokeStyle = '#e2e8f0'; ctx.lineWidth = 3; ctx.stroke();
                    ctx.fillStyle = '#fff8e2';
                    ctx.font = 'bold 14px ui-monospace, monospace';
                    ctx.fillText(p.label, p.x, p.y + 12);
                }

                // Brushed aluminum shooter channel & spring tension gauge on right
                ctx.fillStyle = '#1e293b'; ctx.fillRect(W - 38, 458, 20, 106);
                ctx.strokeStyle = '#cbd5e1'; ctx.lineWidth = 2; ctx.strokeRect(W - 38, 458, 20, 106);
                ctx.fillStyle = '#f3cb60';
                const h = this.tension * 98;
                ctx.fillRect(W - 35, 560 - h, 14, h);

                // Mirror-bright 8.5mm chrome steel pachinko bearings
                for (const b of this.balls) {
                    drawSphere3D(ctx, b.x, b.y, b.r, '#ffffff', '#dbe4ee', '#334155', 1.15);
                }

                if (this.flash > 0) {
                    ctx.fillStyle = '#8f1d16';
                    ctx.font = 'bold 26px Georgia, serif';
                    ctx.textAlign = 'center';
                    ctx.fillText(this.flashText, 240, 102);
                }
                drawCornerRivets(ctx, W, H, 18);
            },
        };
        return g;
    },
};
