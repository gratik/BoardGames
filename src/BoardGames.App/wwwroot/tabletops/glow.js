// A vacuum fluorescent display: shapes of coloured light behind smoked glass. As on the real thing every
// shape has its fixed place and colour, and a game only lights them. Drawn on a canvas, for the glow.

export const WIDTH = 480;
export const HEIGHT = 376;

/** The phosphors. */
export const CYAN = '#5ff5e4';
export const RED = '#ff5340';
export const AMBER = '#ffc83d';
export const GREEN = '#7dff72';
export const BLUE = '#4d8dff';

const SOFT = 8; // the glow is drawn this many times smaller and stretched back, which blurs it

/** A place in the display: { colour, d, x, y }, d an SVG path around its own origin. Overlaps cut holes. */
export class Glow {
    constructor(canvas, places) {
        this.canvas = canvas;
        this.pen = canvas.getContext('2d');
        this.places = new Map(Object.entries(places).map(([id, p]) => {
            const path = new Path2D();
            path.addPath(new Path2D(p.d), new DOMMatrix().translate(p.x, p.y));
            return [id, { colour: p.colour, path }];
        }));
        this.soft = Object.assign(document.createElement('canvas'), { width: WIDTH / SOFT, height: HEIGHT / SOFT });
        this.unlit = document.createElement('canvas');
        this.now = '';
        this.fit();
    }

    /** Matches the canvas to its size on the page, and draws the unlit display once. */
    fit() {
        const scale = Math.min(3, Math.max(1, (this.canvas.clientWidth || WIDTH) * (window.devicePixelRatio || 1) / WIDTH));
        this.canvas.width = this.unlit.width = Math.round(WIDTH * scale);
        this.canvas.height = this.unlit.height = Math.round(HEIGHT * scale);
        this.scale = scale;
        const pen = this.unlit.getContext('2d');
        pen.fillStyle = '#07090b';
        pen.fillRect(0, 0, this.unlit.width, this.unlit.height);
        pen.scale(scale, scale);
        pen.globalAlpha = 0.018;
        for (const { path } of this.places.values()) {
            pen.fillStyle = '#b9d6d2';
            pen.fill(path, 'evenodd');
        }
        // The fine wire mesh in front of the phosphor.
        pen.globalAlpha = 0.05;
        pen.fillStyle = '#9fb4b8';
        for (let x = 0; x < WIDTH; x += 4) pen.fillRect(x, 0, 0.6, HEIGHT);
        this.now = '';
    }

    show(ids) {
        const key = ids.join(' ');
        if (key === this.now) return;
        this.now = key;
        const lit = ids.map((id) => this.places.get(id)).filter(Boolean);
        const soft = this.soft.getContext('2d');
        soft.setTransform(1 / SOFT, 0, 0, 1 / SOFT, 0, 0);
        soft.clearRect(0, 0, WIDTH, HEIGHT);
        const { pen } = this;
        pen.setTransform(1, 0, 0, 1, 0, 0);
        pen.globalCompositeOperation = 'source-over';
        pen.globalAlpha = 1;
        pen.drawImage(this.unlit, 0, 0);
        pen.setTransform(this.scale, 0, 0, this.scale, 0, 0);
        for (const { colour, path } of lit) {
            soft.fillStyle = pen.fillStyle = colour;
            soft.fill(path, 'evenodd');
            pen.fill(path, 'evenodd');
        }
        pen.globalCompositeOperation = 'lighter';
        pen.imageSmoothingQuality = 'high';
        pen.globalAlpha = 0.4;
        pen.drawImage(this.soft, 0, 0, WIDTH, HEIGHT);
        // The hot middle of each shape.
        pen.globalAlpha = 0.07;
        pen.fillStyle = '#ffffff';
        for (const { path } of lit) pen.fill(path, 'evenodd');
    }
}

const BARS = {
    a: 'M2 0H14L11 4H5Z', b: 'M16 1V14L12 12V5Z', c: 'M16 16V29L12 25V18Z', d: 'M2 30H14L11 26H5Z',
    e: 'M0 16V29L4 25V18Z', f: 'M0 1V14L4 12V5Z', g: 'M2 15L5 13H11L14 15 11 17H5Z',
};
const DIGITS = ['abcdef', 'bc', 'abged', 'abgcd', 'fgbc', 'afgcd', 'afgedc', 'abc', 'abcdefg', 'abcdfg'];

/** Places for a number with so many digits. */
export function digitPlaces(x, y, count, colour) {
    return Object.fromEntries(Array.from({ length: count }, (_, i) =>
        Object.entries(BARS).map(([bar, d]) => [`digit-${i}-${bar}`, { colour, d, x: x + i * 21, y }])).flat());
}

export function number(n, count) {
    const text = String(Math.min(n, 10 ** count - 1)).padStart(count);
    return [...text].flatMap((c, i) => (c === ' ' ? [] : [...DIGITS[+c]].map((bar) => `digit-${i}-${bar}`)));
}
