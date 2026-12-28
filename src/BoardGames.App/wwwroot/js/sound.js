// Synthesised sound effects (WebAudio, no audio files), themed per game.
// - play(name, game): cues from Blazor: 'move', 'win', 'loss', 'draw', 'check', 'illegal', 'achievement'.
//   Win, loss and draw are short tunes played on the game's own instrument (a harpsichord for Chess,
//   a koto for Go, a funky synth for Take the Brain…), so they sound like part of the game.
// - effect(kind, delayMs, game): board sounds triggered by the 3D renderer as animations land.
//   Generic kinds ('land', 'capture', 'promote', 'dice') become the game's own sound through KITS;
//   specific kinds ('splash', 'boom', 'seed'…) play as they are.
// When the 3D board is active it takes over move sounds, so the generic 'move' beep is skipped.
window.tttSound = (function () {
    let _ctx = null;
    let _noise = null;
    let _boardSounds = false;
    let _game = null;
    let _out = null;

    function getCtx() {
        if (!_ctx) _ctx = new (window.AudioContext || window.webkitAudioContext)();
        if (_ctx.state === 'suspended') _ctx.resume();
        return _ctx;
    }

    /** Everything goes through one gain node, so effects have a volume of their own. */
    function out() {
        const ctx = getCtx();
        if (!_out) {
            _out = ctx.createGain();
            _out.connect(ctx.destination);
        }
        _out.gain.value = volume();
        return _out;
    }

    function muted() {
        try { return localStorage.getItem('ttt_muted') === 'true' || localStorage.getItem('bg_sfx') === 'off'; } catch { return false; }
    }

    function volume() {
        try {
            const v = parseFloat(localStorage.getItem('bg_sfx_volume'));
            return Number.isFinite(v) ? Math.max(0, Math.min(1, v)) : 1;
        } catch { return 1; }
    }

    function noiseBuffer(ctx) {
        if (_noise) return _noise;
        _noise = ctx.createBuffer(1, ctx.sampleRate, ctx.sampleRate);
        const data = _noise.getChannelData(0);
        for (let i = 0; i < data.length; i++) data[i] = Math.random() * 2 - 1;
        return _noise;
    }

    /** A pitched tone with an exponential decay; optional pitch glide, attack, filter and vibrato. */
    function tone(freq, duration, { type = 'sine', gain = 0.2, toFreq = null, delay = 0, attack = 0.005, lowpass = 0, vibrato = 0 } = {}) {
        const ctx = getCtx();
        const t = ctx.currentTime + delay;
        const osc = ctx.createOscillator();
        const g = ctx.createGain();
        osc.type = type;
        osc.frequency.setValueAtTime(freq, t);
        if (toFreq) osc.frequency.exponentialRampToValueAtTime(toFreq, t + duration);
        if (vibrato) {
            const lfo = ctx.createOscillator(), depth = ctx.createGain();
            lfo.frequency.value = 5.5; depth.gain.value = freq * vibrato;
            lfo.connect(depth).connect(osc.frequency);
            lfo.start(t); lfo.stop(t + duration + 0.05);
        }
        g.gain.setValueAtTime(0.0001, t);
        g.gain.exponentialRampToValueAtTime(gain, t + attack);
        g.gain.exponentialRampToValueAtTime(0.001, t + duration);
        let node = osc.connect(g);
        if (lowpass) {
            const f = ctx.createBiquadFilter();
            f.type = 'lowpass';
            f.frequency.setValueAtTime(lowpass, t);
            f.frequency.exponentialRampToValueAtTime(Math.max(200, lowpass / 4), t + duration);
            node = node.connect(f);
        }
        node.connect(out());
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
        src.connect(f).connect(g).connect(out());
        src.start(t, Math.random() * 0.5);
        src.stop(t + duration + 0.02);
    }

    const hz = midi => 440 * Math.pow(2, (midi - 69) / 12);

    // ── Instruments for the result tunes: (midi note, length in seconds, start delay) ──────────
    const VOICES = {
        chip: (m, d, at) => tone(hz(m), d, { type: 'square', gain: 0.07, delay: at }),
        harpsichord: (m, d, at) => { tone(hz(m), d * 1.4, { type: 'sawtooth', gain: 0.07, delay: at, lowpass: 3200 }); tone(hz(m + 12), d, { type: 'triangle', gain: 0.03, delay: at }); },
        marimba: (m, d, at) => { tone(hz(m), d * 1.2, { gain: 0.2, delay: at }); tone(hz(m) * 4, 0.08, { gain: 0.04, delay: at }); },
        xylophone: (m, d, at) => { tone(hz(m + 12), d, { gain: 0.16, delay: at }); tone(hz(m + 12) * 3, 0.05, { gain: 0.05, delay: at }); },
        piano: (m, d, at) => { tone(hz(m), d * 2, { type: 'triangle', gain: 0.16, delay: at }); tone(hz(m) * 2, d, { gain: 0.05, delay: at }); },
        koto: (m, d, at) => { tone(hz(m) * 1.02, d * 1.6, { type: 'triangle', gain: 0.16, delay: at, toFreq: hz(m) }); noise(0.02, { freq: hz(m) * 4, q: 8, gain: 0.08, delay: at }); },
        brass: (m, d, at) => tone(hz(m), d, { type: 'sawtooth', gain: 0.08, delay: at, attack: 0.04, lowpass: 1800 }),
        horn: (m, d, at) => tone(hz(m - 12), d * 1.3, { type: 'sawtooth', gain: 0.09, delay: at, attack: 0.08, lowpass: 900 }),
        funk: (m, d, at) => { tone(hz(m), d, { type: 'sawtooth', gain: 0.07, delay: at, lowpass: 2600 }); tone(hz(m - 12), d, { type: 'square', gain: 0.04, delay: at, lowpass: 900 }); },
        bleep: (m, d, at) => tone(hz(m + 12), d * 0.7, { gain: 0.1, delay: at }),
        bell: (m, d, at) => { tone(hz(m + 12), d * 2.5, { gain: 0.09, delay: at }); tone(hz(m + 12) * 2.76, d * 1.2, { gain: 0.03, delay: at }); },
        lute: (m, d, at) => { tone(hz(m), d * 1.5, { type: 'triangle', gain: 0.14, delay: at, lowpass: 2400 }); noise(0.015, { freq: hz(m) * 3, q: 6, gain: 0.06, delay: at }); },
        oud: (m, d, at) => { tone(hz(m) * 0.99, d * 1.4, { type: 'sawtooth', gain: 0.06, delay: at, lowpass: 1500, toFreq: hz(m) }); noise(0.02, { freq: 1200, q: 4, gain: 0.07, delay: at }); },
        whistle: (m, d, at) => tone(hz(m + 12), d, { gain: 0.08, delay: at, attack: 0.03, vibrato: 0.012 }),
    };

    // Tunes as [midi, beats] relative to a root; a beat lasts `beat` seconds.
    const TUNES = {
        major: { win: [[0, 1], [4, 1], [7, 1], [12, 3]], loss: [[7, 1], [5, 1], [3, 1], [0, 3]], draw: [[0, 1], [5, 1], [0, 2]] },
        fanfare: { win: [[0, 1], [0, 0.5], [0, 0.5], [7, 1], [4, 1], [12, 3]], loss: [[7, 2], [6, 2], [5, 2], [0, 4]], draw: [[0, 1], [7, 1], [5, 2]] },
        pentatonic: { win: [[0, 1], [2, 1], [4, 1], [7, 1], [9, 1], [12, 3]], loss: [[12, 1], [9, 1], [7, 1], [4, 1], [0, 3]], draw: [[0, 1], [7, 1], [0, 2]] },
        funky: { win: [[0, 0.5], [0, 0.5], [3, 0.5], [5, 1], [7, 0.5], [10, 0.5], [12, 2]], loss: [[12, 1], [10, 1], [7, 1], [6, 1], [0, 3]], draw: [[0, 1], [3, 1], [0, 2]] },
        phrygian: { win: [[0, 1], [1, 1], [4, 1], [5, 1], [7, 1], [12, 3]], loss: [[7, 1], [5, 1], [4, 1], [1, 1], [0, 3]], draw: [[0, 1], [1, 1], [0, 2]] },
        modal: { win: [[0, 1], [2, 1], [3, 1], [7, 1], [10, 1], [12, 3]], loss: [[10, 1], [7, 1], [3, 1], [2, 1], [0, 3]], draw: [[0, 1], [5, 1], [0, 2]] },
        digital: { win: [[0, 0.5], [7, 0.5], [12, 0.5], [19, 1.5]], loss: [[12, 0.5], [6, 0.5], [0, 2]], draw: [[7, 0.5], [7, 0.5], [7, 1]] },
    };

    // ── Each game's sound kit ───────────────────────────────────────────────────────────────
    const clack = (f, g = 0.4) => () => { noise(0.04, { freq: f, q: 5, gain: g }); noise(0.03, { freq: f * 1.3, q: 5, gain: g * 0.4, delay: 0.035 }); };
    const thunk = (f, body) => () => { noise(0.06, { freq: f, q: 3, gain: 0.45 }); tone(body, 0.09, { type: 'triangle', gain: 0.14, toFreq: body * 0.8 }); };
    const knock = (f, body) => () => { thunk(f, body)(); noise(0.04, { freq: f * 1.6, q: 6, gain: 0.35, delay: 0.07 }); };
    const rattle = (n, f) => () => { for (let k = 0; k < n; k++) noise(0.03, { freq: f + Math.random() * 1500, q: 8, gain: 0.22, delay: k * 0.045 + Math.random() * 0.02 }); };

    const KITS = {
        TicTacToe: { voice: 'chip', tune: 'major', root: 72, beat: 0.11 },
        UltimateTicTacToe: { voice: 'chip', tune: 'major', root: 67, beat: 0.11 },
        Draughts: {
            voice: 'marimba', tune: 'major', root: 67, beat: 0.12,
            land: clack(2300), capture: () => { clack(2300)(); clack(2000, 0.35)(); tone(150, 0.1, { gain: 0.08, delay: 0.1 }); },
            promote: () => { clack(2600, 0.3)(); tone(hz(84), 0.35, { gain: 0.08, delay: 0.08 }); tone(hz(88), 0.4, { gain: 0.06, delay: 0.14 }); },
        },
        Camelot: {
            voice: 'harpsichord', tune: 'fanfare', root: 60, beat: 0.13,
            land: thunk(650, 160), capture: knock(850, 130),
        },
        LAttaque: {
            voice: 'brass', tune: 'fanfare', root: 60, beat: 0.12,
            land: thunk(700, 140), capture: knock(500, 160),
        },
        PegSolitaire: { voice: 'harpsichord', tune: 'major', root: 64, beat: 0.12 },
        Lasca: {
            // As Draughts, with a second, deeper clack as the prisoner goes under the column.
            voice: 'marimba', tune: 'major', root: 65, beat: 0.12,
            land: clack(2200), capture: () => { clack(2200)(); clack(1500, 0.4)(); clack(1300, 0.3)(); tone(130, 0.12, { gain: 0.08, delay: 0.12 }); },
            promote: () => { clack(2500, 0.3)(); tone(hz(82), 0.35, { gain: 0.08, delay: 0.08 }); tone(hz(86), 0.4, { gain: 0.06, delay: 0.14 }); },
        },
        TakeTheBrain: {
            voice: 'funk', tune: 'funky', root: 57, beat: 0.11,
            land: () => { noise(0.04, { freq: 2800, q: 3, gain: 0.35 }); tone(520, 0.08, { type: 'square', gain: 0.04, toFreq: 780 }); },
            capture: () => { tone(300, 0.25, { type: 'sawtooth', gain: 0.07, toFreq: 900, lowpass: 2500 }); tone(900, 0.2, { gain: 0.05, delay: 0.2, toFreq: 200 }); },
            promote: () => { [0, 4, 7].forEach((s, k) => VOICES.funk(69 + s, 0.12, k * 0.07)); },
        },
        ConnectFour: {
            voice: 'xylophone', tune: 'major', root: 72, beat: 0.1,
            land: () => { rattle(3, 2200)(); noise(0.05, { freq: 2600, q: 3, gain: 0.4, delay: 0.14 }); },
        },
        Othello: { voice: 'piano', tune: 'major', root: 64, beat: 0.13 },
        Outbreak: { voice: 'chip', tune: 'minor', root: 67, beat: 0.11 },
        Chess: {
            voice: 'harpsichord', tune: 'fanfare', root: 62, beat: 0.13,
            land: thunk(700, 170), capture: knock(900, 140),
            promote: () => { thunk(700, 170)(); VOICES.harpsichord(74, 0.2, 0.08); VOICES.harpsichord(81, 0.3, 0.18); },
            check: () => { VOICES.harpsichord(76, 0.12, 0); VOICES.harpsichord(77, 0.25, 0.12); },
        },
        Xiangqi: {
            voice: 'koto', tune: 'pentatonic', root: 62, beat: 0.13,
            // A wooden disc set down on a wooden board; a capture knocks the taken piece aside.
            land: () => { noise(0.05, { freq: 2200, q: 3, gain: 0.45 }); tone(480, 0.06, { type: 'triangle', gain: 0.1 }); },
            capture: knock(1100, 130),
            check: () => { VOICES.koto(74, 0.12, 0); VOICES.koto(79, 0.3, 0.12); },
        },
        Janggi: {
            voice: 'koto', tune: 'pentatonic', root: 57, beat: 0.14,
            land: () => { noise(0.06, { freq: 1700, q: 2.5, gain: 0.45 }); tone(360, 0.07, { type: 'triangle', gain: 0.1 }); },
            capture: knock(950, 150),
            // "Janggun!" (check): a sharp two-note call.
            check: () => { VOICES.koto(69, 0.1, 0); VOICES.koto(76, 0.35, 0.1); },
        },
        Gomoku: { voice: 'koto', tune: 'pentatonic', root: 62, beat: 0.13, land: () => { noise(0.04, { freq: 4200, q: 7, gain: 0.45 }); tone(2100, 0.05, { gain: 0.05 }); } },
        Go: { voice: 'koto', tune: 'pentatonic', root: 60, beat: 0.15, land: () => { noise(0.04, { freq: 4200, q: 7, gain: 0.45 }); tone(2100, 0.05, { gain: 0.05 }); }, capture: rattle(4, 3800) },
        Breakthrough: {
            voice: 'brass', tune: 'fanfare', root: 60, beat: 0.12,
            land: thunk(500, 120), capture: () => { tone(90, 0.25, { gain: 0.3, toFreq: 50 }); noise(0.15, { filter: 'lowpass', freq: 700, gain: 0.3 }); },
        },
        Battleship: { voice: 'horn', tune: 'fanfare', root: 67, beat: 0.16, loss: 'sink' },
        Overboard: { voice: 'accordion', tune: 'major', root: 62, beat: 0.14, land: clack(1800), capture: () => { clack(1800)(); clack(2400, 0.5)(); tone(90, 0.3, { gain: 0.1, delay: 0.15 }); } },
        CodeBreaker: { voice: 'bleep', tune: 'digital', root: 72, beat: 0.1 },
        Mancala: { voice: 'marimba', tune: 'pentatonic', root: 64, beat: 0.12 },
        ToguzKorgool: { voice: 'marimba', tune: 'pentatonic', root: 62, beat: 0.1 },
        NineMensMorris: { voice: 'lute', tune: 'modal', root: 62, beat: 0.14, land: thunk(1100, 210), capture: knock(1300, 180) },
        Hex: { voice: 'bell', tune: 'pentatonic', root: 72, beat: 0.12 },
        Y: { voice: 'bell', tune: 'major', root: 67, beat: 0.12 },
        Threeways: { voice: 'bell', tune: 'pentatonic', root: 64, beat: 0.12 },
        Pegbridge: { voice: 'marimba', tune: 'major', root: 65, beat: 0.11 },
        Klondike: {
            voice: 'accordion', tune: 'major', root: 60, beat: 0.12,
            // A card flicked down onto the baize: a soft, papery snap.
            land: () => { noise(0.035, { freq: 3200, q: 2.5, gain: 0.35 }); noise(0.05, { freq: 900, q: 0.8, gain: 0.12, delay: 0.01 }); },
        },
        CrazyEights: {
            voice: 'piano', tune: 'major', root: 64, beat: 0.1,
            land: () => { noise(0.035, { freq: 3200, q: 2.5, gain: 0.35 }); noise(0.05, { freq: 900, q: 0.8, gain: 0.12, delay: 0.01 }); },
        },
        Whist: {
            voice: 'harpsichord', tune: 'major', root: 65, beat: 0.12,
            land: () => { noise(0.03, { freq: 2600, q: 2, gain: 0.26 }); noise(0.05, { freq: 700, q: 0.8, gain: 0.1, delay: 0.01 }); },
        },
        Belot: {
            voice: 'piano', tune: 'major', root: 59, beat: 0.11,
            land: () => { noise(0.03, { freq: 2500, q: 2, gain: 0.26 }); noise(0.05, { freq: 620, q: 0.8, gain: 0.1, delay: 0.01 }); },
        },
        Baloot: {
            voice: 'piano', tune: 'major', root: 57, beat: 0.11,
            land: () => { noise(0.03, { freq: 2600, q: 2, gain: 0.26 }); noise(0.05, { freq: 600, q: 0.8, gain: 0.1, delay: 0.01 }); },
        },
        Spades: {
            voice: 'piano', tune: 'major', root: 62, beat: 0.11,
            land: () => { noise(0.03, { freq: 2700, q: 2, gain: 0.26 }); noise(0.05, { freq: 650, q: 0.8, gain: 0.1, delay: 0.01 }); },
        },
        Mahjong: {
            voice: 'koto', tune: 'pentatonic', root: 64, beat: 0.12,
            // A tile clacked down on the table: two bone-hard knocks.
            land: () => { noise(0.03, { freq: 3600, q: 5, gain: 0.5 }); noise(0.025, { freq: 2400, q: 5, gain: 0.3, delay: 0.035 }); },
        },
        Hearts: {
            voice: 'piano', tune: 'major', root: 60, beat: 0.11,
            // A card laid on felt.
            land: () => { noise(0.03, { freq: 2800, q: 2, gain: 0.26 }); noise(0.05, { freq: 600, q: 0.8, gain: 0.1, delay: 0.01 }); },
        },
        Goofspiel: {
            voice: 'piano', tune: 'major', root: 65, beat: 0.11,
            // A card laid face down on felt.
            land: () => { noise(0.03, { freq: 2600, q: 2, gain: 0.24 }); noise(0.05, { freq: 600, q: 0.8, gain: 0.1, delay: 0.01 }); },
        },
        Cribbage: {
            voice: 'harpsichord', tune: 'major', root: 62, beat: 0.11,
            // A card laid down, and a peg tapped into its hole.
            land: () => { noise(0.03, { freq: 3200, q: 2.5, gain: 0.3 }); noise(0.02, { freq: 1800, q: 6, gain: 0.25, delay: 0.04 }); },
        },
        GinRummy: {
            voice: 'piano', tune: 'minor', root: 60, beat: 0.12,
            land: () => { noise(0.03, { freq: 3400, q: 2.5, gain: 0.3 }); noise(0.05, { freq: 700, q: 0.8, gain: 0.12, delay: 0.01 }); },
        },
        MahjongSolitaire: {
            voice: 'koto', tune: 'pentatonic', root: 62, beat: 0.13,
            land: () => { noise(0.03, { freq: 3600, q: 5, gain: 0.5 }); noise(0.025, { freq: 2400, q: 5, gain: 0.3, delay: 0.035 }); },
        },
        Pyramid: {
            voice: 'oud', tune: 'minor', root: 62, beat: 0.12,
            land: () => { noise(0.035, { freq: 3200, q: 2.5, gain: 0.35 }); noise(0.05, { freq: 900, q: 0.8, gain: 0.12, delay: 0.01 }); },
        },
        Golf: {
            voice: 'piano', tune: 'major', root: 60, beat: 0.11,
            land: () => { noise(0.035, { freq: 3200, q: 2.5, gain: 0.35 }); noise(0.05, { freq: 900, q: 0.8, gain: 0.12, delay: 0.01 }); },
        },
        Spider: {
            voice: 'harpsichord', tune: 'minor', root: 57, beat: 0.12,
            land: () => { noise(0.035, { freq: 3200, q: 2.5, gain: 0.35 }); noise(0.05, { freq: 900, q: 0.8, gain: 0.12, delay: 0.01 }); },
        },
        FreeCell: {
            voice: 'marimba', tune: 'major', root: 62, beat: 0.11,
            land: () => { noise(0.035, { freq: 3200, q: 2.5, gain: 0.35 }); noise(0.05, { freq: 900, q: 0.8, gain: 0.12, delay: 0.01 }); },
        },
        DotsAndBoxes: { voice: 'whistle', tune: 'major', root: 67, beat: 0.12 },
        Shires: { voice: 'harp', tune: 'pentatonic', root: 62, beat: 0.12, land: () => { noise(0.04, { freq: 900, q: 1, gain: 0.26 }); noise(0.06, { freq: 300, q: 0.8, gain: 0.12, delay: 0.01 }); } },
        LetterMaze: { voice: 'marimba', tune: 'major', root: 65, beat: 0.1, land: () => { noise(0.025, { freq: 1800, q: 1.5, gain: 0.26 }); noise(0.04, { freq: 500, q: 0.8, gain: 0.12, delay: 0.008 }); } },
        Concentration: { voice: 'piano', tune: 'major', root: 67, beat: 0.11, land: () => { noise(0.03, { freq: 2800, q: 2, gain: 0.24 }); } },
        Minesweeper: { voice: 'marimba', tune: 'major', root: 64, beat: 0.1, land: () => { noise(0.02, { freq: 3800, q: 3, gain: 0.25 }); } },
        Nonogram: { voice: 'marimba', tune: 'pentatonic', root: 62, beat: 0.11, land: () => { noise(0.025, { freq: 2400, q: 2, gain: 0.2 }); } },
        Hnefatafl: {
            voice: 'horn', tune: 'modal', root: 57, beat: 0.18,
            land: thunk(400, 95), capture: () => { tone(70, 0.4, { gain: 0.35, toFreq: 45 }); noise(0.2, { filter: 'lowpass', freq: 500, gain: 0.3 }); },
        },
        Patolli: {
            voice: 'marimba', tune: 'pentatonic', root: 57, beat: 0.13,
            // A stone set down on a reed mat; a stone knocked back off the board.
            land: () => { noise(0.05, { freq: 900, q: 2, gain: 0.35 }); tone(300, 0.05, { type: 'triangle', gain: 0.08 }); },
            capture: () => { noise(0.08, { freq: 1400, q: 3, gain: 0.35 }); tone(240, 0.16, { type: 'triangle', gain: 0.12, toFreq: 120 }); },
            // Five beans scattered on the mat.
            dice: () => { for (let k = 0; k < 5; k++) noise(0.025, { freq: 1800 + Math.random() * 1200, q: 6, gain: 0.25, delay: k * 0.05 + Math.random() * 0.04 }); },
        },
        Puluc: {
            voice: 'marimba', tune: 'major', root: 60, beat: 0.12,
            land: () => { noise(0.04, { freq: 700, q: 2, gain: 0.3 }); tone(260, 0.05, { type: 'triangle', gain: 0.07 }); }, // a warrior set down on earth
            capture: () => { noise(0.07, { freq: 1200, q: 3, gain: 0.32 }); tone(330, 0.12, { type: 'triangle', gain: 0.1, toFreq: 220 }); },
            dice: () => { for (let k = 0; k < 4; k++) noise(0.02, { freq: 2200 + Math.random() * 1000, q: 7, gain: 0.22, delay: k * 0.05 + Math.random() * 0.04 }); }, // kernels scattered
        },
        Bao: { voice: 'marimba', tune: 'pentatonic', root: 57, beat: 0.11 },
        Omweso: { voice: 'marimba', tune: 'pentatonic', root: 60, beat: 0.1 },
        Shogi: {
            voice: 'koto', tune: 'pentatonic', root: 62, beat: 0.14,
            land: () => { clack(2600, 0.8)(); noise(0.03, { freq: 3800, q: 6, gain: 0.3 }); }, // the sharp "pachi" of a koma on kaya
            capture: () => { clack(2200, 0.7)(); noise(0.04, { freq: 1800, q: 5, gain: 0.35, delay: 0.08 }); },
        },
        Surakarta: {
            voice: 'bell', tune: 'pentatonic', root: 62, beat: 0.13,
            // Shell and stone on teak; a capture sets off with a rush round the loop and lands with a gong.
            land: () => { noise(0.04, { freq: 2400, q: 5, gain: 0.4 }); tone(1300, 0.05, { gain: 0.05 }); },
            ride: () => noise(0.7, { freq: 700, q: 0.7, gain: 0.12, toFreq: 2600 }),
            capture: () => { tone(98, 0.9, { gain: 0.16, toFreq: 94 }); tone(196, 0.6, { gain: 0.06 }); noise(0.05, { freq: 2000, q: 4, gain: 0.3 }); },
        },
        Dominoes: {
            voice: 'lute', tune: 'minor', root: 57, beat: 0.12,
            // A tile slapped down on the table, and the boneyard shuffled.
            land: () => { noise(0.05, { freq: 2600, q: 4, gain: 0.55 }); noise(0.03, { freq: 1400, q: 3, gain: 0.25, delay: 0.02 }); },
        },
        Yote: {
            voice: 'marimba', tune: 'pentatonic', root: 57, beat: 0.11,
            // Pebble or stick dropped into a sandy hole; a capture is a quick double slap.
            land: () => { noise(0.06, { freq: 700, q: 1.2, gain: 0.35 }); noise(0.03, { freq: 2200, q: 3, gain: 0.12, delay: 0.02 }); },
            capture: () => { noise(0.05, { freq: 1100, q: 2, gain: 0.45 }); noise(0.05, { freq: 900, q: 2, gain: 0.4, delay: 0.11 }); },
        },
        Kolowis: {
            voice: 'whistle', tune: 'pentatonic', root: 57, beat: 0.13,
            land: () => { noise(0.04, { freq: 1600, q: 4, gain: 0.35 }); tone(700, 0.05, { gain: 0.05 }); }, // a piece on sandstone
            capture: () => { noise(0.06, { freq: 1100, q: 3, gain: 0.35 }); tone(180, 0.4, { gain: 0.1, toFreq: 160 }); },
        },
        MakYek: {
            voice: 'bell', tune: 'pentatonic', root: 60, beat: 0.12,
            land: () => { noise(0.04, { freq: 2400, q: 5, gain: 0.4 }); tone(1200, 0.05, { gain: 0.05 }); }, // shell on teak
            capture: () => { tone(110, 0.7, { gain: 0.14, toFreq: 104 }); noise(0.05, { freq: 2000, q: 4, gain: 0.3 }); },
        },
        HasamiShogi: {
            voice: 'koto', tune: 'pentatonic', root: 64, beat: 0.12,
            land: () => { clack(2600, 0.8)(); noise(0.03, { freq: 3800, q: 6, gain: 0.3 }); }, // the "pachi" of a koma on kaya
            capture: () => { clack(2200, 0.7)(); clack(1900, 0.5)(); noise(0.05, { freq: 1500, q: 4, gain: 0.3, delay: 0.09 }); },
        },
        MuTorere: {
            voice: 'whistle', tune: 'major', root: 60, beat: 0.13,
            // A river stone set down on tōtara.
            land: () => { noise(0.05, { freq: 1500, q: 4, gain: 0.45 }); tone(220, 0.08, { type: 'triangle', gain: 0.12, toFreq: 160 }); },
        },
        Amazons: {
            voice: 'accordion', tune: 'major', root: 57, beat: 0.12,
            land: clack(1600),
            // The arrow: a short whistle, then a thud into the wood.
            arrow: () => { noise(0.18, { freq: 3200, q: 6, gain: 0.08, toFreq: 1200 }); tone(140, 0.12, { type: 'triangle', gain: 0.2, toFreq: 70, delay: 0.16 }); noise(0.05, { freq: 900, q: 2, gain: 0.3, delay: 0.16 }); },
        },
        LinesOfAction: {
            voice: 'piano', tune: 'major', root: 60, beat: 0.12,
            land: clack(1900), capture: () => { clack(1700, 0.5)(); noise(0.06, { freq: 900, q: 1, gain: 0.18, delay: 0.05 }); },
        },
        Fanorona: {
            voice: 'marimba', tune: 'major', root: 57, beat: 0.12,
            land: clack(1500),
            capture: () => { clack(1300, 0.5)(); for (const at of [0.08, 0.15, 0.21]) noise(0.04, { freq: 1700, q: 4, gain: 0.18, delay: at }); },
        },
        Konane: {
            voice: 'marimba', tune: 'major', root: 60, beat: 0.12,
            // Stone on stone, and the clatter of a stone taken off.
            land: () => { noise(0.035, { freq: 2600, q: 6, gain: 0.4 }); tone(1500, 0.05, { gain: 0.05 }); },
            capture: () => { noise(0.035, { freq: 2600, q: 6, gain: 0.4 }); noise(0.05, { freq: 1800, q: 4, gain: 0.25, delay: 0.09 }); },
        },
        Alquerque: {
            voice: 'oud', tune: 'phrygian', root: 52, beat: 0.13,
            land: clack(1700), capture: () => { clack(1500, 0.5)(); noise(0.08, { freq: 700, q: 1, gain: 0.2, delay: 0.06 }); },
        },
        HareAndHounds: {
            voice: 'horn', tune: 'major', root: 58, beat: 0.12,
            // Soft pads on oak.
            land: thunk(700, 150),
        },
        AaduPuli: {
            voice: 'koto', tune: 'pentatonic', root: 62, beat: 0.12,
            // Stone or shell counters on a granite floor.
            land: () => { noise(0.04, { freq: 3200, q: 5, gain: 0.4 }); tone(1700, 0.04, { gain: 0.05 }); },
            capture: () => { noise(0.45, { filter: 'lowpass', freq: 380, gain: 0.35 }); tone(95, 0.4, { type: 'sawtooth', gain: 0.07, lowpass: 400, toFreq: 70 }); },
        },
        Highstead: {
            // A boot on a stone roof; a storey set down with a thud.
            voice: 'lute', tune: 'modal', root: 62, beat: 0.12,
            land: () => { noise(0.05, { freq: 1500, q: 2, gain: 0.4 }); tone(180, 0.09, { gain: 0.14, toFreq: 110 }); },
        },
        Cornerstones: {
            // A chunky plastic shape pressed home.
            voice: 'marimba', tune: 'pentatonic', root: 64, beat: 0.12,
            land: () => { noise(0.04, { freq: 1900, q: 3, gain: 0.4 }); tone(420, 0.06, { gain: 0.1 }); },
        },
        UnderTheLog: {
            // A thick tile clacks down among the leaves.
            voice: 'marimba', tune: 'pentatonic', root: 60, beat: 0.12,
            land: () => { noise(0.05, { freq: 1300, q: 2.5, gain: 0.45 }); tone(300, 0.05, { gain: 0.12 }); },
        },
        Dameo: {
            // A wooden man slid and set down.
            voice: 'marimba', tune: 'diatonic', root: 60, beat: 0.12,
            land: () => { noise(0.05, { freq: 1100, q: 2, gain: 0.4 }); tone(210, 0.06, { gain: 0.12 }); },
        },
        Tumbleweed: {
            // Clay discs stacked on sand.
            voice: 'marimba', tune: 'pentatonic', root: 62, beat: 0.12,
            land: () => { noise(0.05, { freq: 1500, q: 2, gain: 0.4 }); tone(260, 0.06, { gain: 0.12 }); },
        },
        Arimaa: {
            // A heavy counter thumps down on a wooden board.
            voice: 'marimba', tune: 'pentatonic', root: 55, beat: 0.12,
            land: () => { noise(0.05, { freq: 900, q: 2, gain: 0.4 }); tone(170, 0.08, { gain: 0.14, toFreq: 120 }); },
        },
        Homeworlds: {
            // A plastic pyramid set down, with a little space echo.
            voice: 'marimba', tune: 'pentatonic', root: 67, beat: 0.12,
            land: () => { noise(0.04, { freq: 2100, q: 3, gain: 0.35 }); tone(520, 0.08, { gain: 0.09 }); tone(780, 0.12, { gain: 0.04 }); },
        },
        Motley: {
            // A wooden tile clicks down.
            voice: 'marimba', tune: 'pentatonic', root: 65, beat: 0.12,
            land: () => { noise(0.035, { freq: 1900, q: 3, gain: 0.45 }); tone(380, 0.05, { gain: 0.1 }); },
        },
        Smallholding: {
            // A thick cardboard tile put down on grass.
            voice: 'marimba', tune: 'major', root: 60, beat: 0.12,
            land: () => { noise(0.05, { freq: 700, q: 1.2, gain: 0.5 }); tone(170, 0.06, { gain: 0.12 }); },
        },
        Tilewright: {
            // A glazed tile clicks into place.
            voice: 'marimba', tune: 'major', root: 67, beat: 0.12,
            land: () => { noise(0.03, { freq: 3200, q: 4, gain: 0.35 }); tone(820, 0.05, { gain: 0.08 }); },
        },
        TileRummy: {
            // A smooth plastic tile clacks on the table.
            voice: 'piano', tune: 'major', root: 62, beat: 0.12,
            land: () => { noise(0.03, { freq: 2300, q: 3, gain: 0.5 }); tone(520, 0.04, { gain: 0.09 }); },
        },
        Okey101: {
            // A smooth plastic tile clacks on the table.
            voice: 'piano', tune: 'major', root: 62, beat: 0.12,
            land: () => { noise(0.03, { freq: 2300, q: 3, gain: 0.5 }); tone(520, 0.04, { gain: 0.09 }); },
        },
        RemiEtalat: {
            // A smooth plastic tile clacks on the table.
            voice: 'piano', tune: 'major', root: 62, beat: 0.12,
            land: () => { noise(0.03, { freq: 2300, q: 3, gain: 0.5 }); tone(520, 0.04, { gain: 0.09 }); },
        },
        Wordweave: {
            // A wooden letter set down.
            voice: 'marimba', tune: 'pentatonic', root: 57, beat: 0.13,
            land: () => { noise(0.035, { freq: 1500, q: 2.5, gain: 0.45 }); tone(300, 0.05, { gain: 0.1 }); },
        },
        Whispers: {
            // A card laid softly on velvet.
            voice: 'harpsichord', tune: 'minor', root: 62, beat: 0.13,
            land: () => { noise(0.06, { freq: 2600, q: 0.8, gain: 0.3 }); },
        },
        SneezingDragons: {
            // A card slapped down, with a puff of dragon breath.
            voice: 'marimba', tune: 'funky', root: 60, beat: 0.12,
            land: () => { noise(0.07, { freq: 1900, q: 0.7, gain: 0.4 }); },
        },
        Picnic: {
            // A card dropped on a blanket on the grass.
            voice: 'whistle', tune: 'major', root: 72, beat: 0.12,
            land: () => { noise(0.05, { freq: 1500, q: 0.7, gain: 0.32 }); },
        },
        Lapidary: {
            // A gem set down on a glass counter.
            voice: 'bell', tune: 'major', root: 72, beat: 0.12,
            land: () => { noise(0.03, { freq: 5200, q: 2.5, gain: 0.3 }); },
        },
        LastMarble: {
            // A plastic slide clicks a notch along; a glass marble drops into the tray.
            voice: 'marimba', tune: 'major', root: 64, beat: 0.12,
            land: () => { noise(0.03, { freq: 1900, q: 3, gain: 0.45 }); },
            capture: () => { tone(2300, 0.09, { gain: 0.09 }); for (const at of [0.09, 0.17, 0.23]) { noise(0.02, { freq: 3800, q: 6, gain: 0.3, delay: at }); tone(1900, 0.05, { gain: 0.05, delay: at }); } },
        },
        Tika: {
            voice: 'marimba', tune: 'pentatonic', root: 55, beat: 0.18,
            land: () => noise(0.28, { freq: 1100, q: 0.5, gain: 0.16 }),
            capture: () => tone(420, 0.06, { gain: 0.22 }),
        },
        Kalik: {
            voice: 'marimba', tune: 'pentatonic', root: 57, beat: 0.17,
            land: () => noise(0.38, { freq: 760, q: 0.6, gain: 0.17 }),
            capture: () => { tone(610, 0.04, { gain: 0.23 }); noise(0.03, { freq: 2100, q: 2, gain: 0.4 }); },
        },
        Lafo: {
            // A polished shell let go along a woven mat, and shell on shell.
            voice: 'marimba', tune: 'pentatonic', root: 60, beat: 0.15,
            land: () => { noise(0.5, { freq: 900, q: 0.7, gain: 0.2 }); tone(310, 0.04, { gain: 0.12 }); },
            capture: () => { tone(880, 0.04, { gain: 0.25 }); noise(0.025, { freq: 2600, q: 2, gain: 0.5 }); },
        },
        EchoCave: {
            // A call into stone, and the same note again from further off.
            voice: 'marimba', tune: 'pentatonic', root: 57, beat: 0.14,
            land: () => { tone(520, 0.16, { gain: 0.1, toFreq: 500 }); tone(520, 0.3, { gain: 0.035, toFreq: 490, delay: 0.18 }); },
        },
        Hanahuda: {
            // The same stiff cards as Koi-Koi's, on a wooden floor by the sea.
            voice: 'marimba', tune: 'pentatonic', root: 64, beat: 0.14,
            land: () => { noise(0.03, { freq: 1900, q: 1.6, gain: 0.5 }); tone(190, 0.05, { gain: 0.14 }); },
        },
        KoiKoi: {
            // Flower cards are thick and stiff: they are slapped down with a snap.
            voice: 'koto', tune: 'pentatonic', root: 62, beat: 0.13,
            land: () => { noise(0.03, { freq: 2100, q: 1.6, gain: 0.55 }); tone(230, 0.04, { gain: 0.1 }); },
        },
        PennyDrops: {
            // A brass wheel ticks round; a penny drops into the next one, and rings in the cup at the bottom.
            voice: 'marimba', tune: 'major', root: 67, beat: 0.11,
            land: () => { noise(0.018, { freq: 2600, q: 5, gain: 0.3 }); },
            capture: () => { noise(0.03, { freq: 900, q: 2, gain: 0.45 }); tone(1500, 0.08, { gain: 0.06 }); },
            chime: () => { tone(2350, 0.5, { gain: 0.08 }); tone(3520, 0.35, { gain: 0.05, delay: 0.03 }); noise(0.02, { freq: 5000, q: 6, gain: 0.25 }); },
        },
        FaceFacts: {
            // A little plastic door flaps down.
            voice: 'piano', tune: 'major', root: 65, beat: 0.12,
            land: () => { noise(0.03, { freq: 1500, q: 2, gain: 0.4 }); tone(420, 0.04, { gain: 0.07 }); },
        },
        Clatter: {
            voice: 'marimba', tune: 'major', root: 67, beat: 0.11,
            land: () => { noise(0.09, { freq: 1400, q: 1.5, gain: 0.25 }); },
            // Glass on glass, and a marble into the tray.
            seed: () => { tone(2600, 0.05, { gain: 0.05 }); noise(0.015, { freq: 4600, q: 8, gain: 0.22 }); },
            capture: () => { noise(0.03, { freq: 2600, q: 5, gain: 0.45 }); tone(1500, 0.07, { gain: 0.08 }); noise(0.02, { freq: 3300, q: 6, gain: 0.2, delay: 0.08 }); },
        },
        MindTheTeeth: {
            voice: 'marimba', tune: 'minor', root: 50, beat: 0.15,
            land: thunk(900, 180),
            // Snap! Two rows of teeth and a hollow boom.
            capture: () => { noise(0.05, { freq: 1800, q: 1.5, gain: 0.8 }); noise(0.3, { filter: 'lowpass', freq: 320, gain: 0.5, delay: 0.02 }); tone(90, 0.35, { type: 'sawtooth', gain: 0.12, lowpass: 500, toFreq: 55 }); },
        },
        Rattletrap: {
            voice: 'marimba', tune: 'major', root: 65, beat: 0.11,
            land: thunk(1200, 260),
            // seed: a marble knocks on wood. card: a spring lets fly. bell: just that. capture: the cage comes down. cheese: a squeak and a nibble.
            seed: () => { noise(0.02, { freq: 2300, q: 5, gain: 0.32 }); tone(640, 0.05, { type: 'triangle', gain: 0.07, toFreq: 520 }); },
            spring: () => { tone(190, 0.22, { type: 'triangle', gain: 0.13, toFreq: 520 }); tone(380, 0.16, { gain: 0.05, toFreq: 900, delay: 0.02 }); },
            bell: () => { tone(1760, 0.9, { gain: 0.1 }); tone(1760 * 2.76, 0.4, { gain: 0.03 }); },
            capture: () => { noise(0.05, { freq: 1500, q: 1.5, gain: 0.55 }); for (const at of [0.03, 0.09, 0.16]) tone(980 + at * 900, 0.1, { type: 'triangle', gain: 0.07, delay: at }); },
            squeak: () => { tone(1900, 0.07, { gain: 0.07, toFreq: 2600 }); tone(2100, 0.09, { gain: 0.07, toFreq: 1700, delay: 0.09 }); },
        },
        GrumpyDonkey: {
            voice: 'whistle', tune: 'major', root: 65, beat: 0.12,
            land: thunk(700, 150),
            // Hee-haw, and everything goes flying.
            capture: () => { for (const [at, hz, to] of [[0, 620, 760], [0.28, 330, 230], [0.62, 600, 740], [0.88, 320, 210]]) tone(hz, 0.26, { type: 'sawtooth', gain: 0.11, delay: at, lowpass: 1500, toFreq: to }); for (const at of [0.1, 0.3, 0.45, 0.7]) noise(0.08, { freq: 900, q: 1, gain: 0.35, delay: at }); },
        },
        MarketTown: {
            // A card on a market table, with a clink of coins.
            voice: 'lute', tune: 'major', root: 65, beat: 0.13,
            land: () => { noise(0.05, { freq: 3400, q: 1.6, gain: 0.32 }); },
        },
        BranchLines: {
            // A carriage set on the rails, with a short whistle for the tune.
            voice: 'whistle', tune: 'major', root: 67, beat: 0.14,
            land: () => { noise(0.05, { freq: 2100, q: 1.8, gain: 0.38 }); },
        },
        Firebreak: {
            voice: 'marimba', tune: 'major', root: 57, beat: 0.14,
            land: () => noise(0.09, { freq: 920, q: 1.2, gain: 0.36 }),
        },
        Landfall: {
            // A wooden camp set down on the ground.
            voice: 'marimba', tune: 'major', root: 62, beat: 0.15,
            land: () => { noise(0.06, { freq: 620, q: 1.3, gain: 0.45 }); },
        },
        Continents: {
            // A lead soldier set down, and a drum for the tune.
            voice: 'brass', tune: 'fanfare', root: 58, beat: 0.13,
            land: () => { noise(0.04, { freq: 1500, q: 2.4, gain: 0.4 }); },
        },
        BlackthornManor: {
            // A step on an old floorboard, and a clock's chime for the tune.
            voice: 'bell', tune: 'minor', root: 60, beat: 0.17,
            land: () => { noise(0.05, { freq: 380, q: 1.6, gain: 0.5 }); },
        },
        Muddle: {
            // A glazed counter set down in a slate dish.
            voice: 'marimba', tune: 'pentatonic', root: 64, beat: 0.12,
            land: () => { noise(0.03, { freq: 2600, q: 3, gain: 0.35 }); tone(620, 0.06, { gain: 0.08, toFreq: 540 }); },
        },
        BaghChal: {
            voice: 'whistle', tune: 'pentatonic', root: 62, beat: 0.13,
            // Pieces of cast brass on a brass board.
            land: () => { noise(0.03, { freq: 3600, q: 7, gain: 0.32 }); tone(1250, 0.25, { gain: 0.05 }); tone(1870, 0.18, { gain: 0.025 }); },
            // The tiger pounces: a low growl.
            capture: () => { noise(0.45, { filter: 'lowpass', freq: 380, gain: 0.35 }); tone(95, 0.4, { type: 'sawtooth', gain: 0.07, lowpass: 400, toFreq: 70 }); },
        },
        FoxAndGeese: {
            voice: 'whistle', tune: 'modal', root: 62, beat: 0.13,
            land: thunk(900, 180),
            // Taken: an alarmed honk and a flurry of feathers.
            capture: () => { for (const at of [0, 0.12]) tone(360, 0.12, { type: 'sawtooth', gain: 0.08, delay: at, lowpass: 1500, toFreq: 280 }); noise(0.25, { freq: 2500, q: 0.8, gain: 0.12, delay: 0.05 }); },
        },
        ChineseCheckers: { voice: 'bell', tune: 'pentatonic', root: 69, beat: 0.11, land: () => { noise(0.03, { freq: 5000, q: 9, gain: 0.35 }); tone(2600, 0.12, { gain: 0.04 }); } },
        Backgammon: {
            voice: 'oud', tune: 'phrygian', root: 57, beat: 0.13,
            land: clack(2000), capture: () => { clack(1800, 0.5)(); noise(0.1, { freq: 600, q: 1, gain: 0.2, delay: 0.05 }); },
            dice: () => { rattle(6, 2500)(); noise(0.05, { freq: 1500, q: 2, gain: 0.35, delay: 0.32 }); noise(0.05, { freq: 1700, q: 2, gain: 0.3, delay: 0.38 }); },
        },
        Shatranj: { voice: 'harp', tune: 'minor', root: 57, beat: 0.13, land: knock(620, 150), capture: knock(420, 110) },
        Makruk: { voice: 'bell', tune: 'pentatonic', root: 62, beat: 0.12, land: knock(700, 170), capture: knock(480, 120) },
        Senterej: { voice: 'marimba', tune: 'pentatonic', root: 59, beat: 0.13, land: knock(560, 150), capture: knock(380, 110) },
        Shatar: { voice: 'bell', tune: 'pentatonic', root: 57, beat: 0.13, land: knock(520, 160), capture: knock(360, 110) },
        Sittuyin: { voice: 'bell', tune: 'pentatonic', root: 64, beat: 0.12, land: knock(740, 160), capture: knock(460, 120) },
        Shax: { voice: 'marimba', tune: 'pentatonic', root: 57, beat: 0.13, land: clack(1500), capture: knock(900, 150) },
        Dara: { voice: 'marimba', tune: 'pentatonic', root: 60, beat: 0.13, land: knock(300, 70), capture: knock(700, 160) },
        Kharbga: { voice: 'oud', tune: 'minor', root: 50, beat: 0.13, land: knock(360, 80), capture: knock(760, 160) },
        Zamma: { voice: 'oud', tune: 'minor', root: 55, beat: 0.13, land: knock(420, 100), capture: knock(800, 160) },
        Sueca: {
            voice: 'lute', tune: 'minor', root: 57, beat: 0.11,
            land: () => { noise(0.03, { freq: 2500, q: 2, gain: 0.26 }); noise(0.05, { freq: 620, q: 0.8, gain: 0.1, delay: 0.01 }); },
        },
        Konter: {
            voice: 'accordion', tune: 'major', root: 57, beat: 0.12,
            land: () => { noise(0.03, { freq: 2400, q: 2, gain: 0.26 }); noise(0.05, { freq: 560, q: 0.8, gain: 0.12, delay: 0.01 }); },
        },
        Botifarra: {
            voice: 'lute', tune: 'major', root: 55, beat: 0.12,
            land: () => { noise(0.03, { freq: 2500, q: 2, gain: 0.26 }); noise(0.05, { freq: 600, q: 0.8, gain: 0.11, delay: 0.01 }); },
        },
        Kwin: {
            voice: 'marimba', tune: 'pentatonic', root: 59, beat: 0.12,
            land: () => { noise(0.03, { freq: 2400, q: 2, gain: 0.26 }); noise(0.06, { freq: 480, q: 0.8, gain: 0.12, delay: 0.01 }); },
        },
        Tarneeb: {
            voice: 'oud', tune: 'phrygian', root: 57, beat: 0.11,
            land: () => { noise(0.03, { freq: 2700, q: 2, gain: 0.26 }); noise(0.05, { freq: 620, q: 0.8, gain: 0.1, delay: 0.01 }); },
        },
        Briscola: {
            voice: 'accordion', tune: 'major', root: 60, beat: 0.11,
            land: () => { noise(0.03, { freq: 2500, q: 2, gain: 0.26 }); noise(0.05, { freq: 620, q: 0.8, gain: 0.1, delay: 0.01 }); },
        },
        Zole: {
            voice: 'harp', tune: 'minor', root: 57, beat: 0.11,
            land: () => { noise(0.03, { freq: 2500, q: 2, gain: 0.26 }); noise(0.05, { freq: 620, q: 0.8, gain: 0.1, delay: 0.01 }); },
        },
        Skat: {
            voice: 'accordion', tune: 'major', root: 58, beat: 0.11,
            land: () => { noise(0.03, { freq: 2600, q: 2, gain: 0.26 }); noise(0.05, { freq: 620, q: 0.8, gain: 0.1, delay: 0.01 }); },
        },
        Marias: {
            voice: 'harpsichord', tune: 'major', root: 62, beat: 0.11,
            land: () => { noise(0.03, { freq: 2500, q: 2, gain: 0.26 }); noise(0.05, { freq: 620, q: 0.8, gain: 0.1, delay: 0.01 }); },
        },
        Jass: {
            voice: 'accordion', tune: 'major', root: 62, beat: 0.11,
            land: () => { noise(0.03, { freq: 2600, q: 2, gain: 0.26 }); noise(0.05, { freq: 620, q: 0.8, gain: 0.1, delay: 0.01 }); },
        },
        FiveHundred: {
            voice: 'piano', tune: 'major', root: 60, beat: 0.11,
            land: () => { noise(0.03, { freq: 2700, q: 2, gain: 0.26 }); noise(0.05, { freq: 620, q: 0.8, gain: 0.1, delay: 0.01 }); },
        },
        Tarok: {
            voice: 'accordion', tune: 'minor', root: 57, beat: 0.11,
            land: () => { noise(0.03, { freq: 2400, q: 2, gain: 0.26 }); noise(0.05, { freq: 620, q: 0.8, gain: 0.1, delay: 0.01 }); },
        },
        Mus: {
            voice: 'piano', tune: 'major', root: 65, beat: 0.11,
            land: () => { noise(0.03, { freq: 2600, q: 2, gain: 0.26 }); noise(0.05, { freq: 620, q: 0.8, gain: 0.1, delay: 0.01 }); },
        },
        Truco: {
            voice: 'piano', tune: 'major', root: 65, beat: 0.11,
            land: () => { noise(0.03, { freq: 2600, q: 2, gain: 0.26 }); noise(0.05, { freq: 620, q: 0.8, gain: 0.1, delay: 0.01 }); },
        },
        Scopa: {
            voice: 'piano', tune: 'major', root: 65, beat: 0.11,
            land: () => { noise(0.03, { freq: 2600, q: 2, gain: 0.26 }); noise(0.05, { freq: 620, q: 0.8, gain: 0.1, delay: 0.01 }); },
        },
        Chkobba: {
            voice: 'koto', tune: 'minor', root: 62, beat: 0.11,
            land: () => { noise(0.03, { freq: 2600, q: 2, gain: 0.26 }); noise(0.05, { freq: 620, q: 0.8, gain: 0.1, delay: 0.01 }); },
        },
        Casino: {
            voice: 'marimba', tune: 'major', root: 60, beat: 0.11,
            land: () => { noise(0.03, { freq: 2600, q: 2, gain: 0.26 }); noise(0.05, { freq: 620, q: 0.8, gain: 0.1, delay: 0.01 }); },
        },
        PiDeng: {
            voice: 'bell', tune: 'pentatonic', root: 65, beat: 0.11,
            land: () => { noise(0.03, { freq: 2600, q: 2, gain: 0.26 }); noise(0.05, { freq: 620, q: 0.8, gain: 0.1, delay: 0.01 }); },
        },
        TrenteEtQuarante: {
            voice: 'bell', tune: 'major', root: 67, beat: 0.11,
            land: () => { noise(0.03, { freq: 2600, q: 2, gain: 0.26 }); noise(0.05, { freq: 620, q: 0.8, gain: 0.1, delay: 0.01 }); },
        },
        Durak: {
            voice: 'accordion', tune: 'minor', root: 57, beat: 0.11,
            land: () => { noise(0.03, { freq: 2400, q: 2, gain: 0.26 }); noise(0.05, { freq: 620, q: 0.8, gain: 0.1, delay: 0.01 }); },
        },
        Zsir: {
            voice: 'harpsichord', tune: 'minor', root: 62, beat: 0.11,
            land: () => { noise(0.03, { freq: 2500, q: 2, gain: 0.26 }); noise(0.05, { freq: 620, q: 0.8, gain: 0.1, delay: 0.01 }); },
        },
        Murlan: {
            voice: 'strum', tune: 'minor', root: 57, beat: 0.11,
            land: () => { noise(0.03, { freq: 2500, q: 2, gain: 0.26 }); noise(0.05, { freq: 620, q: 0.8, gain: 0.1, delay: 0.01 }); },
        },
        TienLen: {
            voice: 'koto', tune: 'major', root: 62, beat: 0.11,
            land: () => { noise(0.03, { freq: 2600, q: 2, gain: 0.26 }); noise(0.05, { freq: 620, q: 0.8, gain: 0.1, delay: 0.01 }); },
        },
        DouDizhu: {
            voice: 'koto', tune: 'minor', root: 64, beat: 0.11,
            land: () => { noise(0.03, { freq: 2600, q: 2, gain: 0.26 }); noise(0.05, { freq: 620, q: 0.8, gain: 0.1, delay: 0.01 }); },
        },
        YutNori: {
            voice: 'koto', tune: 'pentatonic', root: 60, beat: 0.12,
            land: () => { noise(0.04, { freq: 1500, q: 2, gain: 0.3 }); tone(340, 0.05, { type: 'triangle', gain: 0.08 }); },
            capture: () => { noise(0.07, { freq: 1300, q: 3, gain: 0.32 }); tone(300, 0.14, { type: 'triangle', gain: 0.1, toFreq: 160 }); },
            dice: () => { for (let k = 0; k < 4; k++) { noise(0.04, { freq: 1100 + Math.random() * 700, q: 5, gain: 0.3, delay: k * 0.05 + Math.random() * 0.04 }); tone(420 + k * 60, 0.05, { type: 'triangle', gain: 0.05, delay: k * 0.05 }); } },
        },
        Sho: {
            voice: 'piano', tune: 'pentatonic', root: 55, beat: 0.12,
            land: () => { tone(1500, 0.05, { type: 'triangle', gain: 0.07 }); noise(0.03, { freq: 3000, q: 4, gain: 0.2 }); },
            capture: () => { for (let k = 0; k < 3; k++) tone(1300 + k * 170, 0.06, { type: 'triangle', gain: 0.08, delay: k * 0.05 }); },
            dice: () => { noise(0.09, { freq: 300, q: 1, gain: 0.45 }); for (let k = 0; k < 4; k++) noise(0.03, { freq: 2200, q: 4, gain: 0.2, delay: 0.08 + k * 0.05 }); },
        },
        Tab: {
            voice: 'koto', tune: 'minor', root: 57, beat: 0.12,
            land: () => { noise(0.05, { freq: 600, q: 2, gain: 0.3 }); tone(210, 0.05, { type: 'triangle', gain: 0.08 }); },
            capture: () => { noise(0.09, { freq: 900, q: 2, gain: 0.35 }); tone(190, 0.18, { type: 'triangle', gain: 0.12, toFreq: 90 }); },
            dice: () => { for (let k = 0; k < 4; k++) { noise(0.04, { freq: 1100 + Math.random() * 700, q: 5, gain: 0.3, delay: k * 0.05 + Math.random() * 0.04 }); tone(420 + k * 60, 0.05, { type: 'triangle', gain: 0.05, delay: k * 0.05 }); } },
        },
        Okey: {
            voice: 'koto', tune: 'minor', root: 59, beat: 0.11,
            land: () => { tone(1250, 0.03, { type: 'triangle', gain: 0.1 }); noise(0.03, { freq: 2600, q: 3, gain: 0.3 }); },
        },
        Remi: {
            voice: 'accordion', tune: 'minor', root: 57, beat: 0.11,
            land: () => { tone(1250, 0.03, { type: 'triangle', gain: 0.1 }); noise(0.03, { freq: 2600, q: 3, gain: 0.3 }); },
        },
        Morabaraba: { voice: 'marimba', tune: 'major', root: 62, beat: 0.13, land: thunk(900, 180), capture: knock(1100, 160) },
        Chamgonu: { voice: 'koto', tune: 'pentatonic', root: 62, beat: 0.14, land: clack(1800), capture: knock(1300, 180) },
        Sprouts: { voice: 'piano', tune: 'major', root: 64, beat: 0.12, land: () => { noise(0.12, { freq: 4000, q: 1, gain: 0.08 }); } },
        Fourfold: { voice: 'piano', tune: 'major', root: 60, beat: 0.12, land: clack(1500) },
        Hedgerow: {
            // A wooden pawn on stone; a hedge planted with a rustle of leaves.
            voice: 'marimba', tune: 'major', root: 64, beat: 0.12,
            land: clack(1700),
        },
        Focus: {
            // Plastic discs clacking onto a stack; pieces falling off the bottom rattle into the tray.
            voice: 'piano', tune: 'major', root: 62, beat: 0.12,
            land: clack(2100), capture: () => { clack(2000, 0.5)(); for (const at of [0.08, 0.14]) noise(0.04, { freq: 1600, q: 3, gain: 0.2, delay: at }); },
        },
        Nim: { voice: 'piano', tune: 'minor', root: 57, beat: 0.13, land: () => { noise(0.03, { freq: 3000, q: 4, gain: 0.25 }); } },
        ShutTheBox: {
            voice: 'piano', tune: 'major', root: 60, beat: 0.12,
            // A wooden tile clacking down.
            land: () => { noise(0.04, { freq: 1500, q: 3, gain: 0.4 }); tone(300, 0.05, { type: 'triangle', gain: 0.08 }); },
            dice: () => { rattle(5, 2200)(); noise(0.05, { freq: 1400, q: 2, gain: 0.3, delay: 0.3 }); },
        },
        TurnToStone: {
            voice: 'oud', tune: 'phrygian', root: 50, beat: 0.14,
            // Soft feet on marble; the block grinding round a notch; a hiss as they wake; coins; flesh to stone.
            land: () => { noise(0.05, { filter: 'lowpass', freq: 520, gain: 0.3 }); tone(150, 0.05, { type: 'triangle', gain: 0.07 }); },
            grind: () => { noise(0.26, { filter: 'lowpass', freq: 420, gain: 0.4, toFreq: 180 }); noise(0.12, { freq: 900, q: 2, gain: 0.08, delay: 0.03 }); },
            hiss: () => { noise(1.1, { filter: 'highpass', freq: 5200, gain: 0.1 }); noise(0.7, { freq: 7000, q: 3, gain: 0.08, delay: 0.5 }); },
            coin: () => { for (const [f, at] of [[1900, 0], [2500, 0.06], [2200, 0.13]]) tone(f, 0.22, { gain: 0.05, delay: at }); },
            petrify: () => { noise(0.45, { filter: 'highpass', freq: 4200, gain: 0.09 }); rattle(9, 1500)(); tone(92, 0.7, { type: 'triangle', gain: 0.24, toFreq: 48, delay: 0.12 }); noise(0.25, { filter: 'lowpass', freq: 300, gain: 0.45, delay: 0.14 }); },
        },
        Timberstack: {
            voice: 'piano', tune: 'major', root: 60, beat: 0.12,
            // A block sliding out and set down on top; the tower crashing to the table.
            land: () => { noise(0.04, { freq: 1500, q: 3, gain: 0.35 }); tone(320, 0.05, { type: 'triangle', gain: 0.07 }); },
            capture: () => { rattle(14, 900)(); noise(0.5, { filter: 'lowpass', freq: 500, gain: 0.5, delay: 0.05 }); },
        },
        Farkle: { voice: 'piano', tune: 'major', root: 62, beat: 0.12, land: () => { noise(0.03, { freq: 2200, q: 4, gain: 0.3 }); }, dice: () => { rattle(6, 2500)(); noise(0.05, { freq: 1500, q: 2, gain: 0.35, delay: 0.32 }); } },
        SwingsAndRoundabouts: {
            voice: 'piano', tune: 'major', root: 65, beat: 0.12,
            // The car pulls up with a toot; the wheel clicks round, slower and slower.
            land: () => { for (const at of [0, 0.13]) tone(392, 0.09, { type: 'square', gain: 0.04, delay: at, lowpass: 1500 }); },
            dice: () => { for (let k = 0, at = 0; k < 16; k++, at += 0.018 + k * 0.004) noise(0.02, { freq: 2400, q: 6, gain: 0.3, delay: at }); },
        },
        SixFeathers: {
            voice: 'harp', tune: 'major', root: 62, beat: 0.12,
            // An owl settling on a stump with a flutter of wings.
            land: () => { for (const at of [0, 0.07, 0.13]) noise(0.05, { filter: 'lowpass', freq: 900, gain: 0.22, delay: at }); tone(210, 0.06, { type: 'triangle', gain: 0.08, delay: 0.16 }); },
            dice: () => { rattle(4, 2300)(); noise(0.05, { freq: 1400, q: 2, gain: 0.3, delay: 0.28 }); },
        },
        KnowYourOnions: {
            voice: 'brass', tune: 'major', root: 60, beat: 0.13,
            // A cheap studio: a brass sting, a rude buzzer, a tired "wah-wah".
            theme: () => { [[60, 0.14, 0], [64, 0.14, 0.15], [67, 0.14, 0.3], [72, 0.3, 0.45], [70, 0.12, 0.8], [72, 0.5, 0.95]].forEach(n => VOICES.brass(...n)); rattle(8, 3000)(); },
            ask: () => { VOICES.bell(67, 0.18, 0); VOICES.bell(72, 0.22, 0.12); },
            buzz: () => tone(150, 0.32, { type: 'sawtooth', gain: 0.16, lowpass: 1600 }),
            right: () => { VOICES.bell(76, 0.2, 0); VOICES.bell(79, 0.2, 0.1); VOICES.bell(84, 0.35, 0.2); },
            wrong: () => { tone(233, 0.28, { type: 'sawtooth', gain: 0.1, toFreq: 208, lowpass: 1200, attack: 0.03 }); tone(196, 0.5, { type: 'sawtooth', gain: 0.1, toFreq: 155, delay: 0.3, lowpass: 1000, attack: 0.03 }); },
            onion: () => { tone(300, 0.4, { gain: 0.14, toFreq: 900 }); noise(0.09, { filter: 'lowpass', freq: 500, gain: 0.5, delay: 0.4 }); },
            pass: () => noise(0.06, { freq: 2600, q: 5, gain: 0.12 }),
            land: () => { },
        },
        LiarsDice: { voice: 'piano', tune: 'major', root: 57, beat: 0.12, land: () => { noise(0.03, { freq: 2200, q: 4, gain: 0.3 }); }, dice: () => { rattle(6, 2500)(); noise(0.05, { freq: 1500, q: 2, gain: 0.35, delay: 0.32 }); } },
        Yacht: {
            voice: 'piano', tune: 'major', root: 62, beat: 0.12,
            // A die set down on the felt, or a pencil mark on the card.
            land: () => { noise(0.03, { freq: 2200, q: 4, gain: 0.3 }); tone(540, 0.04, { type: 'triangle', gain: 0.05 }); },
            dice: () => { rattle(7, 2400)(); for (const at of [0.34, 0.39, 0.43, 0.47, 0.5]) noise(0.04, { freq: 1500 + at * 600, q: 2, gain: 0.26, delay: at }); },
        },
        LandlordsGame: {
            voice: 'piano', tune: 'major', root: 60, beat: 0.12,
            // A pewter token set down on the board.
            land: () => { noise(0.035, { freq: 2600, q: 5, gain: 0.34 }); tone(620, 0.05, { type: 'triangle', gain: 0.07 }); },
            // Off to jail: a falling slide.
            capture: () => { tone(700, 0.6, { type: 'sine', gain: 0.1, toFreq: 180 }); },
            dice: () => { rattle(5, 2300)(); noise(0.05, { freq: 1500, q: 2, gain: 0.3, delay: 0.3 }); },
        },
        Goose: {
            voice: 'whistle', tune: 'major', root: 67, beat: 0.11,
            land: () => { noise(0.04, { freq: 2000, q: 4, gain: 0.38 }); tone(480, 0.05, { type: 'triangle', gain: 0.08 }); },
            // A goose flies you on: two honks.
            honk: () => { for (const at of [0, 0.16]) tone(330, 0.13, { type: 'sawtooth', gain: 0.07, delay: at, lowpass: 1400, toFreq: 270 }); },
            // The bridge: a little rising run. Death: a long falling slide.
            promote: () => { [0, 4, 7, 12].forEach((s, k) => VOICES.whistle(67 + s, 0.09, k * 0.07)); },
            capture: () => { tone(900, 0.9, { type: 'sine', gain: 0.11, toFreq: 160 }); },
            dice: () => { rattle(5, 2300)(); noise(0.05, { freq: 1500, q: 2, gain: 0.3, delay: 0.3 }); },
        },
        Senet: {
            voice: 'lute', tune: 'phrygian', root: 64, beat: 0.14,
            // A wooden cone or spool set down on an ivory square.
            land: () => { noise(0.05, { freq: 2100, q: 3.5, gain: 0.42 }); tone(430, 0.06, { type: 'triangle', gain: 0.09 }); },
            capture: () => { noise(0.07, { freq: 1300, q: 2, gain: 0.3 }); tone(260, 0.12, { type: 'triangle', gain: 0.1, toFreq: 180 }); },
            // Four flat sticks clattering on the table.
            dice: () => { for (let k = 0; k < 4; k++) noise(0.04, { freq: 900 + Math.random() * 700, q: 3, gain: 0.32, delay: k * 0.05 + Math.random() * 0.04 }); },
        },
        Ur: {
            voice: 'lute', tune: 'modal', root: 62, beat: 0.14,
            // A counter set down on a shell-inlaid square; a taken piece knocked back to its dish.
            land: () => { noise(0.05, { freq: 2600, q: 4, gain: 0.4 }); tone(520, 0.05, { type: 'triangle', gain: 0.08 }); },
            capture: () => { noise(0.08, { freq: 1100, q: 2, gain: 0.35 }); tone(200, 0.15, { type: 'triangle', gain: 0.12, toFreq: 110 }); },
            // Four little pyramids tumbling on a wooden table.
            dice: () => { for (let k = 0; k < 4; k++) noise(0.03, { freq: 1500 + Math.random() * 900, q: 5, gain: 0.3, delay: k * 0.06 + Math.random() * 0.04 }); },
        },
        Carrom: {
            voice: 'bell', tune: 'pentatonic', root: 60, beat: 0.12,
            // The striker's clack on the coins, and a coin dropping into a pocket's net.
            land: () => { noise(0.025, { freq: 2600, q: 6, gain: 0.4 }); tone(900, 0.03, { type: 'triangle', gain: 0.06 }); },
            capture: () => { noise(0.06, { filter: 'lowpass', freq: 700, gain: 0.3 }); tone(180, 0.08, { type: 'sine', gain: 0.08 }); },
        },
        Pachisi: {
            voice: 'bell', tune: 'pentatonic', root: 62, beat: 0.13,
            land: () => { noise(0.05, { filter: 'lowpass', freq: 900, gain: 0.35 }); tone(220, 0.06, { type: 'triangle', gain: 0.08 }); },
            // Sent back to the Charkoni: a tabla-like drum stroke.
            capture: () => { tone(160, 0.35, { gain: 0.3, toFreq: 90 }); noise(0.05, { freq: 2500, q: 3, gain: 0.25 }); },
            // Six cowries scattering on cloth.
            dice: () => { for (let k = 0; k < 6; k++) noise(0.025, { freq: 3400 + Math.random() * 1800, q: 7, gain: 0.25, delay: k * 0.035 + Math.random() * 0.03 }); noise(0.12, { filter: 'lowpass', freq: 700, gain: 0.12, delay: 0.2 }); },
        },
        Ludo: {
            voice: 'piano', tune: 'major', root: 67, beat: 0.11,
            land: () => { noise(0.04, { freq: 2000, q: 3, gain: 0.4 }); tone(380, 0.05, { type: 'triangle', gain: 0.1 }); },
            // Sent back to the yard: a cartoon "boing" down.
            capture: () => { tone(700, 0.35, { type: 'triangle', gain: 0.14, toFreq: 160 }); noise(0.06, { freq: 1600, q: 2, gain: 0.3 }); },
            dice: () => { rattle(5, 2100)(); noise(0.06, { freq: 1300, q: 2, gain: 0.35, delay: 0.28 }); },
        },
        Knockabout: {
            voice: 'brass', tune: 'major', root: 64, beat: 0.11,
            land: () => { noise(0.04, { freq: 1700, q: 3, gain: 0.4 }); tone(300, 0.05, { type: 'triangle', gain: 0.1 }); },
            // Knocked back to base: a rubber "bonk" and a falling whistle.
            capture: () => { tone(180, 0.18, { gain: 0.3, toFreq: 90 }); tone(1200, 0.45, { type: 'sine', gain: 0.08, toFreq: 400, delay: 0.08 }); },
            // A card snapped off the pile.
            dice: () => { noise(0.05, { freq: 4200, q: 1.2, gain: 0.3, toFreq: 1800 }); noise(0.03, { filter: 'lowpass', freq: 800, gain: 0.35, delay: 0.07 }); },
        },
        RainbowTrail: {
            voice: 'bell', tune: 'pentatonic', root: 76, beat: 0.1,
            land: () => { noise(0.03, { freq: 3000, q: 5, gain: 0.3 }); tone(880, 0.06, { type: 'triangle', gain: 0.06 }); },
            // A shortcut or a landmark: a rising sparkle.
            promote: () => { [0, 4, 7, 12, 16].forEach((s, k) => tone(hz(84 + s), 0.25, { gain: 0.06, delay: k * 0.05 })); },
            // Drawing a card: a flick and a soft slap.
            dice: () => { noise(0.06, { freq: 3500, q: 1.5, gain: 0.25, toFreq: 1500 }); noise(0.04, { filter: 'lowpass', freq: 900, gain: 0.3, delay: 0.09 }); },
        },
        SnakesAndLadders: {
            voice: 'xylophone', tune: 'major', root: 72, beat: 0.1,
            land: () => { noise(0.04, { freq: 2400, q: 4, gain: 0.35 }); tone(520, 0.05, { type: 'triangle', gain: 0.08 }); },
            // Ladder: a quick climbing scale. Snake: a falling slide whistle.
            promote: () => { [0, 2, 4, 5, 7, 9, 11, 12].forEach((s, k) => VOICES.xylophone(72 + s, 0.09, k * 0.06)); },
            capture: () => { tone(1400, 0.7, { type: 'sine', gain: 0.12, toFreq: 300 }); noise(0.5, { freq: 900, q: 0.7, gain: 0.08, toFreq: 300 }); },
            dice: () => { rattle(5, 2300)(); noise(0.05, { freq: 1500, q: 2, gain: 0.3, delay: 0.3 }); },
        },
    };
    const DEFAULT_KIT = { voice: 'piano', tune: 'major', root: 64, beat: 0.12 };

    const EFFECTS = {
        land: () => { noise(0.07, { freq: 1800, q: 4, gain: 0.5 }); tone(320, 0.06, { type: 'triangle', gain: 0.12 }); },
        wood: () => EFFECTS.land(),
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
        promote: () => { tone(1046, 0.4, { gain: 0.12 }); tone(1568, 0.5, { gain: 0.08, delay: 0.06 }); },
        dice: rattle(5, 2400),
        seed: () => { noise(0.025, { freq: 5000 + Math.random() * 1500, q: 10, gain: 0.25 }); },
        chime: () => { tone(1046, 0.4, { gain: 0.12 }); tone(1568, 0.5, { gain: 0.08, delay: 0.06 }); },
        scribble: () => { for (let k = 0; k < 3; k++) noise(0.06, { freq: 2600 + k * 700, q: 3, gain: 0.18, delay: k * 0.05 }); },
        check: () => { tone(hz(76), 0.12, { type: 'triangle', gain: 0.14 }); tone(hz(77), 0.25, { type: 'triangle', gain: 0.14, delay: 0.12 }); },
        illegal: () => { tone(160, 0.12, { type: 'square', gain: 0.05, lowpass: 900 }); tone(150, 0.14, { type: 'square', gain: 0.05, lowpass: 900, delay: 0.13 }); },
        achievement: () => { [0, 4, 7, 12, 16].forEach((s, k) => VOICES.bell(72 + s, 0.25, k * 0.07)); },
        // Battleship's loss: a ship going down, with bubbles.
        sink: () => {
            VOICES.horn(55, 0.6, 0); VOICES.horn(54, 0.6, 0.45); VOICES.horn(48, 1.2, 0.9);
            for (let k = 0; k < 8; k++) tone(300 + Math.random() * 500, 0.08, { gain: 0.05, toFreq: 900 + Math.random() * 600, delay: 1 + k * 0.12 });
        },
    };

    function kitFor(game) { return KITS[game ?? _game] ?? DEFAULT_KIT; }

    /** Plays the game's win, loss or draw tune on its own instrument. */
    function tune(kind, game) {
        const kit = kitFor(game);
        window.bgMusic?.duck(kind === 'loss' && kit.loss ? 3.5 : 2.5); // let the tune be heard over the music
        if (kit[kind] && EFFECTS[kit[kind]]) { EFFECTS[kit[kind]](); return; }
        const notes = (TUNES[kit.tune] ?? TUNES.major)[kind];
        const voice = VOICES[kit.voice] ?? VOICES.piano;
        let at = 0;
        for (const [step, beats] of notes) {
            voice(kit.root + step, kit.beat * beats * 1.6, at);
            at += kit.beat * beats;
        }
        if (kind === 'win') noise(0.6, { filter: 'highpass', freq: 6000, gain: 0.04, delay: at }); // a little sparkle
    }

    function run(kind, game) {
        const kit = kitFor(game);
        const fn = kit[kind] ?? EFFECTS[kind];
        if (fn) fn();
    }

    return {
        /** Called by the 3D renderer so it can own move sounds. */
        setBoardSounds: function (active) { _boardSounds = !!active; },

        /** The game being played, for sounds triggered without one. */
        setGame: function (game) { _game = game || null; },

        effect: function (kind, delayMs, game) {
            if (muted() || !kind) return;
            const go = () => { try { run(kind, game); } catch (e) { } };
            if (delayMs > 0) setTimeout(go, delayMs); else go();
        },

        play: function (name, game) {
            try {
                if (game) _game = game;
                if (muted()) return;
                if (name === 'move') {
                    if (_boardSounds) return; // the 3D board plays a game-specific sound
                    run('land', game);
                } else if (name === 'win' || name === 'loss' || name === 'draw') {
                    tune(name, game);
                } else {
                    run(name, game);
                }
            } catch (e) { }
        }
    };
})();
