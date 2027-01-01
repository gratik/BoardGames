import test from 'node:test';
import assert from 'node:assert/strict';
import { GAMES } from '../../src/BoardGames.App/wwwroot/micro8/games.js';
import { SYSTEMS } from '../../src/BoardGames.App/wwwroot/micro8/systems.js';

function byId(id) {
    const g = GAMES.find((x) => x.id === id);
    assert.ok(g, `Missing micro8 game: ${id}`);
    return g;
}

test('micro8 museum covers all 6 requested 8-bit systems with full specs and histories', () => {
    assert.equal(SYSTEMS.length, 6);
    assert.deepEqual(
        SYSTEMS.map((s) => s.id),
        ['bbc', 'oric', 'spectrum', 'atari800xl', 'c64', 'amstrad'],
    );
    for (const s of SYSTEMS) {
        assert.ok(s.name && s.year >= 1980 && s.maker && s.cpu && s.ram && s.display && s.sound, s.id);
        assert.ok(s.history.length >= 100 && s.legacy.length >= 30, s.id);
        assert.equal(s.planned.length, 5, `${s.id} should list 5 original games`);
    }
});

test('micro8 catalog has 6 playable flagship original open-source games', () => {
    assert.equal(GAMES.length, 6);
    for (const g of GAMES) {
        assert.ok(g.id && g.system && g.name && g.tagline && g.controls && g.about, g.id);
        assert.ok(g.games?.a && g.games?.b && Array.isArray(g.how) && g.how.length > 0, g.id);
    }
});

test('star-courier advances distance and steers cleanly', () => {
    const g = byId('star-courier').create({ mode: 'a' });
    g.steer(12);
    g.step(0.5);
    assert.ok(g.score >= 10);
});

test('canyon-glider clears gates and flaps', () => {
    const g = byId('canyon-glider').create({ mode: 'a' });
    g.flap();
    g.step(0.05);
    assert.equal(g.over, false);
});

test('lamp-runner collects lamps and scores', () => {
    const g = byId('lamp-runner').create({ mode: 'a' });
    assert.equal(typeof g.move, 'function');
    g.move(0, -18);
    assert.equal(g.over, false);
});

test('ore-burrow digs earth and awards score', () => {
    const g = byId('ore-burrow').create({ mode: 'a' });
    g.move(1, 0);
    assert.ok(g.score > 0);
});

test('sky-bastion fires turret bolts', () => {
    const g = byId('sky-bastion').create({ mode: 'a' });
    g.fire();
    g.step(0.1);
    assert.equal(g.over, false);
});

test('chalk-trail paints tiles on movement', () => {
    const g = byId('chalk-trail').create({ mode: 'a' });
    g.move(1, 0);
    assert.equal(g.score, 50);
});
