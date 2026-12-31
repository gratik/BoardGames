// Gallery Shot (#187): 1950s carnival shooting gallery with ducks, bullseyes and bonus bell.
import { drawCabinetWell, drawWoodPlanks, drawCornerRivets } from '../stage3d.js';
const W = 480;
const H = 600;

function makeTargets() {
    return [
        // Top swinging brass bonus bell
        { kind: 'bell', x: 240, y: 120, vx: 65, r: 24, pts: 250, up: true, respawn: 0 },
        // Middle duck rail
        { kind: 'duck', x: 90, y: 248, vx: 95, r: 24, pts: 100, up: true, respawn: 0 },
        { kind: 'duck', x: 240, y: 248, vx: 95, r: 24, pts: 100, up: true, respawn: 0 },
        { kind: 'duck', x: 390, y: 248, vx: 95, r: 24, pts: 100, up: true, respawn: 0 },
        // Lower tin bullseyes
        { kind: 'bull', x: 110, y: 382, vx: -115, r: 22, pts: 150, up: true, respawn: 0 },
        { kind: 'bull', x: 260, y: 382, vx: -115, r: 22, pts: 150, up: true, respawn: 0 },
        { kind: 'bull', x: 410, y: 382, vx: -115, r: 22, pts: 150, up: true, respawn: 0 },
    ];
}

export const GAME = {
    id: 'gallery-shot',
    name: 'Gallery Shot',
    like: { name: 'Mechanical Shooting Gallery', year: 1895 },
    tagline: 'Track moving tin ducks, spinning bullseyes, and the hinged brass bell across the 1950s gallery.',
    games: { a: '45s Gallery', b: '20 Shells' },
    labels: { left: 'Aim ◀', fire: 'Fire!', right: 'Aim ▶' },
    how: [
        'Aim the crosshair directly with your mouse/touch or slide left and right.',
        'Click/tap a target or press Space to fire a brass cork shot.',
        'Flip down ducks (100), bullseyes (150), and the swinging top brass bell (250)!',
    ],
    scores: 'Brass bell 250 · Bullseye 150 · Moving duck 100.',
    controls: 'Move & click on targets · ← / → aim, Space fires · P pauses.',
    about: 'An original homage to 1950s electromechanical boardwalk shooting galleries.',
    create({ mode = 'a' } = {}) {
        const limited = mode === 'b';
        const g = {
            score: 0,
            over: false,
            timeLeft: limited ? 0 : 45,
            shells: limited ? 20 : 999,
            aimX: 240,
            aimY: 248,
            muzzleFlash: 0,
            hitText: '',
            hitTimer: 0,
            moveLeft: false,
            moveRight: false,
            targets: makeTargets(),
            sounds: [],
            get counterLabel() { return limited ? 'Shells' : 'Time'; },
            get counter() { return limited ? this.shells : Math.ceil(Math.max(0, this.timeLeft)); },
            hold(btn, down) {
                if (btn === 'left') this.moveLeft = down;
                if (btn === 'right') this.moveRight = down;
                if (btn === 'fire' && down) this.fire(this.aimX, this.aimY);
            },
            press(btn) {
                if (btn === 'fire') this.fire(this.aimX, this.aimY);
            },
            pointer(nx, ny, _down, event) {
                this.aimX = Math.max(40, Math.min(W - 40, nx * W));
                this.aimY = Math.max(70, Math.min(440, ny * H));
                if (event === 'down') this.fire(this.aimX, this.aimY);
            },
            fire(x, y) {
                if (this.over) return;
                if (limited) {
                    if (this.shells <= 0) return;
                    this.shells--;
                }
                this.muzzleFlash = 0.12;
                let hit = null;
                for (const t of this.targets) {
                    if (!t.up) continue;
                    if (Math.hypot(x - t.x, y - t.y) <= t.r + 16) {
                        hit = t;
                        break;
                    }
                }
                if (hit) {
                    hit.up = false;
                    hit.respawn = hit.kind === 'bell' ? 3.2 : 2.1;
                    this.score += hit.pts;
                    this.hitText = `+${hit.pts}!`;
                    this.hitTimer = 0.65;
                    this.sounds.push(hit.kind === 'bell' ? 'bell' : 'chime');
                } else {
                    this.sounds.push('solenoid');
                }
                if (limited && this.shells <= 0) {
                    this.over = true;
                    this.sounds.push('over');
                }
            },
            tick(dt) {
                if (this.over) return;
                if (!limited) {
                    this.timeLeft -= dt;
                    if (this.timeLeft <= 0) {
                        this.timeLeft = 0;
                        this.over = true;
                        this.sounds.push('over');
                        return;
                    }
                }
                if (this.muzzleFlash > 0) this.muzzleFlash = Math.max(0, this.muzzleFlash - dt);
                if (this.hitTimer > 0) this.hitTimer = Math.max(0, this.hitTimer - dt);
                if (this.moveLeft) this.aimX = Math.max(40, this.aimX - 280 * dt);
                if (this.moveRight) this.aimX = Math.min(W - 40, this.aimX + 280 * dt);

                for (const t of this.targets) {
                    t.x += t.vx * dt;
                    if (t.kind === 'bell') {
                        if (t.x < 120 || t.x > W - 120) t.vx = -t.vx;
                    } else {
                        if (t.x < -30 && t.vx < 0) t.x = W + 30;
                        if (t.x > W + 30 && t.vx > 0) t.x = -30;
                    }
                    if (!t.up) {
                        t.respawn -= dt;
                        if (t.respawn <= 0) t.up = true;
                    }
                }
            },
            draw(ctx) {
                drawCabinetWell(ctx, W, H, '#62211b', '#280e0a');
                // Velvet curtain pleats
                for (let x = 0; x < W; x += 48) {
                    ctx.fillStyle = (x / 48) % 2 === 0 ? 'rgba(0,0,0,0.16)' : 'rgba(255,190,140,0.04)';
                    ctx.fillRect(x, 0, 48, 488);
                }

                // Bevelled brass rails & wooden counter ledge
                const rail = ctx.createLinearGradient(0, 0, 0, 12);
                ctx.fillStyle = '#e0b355';
                ctx.fillRect(0, 268, W, 11);
                ctx.fillRect(0, 404, W, 11);
                drawWoodPlanks(ctx, 0, 488, W, 112, '#623a1e', '#361e0e');

                for (const t of this.targets) {
                    if (!t.up) continue;
                    ctx.textAlign = 'center';
                    ctx.textBaseline = 'middle';
                    ctx.fillStyle = 'rgba(0,0,0,0.42)';
                    ctx.beginPath();
                    ctx.ellipse(t.x + 4, t.y + 8, t.r + 3, t.r * 0.85, 0, 0, Math.PI * 2);
                    ctx.fill();
                    if (t.kind === 'bell') {
                        const bg = ctx.createRadialGradient(t.x - 6, t.y - 6, 3, t.x, t.y, t.r + 6);
                        bg.addColorStop(0, '#fff7cc');
                        bg.addColorStop(0.55, '#f0c04a');
                        bg.addColorStop(1, '#7d540d');
                        ctx.fillStyle = bg;
                        ctx.beginPath();
                        ctx.arc(t.x, t.y, t.r, Math.PI, 0, false);
                        ctx.lineTo(t.x + t.r + 4, t.y + 16);
                        ctx.lineTo(t.x - t.r - 4, t.y + 16);
                        ctx.closePath();
                        ctx.fill();
                        ctx.strokeStyle = '#fff5cf';
                        ctx.lineWidth = 3;
                        ctx.stroke();
                        ctx.fillStyle = '#241405';
                        ctx.font = 'bold 11px ui-monospace, monospace';
                        ctx.fillText('250', t.x, t.y + 2);
                    } else if (t.kind === 'duck') {
                        ctx.fillStyle = '#f5d25c';
                        ctx.beginPath();
                        ctx.ellipse(t.x, t.y, 24, 16, 0, 0, Math.PI * 2);
                        ctx.fill();
                        ctx.beginPath();
                        ctx.arc(t.x + 16, t.y - 12, 11, 0, Math.PI * 2);
                        ctx.fill();
                        ctx.fillStyle = '#d84b36';
                        ctx.fillRect(t.x + 24, t.y - 14, 10, 5);
                        ctx.fillStyle = '#1b110b';
                        ctx.beginPath();
                        ctx.arc(t.x + 19, t.y - 14, 2.2, 0, Math.PI * 2);
                        ctx.fill();
                    } else {
                        ctx.fillStyle = '#f5efe0';
                        ctx.beginPath();
                        ctx.arc(t.x, t.y, t.r, 0, Math.PI * 2);
                        ctx.fill();
                        ctx.fillStyle = '#b42a22';
                        ctx.beginPath();
                        ctx.arc(t.x, t.y, t.r * 0.65, 0, Math.PI * 2);
                        ctx.fill();
                        ctx.fillStyle = '#f3cb60';
                        ctx.beginPath();
                        ctx.arc(t.x, t.y, t.r * 0.3, 0, Math.PI * 2);
                        ctx.fill();
                    }
                }

                ctx.strokeStyle = this.muzzleFlash > 0 ? '#fff5b8' : '#ffe9a8';
                ctx.lineWidth = 2.5;
                ctx.beginPath();
                ctx.arc(this.aimX, this.aimY, 18, 0, Math.PI * 2);
                ctx.moveTo(this.aimX - 24, this.aimY); ctx.lineTo(this.aimX + 24, this.aimY);
                ctx.moveTo(this.aimX, this.aimY - 24); ctx.lineTo(this.aimX, this.aimY + 24);
                ctx.stroke();

                if (this.hitTimer > 0) {
                    ctx.fillStyle = '#ffe9a8';
                    ctx.font = 'bold 24px Georgia, serif';
                    ctx.fillText(this.hitText, 240, 540);
                }
                drawCornerRivets(ctx, W, H, 18);
            },
        };
        return g;
    },
};
