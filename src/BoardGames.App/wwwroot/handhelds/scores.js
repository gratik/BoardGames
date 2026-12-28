// Best scores for the handhelds and the tabletops, kept in this browser: { "<game id>": { a: 0, b: 0 } }.
// Keys that start bg_ are in the progress file, so they move to a new device with the rest.
const KEY = 'bg_handhelds_v1';

function all() {
    try { return JSON.parse(localStorage.getItem(KEY)) ?? {}; } catch { return {}; }
}

export const best = (id, mode) => all()[id]?.[mode] ?? 0;

/** Keeps a score if it is the best yet; true when it is. */
export function keep(id, mode, score) {
    if (score <= best(id, mode)) return false;
    const scores = all();
    scores[id] = { ...scores[id], [mode]: score };
    try { localStorage.setItem(KEY, JSON.stringify(scores)); } catch { /* storage blocked: not kept */ }
    return true;
}
