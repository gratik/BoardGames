// Quilt Patch (quilt-block) — 1850s American geometric pinwheel & star quilt blocks (#316).
const TARGETS = [
    { name: 'Pinwheel', dirs: [0, 1, 3, 2] },
    { name: 'Hourglass', dirs: [1, 2, 0, 3] },
    { name: 'Diamond Star', dirs: [2, 3, 1, 0] },
];

export function createQuiltBlock({ mode = 'a' } = {}) {
    let idx = 0;
    let dirs = [2, 0, 1, 3];
    let score = 0;
    let over = false;
    let message = `Rotate all 4 half-square triangles to match the ${TARGETS[0].name} quilt block.`;

    function drawPatch(d, size = 56) {
        const deg = d * 90;
        return `<svg viewBox="0 0 60 60" width="${size}" height="${size}">
            <g transform="rotate(${deg} 30 30)">
                <polygon points="0,0 60,0 0,60" fill="#f59e0b"/>
                <polygon points="60,60 60,0 0,60" fill="#0f766e"/>
            </g>
        </svg>`;
    }

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Sewn!' : `${TARGETS[idx].name} (${idx + 1}/${TARGETS.length})`; },
        get over() { return over; },
        get dirs() { return [...dirs]; },
        get target() { return TARGETS[idx].dirs; },
        get message() { return message; },
        turn(i) {
            if (over || i < 0 || i >= 4) return;
            dirs[i] = (dirs[i] + 1) % 4;
            const tgt = TARGETS[idx].dirs;
            if (tgt.every((v, k) => dirs[k] === v)) {
                score += mode === 'b' ? 220 : 150;
                if (idx + 1 >= TARGETS.length) {
                    over = true;
                    message = `All ${TARGETS.length} quilt blocks sewn! Final score ${score}.`;
                } else {
                    const prev = TARGETS[idx].name;
                    idx++;
                    dirs = [(TARGETS[idx].dirs[0] + 1) % 4, (TARGETS[idx].dirs[1] + 2) % 4, TARGETS[idx].dirs[2], (TARGETS[idx].dirs[3] + 3) % 4];
                    message = `${prev} sewn! Next pattern: ${TARGETS[idx].name}.`;
                }
            } else {
                const matched = tgt.filter((v, k) => dirs[k] === v).length;
                message = `${matched}/4 triangles match ${TARGETS[idx].name}.`;
            }
        },
        mount(host, { redraw, playSnap }) {
            host.innerHTML = '';
            const row = document.createElement('div');
            row.className = 'cr-row';
            row.style.gap = '1.5rem';

            const tgtBox = document.createElement('div');
            tgtBox.innerHTML = `<div style="font-size:0.74rem;color:#99f6e4;text-align:center;margin-bottom:4px;">PATTERN</div>`;
            const tg = document.createElement('div');
            tg.className = 'cr-grid'; tg.style.gridTemplateColumns = 'repeat(2, 42px)';
            TARGETS[idx].dirs.forEach((d) => {
                const cell = document.createElement('div');
                cell.innerHTML = drawPatch(d, 42);
                tg.appendChild(cell);
            });
            tgtBox.appendChild(tg);

            const workBox = document.createElement('div');
            workBox.innerHTML = `<div style="font-size:0.74rem;color:#fde68a;text-align:center;margin-bottom:4px;">YOUR BLOCK</div>`;
            const wg = document.createElement('div');
            wg.className = 'cr-grid'; wg.style.gridTemplateColumns = 'repeat(2, 56px)';
            dirs.forEach((d, i) => {
                const b = document.createElement('button');
                b.type = 'button';
                b.style.cssText = 'padding:0;border:2px solid #99f6e4;background:none;cursor:pointer;line-height:0;border-radius:4px;overflow:hidden;';
                b.innerHTML = drawPatch(d, 56);
                b.addEventListener('click', () => { playSnap?.(480 + d * 60, 0.04); this.turn(i); redraw(); });
                wg.appendChild(b);
            });
            workBox.appendChild(wg);

            row.append(tgtBox, workBox);
            host.appendChild(row);
        },
    };
}

export const GAME = {
    id: 'quilt-block',
    name: 'Quilt Patch',
    tagline: 'Rotate amber-and-teal half-square triangles into classic Pinwheel and Star blocks.',
    games: { a: 'Standard Quilt', b: 'Master Stitch' },
    how: [
        'Compare the miniature target pattern on the left with your four stitch squares.',
        'Click any quadrant of your block to rotate it 90° clockwise.',
        'Complete Pinwheel, Hourglass, and Diamond Star to finish the sampler.',
    ],
    controls: 'Click quadrants to turn 90°, or press Reset to start the sampler fresh.',
    about: 'Inspired by 1850s American geometric patchwork quilt blocks.',
    create: createQuiltBlock,
};
