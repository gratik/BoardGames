// Progress files: everything this browser keeps for the player, to open on another device.
// ProgressBackup.cs checks a file before restore() is called; the key rule matches IsBackedUp there.
window.bgBackup = {
    isBackedUp: (key) => (key.startsWith('ttt_') || key.startsWith('bg_')) && !key.startsWith('bg_preview_') && key.length <= 100,

    /** Downloads this browser's progress as a file. */
    save: function () {
        const items = {};
        for (let i = 0; i < localStorage.length; i++) {
            const key = localStorage.key(i);
            if (key && this.isBackedUp(key)) items[key] = localStorage.getItem(key);
        }
        const day = new Date().toISOString().slice(0, 10);
        const file = { format: 'boardgames.progress', version: 1, saved: new Date().toISOString(), items };
        bgShare.download(`board-games-progress-${day}.json`, JSON.stringify(file, null, 1), 'application/json');
        return Object.keys(items).length;
    },

    /** Replaces this browser's progress with a checked file's values, then reloads to use them. */
    restore: function (items) {
        const old = [];
        for (let i = 0; i < localStorage.length; i++) {
            const key = localStorage.key(i);
            if (key && this.isBackedUp(key)) old.push(key);
        }
        old.forEach((key) => localStorage.removeItem(key));
        for (const [key, value] of Object.entries(items)) {
            if (this.isBackedUp(key) && typeof value === 'string') localStorage.setItem(key, value);
        }
        sessionStorage.removeItem('bg_online_room'); // a room this tab was in belongs to the old progress
        setTimeout(() => location.reload(), 300);
    },
};
