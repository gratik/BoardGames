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
    },

    setTheme: function (theme) {
        document.documentElement.setAttribute('data-theme', theme);
        localStorage.setItem('ttt_theme', theme);
    },

    toggleTheme: function () {
        const current = document.documentElement.getAttribute('data-theme') || 'light';
        tttStorage.setTheme(current === 'light' ? 'dark' : 'light');
    }
};

// Apply the saved theme and accent colour immediately on script load (before Blazor renders)
(function () {
    try {
        const saved = localStorage.getItem('ttt_theme');
        if (saved === 'light' || saved === 'dark') {
            document.documentElement.setAttribute('data-theme', saved);
        }
        const accent = localStorage.getItem('ttt_accent');
        if (accent) tttStorage.setAccent(accent);
    } catch { /* storage blocked: keep the defaults */ }
})();
