// Ambient sound for the 3D backdrops, synthesised with WebAudio (no audio files).
// - set(game): start (or cross-fade to) the soundscape for that game's backdrop.
// - stop(): fade out (start screen, backgrounds switched off, board disposed).
// - setEnabled(on): the player's own switch (localStorage 'bg_ambient', on unless turned off).
// The global mute ('ttt_muted') silences it too; call refresh() after it changes.
window.bgAmbience = (function () {
    const VOLUME = 0.22;        // master level: well under the move sounds
    const FADE = 1.2;           // seconds

    // Which soundscape each game's backdrop gets.
    const SCENES = {
        Battleship: 'sea', Overboard: 'sea', Backgammon: 'shore', Knockabout: 'shore',
        Draughts: 'fireside', Camelot: 'fireside', NineMensMorris: 'fireside', Hnefatafl: 'fireside', FoxAndGeese: 'wind', BaghChal: 'wind', ToguzKorgool: 'wind', AaduPuli: 'garden', HareAndHounds: 'garden', Alquerque: 'garden', Konane: 'shore', Fanorona: 'savanna', LinesOfAction: 'room', Surakarta: 'garden', MakYek: 'garden', Amazons: 'savanna', MuTorere: 'shore', HasamiShogi: 'garden', Yote: 'savanna', Dominoes: 'room', Shogi: 'garden', Bao: 'shore', Patolli: 'wind', Kolowis: 'wind', Puluc: 'garden',
        Chess: 'study', DotsAndBoxes: 'study', Lasca: 'study', PegSolitaire: 'fireside', LAttaque: 'study',
        Breakthrough: 'wind', Hex: 'wind', Y: 'study', Threeways: 'study', Pegbridge: 'study', Klondike: 'fireside', FreeCell: 'room', Spider: 'fireside', Pyramid: 'wind', Golf: 'garden', CrazyEights: 'room', GinRummy: 'room', Cribbage: 'fireside', Hearts: 'room', Whist: 'fireside', Spades: 'room', Baloot: 'room', Belot: 'room', Mahjong: 'room', MahjongSolitaire: 'room', Senet: 'wind',
        Go: 'garden', Gomoku: 'garden', Xiangqi: 'garden', Janggi: 'wind', SnakesAndLadders: 'garden', Goose: 'garden', Pachisi: 'garden', Carrom: 'garden', RainbowTrail: 'garden',
        Mancala: 'savanna', Omweso: 'savanna', Ur: 'savanna', ChineseCheckers: 'night',
        Sueca: 'room',
        Konter: 'room',
        Botifarra: 'room',
        Kwin: 'garden',
        Tarneeb: 'room',
        Briscola: 'room',
        Zole: 'fireside',
        Skat: 'room',
        Marias: 'room',
        Jass: 'fireside',
        FiveHundred: 'garden',
        Tarok: 'fireside',
        Mus: 'room',
        Truco: 'room',
        Scopa: 'room',
        Chkobba: 'shore',
        Casino: 'shore',
        PiDeng: 'garden',
        TrenteEtQuarante: 'room',
        Durak: 'fireside',
        Zsir: 'room',
        Murlan: 'room',
        TienLen: 'garden',
        DouDizhu: 'garden',
        YutNori: 'garden',
        Sho: 'wind',
        Tab: 'wind',
        Okey: 'room',
        Remi: 'room',
        Okey101: 'room',
        RemiEtalat: 'room',
        Zamma: 'wind', Kharbga: 'wind',
        Highstead: 'shore',
        Cornerstones: 'room',
        UnderTheLog: 'garden',
        Dameo: 'fireside',
        Tumbleweed: 'wind',
        Arimaa: 'savanna',
        Homeworlds: 'hq',
        Motley: 'room',
        Smallholding: 'garden',
        Tilewright: 'garden',
        TileRummy: 'room',
        Wordweave: 'study',
        Whispers: 'fireside',
        SneezingDragons: 'fireside',
        Picnic: 'garden',
        Lapidary: 'room',
        LastMarble: 'room',
        PennyDrops: 'shore',
        EchoCave: 'night',
        KoiKoi: 'garden',
        Hanahuda: 'shore',
        Kalik: 'shore',
        Tika: 'shore',
        Lafo: 'shore',
        FaceFacts: 'room',
        Clatter: 'room',
        MindTheTeeth: 'sea',
        GrumpyDonkey: 'shore',
        Rattletrap: 'room',
        MarketTown: 'garden',
        BranchLines: 'room',
        Firebreak: 'wind',
        Landfall: 'shore',
        Continents: 'hq',
        OrchardEcho: 'garden',
        BlackthornManor: 'night',
        Muddle: 'study',
        TicTacToe: 'synth', UltimateTicTacToe: 'synth', TakeTheBrain: 'synth',
        CodeBreaker: 'hq', Outbreak: 'hq', Othello: 'room', ConnectFour: 'room', Ludo: 'room', LandlordsGame: 'room', Yacht: 'sea', Farkle: 'room', Timberstack: 'room', TurnToStone: 'fireside', KnowYourOnions: 'room', SixFeathers: 'garden', SwingsAndRoundabouts: 'garden', LiarsDice: 'fireside', Goofspiel: 'study', Concentration: 'room', LetterMaze: 'study', Shires: 'garden', Minesweeper: 'hq', Nonogram: 'garden', ShutTheBox: 'room', Nim: 'room', Focus: 'room', Hedgerow: 'garden', Fourfold: 'room', Sprouts: 'study', Morabaraba: 'savanna', Chamgonu: 'wind', Sittuyin: 'garden', Shatar: 'wind', Senterej: 'savanna', Makruk: 'garden', Shatranj: 'study', Dara: 'savanna', Shax: 'savanna',
    };

    let ctx = null, master = null, current = null, wanted = null, noise = null;

    function enabled() {
        try { return localStorage.getItem('bg_ambient') !== 'off' && localStorage.getItem('ttt_muted') !== 'true'; }
        catch { return true; }
    }

    /** The player's ambience volume from the sound bar (0–1, default 1). */
    function userVolume() {
        try {
            const v = parseFloat(localStorage.getItem('bg_ambient_volume'));
            return Number.isFinite(v) ? Math.max(0, Math.min(1, v)) : 1;
        } catch { return 1; }
    }

    function audio() {
        if (!ctx) {
            ctx = new (window.AudioContext || window.webkitAudioContext)();
            master = ctx.createGain();
            master.gain.value = 0;
            master.connect(ctx.destination);
        }
        if (ctx.state === 'suspended') ctx.resume().catch(() => { });
        return ctx;
    }

    function noiseBuffer() {
        if (noise) return noise;
        // Brown-ish noise: softer than white, good for wind, sea and room tone.
        noise = ctx.createBuffer(1, ctx.sampleRate * 4, ctx.sampleRate);
        const d = noise.getChannelData(0);
        let last = 0;
        for (let i = 0; i < d.length; i++) {
            last = (last + 0.02 * (Math.random() * 2 - 1)) / 1.02;
            d[i] = last * 3.5;
        }
        return noise;
    }

    // ── Building blocks (each returns a stop function) ─────────────────

    /** Looping filtered noise; `lfo` slowly sweeps the level (sea swells, gusts). */
    function bed(out, { filter = 'lowpass', freq = 600, q = 0.7, gain = 0.5, lfo = 0, lfoDepth = 0.5 }) {
        const src = ctx.createBufferSource();
        src.buffer = noiseBuffer();
        src.loop = true;
        const f = ctx.createBiquadFilter();
        f.type = filter; f.frequency.value = freq; f.Q.value = q;
        const g = ctx.createGain();
        g.gain.value = gain;
        src.connect(f).connect(g).connect(out);
        let osc = null;
        if (lfo) {
            osc = ctx.createOscillator();
            osc.frequency.value = lfo;
            const depth = ctx.createGain();
            depth.gain.value = gain * lfoDepth;
            osc.connect(depth).connect(g.gain);
            osc.start();
        }
        src.start(0, Math.random() * 3);
        return () => { try { src.stop(); osc?.stop(); } catch { } };
    }

    /** A soft sustained chord (synth pads, hums). */
    function pad(out, freqs, { type = 'sawtooth', cutoff = 700, gain = 0.06, wobble = 0.08 }) {
        const f = ctx.createBiquadFilter();
        f.type = 'lowpass'; f.frequency.value = cutoff; f.Q.value = 2;
        const g = ctx.createGain();
        g.gain.value = gain;
        f.connect(g).connect(out);
        const lfo = ctx.createOscillator();
        lfo.frequency.value = wobble;
        const depth = ctx.createGain();
        depth.gain.value = cutoff * 0.4;
        lfo.connect(depth).connect(f.frequency);
        lfo.start();
        const oscs = freqs.flatMap(fr => [fr, fr * 1.004].map(x => {
            const o = ctx.createOscillator();
            o.type = type; o.frequency.value = x;
            o.connect(f); o.start();
            return o;
        }));
        return () => { try { oscs.forEach(o => o.stop()); lfo.stop(); } catch { } };
    }

    /** Calls `fn(out, when)` at random intervals between `min` and `max` seconds. */
    function every(out, min, max, fn) {
        let timer = 0, live = true;
        const next = () => {
            if (!live) return;
            timer = setTimeout(() => { if (live) { try { fn(out, ctx.currentTime); } catch { } next(); } }, (min + Math.random() * (max - min)) * 1000);
        };
        next();
        return () => { live = false; clearTimeout(timer); };
    }

    function blip(out, t, freq, dur, { type = 'sine', gain = 0.1, to = null } = {}) {
        const o = ctx.createOscillator();
        const g = ctx.createGain();
        o.type = type;
        o.frequency.setValueAtTime(freq, t);
        if (to) o.frequency.exponentialRampToValueAtTime(to, t + dur);
        g.gain.setValueAtTime(0.0001, t);
        g.gain.exponentialRampToValueAtTime(gain, t + Math.min(0.02, dur / 4));
        g.gain.exponentialRampToValueAtTime(0.0001, t + dur);
        o.connect(g).connect(out);
        o.start(t); o.stop(t + dur + 0.05);
    }

    function crack(out, t, { freq = 2500, gain = 0.25, dur = 0.03 } = {}) {
        const src = ctx.createBufferSource();
        src.buffer = noiseBuffer();
        const f = ctx.createBiquadFilter();
        f.type = 'highpass'; f.frequency.value = freq;
        const g = ctx.createGain();
        g.gain.setValueAtTime(gain, t);
        g.gain.exponentialRampToValueAtTime(0.0001, t + dur);
        src.connect(f).connect(g).connect(out);
        src.start(t, Math.random() * 3); src.stop(t + dur + 0.02);
    }

    // ── Soundscapes ────────────────────────────────────────────────────

    const BUILD = {
        sea: o => [
            bed(o, { freq: 500, gain: 0.55, lfo: 0.09, lfoDepth: 0.7 }),
            bed(o, { filter: 'bandpass', freq: 1800, q: 0.5, gain: 0.08, lfo: 0.13, lfoDepth: 0.9 }),
            every(o, 6, 14, (out, t) => { blip(out, t, 1900, 0.18, { gain: 0.025, to: 1300 }); blip(out, t + 0.22, 2000, 0.15, { gain: 0.02, to: 1400 }); }), // gulls
        ],
        shore: o => [
            bed(o, { freq: 420, gain: 0.35, lfo: 0.07, lfoDepth: 0.8 }),
            every(o, 9, 18, (out, t) => blip(out, t, 2100, 0.16, { gain: 0.02, to: 1500 })),
        ],
        fireside: o => [
            bed(o, { freq: 260, gain: 0.45, lfo: 0.3, lfoDepth: 0.25 }),
            every(o, 0.08, 0.6, (out, t) => crack(out, t, { freq: 1800 + Math.random() * 3000, gain: 0.05 + Math.random() * 0.12, dur: 0.01 + Math.random() * 0.04 })),
        ],
        study: o => [
            bed(o, { freq: 300, gain: 0.12 }),
            every(o, 1, 1, (out, t) => crack(out, t, { freq: 3500, gain: 0.06, dur: 0.015 })), // the clock
        ],
        wind: o => [
            bed(o, { filter: 'bandpass', freq: 500, q: 1.2, gain: 0.5, lfo: 0.06, lfoDepth: 0.8 }),
            bed(o, { filter: 'bandpass', freq: 1100, q: 3, gain: 0.08, lfo: 0.11, lfoDepth: 0.9 }),
        ],
        garden: o => [
            bed(o, { filter: 'bandpass', freq: 900, q: 0.6, gain: 0.12, lfo: 0.05, lfoDepth: 0.6 }),
            every(o, 3, 9, (out, t) => {
                const notes = [1046, 1174, 1318, 1568, 1760];
                for (let k = 0; k < 1 + Math.floor(Math.random() * 3); k++)
                    blip(out, t + k * 0.18, notes[Math.floor(Math.random() * notes.length)], 2.2, { gain: 0.03 }); // wind chimes
            }),
            every(o, 5, 12, (out, t) => blip(out, t, 1400, 0.12, { gain: 0.03, to: 700 })), // water drip
        ],
        savanna: o => [
            bed(o, { filter: 'bandpass', freq: 700, q: 0.6, gain: 0.18, lfo: 0.05, lfoDepth: 0.5 }),
            every(o, 0.4, 1.2, (out, t) => { for (let k = 0; k < 3; k++) blip(out, t + k * 0.05, 4400, 0.03, { type: 'triangle', gain: 0.015 }); }), // insects
        ],
        night: o => [
            bed(o, { freq: 300, gain: 0.08 }),
            every(o, 0.6, 1.6, (out, t) => { for (let k = 0; k < 2; k++) blip(out, t + k * 0.07, 3900, 0.05, { type: 'triangle', gain: 0.02 }); }), // crickets
        ],
        synth: o => [
            pad(o, [55, 82.4, 110], { cutoff: 600, gain: 0.05, wobble: 0.07 }),
            every(o, 4, 8, (out, t) => blip(out, t, [440, 523, 659, 784][Math.floor(Math.random() * 4)], 1.4, { type: 'triangle', gain: 0.025 })),
        ],
        hq: o => [
            pad(o, [60, 120], { type: 'sine', cutoff: 400, gain: 0.05, wobble: 0.2 }), // mains hum
            every(o, 2, 6, (out, t) => blip(out, t, 1800 + Math.random() * 1200, 0.06, { type: 'square', gain: 0.012 })), // terminals
        ],
        room: o => [
            bed(o, { freq: 350, gain: 0.1, lfo: 0.04, lfoDepth: 0.3 }),
        ],
    };

    function start(scene) {
        const c = audio();
        const out = c.createGain();
        out.gain.setValueAtTime(0, c.currentTime);
        out.gain.linearRampToValueAtTime(1, c.currentTime + FADE);
        out.connect(master);
        return { scene, out, stops: BUILD[scene](out) };
    }

    function end(sound) {
        if (!sound) return;
        const t = ctx.currentTime;
        sound.out.gain.cancelScheduledValues(t);
        sound.out.gain.setValueAtTime(sound.out.gain.value, t);
        sound.out.gain.linearRampToValueAtTime(0, t + FADE);
        setTimeout(() => { sound.stops.forEach(s => s()); sound.out.disconnect(); }, FADE * 1000 + 100);
    }

    function apply() {
        const scene = wanted && enabled() ? SCENES[wanted] : null;
        if (scene && !BUILD[scene]) return;
        if (current?.scene === scene) { if (master) master.gain.setTargetAtTime(VOLUME * userVolume(), ctx.currentTime, 0.05); return; }
        if (!scene && !current) return;
        audio();
        master.gain.setTargetAtTime(VOLUME * userVolume(), ctx.currentTime, 0.1);
        end(current);
        current = scene ? start(scene) : null;
    }

    // Browsers only allow audio after a user gesture: try again on the first click or key.
    const unlock = () => { if (wanted) apply(); };
    window.addEventListener('pointerdown', unlock, { once: true, capture: true });
    window.addEventListener('keydown', unlock, { once: true, capture: true });
    document.addEventListener('visibilitychange', () => {
        if (!ctx) return;
        if (document.hidden) ctx.suspend().catch(() => { }); else if (wanted && enabled()) ctx.resume().catch(() => { });
    });

    return {
        set(game) { wanted = game; try { apply(); } catch { } },
        stop() { wanted = null; try { apply(); } catch { } },
        refresh() { try { apply(); } catch { } },
        setEnabled(on) {
            try { localStorage.setItem('bg_ambient', on ? 'on' : 'off'); } catch { }
            try { apply(); } catch { }
        },
        isEnabled() { try { return localStorage.getItem('bg_ambient') !== 'off'; } catch { return true; } },
        /** The soundscape name for a game (for tests and the docs). */
        sceneFor(game) { return SCENES[game] ?? null; },
        get playing() { return current?.scene ?? null; },
    };
})();
