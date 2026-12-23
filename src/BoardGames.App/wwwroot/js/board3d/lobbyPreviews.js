// Start-screen board previews. Most games ship a still in wwwroot/images/previews (made with
// tools/render-previews); a game without one is rendered here, off-screen in turn, and cached in
// localStorage. Bump VERSION when the boards' look changes so those stills are re-rendered.

import { renderPreview } from './boardRenderer.js';

const VERSION = 1;
let queue = Promise.resolve();
let lastItems = [];

function show(game, url) {
    for (const img of document.querySelectorAll(`img[data-preview="${game}"]`)) img.src = url;
}

/** Renders the stills for the games that have no shipped picture. @param {{game:string, name:string, json:string, shipped:boolean}[]} items */
export function fill(items) {
    lastItems = items;
    for (const { game, json, shipped } of items) {
        if (shipped) continue;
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

/**
 * For tools/render-previews: renders every game's still (the start screen passes all of them to
 * `fill`, shipped or not) and returns WebP data URLs.
 */
export async function renderAll(width = 640, height = 360, only = null) {
    const out = [];
    for (const { game, json } of lastItems) {
        if (only && !only.includes(game)) continue;
        const url = await renderPreview(json, width, height, 'image/webp', 0.86);
        if (url) out.push({ game, url });
    }
    return out;
}

/** The games the start screen has handed over, for tools/render-previews. */
export function items() {
    return lastItems.map(({ game, name }) => ({ game, name }));
}
