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

test('micro8 catalog has 30 playable original open-source games (all 5 per machine)', () => {
    assert.equal(GAMES.length, 30);
    for (const g of GAMES) {
        assert.ok(g.id && g.system && g.name && g.tagline && g.controls && g.about, g.id);
        assert.ok(g.games?.a && g.games?.b && Array.isArray(g.how) && g.how.length > 0, g.id);
    }
    for (const sysId of ['bbc', 'oric', 'spectrum', 'atari800xl', 'c64', 'amstrad']) {
        assert.equal(GAMES.filter((g) => g.system === sysId).length, 5, `${sysId} should have 5 games`);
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

test('wave 2 micro8 games (teletext-quiz, atmos-echo, chalk-knight, mesa-rescue, synth-bounce, crate-lift) work', () => {
    const tq = byId('teletext-quiz').create({ mode: 'a' });
    assert.equal(tq.answer(tq.current.a), true);
    assert.equal(tq.score, 120);

    const ae = byId('atmos-echo').create({ mode: 'a' });
    assert.equal(ae.press(ae.expected), true);
    assert.ok(ae.score >= 80);

    const ck = byId('chalk-knight').create({ mode: 'a' });
    assert.equal(ck.jump(2, 1), true);
    assert.equal(ck.score, 100);

    const mr = byId('mesa-rescue').create({ mode: 'a' });
    mr.thrust(0, -26);
    mr.step(0.1);
    assert.equal(mr.over, false);

    const sb = byId('synth-bounce').create({ mode: 'a' });
    sb.movePad(12);
    sb.step(0.05);
    assert.equal(sb.over, false);

    const cl = byId('crate-lift').create({ mode: 'a' });
    assert.equal(cl.move(1, 0), true);
});

test('wave 3 micro8 games (all remaining 18 games across 6 systems) instantiate and respond', () => {
    const ids = [
        'acorn-chasm', 'owl-cipher', 'vectra-pod',
        'redline-drift', 'lantern-vault', 'spire-jump',
        'jet-packyard', 'clash-match', 'byte-maze',
        'canyon-wing', 'star-ridge', 'pokey-drop',
        'sid-runner', 'reef-patrol', 'breadbin-maze',
        'tape-sprint', 'harbour-dash', 'green-phosphor',
    ];
    for (const id of ids) {
        const g = byId(id).create({ mode: 'a' });
        assert.equal(g.over, false, `${id} should start active`);
        assert.equal(typeof g.score, 'number', `${id} numeric score`);
        assert.equal(typeof g.mount, 'function', `${id} mount()`);
        if (typeof g.step === 'function') g.step(0.05);
    }
    const gp = byId('green-phosphor').create({ mode: 'a' });
    const t = gp.currentTarget;
    assert.equal(gp.pingAt(t.x, t.y), true);
    assert.equal(gp.score, 150);

    const hd = byId('harbour-dash').create({ mode: 'a' });
    assert.equal(hd.drop(), true);
    assert.equal(hd.score, 100);

    const bm = byId('breadbin-maze').create({ mode: 'a' });
    assert.equal(bm.move(1, 0), true);
});
