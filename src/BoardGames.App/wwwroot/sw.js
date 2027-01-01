// Board Games service worker. Keeps Blazor server navigation fresh while caching the waking-up page,
// icons, and standalone shelf JS/CSS/WebP assets with stale-while-revalidate for fast/offline arcade play (B-415).
const CACHE = 'bg-waking-v3';
const STATIC_CACHE = 'bg-static-v1';
const WAKING = '/waking.html';
const PATIENCE_MS = 3500;
const STATIC_ASSET_RE = /\.(?:js|css|webp|png|svg|woff2?)$/i;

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
            .then((keys) => Promise.all(keys.filter((k) => k !== CACHE && k !== STATIC_CACHE).map((k) => caches.delete(k))))
            .then(() => self.clients.claim())
    );
});

self.addEventListener('fetch', (event) => {
    const req = event.request;
    const url = new URL(req.url);
    if (url.origin !== self.location.origin) return;
    if (url.pathname === '/ping') { event.respondWith(ping(req)); return; }
    if (req.method === 'GET' && url.pathname !== '/sw.js' && !url.pathname.startsWith('/_blazor') && !url.pathname.startsWith('/_framework') && STATIC_ASSET_RE.test(url.pathname)) {
        event.respondWith(staleWhileRevalidate(req));
        return;
    }
    if (req.mode !== 'navigate' || req.method !== 'GET') return; // everything else goes straight through
    event.respondWith(loadPage(req));
});

async function staleWhileRevalidate(req) {
    const cache = await caches.open(STATIC_CACHE);
    const cached = await cache.match(req);
    const refreshed = fetch(req).then((res) => {
        if (res && res.ok) cache.put(req, res.clone()).catch(() => {});
        return res;
    }).catch(() => null);
    return cached || (await refreshed) || Response.error();
}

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
