// Storage for BrowserStorage.cs: area is 'local' (the default) or 'session'.
const tttStore = (area) => area === 'session' ? sessionStorage : localStorage;

window.tttStorage = {
    tableKeys: () => Object.keys(localStorage).filter(key => key.startsWith('bg_table_v1_')),
    getItem: (key, area) => tttStore(area).getItem(key),
    setItem: (key, value, area) => tttStore(area).setItem(key, value),
    removeItem: (key, area) => tttStore(area).removeItem(key),

    /** The player's own date (yyyy-mm-dd), for the daily puzzle: the server's clock may be in another time zone. */
    today: function () {
        const d = new Date();
        return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
    },

    setAccent: function (color) {
        document.documentElement.style.setProperty('--accent', color);
        // Dynamic SVG favicon reflecting active Retro Tech OS accent color (B-436).
        try {
            let icon = document.querySelector('link[rel="icon"][data-dynamic="1"]');
            if (!icon) {
                icon = document.createElement('link');
                icon.rel = 'icon';
                icon.type = 'image/svg+xml';
                icon.setAttribute('data-dynamic', '1');
                document.head.appendChild(icon);
            }
            const safe = String(color || '#d94e1f').replace(/[^#a-zA-Z0-9(),.% ]/g, '');
            const svg = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 32 32"><rect width="32" height="32" rx="7" fill="#14171e"/><rect x="5" y="5" width="22" height="22" rx="4" fill="${safe}"/><path d="M11 11h4v4h-4zm6 0h4v4h-4zm-6 6h4v4h-4zm6 6h4v4h-4z" fill="#fff" opacity=".9"/></svg>`;
            icon.href = `data:image/svg+xml,${encodeURIComponent(svg)}`;
        } catch { /* ignore */ }
    },

    setTheme: function (theme) {
        if (theme === 'system') {
            localStorage.setItem('ttt_theme', 'system');
            const dark = window.matchMedia?.('(prefers-color-scheme: dark)').matches;
            document.documentElement.setAttribute('data-theme', dark ? 'dark' : 'light');
            return;
        }
        document.documentElement.setAttribute('data-theme', theme);
        localStorage.setItem('ttt_theme', theme);
    },

    toggleTheme: function () {
        const current = document.documentElement.getAttribute('data-theme') || 'light';
        tttStorage.setTheme(current === 'light' ? 'dark' : 'light');
    }
};

// Apply the saved theme (including system prefers-color-scheme sync, B-390) and accent colour immediately
(function () {
    try {
        const saved = localStorage.getItem('ttt_theme');
        if (saved === 'light' || saved === 'dark') {
            document.documentElement.setAttribute('data-theme', saved);
        } else if (saved === 'system' || !saved) {
            const dark = window.matchMedia?.('(prefers-color-scheme: dark)').matches;
            document.documentElement.setAttribute('data-theme', dark ? 'dark' : 'light');
        }
        window.matchMedia?.('(prefers-color-scheme: dark)').addEventListener?.('change', (e) => {
            if (localStorage.getItem('ttt_theme') === 'system') {
                document.documentElement.setAttribute('data-theme', e.matches ? 'dark' : 'light');
            }
        });
        const accent = localStorage.getItem('ttt_accent');
        if (accent) tttStorage.setAccent(accent);
    } catch { /* storage blocked: keep the defaults */ }
})();
