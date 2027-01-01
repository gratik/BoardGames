// Hex Mosaic (hex-mosaic) — c. 1890 Victorian encaustic tilework rosettes (#315).
export function createHexMosaic({ mode = 'a' } = {}) {
    const startRots = mode === 'b' ? [1, 3, 5, 2, 4, 3] : [1, 2, 4, 1, 5, 2];
    let rots = [...startRots];
    let moves = 0;
    let score = 0;
    let over = false;
    let message = 'Rotate every hexagonal tile until all spokes align to 0° pointing inward.';

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Aligned!' : `Moves ${moves}`; },
        get over() { return over; },
        get rots() { return rots; },
        get message() { return message; },
        rotate(idx) {
            if (over || idx < 0 || idx >= rots.length) return;
            rots[idx] = (rots[idx] + 1) % 6;
            moves++;
            if (mode === 'b') {
                const n = (idx + 1) % rots.length;
                rots[n] = (rots[n] + 1) % 6;
            }
            const aligned = rots.filter((r) => r === 0).length;
            score = aligned * 60 + Math.max(0, 120 - moves * 4);
            if (aligned === rots.length) {
                over = true;
                message = `Victorian rosette locked in ${moves} turns! Score ${score}.`;
            } else {
                message = `${aligned}/${rots.length} tiles aligned inward.`;
            }
        },
        mount(host, { redraw, playSnap }) {
            host.innerHTML = '';
            const grid = document.createElement('div');
            grid.className = 'cr-grid';
            grid.style.gridTemplateColumns = 'repeat(3, 72px)';
            grid.style.gap = '10px';
            rots.forEach((r, idx) => {
                const btn = document.createElement('button');
                btn.type = 'button';
                btn.className = `cr-tile${r === 0 ? ' is-filled' : ''}`;
                btn.style.cssText = 'width:72px;height:72px;border-radius:16px;font-size:1.5rem;';
                btn.textContent = r === 0 ? '◆' : '▸';
                btn.style.transform = `rotate(${r * 60}deg)`;
                btn.addEventListener('click', () => { playSnap?.(520 + r * 40, 0.04); this.rotate(idx); redraw(); });
                grid.appendChild(btn);
            });
            host.appendChild(grid);
        },
    };
}

export const GAME = {
    id: 'hex-mosaic',
    name: 'Hex Mosaic',
    tagline: 'Align encaustic hexagonal tiles into a seamless Victorian rosette ring.',
    games: { a: 'Single Turn', b: 'Coupled Pair' },
    how: [
        'Each tile rotates in 60° steps until its marker locks upright as a gold diamond (◆).',
        'Single Turn rotates one tile at a time; Coupled Pair nudges its clockwise neighbor too.',
        'Lock all six tiles in the fewest turns for the highest craftsmanship score.',
    ],
    controls: 'Click any tile to rotate it 60° clockwise, or press Reset to scramble.',
    about: 'Inspired by c. 1890 Victorian ceramic and encaustic floor tilework.',
    create: createHexMosaic,
};
