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

    // The service worker only steps in when the server is slow to answer a page load (it has scaled
    // to zero and is starting) or can't be reached: see sw.js. Secure pages only (https or localhost).
    if ('serviceWorker' in navigator && window.isSecureContext) {
        window.addEventListener('load', () => {
            navigator.serviceWorker.register('/sw.js').catch(() => { /* no worker: page loads as before */ });
        });
    }
})();
