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
    if (handheld.id === 'thar-she-blows') {
        for (const roll of [0, .2, .4, .6, .8]) {
            const g = handheld.create({ rng: () => roll });
            for (let i = 0; i < 1500 && !g.over; i++) {
                // Reach the striped plates, then keep aiming at the same place.
                for (let j = 0; j < 4 && !(g.level >= 3 && g.aim); j++) {
                    const key = g.advise();
                    if (key) g.press(key);
                }
                g.update(g.beatMs());
                observe(g);
            }
        }
    }
    if (handheld.id === 'bats-in-the-belfry' || handheld.id === 'pop-goes-the-weasel') {
        // Let the prizes pass, and stay in the air until the magpie arrives.
        let seed = 853;
        const rng = () => (seed = seed * 16807 % 2147483647) / 2147483647;
        for (let run = 0; run < 5000 && unseen.size; run++) {
            const g = handheld.create({ rng });
            for (let turn = 0; turn < 300 && !g.hold; turn++) {
                const key = g.prize ? null : run && rng() < .35
                    ? g.pick([null, 'left', 'right', handheld.pad]) : g.advise();
                if (key) g.press(key);
                g.update(g.beatMs());
                observe(g);
            }
        }
    }
    if (handheld.id === 'wild-goose-chase') {
        // Walk down to the first goose and let it nip.
        for (let x = 0; x < 4; x++) for (const height of [0, .4, .8]) {
            let call = 0;
            const g = handheld.create({ rng: () => call++ % 2 ? height : .99 });
            while (g.x !== x) g.press(x < g.x ? 'left' : 'right');
            while (g.y < g.paths[x].head - 1) g.press('down');
            for (let i = 0; i < 17 && !g.hold; i++) {
                g.update(g.beatMs());
                observe(g);
            }
        }
    }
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
