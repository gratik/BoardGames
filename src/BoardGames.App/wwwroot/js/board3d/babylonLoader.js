// Loads Babylon.js (and earcut, used for extruded polygons) on demand.
// The files are self-hosted in wwwroot/lib so the 3D board works offline; the pinned CDN copy
// is only a fallback. Both locations are checked against the same integrity hash.
// Loading on demand keeps the first paint fast and skips the ~9 MB download for prerender.

const SCRIPTS = [
    {
        name: 'earcut',
        sources: ['lib/earcut/earcut.min.js', 'https://cdn.jsdelivr.net/npm/earcut@2.2.4/dist/earcut.min.js'],
        integrity: 'sha384-2H0pAXlHBLfkdkuPuERxxSBlz7fMZ2EqrwxccEG7J9Svyk1SbUDaknB5UCoel/ZX',
        ready: () => typeof window.earcut === 'function',
    },
    {
        name: 'babylon',
        // babylonjs@9.37.1
        sources: ['lib/babylonjs/babylon.js', 'https://cdn.jsdelivr.net/npm/babylonjs@9.37.1/babylon.js'],
        integrity: 'sha384-qYzjOfcTLS9fbKXcTpEu5bNZu++fEsJlkTmKPFSFiV4hEWt+d3Xo4cZGJndCKesO',
        ready: () => !!window.BABYLON,
    },
];

let loading = null;

function inject(src, integrity) {
    return new Promise((resolve, reject) => {
        const el = document.createElement('script');
        el.src = new URL(src, document.baseURI).href;
        el.integrity = integrity;
        el.crossOrigin = 'anonymous';
        el.async = true;
        el.dataset.board3d = src;
        el.addEventListener('load', () => resolve(), { once: true });
        el.addEventListener('error', () => { el.remove(); reject(new Error(`Failed to load ${src}`)); }, { once: true });
        document.head.appendChild(el);
    });
}

async function loadScript({ name, sources, integrity, ready }) {
    if (ready()) return;
    let lastError;
    for (const src of sources) {
        try {
            await inject(src, integrity);
            if (ready()) return;
        } catch (err) {
            lastError = err;
        }
    }
    throw lastError ?? new Error(`${name} did not initialise`);
}

/** Resolves to the global BABYLON namespace, loading it on first use. */
export function loadBabylon() {
    if (!loading) {
        loading = (async () => {
            for (const s of SCRIPTS) await loadScript(s);
            return window.BABYLON;
        })();
        loading.catch(() => { loading = null; }); // allow a retry on the next board
    }
    return loading;
}
