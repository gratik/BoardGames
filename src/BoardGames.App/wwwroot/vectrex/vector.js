import { HEIGHT, WIDTH } from './games/star-sapper.js';

const WHITE = '#a8ffd2';
const DIM = '#4e9b76';
const GLOW = '#48ff9a';

function path(pen, points, close = false) {
    pen.beginPath();
    pen.moveTo(points[0][0], points[0][1]);
    for (const point of points.slice(1)) pen.lineTo(point[0], point[1]);
    if (close) pen.closePath();
}

export class Vector {
    constructor(canvas) {
        this.canvas = canvas;
        this.pen = canvas.getContext('2d');
        this.last = '';
        this.fit();
    }

    fit() {
        const scale = Math.min(3, Math.max(1, (this.canvas.clientWidth || WIDTH) * (devicePixelRatio || 1) / WIDTH));
        this.canvas.width = Math.round(WIDTH * scale);
        this.canvas.height = Math.round(HEIGHT * scale);
        this.scale = scale;
        this.clear(true);
    }

    clear(full = false) {
        const { pen } = this;
        pen.setTransform(1, 0, 0, 1, 0, 0);
        pen.shadowBlur = 0;
        pen.shadowColor = 'transparent';
        pen.fillStyle = full ? '#010604' : '#01060458';
        pen.fillRect(0, 0, this.canvas.width, this.canvas.height);
    }

    stroke(points, close = false, size = 1.15) {
        const { pen } = this;
        path(pen, points, close);
        pen.lineWidth = size;
        pen.strokeStyle = WHITE;
        pen.shadowColor = GLOW;
        pen.shadowBlur = 8;
        pen.stroke();
        pen.shadowBlur = 2;
        pen.strokeStyle = '#eafff0';
        pen.lineWidth = Math.max(.45, size * .38);
        pen.stroke();
    }

    at(x, y, angle, act) {
        const { pen } = this;
        pen.save();
        pen.translate(x, y);
        pen.rotate(angle);
        act();
        pen.restore();
    }

    mine(mine) {
        const radius = [22, 14, 8][mine.size];
        const points = Array.from({ length: 12 }, (_, i) => {
            const r = radius * (i % 2 ? .56 : 1);
            const angle = i * Math.PI / 6 + mine.angle;
            return [mine.x + Math.cos(angle) * r, mine.y + Math.sin(angle) * r];
        });
        this.stroke(points, true, mine.size === 2 ? .85 : 1.15);
        this.pen.save();
        if (mine.type !== 'floating') {
            this.pen.fillStyle = DIM;
            this.pen.globalAlpha = .8;
            this.pen.beginPath();
            this.pen.arc(mine.x, mine.y, mine.size + 2.5, 0, Math.PI * 2);
            this.pen.fill();
        }
        this.pen.restore();
    }

    ship(ship, thrust, blinking) {
        if (blinking) return;
        this.at(ship.x, ship.y, ship.angle, () => {
            this.stroke([[10, 0], [-7, -7], [-3, 0], [-7, 7], [10, 0]], false);
            if (thrust) this.stroke([[-4, -3], [-13 - 6 * Math.random(), 0], [-4, 3]], false, .9);
        });
    }

    text(value, x, y, size = 10, align = 'left') {
        const { pen } = this;
        pen.save();
        pen.font = `${size}px "Courier New", monospace`;
        pen.textAlign = align;
        pen.fillStyle = WHITE;
        pen.shadowColor = GLOW;
        pen.shadowBlur = 6;
        pen.fillText(value, x, y);
        pen.restore();
    }

    show(game, state) {
        this.clear();
        const { pen } = this;
        const reduceMotion = typeof matchMedia === 'function' && matchMedia('(prefers-reduced-motion: reduce)').matches;
        const sxShake = !reduceMotion && game.shakeTimer > 0 ? (Math.random() - 0.5) * game.shake * 2 : 0;
        const syShake = !reduceMotion && game.shakeTimer > 0 ? (Math.random() - 0.5) * game.shake * 2 : 0;
        pen.setTransform(this.scale, 0, 0, this.scale, sxShake * this.scale, syShake * this.scale);
        pen.lineJoin = 'round';
        pen.lineCap = 'round';

        if (typeof game.draw === 'function') {
            game.draw(this, state);
            pen.setTransform(1, 0, 0, 1, 0, 0);
            const sx = game.ship?.x ?? game.x ?? 0;
            const sy = game.ship?.y ?? game.y ?? 0;
            const sa = game.ship?.angle ?? game.angle ?? 0;
            this.last = `${game.field ?? game.level ?? 1}:${game.score}:${game.lives}:${Math.round(sx)}:${Math.round(sy)}:${Number(sa).toFixed(2)}`;
            return;
        }

        for (const mine of game.mines) this.mine(mine);
        for (const bullet of game.bullets) this.stroke([[bullet.x - bullet.vx * .009, bullet.y - bullet.vy * .009], [bullet.x, bullet.y]], false, 1);
        for (const fireball of game.fireballs) {
            const a = Math.atan2(fireball.vy, fireball.vx);
            this.stroke([[fireball.x - Math.cos(a) * 7, fireball.y - Math.sin(a) * 7], [fireball.x, fireball.y], [fireball.x + Math.sin(a) * 4, fireball.y - Math.cos(a) * 4]], false);
        }
        if (game.layer) {
            this.at(game.layer.x, game.layer.y, 0, () => {
                this.stroke([[-25, 0], [-17, -7], [10, -9], [22, 0], [10, 9], [-17, 7], [-25, 0]], false);
                this.stroke([[-3, -8], [-3, 8]], false, .8);
            });
        }
        for (const burst of game.bursts) {
            const size = (240 - burst.life) * .12 + 3;
            const points = Array.from({ length: 16 }, (_, i) => {
                const angle = i * Math.PI / 8;
                return [burst.x + Math.cos(angle) * size * (i % 2 ? .55 : 1), burst.y + Math.sin(angle) * size * (i % 2 ? .55 : 1)];
            });
            this.stroke(points, false, .9);
        }
        const shipBlinking = game.invulnerable > 0 && game.elapsed > 150 && Math.floor(game.invulnerable / 100) % 2 === 1;
        this.ship(game.ship, game.thrustHeld || game.stickThrust > 0, shipBlinking);

        this.text(String(game.score).padStart(6, '0'), 18, 24, 12);
        this.text(`FIELD ${game.field}`, WIDTH - 18, 24, 10, 'right');
        for (let i = 0; i < Math.max(0, game.lives); i++) {
            this.at(20 + i * 14, HEIGHT - 20, -Math.PI / 2, () => this.stroke([[6, 0], [-4, -4], [-2, 0], [-4, 4], [6, 0]], false, .8));
        }
        if (game.warpAt > 0) this.text(`WARP ${Math.ceil(game.warpAt / 1000)}`, WIDTH - 18, HEIGHT - 16, 9, 'right');
        if (game.fieldWait > 0) this.text('FIELD CLEAR', WIDTH / 2, HEIGHT / 2 - 35, 17, 'center');
        if (game.over) {
            this.text('SHIP LOST', WIDTH / 2, HEIGHT / 2 - 12, 18, 'center');
            this.text('PRESS 1 TO RETURN', WIDTH / 2, HEIGHT / 2 + 16, 10, 'center');
        } else if (state === 'paused') {
            this.text('PAUSED', WIDTH / 2, HEIGHT / 2, 18, 'center');
        }
        pen.setTransform(1, 0, 0, 1, 0, 0);
        this.last = `${game.field}:${game.score}:${game.lives}:${Math.round(game.ship.x)}:${Math.round(game.ship.y)}:${game.ship.angle.toFixed(2)}`;
    }
}
