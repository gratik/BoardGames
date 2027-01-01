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

    // Subtle optional haptic feedback on mobile button taps & wins (B-406).
    window.bgHaptics = {
        tap(ms = 12) {
            try { if (typeof navigator.vibrate === 'function') navigator.vibrate(ms); } catch { /* unsupported */ }
        },
    };

    // Reading & eco preferences persisted locally (B-429, B-430, B-438).
    const READ_SPACE_KEY = 'bg_dyslexic_spacing';
    const FONT_SCALE_KEY = 'bg_font_scale';
    const ECO_FPS_KEY = 'bg_eco_fps';
    const applyPrefs = () => {
        try {
            const dys = localStorage.getItem(READ_SPACE_KEY) === '1';
            document.documentElement.classList.toggle('is-dyslexic-spacing', dys);
            const scale = parseInt(localStorage.getItem(FONT_SCALE_KEY) || '100', 10);
            const clamped = Number.isFinite(scale) ? Math.min(125, Math.max(90, scale)) : 100;
            document.documentElement.style.fontSize = `${clamped}%`;
        } catch { /* storage blocked */ }
    };
    window.bgPrefs = {
        getDyslexic() { try { return localStorage.getItem(READ_SPACE_KEY) === '1'; } catch { return false; } },
        setDyslexic(on) { try { localStorage.setItem(READ_SPACE_KEY, on ? '1' : '0'); } catch { } applyPrefs(); },
        getFontScale() {
            try {
                const v = parseInt(localStorage.getItem(FONT_SCALE_KEY) || '100', 10);
                return Number.isFinite(v) ? Math.min(125, Math.max(90, v)) : 100;
            } catch { return 100; }
        },
        setFontScale(pct) {
            const clamped = Math.min(125, Math.max(90, Number(pct) || 100));
            try { localStorage.setItem(FONT_SCALE_KEY, String(clamped)); } catch { }
            applyPrefs();
        },
        getEcoFps() { try { return localStorage.getItem(ECO_FPS_KEY) === '1'; } catch { return false; } },
        setEcoFps(on) { try { localStorage.setItem(ECO_FPS_KEY, on ? '1' : '0'); } catch { } },
    };
    applyPrefs();

    // Zero-cookie local session timer ("Time played today", B-511).
    const SESSION_KEY = 'bg_time_today_v1';
    window.bgSessionTime = (() => {
        const start = Date.now();
        const today = () => new Date().toISOString().slice(0, 10);
        const read = () => {
            try {
                const raw = JSON.parse(localStorage.getItem(SESSION_KEY) || '{}');
                return raw.date === today() ? (Number(raw.seconds) || 0) : 0;
            } catch { return 0; }
        };
        const flush = () => {
            try {
                const secs = read() + Math.round((Date.now() - start) / 1000);
                localStorage.setItem(SESSION_KEY, JSON.stringify({ date: today(), seconds: secs }));
            } catch { /* storage blocked */ }
        };
        window.addEventListener('pagehide', flush, { once: true });
        return {
            todaySeconds: () => read() + Math.round((Date.now() - start) / 1000),
            todayMinutes: () => Math.floor((read() + Math.round((Date.now() - start) / 1000)) / 60),
        };
    })();

    // Prefetch lightweight /api/arcade-guides summary during idle time (B-426).
    const idlePrefetch = () => {
        if (window.location.pathname === '/' && navigator.onLine) {
            fetch('/api/arcade-guides', { priority: 'low' }).catch(() => {});
        }
    };
    if (typeof window.requestIdleCallback === 'function') {
        window.requestIdleCallback(idlePrefetch, { timeout: 4000 });
    } else {
        setTimeout(idlePrefetch, 3000);
    }
})();
