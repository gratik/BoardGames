window.tttNavigation = {
    init: function (container, size, depth) {
        if (!container) return;
        // Called after every render: refresh dimensions, but attach the listener only once.
        container.dataset.navSize = size;
        container.dataset.navDepth = depth;
        if (container.dataset.navBound) return;
        container.dataset.navBound = '1';
        container.addEventListener('keydown', (e) => {
            this.handleBoardKeyDown(e, parseInt(container.dataset.navSize), parseInt(container.dataset.navDepth));
        });
    },
    focusCell: function (index) {
        const cell = document.querySelector(`.cell[data-index="${index}"]`);
        if (cell) {
            cell.focus();
        }
    },
    handleBoardKeyDown: function (e, size, depth) {
        const active = document.activeElement;
        if (!active || !active.hasAttribute('data-index')) {
            if (e.key.startsWith('Arrow')) {
                const firstCell = document.querySelector('.cell[data-index="0"]');
                if (firstCell) firstCell.focus();
                e.preventDefault();
            }
            return;
        }

        const index = parseInt(active.getAttribute('data-index'));
        const layerSize = size * size;
        let nextIndex = index;

        const layer = Math.floor(index / layerSize);
        const inLayer = index % layerSize;
        const row = Math.floor(inLayer / size);
        const col = inLayer % size;

        switch (e.key) {
            case 'ArrowUp':
                if (row > 0) nextIndex = index - size;
                break;
            case 'ArrowDown':
                if (row < size - 1) nextIndex = index + size;
                break;
            case 'ArrowLeft':
                if (col > 0) nextIndex = index - 1;
                break;
            case 'ArrowRight':
                if (col < size - 1) nextIndex = index + 1;
                break;
            case 'PageUp':
                if (layer < depth - 1) nextIndex = index + layerSize;
                break;
            case 'PageDown':
                if (layer > 0) nextIndex = index - layerSize;
                break;
            default:
                return;
        }

        if (nextIndex !== index) {
            const nextCell = document.querySelector(`.cell[data-index="${nextIndex}"]`);
            if (nextCell) {
                nextCell.focus();
                e.preventDefault();
            }
        }
    }
};
