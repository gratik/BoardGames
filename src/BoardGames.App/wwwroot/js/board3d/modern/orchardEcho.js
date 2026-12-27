import { startBoard, slab, text, swapPieces } from './kit.js';

const paper = ['#fff7de', '#ff9991', '#b6e984', '#d2c096', '#91c3fa'];
const labels = ['', 'Apple', 'Pear', 'Leaf', 'Frost'];

export default {
    build(B, scene, mats) {
        const board = startBoard(B, scene, mats, {
            name: 'orchard', w: 10, d: 7, beta: 0.25,
            draw(ctx) { ctx.fillStyle = '#344831'; ctx.fillRect(0, 0, ctx.canvas.width, ctx.canvas.height); }
        });
        for (let r = 0; r < 5; r++)
            for (let c = 0; c < 5; c++)
                board.spot(r * 12 + c, (c - 2) * 2, (2 - r) * 1.4, 1.94, 1.34);
        return board;
    },
    variant(s, i) {
        const word = s.orchardWords?.[i];
        return word ? [word, Math.floor(s.counts[i] / 1000), s.pieces[i] === 'Queen' ? 1 : 0].join('|') : 'none';
    },
    piece(f, kind, owner, variant) {
        const root = f.root('orchard');
        if (variant === 'none') return root;
        const [word, colour, picked] = variant.split('|');
        const tile = slab(f, 'fruit-' + variant, {
            w: 1.92, d: 1.31, body: paper[colour],
            draw(ctx, w, h) {
                ctx.fillStyle = paper[colour];
                ctx.fillRect(0, 0, w, h);
                text(ctx, word, w/2, h/2, Math.min(h*.33, w*1.52/word.length), '#201909', { font: 'sans-serif' });
                text(ctx, labels[colour], w/2, h*.82, h*.19, '#201909');
                if (+picked) ctx.fillRect(w*.04, h*.5, w*.92, h*.035);
            }
        });
        tile.parent = root;
        return root;
    },
    sync(r, s, next) { swapPieces(r, next); return true; },
    mark() {}
};
