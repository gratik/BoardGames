import assert from 'node:assert/strict';
import game from '../../../src/BoardGames.App/wwwroot/js/board3d/modern/tika.js';

// Drive the tween manually. A second update must not clear the ground mid-flight.
const noop = () => {};
function node() {
    return {
        rotation: {}, setEnabled(value) { this.enabled = value; },
        position: { set(x, y, z) { Object.assign(this, { x, y, z }); } },
    };
}
const board = {
    reeds: Array.from({ length: 8 }, () => ({ root: node(), cord: node(), knots: [], count: noop })),
    strings: [noop, noop], launch: noop, wind: noop, ring: node(), scores: [noop, noop], best: noop, metres: [],
};
const pending = [];
const renderer = { board, gfx: { animations: true }, pace: 260, sfx: noop, tweens: { add: t => pending.push(t) } };
const counts = Array(64).fill(0);
counts[0] = 3;
counts[28] = 1;
counts[29] = 2;
const first = { counts };
game.place(renderer, first);
const shot = { counts: [...counts] };
shot.counts[33] = 1;
shot.counts[37] = 2;
shot.counts[38] = 410;
shot.counts[8] = 23457;
shot.counts[16] = 3000;
const later = { counts: [...shot.counts] };
later.counts[30] = 5;
game.sync(renderer, shot);
game.sync(renderer, later);
assert.equal(pending.length, 1);
assert.equal(board.shown, first);
pending[0].update(0.3);
assert.ok(board.reeds[0].root.position.y > 1);
pending[0].update(1);
assert.ok(Math.abs(board.reeds[0].root.position.z - 9.238) < 0.001);
pending[0].done();
assert.equal(board.shown, later);
assert.equal(board.busy, false);

for (const force of [610, 710]) {
    const ready = { variant: 3, counts: [...counts] };
    ready.counts[0] = 7;
    game.place(renderer, ready);
    const thrown = { variant: 3, counts: [...ready.counts] };
    thrown.counts[33] = 1;
    thrown.counts[37] = 2;
    thrown.counts[38] = force;
    thrown.counts[41] = force === 610 ? 1 : 0;
    thrown.counts[8] = force === 610 ? 25808 : 22838;
    thrown.counts[16] = 3000;
    game.sync(renderer, thrown);
    const tween = pending.at(-1);
    tween.update(0);
    assert.equal(board.reeds[0].cord.enabled, force === 610);
    assert.equal(board.reeds[0].root.position.y === 0.15, force === 710);
    tween.done();
    assert.equal(board.reeds[0].cord.enabled, force === 610);
}
