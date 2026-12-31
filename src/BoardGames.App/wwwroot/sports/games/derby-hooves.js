// Derby Hooves (#209): Vintage mechanical tin-horse racing carnival track.
import { drawBaize } from '../../electromech/stage3d.js';

export const GAME = {
    id: 'derby-hooves',
    name: 'Derby Hooves',
    like: { name: 'Boardwalk Horse Derby', year: 1930 },
    tagline: 'Tap briskly in rhythm to drive your mechanical tin racer past three rivals to the brass bell!',
    games: { a: 'Standard Derby', b: 'Fast Track' },
    how: [
        'Click/tap the track (or press Space) to gallop your blue tin horse forward.',
        'Cross the checkered white finish line at the right side before the other three racers!',
        'Quicker finishes earn higher brass-bell trophy scores.',
    ],
    controls: 'Tap/click anywhere on the track or press Space repeatedly to sprint!',
    about: 'A vintage midway homage to mechanical slot-track horse derbies.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const fast = mode === 'b';
        return {
            horses: [
                { name: 'You', x: 58, col: '#2563eb' },
                { name: 'Red', x: 58, col: '#dc2626' },
                { name: 'Gold', x: 58, col: '#ca8a04' },
                { name: 'Green', x: 58, col: '#16a34a' },
            ],
            score: 0,
            elapsed: 0,
            over: false,
            sounds: [],
            message: 'Tap or press Space rapidly to gallop ahead!',
            get scoreLabel() { return 'Score'; },
            get roundLabel() { return `${Math.round((this.horses[0].x - 58) / 4.0)}%`; },
            tap() {
                if (this.over) return false;
                this.horses[0].x += 19;
                this.score += 10;
                this.sounds.push('ratchet');
                if (this.horses[0].x >= 458) {
                    this.over = true;
                    this.score += Math.max(100, Math.round(500 - this.elapsed * 20));
                    this.message = `PHOTO FINISH! YOU WIN! Score ${this.score}`;
                    this.sounds.push('jackpot');
                }
                return true;
            },
            tick(dt) {
                if (this.over) return;
                this.elapsed += dt;
                const spd = fast ? 62 : 46;
                for (let i = 1; i < 4; i++) {
                    this.horses[i].x += (spd + rng() * 24) * dt;
                    if (this.horses[i].x >= 458) {
                        this.over = true;
                        this.message = `${this.horses[i].name} won the race! Try again!`;
                        this.sounds.push('over');
                        return;
                    }
                }
            },
            draw(ctx, w, h) {
                drawBaize(ctx, 0, 0, w, h, '#3d7d44', '#1d4522');
                for (let i = 0; i < 4; i++) {
                    const y = 104 + i * 98;
                    ctx.fillStyle = '#4a3728'; ctx.fillRect(28, y + 18, w - 56, 12);
                    ctx.fillStyle = 'rgba(255,255,255,0.22)'; ctx.fillRect(28, y + 22, w - 56, 3);
                }
                // Checkered finish line
                for (let y = 52; y < h - 52; y += 16) {
                    ctx.fillStyle = ((y / 16) | 0) % 2 === 0 ? '#fff' : '#111';
                    ctx.fillRect(458, y, 16, 16);
                }
                this.horses.forEach((hr, i) => {
                    const y = 104 + i * 98;
                    const bob = this.over ? 0 : Math.sin(this.elapsed * (i === 0 ? 10 : 8) + i) * 3;
                    ctx.save();
                    ctx.translate(hr.x, y + bob);
                    // Drop shadow on turf track
                    ctx.fillStyle = 'rgba(0,0,0,0.38)';
                    ctx.beginPath(); ctx.ellipse(0, 20 - bob, 24, 6, 0, 0, Math.PI * 2); ctx.fill();
                    // Tin horse legs
                    ctx.strokeStyle = '#1e1b18'; ctx.lineWidth = 3.5;
                    ctx.beginPath();
                    ctx.moveTo(-12, 8); ctx.lineTo(-18, 22);
                    ctx.moveTo(10, 8); ctx.lineTo(18, 21);
                    ctx.stroke();
                    // Horse torso, neck, head & tail
                    ctx.fillStyle = hr.col; ctx.strokeStyle = '#fff5d6'; ctx.lineWidth = 1.6;
                    ctx.beginPath(); ctx.ellipse(0, 2, 20, 10, -0.05, 0, Math.PI * 2); ctx.fill(); ctx.stroke();
                    ctx.beginPath(); ctx.moveTo(10, -3); ctx.lineTo(22, -16); ctx.lineTo(31, -12); ctx.lineTo(27, -5); ctx.lineTo(16, 4); ctx.closePath(); ctx.fill(); ctx.stroke();
                    ctx.fillStyle = '#3b2412';
                    ctx.beginPath(); ctx.moveTo(-19, -2); ctx.lineTo(-29, 8); ctx.lineTo(-21, 7); ctx.closePath(); ctx.fill();
                    // Jockey cap & jersey
                    ctx.fillStyle = i === 0 ? '#fde047' : '#ffffff';
                    ctx.beginPath(); ctx.arc(0, -10, 6.5, 0, Math.PI * 2); ctx.fill();
                    ctx.fillStyle = hr.col;
                    ctx.fillRect(-5, -16, 11, 5);
                    ctx.restore();
                });
            },
        };
    },
};
