// Synthesised sound effects (WebAudio, no audio files).
// - play(name): UI-level cues from Blazor ('move', 'win', 'draw').
// - effect(kind): per-game board sounds, triggered by the 3D renderer as animations land.
// When the 3D board is active it takes over move sounds, so the generic 'move' beep is skipped.
window.tttSound = (function () {
    let _ctx = null;
    let _noise = null;
    let _boardSounds = false;

    function getCtx() {
        if (!_ctx) _ctx = new (window.AudioContext || window.webkitAudioContext)();
        if (_ctx.state === 'suspended') _ctx.resume();
        return _ctx;
    }

    function muted() {
        try { return localStorage.getItem('ttt_muted') === 'true'; } catch { return false; }
    }

    function noiseBuffer(ctx) {
        if (_noise) return _noise;
        _noise = ctx.createBuffer(1, ctx.sampleRate, ctx.sampleRate);
        const data = _noise.getChannelData(0);
        for (let i = 0; i < data.length; i++) data[i] = Math.random() * 2 - 1;
        return _noise;
    }

    /** A pitched tone with an exponential decay; optional pitch glide to `toFreq`. */
    function tone(freq, duration, { type = 'sine', gain = 0.2, toFreq = null, delay = 0 } = {}) {
        const ctx = getCtx();
        const t = ctx.currentTime + delay;
        const osc = ctx.createOscillator();
        const g = ctx.createGain();
        osc.type = type;
        osc.frequency.setValueAtTime(freq, t);
        if (toFreq) osc.frequency.exponentialRampToValueAtTime(toFreq, t + duration);
        g.gain.setValueAtTime(gain, t);
        g.gain.exponentialRampToValueAtTime(0.001, t + duration);
        osc.connect(g).connect(ctx.destination);
        osc.start(t);
        osc.stop(t + duration + 0.02);
    }

    /** A burst of filtered noise: clicks, clacks, splashes and rumbles. */
    function noise(duration, { filter = 'bandpass', freq = 2000, q = 1, gain = 0.3, delay = 0, toFreq = null } = {}) {
        const ctx = getCtx();
        const t = ctx.currentTime + delay;
        const src = ctx.createBufferSource();
        src.buffer = noiseBuffer(ctx);
        const f = ctx.createBiquadFilter();
        f.type = filter;
        f.frequency.setValueAtTime(freq, t);
        if (toFreq) f.frequency.exponentialRampToValueAtTime(toFreq, t + duration);
        f.Q.value = q;
        const g = ctx.createGain();
        g.gain.setValueAtTime(gain, t);
        g.gain.exponentialRampToValueAtTime(0.001, t + duration);
        src.connect(f).connect(g).connect(ctx.destination);
        src.start(t, Math.random() * 0.5);
        src.stop(t + duration + 0.02);
    }

    const EFFECTS = {
        wood: () => { noise(0.07, { freq: 1800, q: 4, gain: 0.5 }); tone(320, 0.06, { type: 'triangle', gain: 0.12 }); },
        stone: () => { noise(0.05, { freq: 3800, q: 6, gain: 0.45 }); tone(1900, 0.04, { gain: 0.05 }); },
        plastic: () => {
            noise(0.05, { freq: 2600, q: 3, gain: 0.4 });
            noise(0.04, { freq: 2600, q: 3, gain: 0.18, delay: 0.09 }); // small bounce
        },
        neon: () => { tone(880, 0.12, { type: 'square', gain: 0.05, toFreq: 1320 }); tone(1760, 0.08, { gain: 0.04, delay: 0.03 }); },
        peg: () => { noise(0.03, { freq: 4200, q: 8, gain: 0.35 }); },
        flip: () => { noise(0.18, { freq: 600, q: 0.8, gain: 0.12, toFreq: 3000 }); noise(0.05, { freq: 3800, q: 6, gain: 0.35, delay: 0.16 }); },
        splash: () => { noise(0.45, { filter: 'lowpass', freq: 3000, gain: 0.35, toFreq: 300 }); noise(0.25, { freq: 900, q: 0.6, gain: 0.15, delay: 0.05 }); },
        boom: () => { tone(110, 0.5, { gain: 0.45, toFreq: 35 }); noise(0.6, { filter: 'lowpass', freq: 900, gain: 0.45, toFreq: 120 }); },
        capture: () => { noise(0.09, { freq: 900, q: 2, gain: 0.35 }); tone(180, 0.12, { type: 'triangle', gain: 0.12, toFreq: 90 }); },
        seed: () => { noise(0.025, { freq: 5000 + Math.random() * 1500, q: 10, gain: 0.25 }); },
        chime: () => { tone(1046, 0.4, { gain: 0.12 }); tone(1568, 0.5, { gain: 0.08, delay: 0.06 }); },
        scribble: () => { for (let k = 0; k < 3; k++) noise(0.06, { freq: 2600 + k * 700, q: 3, gain: 0.18, delay: k * 0.05 }); },
    };

    return {
        /** Called by the 3D renderer so it can own move sounds. */
        setBoardSounds: function (active) { _boardSounds = !!active; },

        effect: function (kind, delayMs) {
            if (muted() || !EFFECTS[kind]) return;
            const run = () => { try { EFFECTS[kind](); } catch (e) { } };
            if (delayMs > 0) setTimeout(run, delayMs); else run();
        },

        play: function (name) {
            try {
                if (muted()) return;
                if (name === 'move') {
                    if (_boardSounds) return; // the 3D board plays a game-specific sound
                    tone(440, 0.08, { gain: 0.15 });
                } else if (name === 'win') {
                    tone(523, 0.12, { gain: 0.25 });
                    tone(659, 0.12, { gain: 0.25, delay: 0.13 });
                    tone(784, 0.2, { gain: 0.25, delay: 0.26 });
                } else if (name === 'draw') {
                    tone(330, 0.15, { type: 'triangle', gain: 0.2 });
                    tone(277, 0.25, { type: 'triangle', gain: 0.2, delay: 0.18 });
                }
            } catch (e) { }
        }
    };
})();
