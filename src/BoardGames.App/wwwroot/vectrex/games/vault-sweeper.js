import { WIDTH, HEIGHT, VectorGame, clamp, dist, drawBox, drawRing, drawHud, isBlinking } from '../arcade.js';

export class VaultSweeper extends VectorGame {
    constructor(opts) { super(opts); this.restart(); }

    restart() {
        this.score = 0; this.lives = 3; this.field = 1; this.over = false; this.bonus = false;
        this.elapsed = 0; this.bursts = []; this.carrying = 0;
        this.x = WIDTH / 2; this.y = HEIGHT - 76;
        this.newVault();
    }

    newVault() {
        this.coins = [];
        for (let r = 0; r < 5; r++) for (let c = 0; c < 5; c++) {
            this.coins.push({ x: 56 + c * 62, y: 78 + r * 64 });
        }
        this.thieves = Array.from({ length: 2 + Math.min(2, this.field) }, (_, i) => ({
            x: i % 2 ? 44 : WIDTH - 44,
            y: 78 + i * 70,
            sp: 38 + this.field * 6,
        }));
    }

    special() {
        if (this.specialCd > 0) return;
        this.specialCd = 4000;
        this.point(this.carrying * 50, 'stage');
        this.carrying = 0;
    }

    update(ms) {
        if (this.over) return;
        const dt = ms / 1000;
        this.tickTimers(ms);
        this.x = clamp(this.x + this.stickX * 135 * dt, 22, WIDTH - 22);
        this.y = clamp(this.y + this.stickY * 135 * dt, 52, HEIGHT - 46);

        // Scoop coins.
        const got = this.coins.filter((c) => dist(c.x, c.y, this.x, this.y) < 16);
        if (got.length) {
            this.coins = this.coins.filter((c) => !got.includes(c));
            this.carrying += got.length;
            this.point(got.length * 40);
        }
        // Deposit at bottom bank chute.
        if (this.carrying > 0 && Math.abs(this.x - WIDTH / 2) < 34 && this.y > HEIGHT - 66) {
            this.point(this.carrying * 60, 'home');
            this.carrying = 0;
        }
        for (const t of this.thieves) {
            const a = Math.atan2(this.y - t.y, this.x - t.x);
            t.x += Math.cos(a) * t.sp * dt;
            t.y += Math.sin(a) * t.sp * dt;
            if (dist(t.x, t.y, this.x, this.y) < 16 && this.invulnerable <= 0) {
                this.loseLife(() => { this.x = WIDTH / 2; this.y = HEIGHT - 76; });
                return;
            }
        }
        if (this.coins.length === 0) { this.field++; this.point(400, 'fanfare'); this.newVault(); }
    }

    advise() {
        const target = this.carrying >= 4 ? { x: WIDTH / 2, y: HEIGHT - 54 } : this.coins[0];
        if (!target) return { x: 0, y: 0, fire: false };
        const a = Math.atan2(target.y - this.y, target.x - this.x);
        return { x: Math.cos(a), y: Math.sin(a), fire: false, warp: this.carrying >= 4 && this.specialCd <= 0 };
    }

    draw(v, state) {
        drawBox(v, WIDTH / 2, HEIGHT - 48, 66, 22, 1.1);
        v.text('BANK', WIDTH / 2, HEIGHT - 44, 9, 'center');
        for (const c of this.coins) drawRing(v, c.x, c.y, 4, 6, 0, 0.9);
        for (const t of this.thieves) drawBox(v, t.x, t.y, 16, 16, 1.1);
        if (!isBlinking(this)) {
            drawRing(v, this.x, this.y, 10, 8, this.elapsed / 140, 1.15);
            if (this.carrying > 0) v.text(String(this.carrying), this.x, this.y + 4, 8, 'center');
        }
        this.drawBursts(v);
        drawHud(v, this, state, `BAG ${this.carrying}`);
    }
}

export default {
    id: 'vault-sweeper', name: 'Vault Sweeper',
    tagline: 'Vacuum coins off the vault floor and bank them before the thieves close in.',
    like: { name: 'Clean Sweep', year: 1982 },
    overlay: 'rgba(125, 255, 212, 0.14)',
    buttons: ['Start', 'Bank', 'Move', 'Hold'],
    prompt: 'Sweep the vault.',
    games: { a: 'Sweep', b: 'Rush' },
    how: ['Move with the stick to scoop coins.', 'Bring coins to the BANK chute at the bottom (or press Button 2 to quick-bank).', 'Avoid the square thieves.'],
    scores: 'Coin 40. Banked 60 each. Vault cleared 400. Extra life at 10,000.',
    create: (o) => new VaultSweeper(o),
};
