// Board Games service worker. It caches only the waking-up page, favicon and app icon, so a deploy
// can never leave anyone on stale scripts. Page loads go to the server as normal; if the server
// hasn't answered within a few seconds (scale-to-zero cold start) or can't be reached, the waking-up
// page shows instead. It waits for /ping and then reloads the page asked for.
const CACHE = 'bg-waking-v2';
const WAKING = '/waking.html';
const PATIENCE_MS = 3500;

self.addEventListener('install', (event) => {
    event.waitUntil(
        caches.open(CACHE)
            .then((cache) => cache.addAll([WAKING, '/favicon.png', '/images/app/icon-192.png']))
            .then(() => self.skipWaiting())
    );
});

self.addEventListener('activate', (event) => {
    event.waitUntil(
        caches.keys()
            .then((keys) => Promise.all(keys.filter((k) => k !== CACHE).map((k) => caches.delete(k))))
            .then(() => self.clients.claim())
    );
});

self.addEventListener('fetch', (event) => {
    const req = event.request;
    const url = new URL(req.url);
    if (url.pathname === '/ping') { event.respondWith(ping(req)); return; }
    if (req.mode !== 'navigate' || req.method !== 'GET') return; // everything else goes straight through
    event.respondWith(loadPage(req));
});

// Once the waking page has heard from the server, the reload it makes waits as long as it takes.
let awakeAt = 0;

async function ping(req) {
    const res = await fetch(req);
    if (res.ok) awakeAt = Date.now();
    return res;
}

async function loadPage(req) {
    const network = fetch(req).catch(() => null);
    if (Date.now() - awakeAt < 60000) {
        const res = await network;
        return res || (await caches.match(WAKING)) || Response.error();
    }
    const waited = new Promise((resolve) => setTimeout(() => resolve(null), PATIENCE_MS));
    const res = await Promise.race([network, waited]);
    if (res) return res;
    const waking = await caches.match(WAKING);
    return waking || (await network) || Response.error();
}
