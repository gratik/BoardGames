// Global Ctrl+K / Cmd+K / '/' shortcut hook and keyboard/focus helpers for CommandPalette and ArcadeCabinet.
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
    };
})();
