// Ring Toss (#208): Vintage boardwalk peg toss with braided rope rings.
import { drawWoodPlanks, drawBrassPost } from '../../electromech/stage3d.js';

const PEGS = [
    { x: 140, y: 120, pts: 150 }, { x: 260, y: 105, pts: 250 }, { x: 380, y: 120, pts: 150 },
    { x: 195, y: 215, pts: 100 }, { x: 325, y: 215, pts: 100 },
    { x: 260, y: 310, pts: 50 },
];

export const GAME = {
    id: 'ring-toss',
    name: 'Ring Toss',
    like: { name: 'Boardwalk Ring Toss', year: 1910 },
    tagline: 'Arc braided rope rings onto numbered carnival pegs — land the rear 250 peg!',
    games: { a: '8 Rings', b: '12 Rings' },
    how: [
        'Drag back from the bottom line and release to toss a rope ring through the air.',
        'Land cleanly around a peg to score 50, 100, 150, or 250 points!',
        'Farther pegs pay bigger rewards — judge your arc gently.',
    ],
    controls: 'Drag back and release to arc rope rings toward the pegs.',
    about: 'A warm seaside boardwalk tribute to classic peg-and-rope toss booths.',
    create({ mode = 'a' } = {}) {
        return {
            left: mode === 'b' ? 12 : 8,
            ring: null,
            landed: [],
            score: 0,
            over: false,
            sounds: [],
            message: 'Toss braided rope rings onto the wooden pegs!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `Rings ${this.left}`; },
            shoot(sx, _sy, dx, dy) {
                if (this.over || this.ring || this.left <= 0) return false;
                const x = Math.max(90, Math.min(430, sx));
                const spd = Math.min(720, Math.hypot(dx, dy) * 3.8);
                const ang = Math.atan2(dy, dx);
                this.ring = { x, y: 468, vx: Math.cos(ang) * spd, vy: Math.sin(ang) * spd, z: 0, vz: 250 };
                this.left--;
                this.sounds.push('clink');
                return true;
            },
            tick(dt) {
                if (this.over || !this.ring) return;
                const r = this.ring;
                r.x += r.vx * dt; r.y += r.vy * dt;
                r.z += r.vz * dt; r.vz -= 620 * dt;
                if (r.z <= 0) {
                    const hit = PEGS.find((p) => Math.hypot(r.x - p.x, r.y - p.y) <= 28);
                    if (hit) {
                        this.score += hit.pts;
                        this.landed.push({ x: hit.x, y: hit.y, hit: true });
                        this.message = `Ringed! +${hit.pts}`;
                        this.sounds.push(hit.pts >= 250 ? 'jackpot' : 'bell');
                    } else {
                        this.landed.push({ x: r.x, y: r.y, hit: false });
                        this.message = 'Missed peg — adjust your toss!';
                        this.sounds.push('drop');
                    }
                    this.ring = null;
                    if (this.left <= 0) {
                        this.over = true;
                        this.message = `Out of rings — Final score: ${this.score}!`;
                        this.sounds.push('over');
                    }
                }
            },
            draw(ctx, w, h, drag) {
                drawWoodPlanks(ctx, 0, 0, w, h, '#946233', '#5c3616');
                for (const p of PEGS) {
                    drawBrassPost(ctx, p.x, p.y, 13);
                    ctx.fillStyle = '#ffe9a8'; ctx.font = 'bold 12px ui-monospace, monospace'; ctx.textAlign = 'center';
                    ctx.fillText(String(p.pts), p.x, p.y + 28);
                }
                for (const l of this.landed) {
                    ctx.strokeStyle = l.hit ? '#ef4444' : '#cbd5e1'; ctx.lineWidth = 6;
                    ctx.beginPath(); ctx.arc(l.x, l.y, 21, 0, Math.PI * 2); ctx.stroke();
                }
                if (this.ring) {
                    const s = 1 + this.ring.z * 0.009;
                    ctx.strokeStyle = '#ef4444'; ctx.lineWidth = 6 * s;
                    ctx.beginPath(); ctx.arc(this.ring.x, this.ring.y - this.ring.z * 0.35, 22 * s, 0, Math.PI * 2); ctx.stroke();
                } else if (drag && !this.over && this.left > 0) {
                    const bx = Math.max(90, Math.min(430, drag.sx));
                    ctx.strokeStyle = '#ffe9a8'; ctx.lineWidth = 3;
                    ctx.beginPath(); ctx.moveTo(bx, 468); ctx.lineTo(bx + (drag.sx - drag.x) * 0.6, 468 + (drag.sy - drag.y) * 0.7); ctx.stroke();
                    ctx.strokeStyle = '#ef4444'; ctx.lineWidth = 6;
                    ctx.beginPath(); ctx.arc(bx, 468, 22, 0, Math.PI * 2); ctx.stroke();
                }
            },
        };
    },
};
