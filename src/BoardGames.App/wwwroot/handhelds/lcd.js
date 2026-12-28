// The LCD: everything that can ever show is drawn once, as SVG, and a game only switches segments on
// and off. Segments that are off stay faintly visible, as they were on the real thing.

export const WIDTH = 480;
export const HEIGHT = 300;
/** Where the lower screen starts, in a game with two (`screens: 2`): the hinge lies between them. */
export const LOWER = HEIGHT + 12;

// Shapes. Segments are built from ink (dark) and gap (the paper showing through); print is in colour.
export const ink = (d) => `<path class="ink" d="${d}"/>`;
export const gap = (d) => `<path class="gap" d="${d}"/>`;
export const line = (points, width) => `<path class="stroke" stroke-width="${width}" d="M${points.map((p) => p.join(' ')).join('L')}"/>`;
/** A bent arm or leg through three points. */
export const limb = ([a, b, c], width) => `<path class="stroke" stroke-width="${width}" d="M${a.join(' ')}Q${b.join(' ')} ${c.join(' ')}"/>`;
export const ellipse = (x, y, rx, ry, fill) => `<ellipse cx="${x}" cy="${y}" rx="${rx}" ry="${ry}" fill="${fill}"/>`;
export const path = (d, fill, stroke = '', width = 0) => `<path d="${d}" fill="${fill}"${stroke ? ` stroke="${stroke}" stroke-width="${width}" stroke-linecap="round" stroke-linejoin="round"` : ''}/>`;

// The seven bars of a digit, in a box 16 by 30.
export const BARS = {
    a: 'M2 0H14L11 4H5Z', b: 'M16 1V14L12 12V5Z', c: 'M16 16V29L12 25V18Z', d: 'M2 30H14L11 26H5Z',
    e: 'M0 16V29L4 25V18Z', f: 'M0 1V14L4 12V5Z', g: 'M2 15L5 13H11L14 15 11 17H5Z',
};
export const DIGITS = ['abcdef', 'bc', 'abged', 'abgcd', 'fgbc', 'afgcd', 'afgedc', 'abc', 'abcdefg', 'abcdfg'];

/** Segments for a small number of a game's own, somewhere on its screen; numberLit says which to light. */
export function numberSegments(name, x, y, count) {
    return Object.fromEntries(Array.from({ length: count }, (_, i) => Object.entries(BARS)
        .map(([bar, d]) => [`${name}-${i}-${bar}`, `<g transform="translate(${x + i * 21} ${y})">${ink(d)}</g>`])).flat());
}

export function numberLit(name, n, count) {
    return [...String(n).padStart(count)].flatMap((c, i) => (c === ' ' ? [] : [...DIGITS[+c]].map((bar) => `${name}-${i}-${bar}`)));
}

/** A figure cut out of something dark, about 16 by 30 before it is scaled. */
export const figure = (n) => [...DIGITS[n]].map((bar) => gap(BARS[bar])).join('');

/** The screen of one handheld, inside an svg element. */
export class Screen {
    constructor(svg, game) {
        const { print, segments, score, misses } = game.art();
        this.svg = svg;
        this.on = new Set();
        const digits = [0, 1, 2, 3].map((i) => `<g transform="translate(${score[0] + i * 21 + (i > 1 ? 8 : 0)} ${score[1]})">`
            + Object.entries(BARS).map(([bar, d]) => `<g class="seg" data-seg="digit-${i}-${bar}">${ink(d)}</g>`).join('') + '</g>').join('');
        const colon = `<g class="seg" data-seg="colon" transform="translate(${score[0] + 40} ${score[1]})">${ink('M0 8h5v5h-5zM0 18h5v5h-5z')}</g>`;
        // A game of luck has no misses to mark.
        const marks = !misses ? '' : [0, 1, 2].map((i) => `<g class="seg" data-seg="miss-${i}" transform="translate(${misses[0] + i * 28} ${misses[1]})">${game.missMark}</g>`).join('');
        // tall turns the single pane upright without adding a hinge.
        const width = game.tall ? HEIGHT : WIDTH;
        const height = game.tall ? WIDTH : game.screens === 2 ? LOWER + HEIGHT : HEIGHT;
        const hinge = game.screens === 2 ? `<rect class="hinge" y="${HEIGHT}" width="${WIDTH}" height="${LOWER - HEIGHT}"/>` : '';
        svg.setAttribute('viewBox', `0 0 ${width} ${height}`);
        svg.style.setProperty('aspect-ratio', `${width} / ${height}`);
        // The art is written by hand in games/*.js; nothing from a player or the network goes through here.
        svg.innerHTML = `<g class="print">${print}</g>`
            + Object.entries(segments).map(([id, body]) => `<g class="seg" data-seg="${id}">${body}</g>`).join('') + digits + colon + marks + hinge;
        this.segments = new Map([...svg.querySelectorAll('.seg')].map((el) => [el.dataset.seg, el]));
    }

    /** Lights exactly these segments. */
    show(ids) {
        const next = new Set(ids);
        for (const id of this.on) if (!next.has(id)) this.segments.get(id)?.classList.remove('is-on');
        for (const id of next) if (!this.on.has(id)) this.segments.get(id)?.classList.add('is-on');
        this.on = next;
    }

    /** Segments for a number, with no leading noughts. */
    static number(n) {
        return bars(String(Math.min(n, 9999)).padStart(4));
    }

    static duel(left, right) {
        return bars(String(left).padStart(2, '0') + String(right).padStart(2, '0'));
    }

    /** Segments for a time of day. */
    static clock(now) {
        const text = String(now.getHours()).padStart(2) + String(now.getMinutes()).padStart(2, '0');
        return [...bars(text), ...(now.getSeconds() % 2 ? [] : ['colon'])];
    }
}

function bars(text) {
    return [...text].flatMap((c, i) => c === ' ' ? [] : [...DIGITS[+c]].map((bar) => `digit-${i}-${bar}`));
}
