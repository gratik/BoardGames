// Fortune Wheel (#186): Weighted brass-peg carnival spinner with leather flapper clicker.
import { drawCabinetWell, drawBrassPost, drawCornerRivets } from '../stage3d.js';
const W = 480;
const H = 600;

const WEDGES = [
    { label: '50', pts: 50, color: '#3b73b5' },
    { label: '100', pts: 100, color: '#2b8a63' },
    { label: '25', pts: 25, color: '#70492e' },
    { label: '200', pts: 200, color: '#d84b36' },
    { label: '50', pts: 50, color: '#3b73b5' },
    { label: '2×', pts: 0, mult: 2, color: '#7f3e98' },
    { label: '75', pts: 75, color: '#e59f34' },
    { label: '150', pts: 150, color: '#2b8a63' },
    { label: '25', pts: 25, color: '#70492e' },
    { label: '500', pts: 500, color: '#f3cb60', jackpot: true },
    { label: '100', pts: 100, color: '#3b73b5' },
    { label: '75', pts: 75, color: '#d84b36' },
];

export const GAME = {
    id: 'fortune-wheel',
    is3D: true,
    name: 'Fortune Wheel',
    like: { name: 'Big Six / Carnival Wheel', year: 1880 },
    tagline: 'Spin the weighted brass-peg wheel past the leather flapper and build your jackpot multiplier.',
    games: { a: '7 Spins', b: 'Jackpot Run' },
    labels: { left: 'Slow Spin', fire: 'Spin!', right: 'Fast Spin' },
    how: [
        'Choose soft, medium, or strong spin power (or click/Space to spin).',
        'Listen for every brass peg clicking past the top leather flapper!',
        'Land on 2× to double your next wedge, or hit the gold 500 jackpot wedge!',
    ],
    scores: 'Gold 500 jackpot · 200 / 150 / 100 / 75 / 50 / 25 · 2× doubles the next spin.',
    controls: '← soft spin · Space medium spin · → strong spin · P pauses.',
    about: 'An original homage to vintage boardwalk carnival wheel cabinets.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const g = {
            score: 0,
            over: false,
            spinsLeft: mode === 'b' ? 10 : 7,
            mult: 1,
            angle: 0,
            omega: 0,
            lastPeg: 0,
            flapperKick: 0,
            spinning: false,
            flash: 0,
            flashText: '',
            sounds: [],
            get counterLabel() { return 'Spins'; },
            get counter() { return this.spinsLeft; },
            hold(btn, down) {
                if (!down) return;
                if (btn === 'left') this.spin(6.5);
                if (btn === 'fire') this.spin(10.5);
                if (btn === 'right') this.spin(14.5);
            },
            press(btn) {
                if (btn === 'fire') this.spin(10.5);
            },
            pointer(_nx, _ny, _down, event) {
                if (event === 'down') this.spin(9 + rng() * 6);
            },
            spin(strength) {
                if (this.over || this.spinning || this.spinsLeft <= 0) return;
                this.spinsLeft--;
                this.spinning = true;
                this.omega = strength + (rng() - 0.5) * 3.8;
                this.sounds.push('solenoid');
            },
            landedWedge() {
                const slice = (Math.PI * 2) / WEDGES.length;
                const norm = ((-this.angle - Math.PI / 2) % (Math.PI * 2) + Math.PI * 2) % (Math.PI * 2);
                const idx = Math.floor(norm / slice) % WEDGES.length;
                return WEDGES[idx];
            },
            tick(dt) {
                if (this.over) return;
                if (this.flash > 0) this.flash = Math.max(0, this.flash - dt);
                if (this.flapperKick > 0) this.flapperKick = Math.max(0, this.flapperKick - dt * 8);
                if (!this.spinning) return;

                this.angle += this.omega * dt;
                this.omega *= Math.pow(0.42, dt);

                const slice = (Math.PI * 2) / WEDGES.length;
                const peg = Math.floor((this.angle % (Math.PI * 2) + Math.PI * 2) % (Math.PI * 2) / slice);
                if (peg !== this.lastPeg) {
                    this.lastPeg = peg;
                    this.flapperKick = 1;
                    this.sounds.push('ratchet');
                }

                if (this.omega < 0.18) {
                    this.omega = 0;
                    this.spinning = false;
                    const w = this.landedWedge();
                    if (w.mult) {
                        this.mult = Math.min(4, this.mult * w.mult);
                        this.flashText = `MULTIPLIER ${this.mult}×!`;
                        this.sounds.push('chime');
                    } else {
                        const earned = w.pts * this.mult;
                        this.score += earned;
                        this.mult = 1;
                        this.flashText = w.jackpot ? `JACKPOT +${earned}!` : `+${earned}`;
                        this.sounds.push(w.jackpot ? 'jackpot' : 'bell');
                    }
                    this.flash = 1.4;
                    if (this.spinsLeft <= 0) {
                        this.over = true;
                        this.sounds.push('over');
                    }
                }
            },
            draw(ctx) {
                // Vintage 1880s Big Six carnival midway curtain booth with glowing string bulbs
                drawCabinetWell(ctx, W, H, '#4d141c', '#1c0609');
                for (let sx = 0; sx < W; sx += 44) {
                    ctx.fillStyle = ((sx / 44) | 0) % 2 === 0 ? 'rgba(140,28,36,0.34)' : 'rgba(20,5,8,0.28)';
                    ctx.fillRect(sx, 0, 44, H);
                }
                for (let bx = 34; bx <= W - 34; bx += 52) {
                    ctx.fillStyle = 'rgba(255,224,130,0.28)';
                    ctx.beginPath(); ctx.arc(bx, 34, 10, 0, Math.PI * 2); ctx.fill();
                    ctx.fillStyle = '#fff3b0';
                    ctx.beginPath(); ctx.arc(bx, 34, 4.5, 0, Math.PI * 2); ctx.fill();
                }

                const cx = 240, cy = 290, r = 192;
                const slice = (Math.PI * 2) / WEDGES.length;

                // Heavy walnut A-frame carnival pedestal stand behind the wheel
                ctx.fillStyle = '#361e10';
                ctx.beginPath(); ctx.moveTo(cx - 32, cy); ctx.lineTo(cx - 115, 588); ctx.lineTo(cx - 72, 588); ctx.lineTo(cx - 10, cy + 40); ctx.closePath(); ctx.fill();
                ctx.beginPath(); ctx.moveTo(cx + 32, cy); ctx.lineTo(cx + 115, 588); ctx.lineTo(cx + 72, 588); ctx.lineTo(cx + 10, cy + 40); ctx.closePath(); ctx.fill();
                ctx.strokeStyle = '#c89b44'; ctx.lineWidth = 2;
                ctx.strokeRect(cx - 122, 578, 244, 12);

                // Cast shadow & carved dark-wood outer rim ring
                ctx.fillStyle = 'rgba(0,0,0,0.58)';
                ctx.beginPath(); ctx.arc(cx + 4, cy + 12, r + 10, 0, Math.PI * 2); ctx.fill();
                ctx.fillStyle = '#29150b';
                ctx.beginPath(); ctx.arc(cx, cy, r + 8, 0, Math.PI * 2); ctx.fill();
                ctx.strokeStyle = '#d9ad4f'; ctx.lineWidth = 3; ctx.stroke();

                ctx.save();
                ctx.translate(cx, cy);
                ctx.rotate(this.angle);

                for (let i = 0; i < WEDGES.length; i++) {
                    const w = WEDGES[i];
                    const a0 = i * slice;
                    ctx.fillStyle = w.color;
                    ctx.beginPath(); ctx.moveTo(0, 0); ctx.arc(0, 0, r, a0, a0 + slice); ctx.closePath(); ctx.fill();
                    // Gold leaf pinstriping borders & alternating inner accent band
                    ctx.strokeStyle = '#f3d280'; ctx.lineWidth = 2.5; ctx.stroke();
                    ctx.strokeStyle = 'rgba(255,244,200,0.32)'; ctx.lineWidth = 6;
                    ctx.beginPath(); ctx.arc(0, 0, r - 12, a0 + 0.04, a0 + slice - 0.04); ctx.stroke();

                    ctx.save();
                    ctx.rotate(a0 + slice / 2);
                    ctx.fillStyle = w.jackpot ? '#241405' : '#fff6df';
                    ctx.font = 'bold 20px Georgia, serif';
                    ctx.textAlign = 'right'; ctx.textBaseline = 'middle';
                    ctx.fillText(w.label, r - 26, 0);
                    ctx.restore();

                    drawBrassPost(ctx, Math.cos(a0) * (r - 2), Math.sin(a0) * (r - 2), 6.5);
                }

                // Overhead 3D lacquer gloss
                const sheen = ctx.createRadialGradient(-40, -60, 12, 0, 0, r);
                sheen.addColorStop(0, 'rgba(255,250,225,0.22)');
                sheen.addColorStop(0.6, 'rgba(0,0,0,0)');
                sheen.addColorStop(1, 'rgba(0,0,0,0.34)');
                ctx.fillStyle = sheen;
                ctx.beginPath(); ctx.arc(0, 0, r, 0, Math.PI * 2); ctx.fill();

                // Ornate cast-brass hub rosette
                drawBrassPost(ctx, 0, 0, 38);
                ctx.strokeStyle = '#4a2f08'; ctx.lineWidth = 2;
                ctx.beginPath(); ctx.arc(0, 0, 29, 0, Math.PI * 2); ctx.stroke();
                ctx.fillStyle = '#241405'; ctx.font = 'bold 18px ui-monospace, monospace';
                ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
                ctx.fillText(`${this.mult}×`, 0, 1);
                ctx.restore();

                // Classic bolted black-leather tapered flapper clapper at 12 o'clock
                ctx.save();
                ctx.translate(cx, cy - r - 12);
                ctx.rotate(-this.flapperKick * 0.45);
                ctx.fillStyle = '#1b1411';
                ctx.beginPath(); ctx.moveTo(-12, -14); ctx.lineTo(12, -14); ctx.lineTo(4, 34); ctx.lineTo(-4, 34); ctx.closePath();
                ctx.fill();
                ctx.strokeStyle = '#d9ad4f'; ctx.lineWidth = 2.5; ctx.stroke();
                drawBrassPost(ctx, 0, -6, 6);
                ctx.restore();

                ctx.fillStyle = '#ffe9a8';
                ctx.font = 'bold 23px Georgia, serif';
                ctx.textAlign = 'center';
                if (this.flash > 0) ctx.fillText(this.flashText, 240, 536);
                else ctx.fillText(this.spinning ? 'ROUND AND ROUND…' : 'SPIN THE BIG SIX!', 240, 536);
                drawCornerRivets(ctx, W, H, 18);
            },
        };
        return g;
    },
};
