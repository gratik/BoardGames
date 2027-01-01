// The loading card (#boot-screen in App.razor) and the service worker that shows the waking-up page.
//
// The page is drawn on the server before it connects, and clicks do nothing until it has, so the
// card covers it until the first interactive render calls tttBoot.ready() (MainLayout). It stays
// see-through for the first moment, so a quick connection never flashes it.
window.tttBoot = {
    ready: function () {
        const screen = document.getElementById('boot-screen');
        if (!screen || screen.classList.contains('boot-done')) return;
        screen.classList.add('boot-done');
        setTimeout(() => screen.remove(), 400);
    }
};

(function () {
    // A connection that still hasn't come after a while: offer a reload instead of an endless wait.
    setTimeout(() => {
        const screen = document.getElementById('boot-screen');
        if (screen && !screen.classList.contains('boot-done')) screen.classList.add('boot-slow');
    }, 20000);

    // Installing as an app: the browser offers it once the manifest and service worker are in place.
    // <html> gets .can-install while it does (the start screen then shows an Install button), and
    // .is-ios on an iPhone or iPad not yet added to the Home Screen, where Safari's Share menu does it.
    const html = document.documentElement;
    let installPrompt = null;
    window.addEventListener('beforeinstallprompt', (e) => {
        e.preventDefault();
        installPrompt = e;
        html.classList.add('can-install');
    });
    window.addEventListener('appinstalled', () => { installPrompt = null; html.classList.remove('can-install'); });
    const standalone = matchMedia('(display-mode: standalone)').matches || navigator.standalone === true;
    if (!standalone && /iPad|iPhone|iPod/.test(navigator.userAgent)) html.classList.add('is-ios');
    tttBoot.install = async function () {
        if (!installPrompt) return;
        const prompt = installPrompt;
        installPrompt = null;
        html.classList.remove('can-install');
        await prompt.prompt();
    };

    // The service worker only steps in when the server is slow to answer a page load (it has scaled
    // to zero and is starting) or can't be reached: see sw.js. Secure pages only (https or localhost).
    if ('serviceWorker' in navigator && window.isSecureContext) {
        window.addEventListener('load', () => {
            navigator.serviceWorker.register('/sw.js').catch(() => { /* no worker: page loads as before */ });
        });
    }

    // Subtle offline indicator pill for cached standalone arcade play (B-416).
    const syncOfflinePill = () => {
        const existing = document.getElementById('bg-offline-pill');
        if (navigator.onLine) {
            existing?.remove();
            return;
        }
        if (existing || !document.body) return;
        const pill = document.createElement('div');
        pill.id = 'bg-offline-pill';
        pill.setAttribute('role', 'status');
        pill.setAttribute('aria-live', 'polite');
        pill.textContent = 'Offline mode — playing from cache';
        document.body.appendChild(pill);
    };
    window.addEventListener('online', syncOfflinePill);
    window.addEventListener('offline', syncOfflinePill);
    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', syncOfflinePill, { once: true });
    } else {
        syncOfflinePill();
    }

    // Opt-in WebGPU preference helper probed by Settings drawer (B-020).
    const WEBGPU_KEY = 'bg_prefer_webgpu';
    window.bgWebGpu = {
        async probe() {
            if (!navigator.gpu || typeof navigator.gpu.requestAdapter !== 'function') return false;
            try { return Boolean(await navigator.gpu.requestAdapter({ powerPreference: 'high-performance' })); }
            catch { return false; }
        },
        getPreferred() {
            try { return localStorage.getItem(WEBGPU_KEY) === '1'; } catch { return false; }
        },
        setPreferred(on) {
            try { localStorage.setItem(WEBGPU_KEY, on ? '1' : '0'); } catch { /* storage blocked */ }
        },
    };
})();
