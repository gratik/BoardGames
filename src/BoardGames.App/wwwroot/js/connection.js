// Starts Blazor with a connection that gets over a poor network quickly (docs/architecture.md, "The connection").
//
// When a network loses data, an open connection can stall for 20 seconds or more while a new one would
// work at once. So the page gives up on a silent server sooner than Blazor's usual 30 seconds (the server
// says something every 5: Program.cs), and comes back on a new WebSocket straight away.
(function () {
    const SILENCE_MS = 15000;  // three of the server's messages missed
    const OPEN_MS = 8000;      // a new connection not open by now is stuck too: drop it and try another
    const WEBSOCKETS = 1;      // SignalR's HttpTransportType.WebSockets

    let connections = 0, opened = false;

    class ImpatientWebSocket extends WebSocket {
        constructor(...args) {
            super(...args);
            // Only once one has opened: the very first may be waiting for the server to start.
            const timer = opened ? setTimeout(() => { if (this.readyState === WebSocket.CONNECTING) this.close(); }, OPEN_MS) : 0;
            this.addEventListener('open', () => { opened = true; clearTimeout(timer); });
            this.addEventListener('close', () => clearTimeout(timer));
        }
    }

    Blazor.start({
        circuit: {
            // Called for the first connection and again for each attempt to get it back.
            configureSignalR: (builder) => {
                builder.withServerTimeout(SILENCE_MS);
                // The usual start asks the server over HTTP which transport to use, on the browser's existing
                // connection, which may be the one that has stalled. Where WebSockets have worked on this page,
                // go straight to a new one; every third attempt asks as usual, in case they have stopped working.
                const direct = opened && connections++ % 3 !== 2;
                builder.withUrl('_blazor', direct
                    ? { WebSocket: ImpatientWebSocket, transport: WEBSOCKETS, skipNegotiation: true }
                    : opened ? { WebSocket: ImpatientWebSocket, timeout: OPEN_MS } : { WebSocket: ImpatientWebSocket });
            },
            // Keep trying every few seconds for as long as the server holds the page's place (3 minutes).
            reconnectionOptions: { maxRetries: 60, retryIntervalMilliseconds: (n, max) => n >= max ? null : n < 5 ? 0 : 3000 },
        },
    });
})();
