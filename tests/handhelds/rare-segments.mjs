import { DENS, maze, walk } from '../../src/BoardGames.App/wwwroot/handhelds/games/let-sleeping-bears-lie.js';

// Visit every reachable arrangement, including wrong turns and fruitless pushes.
function visitDens(handheld, look) {
    const g = handheld.create({});
    for (let index = 0; index < DENS; index++) for (let flip = 0; flip < 4; flip++) {
        Object.assign(g, { index, flip });
        g.restart();
        const queue = [maze(index, flip)];
        const seen = new Set();
        for (const state of queue) {
            const id = [state.mouse, ...state.logs].join();
            if (seen.has(id)) continue;
            seen.add(id);
            Object.assign(g, state, { push: 0 });
            look(g);
            for (const key of ['up','down','left','right']) {
                const next = walk(g, state.mouse, state.logs, key);
                if (!next || next.mouse === g.clock) continue;
                queue.push(next);
                if (state.logs !== next.logs) {
                    Object.assign(g, state);
                    g.press(key);
                    look(g);
                }
            }
        }
    }
}

export function visitRareSegments(handheld, unseen) {
    const observe = g => { for (const id of [...g.lit(), ...g.missed]) unseen.delete(id); };
    if (handheld.id === 'let-sleeping-bears-lie') {
        visitDens(handheld, observe);
        for (const route of ['', 'uurrrrururrd']) {
            const g = handheld.create({ rng: () => 0 });
            g.round = 10;
            g.next();
            for (const k of route) g.press(({ u: 'up', r: 'right', d: 'down' })[k]);
            while (!g.hold) { g.update(1000); observe(g); }
        }
    }
    if (handheld.id === 'bill-collector') {
        const choices = [0.99, 0.9, 0];
        const g = handheld.create({ mode: 'b', rng: () => choices.shift() ?? 0.99 });
        while (g.load < 3 && !g.hold) {
            const x = g.air[0]?.x ?? g.x;
            if (x !== g.x) g.press(x < g.x ? 'left' : 'right');
            g.update(140);
        }
        while (g.open && !g.hold) g.update(50);
        while (g.x > 0 && !g.hold) g.press('left');
        observe(g);
    }
}
