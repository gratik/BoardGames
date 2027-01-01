import test from 'node:test';
import assert from 'node:assert/strict';
import { GAMES } from '../../src/BoardGames.App/wwwroot/textadv/games.js';

function play(id, cmds) {
    const def = GAMES.find((x) => x.id === id);
    assert.ok(def, `Missing textadv game: ${id}`);
    const g = def.create();
    for (const c of cmds) g.run(c);
    return g;
}

test('textadv catalog has all 6 interactive fiction homages with platforms and histories', () => {
    assert.equal(GAMES.length, 6);
    for (const g of GAMES) {
        assert.ok(g.id && g.name && g.eraYear && g.eraLabel && g.tagline && g.controls && g.about, g.id);
        assert.ok(Array.isArray(g.platforms) && g.platforms.length >= 4, `${g.id}: platforms`);
        assert.ok(g.history.length >= 80 && g.parserNote.length >= 30, `${g.id}: history`);
        assert.ok(g.bannerSvg.includes('<svg'), `${g.id}: bannerSvg`);
    }
});

test('all 6 text adventures are 100% winnable end-to-end through the parser', () => {
    assert.equal(play('lantern-hollow', ['north', 'take lantern', 'light lantern', 'south', 'east', 'take key', 'west', 'west', 'open gate', 'south', 'take barometer', 'north', 'east']).won, true);
    assert.equal(play('brass-postbox', ['open box', 'east', 'take sun seal', 'west', 'west', 'up', 'take star seal', 'down', 'down', 'take gear seal']).won, true);
    assert.equal(play('abbey-bells', ['west', 'take ledger', 'east', 'east', 'talk watchman', 'take pin', 'west', 'north', 'ring bell']).won, true);
    assert.equal(play('orbital-parcel', ['take towel', 'west', 'take tea', 'east', 'north', 'take stamp', 'south', 'east', 'use chute']).won, true);
    assert.equal(play('glass-bog', ['west', 'take button', 'east', 'east', 'pay ferryman', 'north', 'take prism']).won, true);
    assert.equal(play('station-signal', ['west', 'take fuse', 'east', 'north', 'pull lever']).won, true);
});
