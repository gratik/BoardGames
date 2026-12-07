// Start-screen board previews: one still per game, rendered off-screen in turn and cached in
// localStorage. Bump VERSION when the boards' look changes so the stills are re-rendered.

import { renderPreview } from './boardRenderer.js';

const VERSION = 1;
let queue = Promise.resolve();

function show(game, url) {
    for (const img of document.querySelectorAll(`img[data-preview="${game}"]`)) img.src = url;
}

/** @param {{game:string, json:string}[]} items */
export function fill(items) {
    for (const { game, json } of items) {
        const key = `bg_preview_v${VERSION}_${game}`;
        let cached = null;
        try { cached = localStorage.getItem(key); } catch { /* storage blocked */ }
        if (cached) { show(game, cached); continue; }
        queue = queue.then(async () => {
            if (!document.querySelector(`img[data-preview="${game}"]`)) return; // start screen closed
            const url = await renderPreview(json);
            if (!url) return;
            try { localStorage.setItem(key, url); } catch { /* full: just show it */ }
            show(game, url);
        }).catch(() => { /* keep going with the next game */ });
    }
}
