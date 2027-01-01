// Reusable verb-noun interactive fiction engine with auto-map, quick-chips, hints & scoring (B-572).
const DIR_ALIASES = {
    n: 'north', north: 'north',
    s: 'south', south: 'south',
    e: 'east', east: 'east',
    w: 'west', west: 'west',
    u: 'up', up: 'up',
    d: 'down', down: 'down',
};

export function createTextAdventure(spec) {
    const rooms = spec.rooms;
    let roomId = spec.start;
    let visited = new Set([roomId]);
    let inv = new Set(spec.startInv ?? []);
    let flags = new Set();
    let score = 0;
    let turns = 0;
    let over = false;
    let won = false;
    const log = [];

    const room = () => rooms[roomId];
    const addScore = (pts, flag) => {
        if (flag && flags.has(flag)) return;
        if (flag) flags.add(flag);
        score = Math.min(100, score + pts);
    };

    const describeRoom = () => {
        const r = room();
        const itemsHere = Object.values(spec.items ?? {})
            .filter((it) => it.at === roomId && !inv.has(it.id) && !flags.has(`gone:${it.id}`))
            .map((it) => it.here ?? `There is a ${it.name} here.`);
        const exits = Object.keys(r.exits ?? {}).map((k) => k.toUpperCase()).join(', ') || 'none';
        return `[${r.title}]\n${typeof r.desc === 'function' ? r.desc({ inv, flags }) : r.desc}${itemsHere.length ? '\n' + itemsHere.join(' ') : ''}\nExits: ${exits}`;
    };

    log.push({ kind: 'room', text: `${spec.intro}\n\n${describeRoom()}` });

    function findItem(noun) {
        if (!noun) return null;
        const n = noun.toLowerCase();
        return Object.values(spec.items ?? {}).find((it) => {
            const match = it.id === n || it.name.toLowerCase().includes(n) || (it.aliases ?? []).some((a) => a.includes(n));
            return match && (inv.has(it.id) || (it.at === roomId && !flags.has(`gone:${it.id}`)));
        }) ?? null;
    }

    function push(text, kind = 'msg') { log.push({ kind, text }); }

    function run(raw) {
        const line = String(raw || '').trim();
        if (!line) return;
        const lower = line.toLowerCase().replace(/^(go|walk|move)\s+/, '');
        push(`> ${line}`, 'cmd');
        if (over) { push('The story is complete. Click Restart to play again.'); return; }
        turns++;

        // Direction shortcut
        if (DIR_ALIASES[lower]) {
            const dir = DIR_ALIASES[lower];
            const r = room();
            const target = r.exits?.[dir];
            if (!target) { push('You cannot go that way.'); return; }
            if (typeof target === 'object') {
                if (target.check && !target.check({ inv, flags })) {
                    push(target.blocked ?? 'The way is blocked.');
                    return;
                }
                roomId = target.to;
            } else {
                roomId = target;
            }
            visited.add(roomId);
            if (room().visitScore) addScore(room().visitScore, `vis:${roomId}`);
            push(describeRoom(), 'room');
            if (spec.checkWin?.({ roomId, inv, flags, addScore })) {
                over = true; won = true;
                push(spec.winText, 'win');
            }
            return;
        }

        const [verb, ...rest] = lower.split(/\s+/);
        const noun = rest.join(' ').replace(/^(the|a|an)\s+/, '').trim();

        if (['l', 'look'].includes(verb) && !noun) { push(describeRoom(), 'room'); return; }
        if (['i', 'inv', 'inventory'].includes(verb)) {
            const names = [...inv].map((id) => spec.items[id]?.name ?? id);
            push(names.length ? `You carry: ${names.join(', ')}.` : 'Your hands are empty.');
            return;
        }
        if (['help', '?'].includes(verb)) {
            push('Try: NORTH/SOUTH/EAST/WEST (or N/S/E/W), LOOK, EXAMINE <thing>, TAKE <thing>, USE <thing>, OPEN <thing>, TALK, HINT, INVENTORY.');
            return;
        }
        if (verb === 'hint') {
            push(`Hint: ${spec.hint({ roomId, inv, flags })}`);
            return;
        }
        if (['x', 'exam', 'examine', 'read', 'inspect'].includes(verb)) {
            const item = findItem(noun);
            if (!item) { push(noun ? `You see no "${noun}" here.` : 'Examine what?'); return; }
            push(typeof item.examine === 'function' ? item.examine({ inv, flags, addScore }) : item.examine);
            return;
        }
        if (['take', 'get', 'grab', 'pick'].includes(verb)) {
            const item = findItem(noun);
            if (!item) { push(noun ? `You cannot take "${noun}".` : 'Take what?'); return; }
            if (inv.has(item.id)) { push(`You already have the ${item.name}.`); return; }
            if (item.fixed) { push(item.fixed); return; }
            inv.add(item.id);
            if (item.takeScore) addScore(item.takeScore, `take:${item.id}`);
            push(item.taken ?? `Taken: ${item.name}.`);
            if (spec.checkWin?.({ roomId, inv, flags, addScore })) {
                over = true; won = true;
                push(spec.winText, 'win');
            }
            return;
        }
        if (['drop', 'leave'].includes(verb)) {
            const item = findItem(noun);
            if (!item || !inv.has(item.id)) { push('You are not carrying that.'); return; }
            inv.delete(item.id); item.at = roomId;
            push(`Dropped ${item.name}.`);
            return;
        }
        if (['use', 'open', 'unlock', 'light', 'turn', 'ring', 'brew', 'pay', 'give', 'decode', 'flip', 'pull', 'push'].includes(verb)) {
            const res = spec.onAction?.({ verb, noun, roomId, inv, flags, addScore });
            if (res) {
                push(res);
                if (spec.checkWin?.({ roomId, inv, flags, addScore })) {
                    over = true; won = true;
                    push(spec.winText, 'win');
                }
                return;
            }
            push(`Nothing happens when you try to ${verb}${noun ? ' ' + noun : ''}.`);
            return;
        }
        if (['talk', 'ask', 'speak'].includes(verb)) {
            const res = spec.onTalk?.({ noun, roomId, inv, flags, addScore });
            push(res ?? 'Only the wind answers.');
            return;
        }

        // Fallback custom parser hook
        const custom = spec.onAction?.({ verb, noun, roomId, inv, flags, addScore });
        if (custom) {
            push(custom);
            if (spec.checkWin?.({ roomId, inv, flags, addScore })) { over = true; won = true; push(spec.winText, 'win'); }
            return;
        }
        push(`I didn’t understand "${line}". Try HELP or click one of the quick commands below.`);
    }

    function quickCommands() {
        const r = room();
        const cmds = Object.keys(r.exits ?? {});
        const here = Object.values(spec.items ?? {}).filter((it) => it.at === roomId && !inv.has(it.id) && !flags.has(`gone:${it.id}`));
        for (const it of here.slice(0, 2)) {
            cmds.push(it.fixed ? `examine ${it.id}` : `take ${it.id}`);
        }
        if (spec.quickFor) cmds.push(...spec.quickFor({ roomId, inv, flags }));
        cmds.push('hint');
        return [...new Set(cmds)].slice(0, 7);
    }

    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Complete' : `Turns ${turns}`; },
        get turns() { return turns; },
        get roomId() { return roomId; },
        get roomTitle() { return room().title; },
        get over() { return over; },
        get won() { return won; },
        get log() { return log; },
        get visited() { return visited; },
        get inventory() { return [...inv].map((id) => spec.items[id]?.name ?? id); },
        get mapCells() { return spec.map; },
        get quick() { return quickCommands(); },
        get message() { return over ? 'Victory!' : room().title; },
        run,
    };
}
