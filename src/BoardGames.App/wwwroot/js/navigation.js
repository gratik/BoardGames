// Keyboard play on the board's DOM grid (which mirrors the 3D scene for keyboard and screen readers).
// - The grid is a single Tab stop (roving tabindex): Tab lands on the last focused cell, or the first
//   cell you can play.
// - Arrow keys move within a layer, PageUp/PageDown between 3D layers, Home/End to the row's ends,
//   Ctrl+Home/End to the first and last cell. Enter or Space plays the focused cell (it is a button).
// - Escape is handled in Blazor (GameBoard → OnCancel) to drop a selected piece.
window.tttNavigation = {
    init: function (container, size, depth, cols = size) {
        if (!container) return;
        // Called after every render: refresh dimensions and the tab stop, but attach listeners only once.
        // cols: columns in play, when the game leaves some of the grid unused (Take the Brain).
        container.dataset.navSize = size;
        container.dataset.navCols = cols;
        container.dataset.navDepth = depth;
        this.syncTabStop(container);
        if (container.dataset.navBound) return;
        container.dataset.navBound = '1';
        container.addEventListener('keydown', (e) => {
            this.handleBoardKeyDown(e, container, parseInt(container.dataset.navSize), parseInt(container.dataset.navDepth), parseInt(container.dataset.navCols));
        });
        container.addEventListener('focusin', (e) => {
            const idx = e.target?.getAttribute?.('data-index');
            if (idx == null) return;
            container.dataset.navActive = idx;
            this.syncTabStop(container);
        });
    },

    cells: container => container.querySelectorAll('.cell[data-index]'),

    /** Exactly one cell is reachable with Tab: the last focused one, else the first playable one. */
    syncTabStop: function (container) {
        const cells = this.cells(container);
        if (!cells.length) return;
        let active = container.querySelector(`.cell[data-index="${container.dataset.navActive}"]`);
        if (!active) active = container.querySelector('.cell[aria-disabled="false"]') ?? cells[0];
        cells.forEach(c => c.setAttribute('tabindex', c === active ? '0' : '-1'));
    },

    focusCell: function (index) {
        const cell = document.querySelector(`.cell[data-index="${index}"]`);
        if (cell) cell.focus();
    },

    handleBoardKeyDown: function (e, container, size, depth, cols = size) {
        const active = document.activeElement;
        if (!active || !active.hasAttribute('data-index')) {
            if (e.key.startsWith('Arrow')) {
                (container.querySelector('.cell[tabindex="0"]') ?? container.querySelector('.cell[data-index]'))?.focus();
                e.preventDefault();
            }
            return;
        }

        const index = parseInt(active.getAttribute('data-index'));
        const layerSize = size * size;
        const layer = Math.floor(index / layerSize);
        const inLayer = index % layerSize;
        const row = Math.floor(inLayer / size);
        const col = inLayer % size;
        let next = index;

        switch (e.key) {
            case 'ArrowUp': if (row > 0) next = index - size; break;
            case 'ArrowDown': if (row < size - 1) next = index + size; break;
            case 'ArrowLeft': if (col > 0) next = index - 1; break;
            case 'ArrowRight': if (col < cols - 1) next = index + 1; break;
            case 'PageUp': if (layer < depth - 1) next = index + layerSize; break;
            case 'PageDown': if (layer > 0) next = index - layerSize; break;
            case 'Home': next = e.ctrlKey ? Number(container.querySelector('.cell[data-index]').dataset.index) : index - col; break;
            case 'End': next = e.ctrlKey ? depth * layerSize - 1 - (size - cols) : index - col + cols - 1; break;
            default: return;
        }

        e.preventDefault(); // keep the page from scrolling, even at the board's edge
        if (next !== index) container.querySelector(`.cell[data-index="${next}"]`)?.focus();
    }
};

// Small page helpers.
window.bgUi = {
    /** Scrolls the first element matching the selector into view within its own scrolling list, without moving the page. */
    reveal: function (selector) {
        document.querySelector(selector)?.scrollIntoView({ block: 'nearest', inline: 'nearest' });
    },
    /** Scrolls the page smoothly to the element with this id (the timeline's era links). */
    scrollToId: function (id) {
        document.getElementById(id)?.scrollIntoView({ behavior: 'smooth', block: 'start' });
    }
};

// Online invites: the phone's share sheet where there is one, else the clipboard.
// Returns 'shared', 'copied' or 'failed' (the room bar shows the link to copy by hand).
window.bgShare = {
    invite: async function (url, title) {
        const touch = matchMedia('(pointer: coarse)').matches;
        if (touch && navigator.share) {
            try { await navigator.share({ title, text: title, url }); return 'shared'; }
            catch (e) { if (e && e.name === 'AbortError') return 'shared'; } // closed the sheet: nothing to do
        }
        try { await navigator.clipboard.writeText(url); return 'copied'; } catch { return 'failed'; }
    },
    /** Sends a message: the phone's share sheet where there is one, else the clipboard. */
    text: async function (text) {
        if (matchMedia('(pointer: coarse)').matches && navigator.share) {
            try { await navigator.share({ text }); return 'shared'; }
            catch (e) { if (e && e.name === 'AbortError') return 'shared'; } // closed the sheet: nothing to do
        }
        try { await navigator.clipboard.writeText(text); return 'copied'; } catch { return 'failed'; }
    },
    /** Drops ?room= or ?game= from the address once it has been opened, so a refresh doesn't open it again. */
    clearParam: function (name) {
        const u = new URL(location.href);
        if (!u.searchParams.has(name)) return;
        u.searchParams.delete(name);
        history.replaceState(history.state, '', u.pathname + u.search + u.hash);
    },
    clearRoomParam: function () { this.clearParam('room'); },
    /** Saves text as a file (a saved game, PGN or SGF). */
    download: function (name, text, mime) {
        const url = URL.createObjectURL(new Blob([text], { type: mime + ';charset=utf-8' }));
        const a = Object.assign(document.createElement('a'), { href: url, download: name });
        document.body.appendChild(a);
        a.click();
        a.remove();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
    },
};
