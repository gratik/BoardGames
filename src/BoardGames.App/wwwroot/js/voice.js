// Voice moves: listens for one phrase with the browser's speech recognition and hands back what it
// heard (a few guesses, best first). The matching to a move happens in .NET (Core/Voice/VoiceMoves.cs).
window.bgVoice = (() => {
    const Recognition = window.SpeechRecognition || window.webkitSpeechRecognition;
    let current = null;

    return {
        /** Whether this browser can listen (Chrome, Edge and Safari can; Firefox can't). */
        supported: () => !!Recognition,

        /** Listens for one phrase. Resolves with the guesses, or [] on silence, an error or no permission. */
        listen: () => new Promise(resolve => {
            if (!Recognition) { resolve([]); return; }
            if (current) { try { current.abort(); } catch { } }
            const r = new Recognition();
            current = r;
            r.lang = document.documentElement.lang || 'en-GB';
            r.interimResults = false;
            r.maxAlternatives = 4;
            let done = false;
            const finish = guesses => { if (!done) { done = true; current = null; resolve(guesses); } };
            r.onresult = e => finish(Array.from(e.results[0] || []).map(a => a.transcript));
            r.onerror = () => finish([]);
            r.onend = () => finish([]);
            try { r.start(); } catch { finish([]); }
        }),

        /** Stops listening early. */
        stop: () => { if (current) { try { current.stop(); } catch { } } },
    };
})();
