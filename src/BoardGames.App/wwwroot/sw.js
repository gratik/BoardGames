// Board Games service worker. It caches nothing but the waking-up page, so a deploy can never leave
// anyone on stale files. Page loads go to the server as normal; if the server hasn't answered within
// a few seconds (after a quiet spell the host scales to zero and takes a while to start) or can't be
// reached, the waking-up page shows instead. It waits for /ping and then reloads the page asked for.
const CACHE = 'bg-waking-v1';
const WAKING = '/waking.html';
const PATIENCE_MS = 3500;

self.addEventListener('install', (event) => {
    event.waitUntil(caches.open(CACHE).then((cache) => cache.addAll([WAKING, '/favicon.png'])).then(() => self.skipWaiting()));
});

self.addEventListener('activate', (event) => {
    event.waitUntil(caches.keys()
        .then((keys) => Promise.all(keys.filter((k) => k !== CACHE).map((k) => caches.delete(k))))
        .then(() => self.clients.claim()));
});

self.addEventListener('fetch', (event) => {
    const req = event.request;
    if (new URL(req.url).pathname === '/ping') { event.respondWith(ping(req)); return; }
    if (req.mode !== 'navigate' || req.method !== 'GET') return; // everything else goes straight through
    event.respondWith(loadPage(req));
});

// Once the waking page has heard from the server, the reload it makes waits as long as it takes:
// a server that has only just started can be slow over its first page, and must not bounce the
// player back to the waking page.
let awakeAt = 0;

async function ping(req) {
    const res = await fetch(req);
    if (res.ok) awakeAt = Date.now();
    return res;
}

async function loadPage(req) {
    const network = fetch(req);
    if (Date.now() - awakeAt < 60000) return network;
    const waited = new Promise((resolve) => setTimeout(() => resolve(null), PATIENCE_MS));
    try {
        const res = await Promise.race([network, waited]);
        if (res) return res;
    } catch { /* offline or the server refused: show the waking page, which keeps trying */ }
    const waking = await caches.match(WAKING);
    return waking || network;
}
