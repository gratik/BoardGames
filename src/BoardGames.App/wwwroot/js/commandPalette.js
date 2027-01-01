// Global Ctrl+K / Cmd+K / '/' shortcut hook, keyboard/focus helpers, and seamless auto-height iframe sync.
window.bgPalette = (() => {
    let handler = null;
    let frameCleanup = null;

    return {
        attach(dotNetRef) {
            this.detach();
            handler = (e) => {
                const key = e.key?.toLowerCase();
                const inField = e.target?.closest?.('input, textarea, select, [contenteditable="true"]');
                const isCmdK = (e.ctrlKey || e.metaKey) && key === 'k';
                const isSlash = !e.ctrlKey && !e.metaKey && !e.altKey && e.key === '/' && !inField;
                if (isCmdK || isSlash) {
                    e.preventDefault();
                    dotNetRef.invokeMethodAsync('OpenFromShortcut');
                    return;
                }
                // Guard accidental hard reload during an active match (B-398).
                if (e.ctrlKey && e.shiftKey && key === 'r' && document.querySelector('.in-game')) {
                    if (!window.confirm('Hard reload and leave the active game?')) e.preventDefault();
                    return;
                }
                // J/K keyboard stepping through visible lobby cards (B-386).
                if (!e.ctrlKey && !e.metaKey && !e.altKey && !inField && (key === 'j' || key === 'k')) {
                    const cards = [...document.querySelectorAll('#lobby-all .lobby-card-wrap:not([hidden]) .lobby-card')];
                    if (cards.length === 0) return;
                    const idx = cards.indexOf(document.activeElement);
                    const next = key === 'j'
                        ? (idx < 0 ? 0 : (idx + 1) % cards.length)
                        : (idx < 0 ? cards.length - 1 : (idx - 1 + cards.length) % cards.length);
                    cards[next].focus();
                    cards[next].scrollIntoView({ block: 'nearest' });
                }
            };
            window.addEventListener('keydown', handler);
        },
        detach() {
            if (handler) {
                window.removeEventListener('keydown', handler);
                handler = null;
            }
        },
        /** Auto-sizes the embedded game iframe to its full document height so there is NEVER a nested vertical scrollbar. */
        watchCabinetFrame(id) {
            if (frameCleanup) { frameCleanup(); frameCleanup = null; }
            const iframe = document.getElementById(id);
            if (!iframe) return;

            let ro = null;
            let mo = null;
            let timer = null;

            const syncHeight = () => {
                try {
                    const doc = iframe.contentDocument;
                    if (!doc || !doc.body) return;
                    const bodyH = doc.body.scrollHeight || 0;
                    const docH = doc.documentElement ? doc.documentElement.scrollHeight : 0;
                    const next = Math.max(520, Math.ceil(Math.max(bodyH, docH)) + 16);
                    if (Math.abs((parseInt(iframe.style.height, 10) || 0) - next) > 4) {
                        iframe.style.height = `${next}px`;
                    }
                } catch { /* ignore cross-origin */ }
            };

            const attachObservers = () => {
                ro?.disconnect();
                mo?.disconnect();
                try {
                    const doc = iframe.contentDocument;
                    if (!doc || !doc.body) return;
                    doc.documentElement.style.overflowY = 'hidden';
                    doc.body.style.overflowY = 'hidden';
                    if (window.ResizeObserver) {
                        ro = new ResizeObserver(syncHeight);
                        ro.observe(doc.body);
                        ro.observe(doc.documentElement);
                    }
                    if (window.MutationObserver) {
                        mo = new MutationObserver(syncHeight);
                        mo.observe(doc.body, { childList: true, subtree: true, attributes: true });
                    }
                    syncHeight();
                    setTimeout(syncHeight, 120);
                    setTimeout(syncHeight, 500);
                    setTimeout(syncHeight, 1200);
                } catch { /* ignore */ }
            };

            const onLoad = () => attachObservers();
            iframe.addEventListener('load', onLoad);
            window.addEventListener('resize', syncHeight);
            if (iframe.contentDocument?.readyState === 'complete') attachObservers();
            timer = setInterval(syncHeight, 900);

            frameCleanup = () => {
                iframe.removeEventListener('load', onLoad);
                window.removeEventListener('resize', syncHeight);
                ro?.disconnect();
                mo?.disconnect();
                clearInterval(timer);
            };
        },
        unwatchCabinetFrame() {
            if (frameCleanup) { frameCleanup(); frameCleanup = null; }
        },
        focusInput(id) {
            requestAnimationFrame(() => document.getElementById(id)?.focus());
        },
        scrollActiveIntoView(containerId) {
            requestAnimationFrame(() => {
                const active = document.querySelector(`#${containerId} .is-active`);
                active?.scrollIntoView({ block: 'nearest' });
            });
        },
        copyText(text) {
            if (navigator.clipboard?.writeText) {
                return navigator.clipboard.writeText(text).then(() => true).catch(() => false);
            }
            return Promise.resolve(false);
        },
        openNewTab(url) {
            window.open(url, '_blank', 'noopener,noreferrer');
        },
        /** Bookmarkable URL query sync for lobby filters without navigation reload (B-531). */
        syncLobbyUrl(params) {
            try {
                const url = new URL(window.location.href);
                for (const key of ['wing', 'shelf', 'q', 'era', 'only3d']) url.searchParams.delete(key);
                if (params) {
                    for (const [k, v] of Object.entries(params)) {
                        if (v !== null && v !== undefined && String(v).length > 0) url.searchParams.set(k, String(v));
                    }
                }
                const next = url.pathname + (url.searchParams.toString() ? `?${url.searchParams}` : '') + url.hash;
                if (next !== window.location.pathname + window.location.search + window.location.hash) {
                    window.history.replaceState(null, '', next);
                }
            } catch { /* ignore */ }
        },
        /** Save/restore lobby scroll position across ArcadeCabinet visits (B-376) + View Transitions helper (B-393). */
        saveLobbyScroll() {
            try { sessionStorage.setItem('bg_lobby_scroll', String(window.scrollY || 0)); } catch { /* ignore */ }
        },
        restoreLobbyScroll() {
            try {
                const raw = sessionStorage.getItem('bg_lobby_scroll');
                if (raw !== null) {
                    const y = parseInt(raw, 10) || 0;
                    if (y > 0) requestAnimationFrame(() => window.scrollTo({ top: y, behavior: 'instant' }));
                }
            } catch { /* ignore */ }
        },
        transition(fn) {
            if (typeof document.startViewTransition === 'function') {
                document.startViewTransition(() => fn?.());
            } else {
                fn?.();
            }
        },
        /** Standalone arcade favourites & recently played persistence (B-532). */
        getArcadeLists() {
            const read = (k) => {
                try {
                    const v = JSON.parse(localStorage.getItem(k) || '[]');
                    return Array.isArray(v) ? v.filter((x) => typeof x === 'string') : [];
                } catch { return []; }
            };
            return { favs: read('bg_arcade_favs'), recent: read('bg_arcade_recent') };
        },
        toggleArcadeFav(id) {
            try {
                const { favs } = this.getArcadeLists();
                const idx = favs.indexOf(id);
                if (idx >= 0) favs.splice(idx, 1);
                else favs.unshift(id);
                localStorage.setItem('bg_arcade_favs', JSON.stringify(favs.slice(0, 24)));
                return favs;
            } catch { return []; }
        },
        recordArcadeRecent(id) {
            try {
                const { recent } = this.getArcadeLists();
                const next = [id, ...recent.filter((x) => x !== id)].slice(0, 10);
                localStorage.setItem('bg_arcade_recent', JSON.stringify(next));
                return next;
            } catch { return []; }
        },
    };
})();
