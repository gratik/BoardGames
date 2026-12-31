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
    is3D: true,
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
                // Classic boardwalk painted woodland sky & hills behind red/cream canvas awning
                const sky = ctx.createLinearGradient(0, 0, 0, 488);
                sky.addColorStop(0, '#5a8ab8'); sky.addColorStop(0.55, '#9ec0db'); sky.addColorStop(1, '#dce8cf');
                ctx.fillStyle = sky; ctx.fillRect(0, 0, W, 488);
                // Painted rolling green carnival hills
                ctx.fillStyle = '#4e7c44';
                ctx.beginPath(); ctx.moveTo(0, 340); ctx.quadraticCurveTo(120, 260, 250, 330); ctx.quadraticCurveTo(370, 250, W, 330); ctx.lineTo(W, 488); ctx.lineTo(0, 488); ctx.closePath(); ctx.fill();
                ctx.fillStyle = '#396131';
                ctx.beginPath(); ctx.moveTo(0, 405); ctx.quadraticCurveTo(180, 355, 340, 410); ctx.quadraticCurveTo(420, 380, W, 412); ctx.lineTo(W, 488); ctx.lineTo(0, 488); ctx.closePath(); ctx.fill();

                // Classic red-and-cream striped midway canvas awning valance
                for (let ax = 0; ax < W; ax += 40) {
                    ctx.fillStyle = ((ax / 40) | 0) % 2 === 0 ? '#b42318' : '#f8f0dc';
                    ctx.fillRect(ax, 0, 40, 52);
                    ctx.beginPath(); ctx.arc(ax + 20, 52, 20, 0, Math.PI, false); ctx.fill();
                }
                for (let bx = 28; bx <= W - 28; bx += 54) {
                    ctx.fillStyle = '#fef08a';
                    ctx.beginPath(); ctx.arc(bx, 18, 4.5, 0, Math.PI * 2); ctx.fill();
                }

                // Heavy riveted steel endless-chain conveyor target tracks
                for (const ry of [266, 400]) {
                    ctx.fillStyle = '#334155'; ctx.fillRect(0, ry, W, 16);
                    ctx.fillStyle = '#94a3b8'; ctx.fillRect(0, ry + 2, W, 3);
                    ctx.fillStyle = '#1e293b'; ctx.fillRect(0, ry + 7, W, 4);
                    ctx.fillStyle = '#cbd5e1';
                    for (let rx = 18; rx < W; rx += 36) {
                        ctx.beginPath(); ctx.arc(rx, ry + 13, 2, 0, Math.PI * 2); ctx.fill();
                    }
                }

                // Ornate brass bonus bell arch yoke bar
                ctx.strokeStyle = '#7f1d1d'; ctx.lineWidth = 6;
                ctx.beginPath(); ctx.moveTo(0, 96); ctx.lineTo(W, 96); ctx.stroke();

                for (const t of this.targets) {
                    if (!t.up) continue;
                    ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
                    ctx.fillStyle = 'rgba(0,0,0,0.34)';
                    ctx.beginPath(); ctx.ellipse(t.x + 3, t.y + 8, t.r + 2, t.r * 0.72, 0, 0, Math.PI * 2); ctx.fill();
                    if (t.kind === 'bell') {
                        // Suspended hanging brass liberty bell on stalk
                        ctx.strokeStyle = '#334155'; ctx.lineWidth = 4;
                        ctx.beginPath(); ctx.moveTo(t.x, 96); ctx.lineTo(t.x, t.y - 18); ctx.stroke();
                        const bg = ctx.createRadialGradient(t.x - 6, t.y - 6, 3, t.x, t.y, t.r + 6);
                        bg.addColorStop(0, '#fff7cc'); bg.addColorStop(0.55, '#f0c04a'); bg.addColorStop(1, '#7d540d');
                        ctx.fillStyle = bg;
                        ctx.beginPath(); ctx.arc(t.x, t.y, t.r, Math.PI, 0, false); ctx.lineTo(t.x + t.r + 5, t.y + 18); ctx.lineTo(t.x - t.r - 5, t.y + 18); ctx.closePath(); ctx.fill();
                        ctx.strokeStyle = '#fff5cf'; ctx.lineWidth = 2.5; ctx.stroke();
                        ctx.fillStyle = '#241405'; ctx.font = 'bold 11px ui-monospace, monospace'; ctx.fillText('250', t.x, t.y + 4);
                    } else if (t.kind === 'duck') {
                        // Hinged painted cast-iron carnival mallard duck silhouette
                        ctx.fillStyle = '#64748b'; ctx.fillRect(t.x - 4, t.y + 10, 8, 12);
                        ctx.fillStyle = '#facc15'; ctx.strokeStyle = '#78350f'; ctx.lineWidth = 2;
                        ctx.beginPath(); ctx.ellipse(t.x, t.y, 24, 15, 0, 0, Math.PI * 2); ctx.fill(); ctx.stroke();
                        ctx.fillStyle = '#166534';
                        ctx.beginPath(); ctx.arc(t.x + 17, t.y - 12, 11, 0, Math.PI * 2); ctx.fill(); ctx.stroke();
                        ctx.fillStyle = '#f97316'; ctx.fillRect(t.x + 25, t.y - 14, 11, 5);
                        ctx.fillStyle = '#dc2626';
                        ctx.beginPath(); ctx.arc(t.x - 2, t.y, 5, 0, Math.PI * 2); ctx.fill();
                        ctx.fillStyle = '#fff'; ctx.beginPath(); ctx.arc(t.x + 20, t.y - 14, 2.5, 0, Math.PI * 2); ctx.fill();
                    } else {
                        // Concentric enamel tin bullseye mounted on steel stalk
                        ctx.fillStyle = '#475569'; ctx.fillRect(t.x - 4, t.y + 12, 8, 16);
                        ctx.fillStyle = '#f8f4ea'; ctx.beginPath(); ctx.arc(t.x, t.y, t.r, 0, Math.PI * 2); ctx.fill();
                        ctx.strokeStyle = '#1e293b'; ctx.lineWidth = 2; ctx.stroke();
                        ctx.fillStyle = '#b42318'; ctx.beginPath(); ctx.arc(t.x, t.y, t.r * 0.68, 0, Math.PI * 2); ctx.fill();
                        ctx.fillStyle = '#facc15'; ctx.beginPath(); ctx.arc(t.x, t.y, t.r * 0.34, 0, Math.PI * 2); ctx.fill();
                    }
                }

                // Varnished cedar foreground shooting counter with brass cork cartridges
                drawWoodPlanks(ctx, 0, 488, W, 112, '#7c4c26', '#452610');
                ctx.fillStyle = '#c89b44'; ctx.fillRect(0, 486, W, 6);
                const visibleShells = limited ? Math.min(20, this.shells) : 10;
                for (let i = 0; i < visibleShells; i++) {
                    const sx = 46 + i * 19;
                    ctx.fillStyle = '#eab308'; ctx.fillRect(sx, 534, 9, 26);
                    ctx.fillStyle = '#fef08a'; ctx.fillRect(sx + 1, 534, 3, 24);
                    ctx.fillStyle = '#78350f'; ctx.fillRect(sx, 558, 9, 4);
                }

                // Classic iron bead crosshair sight
                ctx.strokeStyle = this.muzzleFlash > 0 ? '#fff5b8' : '#1e1b18';
                ctx.lineWidth = 4;
                ctx.beginPath(); ctx.arc(this.aimX, this.aimY, 18, 0, Math.PI * 2);
                ctx.moveTo(this.aimX - 24, this.aimY); ctx.lineTo(this.aimX + 24, this.aimY);
                ctx.moveTo(this.aimX, this.aimY - 24); ctx.lineTo(this.aimX, this.aimY + 24);
                ctx.stroke();
                ctx.strokeStyle = this.muzzleFlash > 0 ? '#fde047' : '#fef3c7'; ctx.lineWidth = 2; ctx.stroke();

                if (this.hitTimer > 0) {
                    ctx.fillStyle = '#ffe9a8'; ctx.font = 'bold 24px Georgia, serif'; ctx.fillText(this.hitText, 240, 520);
                }
                drawCornerRivets(ctx, W, H, 16);
            },
        };
        return g;
    },
};
