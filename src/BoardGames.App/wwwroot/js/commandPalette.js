// Global Ctrl+K / Cmd+K / '/' shortcut hook for the BoardGames Command Palette.
window.bgPalette = (() => {
    let handler = null;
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
        focusInput(id) {
            requestAnimationFrame(() => document.getElementById(id)?.focus());
        },
    };
})();
