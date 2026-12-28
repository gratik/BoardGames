// Background music for each game (window.bgMusic).
// Every game has a playlist: music composed live in WebAudio in a style that suits it (STYLES),
// plus any free-licensed recorded tracks listed in TRACKS (files in wwwroot/audio, credited in
// wwwroot/audio/CREDITS.md and on the credits page). Skip moves to the next item in the playlist.
// - set(game) / stop(): follow the game on screen (called by the 3D renderer, like ambience.js).
// - setEnabled(on), setVolume(0–1), next(): the on-screen controls. Saved as 'bg_music' and
//   'bg_music_volume'. The global mute ('ttt_muted') silences it too; call refresh() after it changes.
// - duck(seconds): drop the level under a win or loss tune (sound.js calls it).
window.bgMusic = (function () {
    const LEVEL = 0.2;          // master level at volume 1: under the effects and the ambience
    const FADE = 1.5;           // seconds
    const LOOKAHEAD = 0.25;     // schedule notes this far ahead (seconds)

    // ── Recorded tracks (all CC0 / public domain, or CC-BY with credit) ─────────────────────
    // { src: 'audio/…', title, author, licence, url } — keep wwwroot/audio/CREDITS.md in step.
    const C = 'https://commons.wikimedia.org/wiki/File:';
    const TRACKS = {
        Chess: [{ src: 'audio/chess-bach-partita3-preludio.ogg', title: 'Bach: Partita No. 3, Preludio', author: 'Gordon Rowland, Musopen', licence: 'Public domain', url: C + 'Johann_Sebastian_Bach_-_partita_no._3_in_e_major,_bwv_1006_-_1._preludio.ogg' }],
        Othello: [{ src: 'audio/othello-satie-gymnopedie1.ogg', title: 'Satie: Gymnopédie No. 1', author: 'Teknopazzo', licence: 'CC0', url: C + 'Gymnopedie_No._1..ogg' }],
        Draughts: [{ src: 'audio/draughts-chopin-waltz-op69-1.ogg', title: 'Chopin: Waltz Op. 69 No. 1', author: 'Musopen', licence: 'CC0', url: C + 'Chopin-waltz-op-69-no-1-in-a-flat-major.ogg' }],
        ConnectFour: [{ src: 'audio/connectfour-joplin-entertainer.ogg', title: 'Joplin: The Entertainer', author: 'Mutopia Project', licence: 'Public domain', url: C + 'The_Entertainer_-_Scott_Joplin.ogg' }],
        Battleship: [{ src: 'audio/battleship-haul-the-woodpile-down.ogg', title: 'Haul the Woodpile Down (sea shanty)', author: 'Traditional', licence: 'Public domain', url: C + 'HaultheWoodpileDown.ogg' }],
    };

    // ── Composed styles ─────────────────────────────────────────────────────────────────────
    const MAJOR = [0, 2, 4, 5, 7, 9, 11], MINOR = [0, 2, 3, 5, 7, 8, 10], HARMONIC = [0, 2, 3, 5, 7, 8, 11];
    const DORIAN = [0, 2, 3, 5, 7, 9, 10], PENTA = [0, 2, 4, 7, 9], MINPENTA = [0, 3, 5, 7, 10];
    const PHRYG_DOM = [0, 1, 4, 5, 7, 8, 10];
    const MIYAKO = [0, 1, 5, 7, 8]; // miyako-bushi, the in scale of koto and shamisen music
    const YAMAN = [0, 2, 4, 6, 7, 9, 11]; // the evening raga's scale, with its raised fourth
    const PELOG = [0, 1, 3, 7, 8]; // close to gamelan pelog (selisir), in Western semitones
    // Chords as semitones above the key.
    const I = [0, 4, 7], ii = [2, 5, 9], iii = [4, 7, 11], IV = [5, 9, 12], V = [7, 11, 14], vi = [9, 12, 16];
    const i = [0, 3, 7], iv = [5, 8, 12], v = [7, 10, 14], VI = [8, 12, 15], VII = [10, 14, 17], III = [3, 7, 10], V7h = [7, 11, 14, 17];
    const IIb = [1, 5, 8];
    const maj7 = [0, 4, 7, 11], m7 = [2, 5, 9, 12], dom7 = [7, 11, 14, 17], vi7 = [9, 12, 16, 19];

    // steps: steps per bar. Patterns are strings, one character per step: x = play, . = rest.
    // chords: pad (held), stab (short hits), arp (one chord note per hit), strum.
    const STYLES = {
        chiptune: { title: 'Pixel Grid', bpm: 140, steps: 16, key: 60, scale: MAJOR, prog: [I, V, vi, IV],
            lead: 'square', bass: 'triangle', chords: 'arp', chordPat: 'x.x.x.x.x.x.x.x.', bassPat: 'x...x...x...x...',
            melody: 'x.x.x.x.x...x.x.', density: 0.8, drums: { hat: '..x...x...x...x.', kick: 'x.......x.......', snare: '....x.......x...' } },
        baroque: { title: 'Prelude for the King', bpm: 84, steps: 16, key: 50, scale: HARMONIC, prog: [i, iv, V7h, i, VI, iv, V7h, i],
            lead: 'harpsichord', bass: 'harpsichord', chords: 'arp', chordPat: 'x.x.x.x.x.x.x.x.', bassPat: 'x.......x.......',
            melody: 'x...x...x.x.x...', density: 0.75 },
        parlour: { title: 'Fireside Waltz', bpm: 96, steps: 12, key: 55, scale: MAJOR, prog: [I, IV, V, I, vi, ii, V, I],
            lead: 'piano', bass: 'piano', chords: 'stab', chordPat: '....x...x...', bassPat: 'x...........',
            melody: 'x...x...x.x.', density: 0.7 },
        funk70s: { title: 'Brain Train', bpm: 102, steps: 16, key: 45, scale: DORIAN, prog: [i, [5, 9, 12], i, [7, 10, 14]],
            lead: 'funk', bass: 'slap', chords: 'stab', chordPat: '..x...x...x.x...', bassPat: 'x..x..x.x.....x.',
            melody: 'x.x...x.x.x...x.', density: 0.55, drums: { kick: 'x.....x...x.....', snare: '....x.......x...', hat: 'x.x.x.x.x.x.x.x.' } },
        toybox: { title: 'Drop Four', bpm: 120, steps: 16, key: 67, scale: MAJOR, prog: [I, vi, IV, V],
            lead: 'xylophone', bass: 'marimba', chords: 'arp', chordPat: 'x...x...x...x...', bassPat: 'x.......x.......',
            melody: 'x.x.x...x.x.x...', density: 0.8, drums: { shaker: '..x...x...x...x.' } },
        fairground: { title: 'Up and Down Again', bpm: 132, steps: 12, key: 65, scale: MAJOR, prog: [I, I, V, V, IV, I, V, I],
            lead: 'accordion', bass: 'tuba', chords: 'stab', chordPat: '...x..x.....', bassPat: 'x.....x.....',
            melody: 'x.xx.xx.x.x.', density: 0.75, drums: { kick: 'x.....x.....', shaker: '..x..x..x..x' } },
        skiffle: { title: 'Six to Start', bpm: 144, steps: 16, key: 62, scale: MAJOR, prog: [I, vi, ii, V, I, IV, V, I],
            lead: 'piano', bass: 'upright', chords: 'strum', chordPat: '..x...x...x...x.', bassPat: 'x...x...x...x...',
            melody: 'x.x.x..xx.x.x...', density: 0.75, drums: { brush: 'x.x.x.x.x.x.x.x.', snare: '....x.......x...' } },
        // A 1900s rag for The Landlord's Game: a syncopated piano right hand over an oom-pah left, through the secondary dominant.
        ragtime: { title: 'Rent Day Rag', bpm: 104, steps: 16, key: 60, scale: MAJOR, prog: [I, I, [2, 6, 9, 12], [2, 6, 9, 12], [7, 11, 14, 17], [7, 11, 14, 17], I, V],
            lead: 'piano', bass: 'piano', chords: 'stab', chordPat: '..x...x...x...x.', bassPat: 'x...x...x...x...',
            melody: 'x.xx.x.xx.x.xx..', density: 0.8, drums: { brush: '..x...x...x...x.' } },
        boardwalk: { title: 'Pier Pressure', bpm: 152, steps: 16, key: 52, scale: MINPENTA, prog: [I, I, IV, I, V, IV, I, V],
            lead: 'funk', bass: 'upright', chords: 'strum', chordPat: 'x..x..x...x..x..', bassPat: 'x.x.x.x.x.x.x.x.',
            melody: 'x.x.xx..x.x.x..x', density: 0.7, drums: { kick: 'x.......x.......', snare: '....x.......x...', hat: 'x.x.x.x.x.x.x.x.' } },
        musicbox: { title: 'Over the Garden Gate', bpm: 108, steps: 12, key: 72, scale: PENTA, prog: [I, IV, I, V, vi, IV, V, I],
            lead: 'bell', bass: 'marimba', chords: 'arp', chordPat: 'x.x.x.x.x.x.', bassPat: 'x.....x.....',
            melody: 'x..x.xx..x..', density: 0.7, drums: { shaker: '...x.....x..' } },
        raga: { title: 'Courtyard of the Charkoni', bpm: 84, steps: 16, key: 50, scale: YAMAN, prog: [[0, 7, 12], [0, 7, 12], [0, 7, 14], [0, 7, 12]],
            lead: 'koto', bass: 'drone', chords: 'pad', chordPat: 'x...............', bassPat: 'x.......x.......',
            melody: 'x..x.x..x.x.x...', density: 0.6, drums: { doum: 'x.....x...x.....', frame: '..x.x...x.x..x.x' } },
        // A plucked lyre over a drone and frame drum, in the old diatonic tuning of the Hurrian songs.
        lyre: { title: 'Song of the Lyre', bpm: 72, steps: 16, key: 50, scale: DORIAN, prog: [[0, 7, 12], [3, 10, 15], [0, 7, 12], [-2, 5, 10]],
            lead: 'lute', bass: 'drone', chords: 'arp', chordPat: 'x.......x.......', bassPat: 'x...............',
            melody: 'x.x..x.xx...x.x.', density: 0.6, drums: { frame: 'x.....x...x..x..' } },
        // An arched harp in the tomb paintings' style, over a drone, with clappers and a frame drum.
        nile: { title: 'Passing on the Nile', bpm: 80, steps: 16, key: 52, scale: PHRYG_DOM, prog: [[0, 7, 12], [1, 8, 13], [0, 7, 12], [-2, 5, 10]],
            lead: 'lute', bass: 'drone', chords: 'arp', chordPat: 'x...x...x...x...', bassPat: 'x.......x.......',
            melody: 'x.x.x...x..xx...', density: 0.65, drums: { frame: 'x.....x.....x...', tek: '...x...x...x...x' } },
        // A hurdy-gurdy-ish whistle tune over a jig, for a Dutch print of the 1600s.
        polder: { title: 'Geese over the Polder', bpm: 116, steps: 12, key: 67, scale: MAJOR, prog: [I, IV, I, V, I, IV, V, I],
            lead: 'whistle', bass: 'drone', chords: 'arp', chordPat: 'x..x..x..x..', bassPat: 'x.....x.....',
            melody: 'x.xx.xx.xx.x', density: 0.7, drums: { frame: 'x.....x.....', shaker: '..x..x..x..x' } },
        lounge: { title: 'Black and White', bpm: 78, steps: 16, key: 53, scale: MAJOR, prog: [maj7, m7, dom7, maj7, vi7, m7, dom7, maj7],
            lead: 'piano', bass: 'upright', chords: 'pad', chordPat: 'x...............', bassPat: 'x...x...x...x...',
            melody: 'x..x..x...x..x..', density: 0.5, drums: { brush: 'x.x.x.x.x.x.x.x.' } },
        zen: { title: 'Stones in the Garden', bpm: 58, steps: 16, key: 62, scale: PENTA, prog: [[0, 7, 14], [5, 12, 16], [0, 7, 14], [9, 14, 16]],
            lead: 'koto', bass: 'drone', chords: 'pad', chordPat: 'x...............', bassPat: 'x...............',
            melody: 'x...x.....x.x...', density: 0.45 },
        march: { title: 'Over the Line', bpm: 112, steps: 16, key: 58, scale: MAJOR, prog: [I, IV, V, I, vi, IV, V, I],
            lead: 'brass', bass: 'tuba', chords: 'stab', chordPat: '....x.......x...', bassPat: 'x.......x.......',
            melody: 'x...x.x.x...x...', density: 0.8, drums: { snare: '....x...x.x.x...', kick: 'x.......x.......' } },
        shanty: { title: 'Fleet at Dawn', bpm: 104, steps: 12, key: 50, scale: DORIAN, prog: [i, i, VII, VII, i, iv, v, i],
            lead: 'accordion', bass: 'tuba', chords: 'stab', chordPat: '...x.....x..', bassPat: 'x.....x.....',
            melody: 'x..x.xx..x..', density: 0.85, drums: { kick: 'x.....x.....', hat: '...x.....x..' } },
        spy: { title: 'Cipher', bpm: 110, steps: 16, key: 52, scale: MINOR, prog: [i, i, VI, v],
            lead: 'bleep', bass: 'pluckBass', chords: 'pad', chordPat: 'x...............', bassPat: 'x.xx.x..x.xx.x..',
            melody: 'x.....x.x...x...', density: 0.5, drums: { hat: '..x...x...x...x.', kick: 'x.......x.......' } },
        savanna: { title: 'Seeds and Sun', bpm: 104, steps: 12, key: 62, scale: PENTA, prog: [I, IV, I, V],
            lead: 'marimba', bass: 'marimba', chords: 'arp', chordPat: 'x..x..x..x..', bassPat: 'x.....x..x..',
            melody: 'x.x..x.x..x.', density: 0.7, drums: { shaker: 'x.xx.xx.xx.x', kick: 'x.....x.....' } },
        medieval: { title: 'The Mill', bpm: 80, steps: 12, key: 50, scale: DORIAN, prog: [i, VII, i, VII, III, VII, i, i],
            lead: 'lute', bass: 'drone', chords: 'arp', chordPat: 'x..x..x..x..', bassPat: 'x...........',
            melody: 'x..x..x.xx..', density: 0.7, drums: { frame: 'x.....x..x..' } },
        bells: { title: 'Glass Hexagons', bpm: 66, steps: 16, key: 64, scale: PENTA, prog: [I, vi, IV, I],
            lead: 'bell', bass: 'drone', chords: 'arp', chordPat: 'x...x...x...x...', bassPat: 'x...............',
            melody: 'x.......x...x...', density: 0.5 },
        whistler: { title: 'Joining the Dots', bpm: 100, steps: 16, key: 60, scale: MAJOR, prog: [I, IV, I, V],
            lead: 'whistle', bass: 'pluckBass', chords: 'strum', chordPat: 'x.....x...x.....', bassPat: 'x.......x.......',
            melody: 'x...x.x.x...x...', density: 0.7, drums: { kick: 'x.......x.......', snare: '....x.......x...' } },
        // A hunting-horn call over a galloping fiddle-ish drone, in a minor mode.
        hunt: { title: 'Over the Frozen Field', bpm: 104, steps: 12, key: 57, scale: DORIAN, prog: [i, i, VII, i, VI, VII, i, i],
            lead: 'horn', bass: 'drone', chords: 'arp', chordPat: 'x..x..x..x..', bassPat: 'x.....x.....',
            melody: 'x.xx..x.x.x.', density: 0.6, drums: { frame: 'x..x..x..x..' } },
        // A veena-like pluck over a tanpura drone and mridangam-ish strokes, in a bright raga mode.
        veena: { title: 'Temple Courtyard at Noon', bpm: 96, steps: 16, key: 50, scale: YAMAN, prog: [[0, 7, 12], [0, 7, 12], [0, 5, 12], [0, 7, 12]],
            lead: 'koto', bass: 'drone', chords: 'arp', chordPat: 'x.......x.......', bassPat: 'x...............',
            melody: 'x.xx.x..x.x.xx..', density: 0.65, drums: { doum: 'x..x....x..x....', tek: '..x...x...x...x.' } },
        // A bamboo flute over a drone and a madal-like drum, in a pentatonic mode.
        // A clay flute over a log drum and a skin drum, in a minor pentatonic: a nod to Mexica music, whose own sound is lost.
        tenochtitlan: { title: 'Market Day at Tlatelolco', bpm: 92, steps: 16, key: 57, scale: MINPENTA, prog: [[0, 3, 7], [0, 3, 7], [-2, 2, 5], [0, 3, 7]],
            lead: 'whistle', bass: 'drone', chords: 'arp', chordPat: 'x.......x.......', bassPat: 'x.......x.......',
            melody: 'x.x.xx..x.x.x...', density: 0.6, drums: { doum: 'x.....x.x.....x.', frame: '..x...x...x.x...', shaker: 'x.x.x.x.x.x.x.x.' } },
        // A Guatemalan marimba band in the plaza: a wooden marimba over a log drum, in a bright major key.
        marimbaplaza: { title: 'Marimba in the Plaza', bpm: 116, steps: 12, key: 60, scale: MAJOR, prog: [I, IV, V, I, I, IV, V, V],
            lead: 'marimba', bass: 'upright', chords: 'arp', chordPat: 'x..x..x..x..', bassPat: 'x.....x.....',
            melody: 'x.xx.xx.xx.x', density: 0.7, drums: { doum: 'x.....x.....', shaker: 'x.xx.xx.xx.x' } },
        // Gamelan from the court of Surakarta: interlocking metallophones over a gong cycle, in a pelog-like mode.
        gamelan: { title: 'Pendopo at Dawn', bpm: 84, steps: 16, key: 62, scale: PELOG, prog: [[0, 7, 12], [0, 7, 12], [3, 10, 15], [0, 7, 12]],
            lead: 'bell', bass: 'drone', chords: 'arp', chordPat: 'x.x.x.x.x.x.x.x.', bassPat: 'x...............',
            melody: 'x.xx.x.xx.x.xx.x', density: 0.6, drums: { frame: 'x.....x...x.x...', doum: 'x...............' } },
        // Chamamé from Misiones, near the Iguazú falls: accordion over a strummed guitar in a lilting 6/8.
        // A waiata on the East Coast of Aotearoa: a strummed guitar, a breathy kōauau-like flute, poi keeping time.
        // A summer matsuri: taiko, a shinobue flute and a shamisen-like pluck, bright and quick.
        // Sabar drumming from Senegal with a kora-like harp: quick, rolling, and full of answers.
        // Son cubano on a Havana evening: a tres-like guitar, a bass on the anticipated beat, clave and bongos.
        son: { title: 'Evening in Havana', bpm: 104, steps: 16, key: 57, scale: MINOR, prog: [I, IV, V, I, I, IV, V, V],
            lead: 'lute', bass: 'upright', chords: 'strum', chordPat: 'x..x..x...x.x...', bassPat: '...x...x...x...x',
            melody: 'x.x..x.xx..x.x..', density: 0.6, drums: { tek: 'x..x..x...x.x...', shaker: 'x.x.x.x.x.x.x.x.', frame: '......x.......x.' } },
        sabar: { title: 'Sabar in the Sand', bpm: 126, steps: 16, key: 57, scale: MAJOR, prog: [I, IV, V, IV, I, IV, V, I],
            lead: 'marimba', bass: 'pluckBass', chords: 'arp', chordPat: 'x.x.x.x.x.x.x.x.', bassPat: 'x..x..x.x..x..x.',
            melody: 'x.xx.x.xx.x.x.x.', density: 0.65, drums: { doum: 'x..x..x...x..x..', tek: '..x.x..x.x..x.x.', shaker: 'xxxxxxxxxxxxxxxx' } },
        matsuri: { title: 'Summer Festival', bpm: 120, steps: 16, key: 62, scale: [0, 2, 4, 7, 9, 12, 14], prog: [I, I, IV, I, V, IV, I, I],
            lead: 'whistle', bass: 'pluckBass', chords: 'stab', chordPat: 'x...x...x...x...', bassPat: 'x.x.....x.x.....',
            melody: 'x.xxx.x.x.x.xx..', density: 0.6, drums: { kick: 'x...x.x.x...x.x.', frame: '..x...x...x...x.' } },
        waiata: { title: 'Waiata on the East Coast', bpm: 88, steps: 16, key: 60, scale: MAJOR, prog: [I, I, IV, I, I, V, IV, I],
            lead: 'whistle', bass: 'pluckBass', chords: 'strum', chordPat: 'x..x..x.x..x..x.', bassPat: 'x.......x.......',
            melody: 'x.x.xx..x.x.x...', density: 0.55, drums: { shaker: 'x.x.x.x.x.x.x.x.' } },
        chamame: { title: 'Mist over Iguazú', bpm: 108, steps: 12, key: 57, scale: MAJOR, prog: [I, I, V, V, I, IV, V, I],
            lead: 'accordion', bass: 'pluckBass', chords: 'strum', chordPat: 'x..x.xx..x.x', bassPat: 'x.....x.....',
            melody: 'x.xx.xx.x.x.', density: 0.65, drums: { shaker: 'x.xx.xx.xx.x' } },
        // Taarab, Zanzibar's sung poetry: an oud over a rolling darbuka, in a minor mode.
        taarab: { title: 'Evening at the Baraza', bpm: 96, steps: 16, key: 55, scale: HARMONIC, prog: [[0, 3, 7], [5, 8, 12], [7, 11, 14], [0, 3, 7]],
            lead: 'oud', bass: 'drone', chords: 'arp', chordPat: 'x.....x.....x...', bassPat: 'x.......x.......',
            melody: 'x.xx.x..x.x.xx..', density: 0.65, drums: { doum: 'x.....x...x.....', tek: '..x.x...x...x.x.' } },
        // Koto in the in scale over a drone, with a frame drum marking the phrases: a quiet Edo-period hall.
        miyako: { title: 'The Ninth Rank', bpm: 66, steps: 16, key: 62, scale: MIYAKO, prog: [[0, 7, 12], [5, 8, 12], [0, 7, 12], [1, 5, 8]],
            lead: 'koto', bass: 'drone', chords: 'arp', chordPat: 'x.......x.......', bassPat: 'x...............',
            melody: 'x..x....x.x.....', density: 0.5, drums: { frame: 'x...............' } },
        // West Coast cool: muted piano over walking upright bass and brushes, ii–V–I in the late sixties.
        cooljazz: { title: 'A Gamut of Games', bpm: 112, steps: 16, key: 58, scale: DORIAN, prog: [m7, dom7, maj7, vi7, m7, dom7, maj7, maj7],
            lead: 'piano', bass: 'upright', chords: 'stab', chordPat: '..x.....x..x....', bassPat: 'x...x...x...x...',
            melody: 'x..x.x....x.x...', density: 0.55, drums: { brush: 'x.x.x.x.x.x.x.x.', hat: '....x.......x...' } },
        // Accordion over a bouncing bass and shakers, in the 6/8 lilt of Malagasy salegy.
        salegy: { title: 'Avenue of the Baobabs', bpm: 120, steps: 12, key: 57, scale: MAJOR, prog: [I, IV, V, I, I, IV, V, V],
            lead: 'accordion', bass: 'pluckBass', chords: 'arp', chordPat: 'x.xx.xx.xx.x', bassPat: 'x..x..x..x..',
            melody: 'x.x.xx.x.xx.', density: 0.7, drums: { shaker: 'xxxxxxxxxxxx', kick: 'x.....x.....' } },
        // A slack-key guitar over a gentle ukulele strum, in an easy major.
        slackkey: { title: 'Trade Winds at Kalapana', bpm: 84, steps: 16, key: 55, scale: MAJOR, prog: [I, IV, I, V, I, IV, V, I],
            lead: 'lute', bass: 'pluckBass', chords: 'strum', chordPat: 'x..x..x.x..x..x.', bassPat: 'x.......x.......',
            melody: 'x..x.x..x.x..x..', density: 0.55 },
        // A lute over a drone and frame drum, in the Phrygian-dominant colour of Andalusian music.
        andalus: { title: 'The Orange-Tree Court', bpm: 88, steps: 12, key: 52, scale: PHRYG_DOM, prog: [I, IIb, I, [10, 14, 17], I, IIb, [10, 14, 17], I],
            lead: 'lute', bass: 'drone', chords: 'arp', chordPat: 'x..x..x..x..', bassPat: 'x.....x.....',
            melody: 'x.xxx.x..xx.', density: 0.65, drums: { frame: 'x..x.x..x.x.' } },
        // A drone and a reedy tune over frame drums, as at a feast in the south of Tunisia.
        mezoued: { title: 'Tea under the Palms', bpm: 104, steps: 12, key: 50, scale: PHRYG_DOM, prog: [I, I, IIb, I, IV, I, IIb, I],
            lead: 'lute', bass: 'drone', chords: 'arp', chordPat: '..x..x..x..x', bassPat: 'x.....x.....',
            melody: 'xx.x.xxx.x.x', density: 0.6, drums: { frame: 'x.xx.xx.xx.x' } },
        // A hunting horn's fanfare in a lilting 6/8, as for a French hunt.
        chasse: { title: 'The Hounds Are Out', bpm: 112, steps: 12, key: 58, scale: MAJOR, prog: [I, I, V, I, IV, I, V, I],
            lead: 'horn', bass: 'pluckBass', chords: 'arp', chordPat: 'x..x..x..x..', bassPat: 'x.....x.....',
            melody: 'x.xx.xx.xx..', density: 0.7, drums: { frame: 'x..x.xx..x..' } },
        himalaya: { title: 'Above the Terraces', bpm: 92, steps: 16, key: 62, scale: PENTA, prog: [[0, 7, 12], [0, 7, 12], [-3, 4, 9], [0, 7, 12]],
            lead: 'whistle', bass: 'drone', chords: 'pad', chordPat: 'x...............', bassPat: 'x.......x.......',
            melody: 'x..x.x..xx.x..x.', density: 0.6, drums: { doum: 'x.....x...x.....', frame: '..x.x...x.x...x.' } },
        nordic: { title: 'Shield Wall', bpm: 72, steps: 16, key: 45, scale: MINOR, prog: [i, VI, VII, i],
            lead: 'horn', bass: 'drone', chords: 'pad', chordPat: 'x...............', bassPat: 'x...............',
            melody: 'x.......x...x...', density: 0.6, drums: { frame: 'x.......x..x....' } },
        silk: { title: 'Six Points', bpm: 76, steps: 16, key: 66, scale: PENTA, prog: [[0, 4, 9], [2, 7, 11], [4, 9, 12], [0, 7, 9]],
            lead: 'koto', bass: 'pluckBass', chords: 'arp', chordPat: 'x...x...x...x...', bassPat: 'x.......x.......',
            melody: 'x.x...x.x...x...', density: 0.6, drums: { frame: 'x...............' } },
        teahouse: { title: 'Across the River', bpm: 66, steps: 16, key: 62, scale: PENTA, prog: [[0, 7, 16], [2, 9, 14], [4, 9, 16], [0, 7, 14]],
            lead: 'koto', bass: 'drone', chords: 'arp', chordPat: 'x.......x.......', bassPat: 'x...............',
            melody: 'x.x.x...x...x.x.', density: 0.55, drums: { frame: 'x.......x.......' } },
        // A slow 12-beat jangdan on the janggu, under a gayageum-like zither.
        hanok: { title: 'Palace Lines', bpm: 70, steps: 12, key: 57, scale: MINPENTA, prog: [[0, 7, 12], [5, 10, 15], [3, 7, 12], [0, 7, 10]],
            lead: 'koto', bass: 'pluckBass', chords: 'pad', chordPat: 'x...........', bassPat: 'x.....x.....',
            melody: 'x..x.x..x.x.', density: 0.5, drums: { frame: 'x..x..x.x...' } },
        bazaar: { title: 'Harbour Café', bpm: 96, steps: 16, key: 52, scale: PHRYG_DOM, prog: [I, IIb, I, [10, 14, 17]],
            lead: 'oud', bass: 'pluckBass', chords: 'strum', chordPat: 'x.......x.......', bassPat: 'x..x..x.x.......',
            melody: 'x.xx.x..x.x.x...', density: 0.7, drums: { doum: 'x.....x...x.....', tek: '...x....x...x.x.' } },
    };

    const STYLE_FOR = {
        TicTacToe: 'chiptune', UltimateTicTacToe: 'chiptune', Outbreak: 'chiptune', Chess: 'baroque', Draughts: 'parlour', Lasca: 'march', PegSolitaire: 'baroque', LAttaque: 'march', Camelot: 'medieval', TakeTheBrain: 'funk70s', ConnectFour: 'toybox',
        Othello: 'lounge', Go: 'zen', Gomoku: 'zen', Breakthrough: 'march', Battleship: 'shanty', Overboard: 'shanty', CodeBreaker: 'spy',
        Mancala: 'savanna', Omweso: 'savanna', ToguzKorgool: 'himalaya', NineMensMorris: 'medieval', Hex: 'bells', Y: 'lounge', Threeways: 'bells', Pegbridge: 'cooljazz', Klondike: 'lounge', FreeCell: 'cooljazz', Spider: 'lounge', Pyramid: 'nile', Golf: 'ragtime', CrazyEights: 'skiffle', GinRummy: 'cooljazz', Cribbage: 'parlour', Hearts: 'ragtime', Whist: 'parlour', Spades: 'cooljazz', Baloot: 'bazaar', Belot: 'parlour', Mahjong: 'teahouse', MahjongSolitaire: 'teahouse', DotsAndBoxes: 'whistler', Hnefatafl: 'nordic', FoxAndGeese: 'hunt', BaghChal: 'himalaya', AaduPuli: 'veena', HareAndHounds: 'chasse', Alquerque: 'andalus', Konane: 'slackkey', Fanorona: 'salegy', LinesOfAction: 'cooljazz', Surakarta: 'gamelan', MakYek: 'gamelan', Amazons: 'chamame', MuTorere: 'waiata', HasamiShogi: 'matsuri', Yote: 'sabar', Dominoes: 'son', Shogi: 'miyako', Bao: 'taarab', Patolli: 'tenochtitlan', Kolowis: 'whistler',
        ChineseCheckers: 'silk', Backgammon: 'bazaar', SnakesAndLadders: 'fairground', Ludo: 'skiffle', Pachisi: 'raga', Carrom: 'raga',
        RainbowTrail: 'musicbox', Knockabout: 'boardwalk', Xiangqi: 'teahouse', Janggi: 'hanok', Ur: 'lyre', Senet: 'nile', Puluc: 'marimbaplaza', Goose: 'polder', KnowYourOnions: 'boardwalk', Yacht: 'shanty', Farkle: 'skiffle', Timberstack: 'skiffle', TurnToStone: 'lyre', SixFeathers: 'musicbox', SwingsAndRoundabouts: 'boardwalk', LiarsDice: 'shanty', Goofspiel: 'ragtime', Concentration: 'musicbox', LetterMaze: 'lounge', Shires: 'medieval', Minesweeper: 'chiptune', Nonogram: 'zen', ShutTheBox: 'skiffle', Nim: 'lounge', Focus: 'cooljazz', Hedgerow: 'bells', Fourfold: 'lounge', Sprouts: 'cooljazz', Morabaraba: 'savanna', Chamgonu: 'hanok', Sittuyin: 'gamelan', Shatar: 'himalaya', Senterej: 'savanna', Makruk: 'gamelan', Shatranj: 'andalus', LandlordsGame: 'ragtime', Dara: 'sabar', Shax: 'savanna',
        Sueca: 'polder',
        Konter: 'parlour',
        Botifarra: 'medieval',
        Tarneeb: 'bazaar',
        Briscola: 'skiffle',
        Zole: 'nordic',
        Skat: 'polder',
        Marias: 'polder',
        Jass: 'polder',
        FiveHundred: 'ragtime',
        Tarok: 'polder',
        Mus: 'polder',
        Truco: 'polder',
        Scopa: 'polder',
        Chkobba: 'andalus',
        Casino: 'ragtime',
        PiDeng: 'gamelan',
        TrenteEtQuarante: 'ragtime',
        Durak: 'polder',
        Zsir: 'polder',
        Murlan: 'andalus',
        TienLen: 'teahouse',
        DouDizhu: 'teahouse',
        YutNori: 'hanok',
        Sho: 'himalaya',
        Tab: 'andalus',
        Okey: 'andalus',
        Remi: 'polder',
        Okey101: 'andalus',
        RemiEtalat: 'polder',
        Zamma: 'andalus', Kharbga: 'mezoued',
        UnderTheLog: 'marimbaplaza',
        Dameo: 'polder',
        Tumbleweed: 'andalus',
        Arimaa: 'savanna',
        Homeworlds: 'cooljazz',
        Motley: 'cooljazz',
        Smallholding: 'polder',
        Tilewright: 'medieval',
        TileRummy: 'lounge',
        Wordweave: 'cooljazz',
        Whispers: 'medieval',
        SneezingDragons: 'skiffle',
        Picnic: 'skiffle',
        Lapidary: 'parlour',
        LastMarble: 'cooljazz',
        PennyDrops: 'polder',
        EchoCave: 'bells',
        KoiKoi: 'miyako',
        Hanahuda: 'slackkey',
        Kalik: 'slackkey',
        Tika: 'slackkey',
        Lafo: 'slackkey',
        Kwin: 'slackkey',
        FaceFacts: 'lounge',
        Clatter: 'marimbaplaza',
        MindTheTeeth: 'cooljazz',
        GrumpyDonkey: 'polder',
        Rattletrap: 'skiffle',
        MarketTown: 'medieval',
        BranchLines: 'skiffle',
        Firebreak: 'himalaya',
        Landfall: 'shanty',
        Continents: 'march',
        OrchardEcho: 'lounge',
        BlackthornManor: 'lounge',
        Muddle: 'marimbaplaza',
        Highstead: 'andalus',
        Cornerstones: 'lounge',
    };

    // ── Audio plumbing ──────────────────────────────────────────────────────────────────────
    let ctx = null, master = null, duckGain = null, noise = null;
    let wanted = null, current = null, index = 0;

    function on() {
        try { return localStorage.getItem('bg_music') !== 'off' && localStorage.getItem('ttt_muted') !== 'true'; }
        catch { return true; }
    }
    function userVolume() {
        try {
            const v = parseFloat(localStorage.getItem('bg_music_volume'));
            return Number.isFinite(v) ? Math.max(0, Math.min(1, v)) : 0.6;
        } catch { return 0.6; }
    }

    function audio() {
        if (!ctx) {
            ctx = new (window.AudioContext || window.webkitAudioContext)();
            master = ctx.createGain();
            master.gain.value = 0;
            duckGain = ctx.createGain();
            master.connect(duckGain).connect(ctx.destination);
        }
        if (ctx.state === 'suspended') ctx.resume().catch(() => { });
        return ctx;
    }

    function noiseBuffer() {
        if (noise) return noise;
        noise = ctx.createBuffer(1, ctx.sampleRate, ctx.sampleRate);
        const d = noise.getChannelData(0);
        for (let k = 0; k < d.length; k++) d[k] = Math.random() * 2 - 1;
        return noise;
    }

    const hz = m => 440 * Math.pow(2, (m - 69) / 12);

    function osc(out, t, freq, dur, { type = 'sine', gain = 0.1, attack = 0.005, release = null, lowpass = 0, q = 0.7, sweep = 0, vibrato = 0, glide = 0 }) {
        const o = ctx.createOscillator();
        const g = ctx.createGain();
        o.type = type;
        o.frequency.setValueAtTime(glide ? freq * glide : freq, t);
        if (glide) o.frequency.exponentialRampToValueAtTime(freq, t + 0.06);
        if (vibrato) {
            const l = ctx.createOscillator(), d = ctx.createGain();
            l.frequency.value = 5; d.gain.value = freq * vibrato;
            l.connect(d).connect(o.frequency); l.start(t); l.stop(t + dur + 0.1);
        }
        g.gain.setValueAtTime(0.0001, t);
        g.gain.exponentialRampToValueAtTime(gain, t + attack);
        if (release) {
            g.gain.setValueAtTime(gain, t + Math.max(attack, dur - release));
            g.gain.exponentialRampToValueAtTime(0.0005, t + dur);
        } else {
            g.gain.exponentialRampToValueAtTime(0.0005, t + dur);
        }
        let n = o.connect(g);
        if (lowpass) {
            const f = ctx.createBiquadFilter();
            f.type = 'lowpass'; f.Q.value = q;
            f.frequency.setValueAtTime(lowpass * (sweep ? 2.5 : 1), t);
            if (sweep) f.frequency.exponentialRampToValueAtTime(lowpass * 0.5, t + Math.min(dur, sweep));
            n = n.connect(f);
        }
        n.connect(out);
        o.start(t); o.stop(t + dur + 0.05);
    }

    function hit(out, t, dur, { filter = 'bandpass', freq = 2000, q = 1, gain = 0.1, toFreq = null }) {
        const s = ctx.createBufferSource();
        s.buffer = noiseBuffer();
        const f = ctx.createBiquadFilter();
        f.type = filter; f.frequency.setValueAtTime(freq, t); f.Q.value = q;
        if (toFreq) f.frequency.exponentialRampToValueAtTime(toFreq, t + dur);
        const g = ctx.createGain();
        g.gain.setValueAtTime(gain, t);
        g.gain.exponentialRampToValueAtTime(0.0005, t + dur);
        s.connect(f).connect(g).connect(out);
        s.start(t, Math.random() * 0.5); s.stop(t + dur + 0.02);
    }

    // Instruments: (out, time, midi, seconds, loudness 0–1)
    const INSTR = {
        square: (o, t, m, d, v) => osc(o, t, hz(m), d, { type: 'square', gain: 0.05 * v, lowpass: 4000 }),
        triangle: (o, t, m, d, v) => osc(o, t, hz(m), d, { type: 'triangle', gain: 0.16 * v, release: 0.05 }),
        harpsichord: (o, t, m, d, v) => { osc(o, t, hz(m), d * 1.6, { type: 'sawtooth', gain: 0.05 * v, lowpass: 2800 }); osc(o, t, hz(m + 12), d, { type: 'square', gain: 0.012 * v, lowpass: 5000 }); },
        piano: (o, t, m, d, v) => { osc(o, t, hz(m), d * 2.2, { type: 'triangle', gain: 0.11 * v }); osc(o, t, hz(m) * 2.005, d * 1.2, { gain: 0.035 * v }); },
        upright: (o, t, m, d, v) => osc(o, t, hz(m), d * 1.2, { type: 'triangle', gain: 0.2 * v, lowpass: 600, attack: 0.01 }),
        funk: (o, t, m, d, v) => osc(o, t, hz(m), Math.min(d, 0.25), { type: 'sawtooth', gain: 0.05 * v, lowpass: 900, q: 6, sweep: 0.2 }),
        slap: (o, t, m, d, v) => { osc(o, t, hz(m), Math.min(d, 0.3), { type: 'sawtooth', gain: 0.1 * v, lowpass: 500, q: 3, sweep: 0.15 }); hit(o, t, 0.02, { freq: 2500, gain: 0.03 * v }); },
        xylophone: (o, t, m, d, v) => { osc(o, t, hz(m + 12), 0.35, { gain: 0.1 * v }); osc(o, t, hz(m + 12) * 3, 0.06, { gain: 0.03 * v }); },
        marimba: (o, t, m, d, v) => { osc(o, t, hz(m), 0.45, { gain: 0.14 * v }); osc(o, t, hz(m) * 4, 0.05, { gain: 0.025 * v }); },
        koto: (o, t, m, d, v) => { osc(o, t, hz(m), 1.2, { type: 'triangle', gain: 0.1 * v, glide: 1.015 }); hit(o, t, 0.015, { freq: hz(m) * 4, q: 8, gain: 0.04 * v }); },
        drone: (o, t, m, d, v) => { osc(o, t, hz(m - 12), d, { type: 'sawtooth', gain: 0.025 * v, lowpass: 400, attack: 0.6, release: 0.6 }); osc(o, t, hz(m - 5), d, { type: 'sine', gain: 0.03 * v, attack: 0.6, release: 0.6 }); },
        brass: (o, t, m, d, v) => osc(o, t, hz(m), d, { type: 'sawtooth', gain: 0.045 * v, attack: 0.03, release: 0.06, lowpass: 1600 }),
        tuba: (o, t, m, d, v) => osc(o, t, hz(m - 12), Math.min(d, 0.4), { type: 'sawtooth', gain: 0.09 * v, attack: 0.02, lowpass: 500 }),
        accordion: (o, t, m, d, v) => { osc(o, t, hz(m), d, { type: 'sawtooth', gain: 0.03 * v, attack: 0.03, release: 0.05, lowpass: 2200, vibrato: 0.004 }); osc(o, t, hz(m) * 1.004, d, { type: 'square', gain: 0.015 * v, attack: 0.03, release: 0.05, lowpass: 2000 }); },
        bleep: (o, t, m, d, v) => osc(o, t, hz(m + 12), 0.18, { gain: 0.06 * v }),
        pluckBass: (o, t, m, d, v) => osc(o, t, hz(m - 12), 0.35, { type: 'triangle', gain: 0.2 * v, lowpass: 900 }),
        lute: (o, t, m, d, v) => { osc(o, t, hz(m), 0.9, { type: 'triangle', gain: 0.1 * v, lowpass: 2200 }); hit(o, t, 0.012, { freq: hz(m) * 3, q: 6, gain: 0.03 * v }); },
        bell: (o, t, m, d, v) => { osc(o, t, hz(m + 12), 2.2, { gain: 0.05 * v }); osc(o, t, hz(m + 12) * 2.76, 1, { gain: 0.015 * v }); },
        whistle: (o, t, m, d, v) => osc(o, t, hz(m + 12), d, { gain: 0.05 * v, attack: 0.04, release: 0.05, vibrato: 0.01 }),
        horn: (o, t, m, d, v) => osc(o, t, hz(m - 12), d * 1.2, { type: 'sawtooth', gain: 0.05 * v, attack: 0.12, release: 0.2, lowpass: 800 }),
        oud: (o, t, m, d, v) => { osc(o, t, hz(m), 0.7, { type: 'sawtooth', gain: 0.04 * v, lowpass: 1400, glide: 0.99 }); hit(o, t, 0.02, { freq: 1200, q: 4, gain: 0.03 * v }); },
        pad: (o, t, m, d, v) => osc(o, t, hz(m), d, { type: 'sawtooth', gain: 0.012 * v, attack: 0.4, release: 0.4, lowpass: 900 }),
    };

    const DRUMS = {
        kick: (o, t) => osc(o, t, 110, 0.18, { gain: 0.25, glide: 2 }),
        snare: (o, t) => { hit(o, t, 0.12, { filter: 'highpass', freq: 1500, gain: 0.07 }); osc(o, t, 190, 0.06, { type: 'triangle', gain: 0.05 }); },
        hat: (o, t) => hit(o, t, 0.035, { filter: 'highpass', freq: 7000, gain: 0.04 }),
        shaker: (o, t) => hit(o, t, 0.05, { filter: 'highpass', freq: 5000, gain: 0.03 }),
        brush: (o, t) => hit(o, t, 0.12, { filter: 'bandpass', freq: 4000, q: 0.5, gain: 0.015 }),
        frame: (o, t) => { osc(o, t, 75, 0.3, { gain: 0.18, glide: 1.4 }); hit(o, t, 0.05, { freq: 800, gain: 0.03 }); },
        doum: (o, t) => osc(o, t, 90, 0.25, { gain: 0.2, glide: 1.3 }),
        tek: (o, t) => hit(o, t, 0.04, { freq: 3500, q: 3, gain: 0.06 }),
    };

    /** A small seeded random generator, so each style keeps its own tunes. */
    function rng(seed) {
        return () => { seed = (seed * 1664525 + 1013904223) >>> 0; return seed / 4294967296; };
    }

    /** Writes a 4-bar melody over the progression: steps through the scale, chord notes on strong beats. */
    function compose(style, start, rand) {
        const notes = [];
        const scale = style.scale;
        const degreeToMidi = deg => style.key + 12 + scale[((deg % scale.length) + scale.length) % scale.length] + 12 * Math.floor(deg / scale.length);
        let deg = Math.floor(rand() * scale.length);
        for (let bar = 0; bar < 4; bar++) {
            const chord = style.prog[(start + bar) % style.prog.length];
            for (let s = 0; s < style.steps; s++) {
                if (style.melody[s] !== 'x' || rand() > style.density) continue;
                const strong = s % (style.steps / (style.steps === 12 ? 2 : 4)) === 0;
                deg += [-2, -1, -1, 0, 1, 1, 2][Math.floor(rand() * 7)];
                deg = Math.max(-2, Math.min(scale.length + 4, deg));
                let m = degreeToMidi(deg);
                if (strong) {
                    // Snap to the nearest chord note.
                    const tones = chord.flatMap(c => [style.key + 12 + c, style.key + 24 + c]);
                    m = tones.reduce((a, b) => Math.abs(b - m) < Math.abs(a - m) ? b : a);
                }
                let len = 1;
                while (s + len < style.steps && style.melody[s + len] !== 'x' && len < 4) len++;
                notes.push({ bar, step: s, midi: m, len });
            }
        }
        return notes;
    }

    // ── Composed playback ───────────────────────────────────────────────────────────────────
    function playStyle(name) {
        const style = STYLES[name];
        const out = ctx.createGain();
        out.gain.setValueAtTime(0, ctx.currentTime);
        out.gain.linearRampToValueAtTime(1, ctx.currentTime + FADE);
        out.connect(master);
        const stepLen = 60 / style.bpm / (style.steps === 12 ? 3 : 4);
        const rand = rng([...name].reduce((a, c) => a * 31 + c.charCodeAt(0), 7));
        let next = ctx.currentTime + 0.1, bar = 0, step = 0, phrase = compose(style, 0, rand), repeats = 0;
        const lead = INSTR[style.lead], bass = INSTR[style.bass], chordI = INSTR[style.chords === 'pad' ? 'pad' : style.lead === 'square' ? 'square' : style.lead];
        const timer = setInterval(() => {
            while (next < ctx.currentTime + LOOKAHEAD) {
                const chord = style.prog[bar % style.prog.length];
                const t = next;
                if (style.bassPat[step] === 'x') bass(out, t, style.key - 12 + chord[0], stepLen * (style.bass === 'drone' ? style.steps : 4), 1);
                if (style.chordPat[step] === 'x') {
                    const barLen = stepLen * style.steps;
                    if (style.chords === 'pad') chord.forEach(c => INSTR.pad(out, t, style.key + c, barLen, 1));
                    else if (style.chords === 'arp') {
                        const k = style.chordPat.slice(0, step).split('x').length - 1;
                        chordI(out, t, style.key + chord[k % chord.length], stepLen * 2, 0.55);
                    } else if (style.chords === 'strum') chord.forEach((c, n) => chordI(out, t + n * 0.02, style.key + c, stepLen * 3, 0.45));
                    else chord.forEach(c => chordI(out, t, style.key + c, stepLen * 1.5, 0.45));
                }
                for (const n of phrase) if (n.bar === bar % 4 && n.step === step) lead(out, t, n.midi, stepLen * n.len, 0.9);
                for (const [drum, pat] of Object.entries(style.drums ?? {})) if (pat[step] === 'x') DRUMS[drum](out, t);
                next += stepLen;
                if (++step >= style.steps) {
                    step = 0;
                    if (++bar % 4 === 0) {
                        // Play each phrase twice, then write a new one.
                        if (++repeats >= 2) { phrase = compose(style, bar, rand); repeats = 0; }
                    }
                }
            }
        }, 60);
        return { kind: 'style', name, title: style.title, out, stop: () => clearInterval(timer) };
    }

    function playFile(track) {
        const el = new Audio(track.src);
        el.loop = true;
        el.crossOrigin = 'anonymous';
        const src = ctx.createMediaElementSource(el);
        const out = ctx.createGain();
        out.gain.setValueAtTime(0, ctx.currentTime);
        out.gain.linearRampToValueAtTime(1, ctx.currentTime + FADE);
        src.connect(out).connect(master);
        const item = { kind: 'file', title: track.title, author: track.author, out, stop: () => { el.pause(); el.removeAttribute('src'); } };
        // A browser that can't play the file (or a missing file) moves on to the next item.
        el.addEventListener('error', () => { if (current === item) api.next(); }, { once: true });
        el.play().catch(() => { });
        return item;
    }

    function playlist(game) {
        // Recorded tracks first where a game has them, then its composed music.
        const list = (TRACKS[game] ?? []).map(t => ({ track: t }));
        if (STYLE_FOR[game]) list.push({ style: STYLE_FOR[game] });
        return list;
    }

    function end(item) {
        if (!item) return;
        const t = ctx.currentTime;
        item.out.gain.cancelScheduledValues(t);
        item.out.gain.setValueAtTime(item.out.gain.value, t);
        item.out.gain.linearRampToValueAtTime(0, t + FADE);
        setTimeout(() => { item.stop(); item.out.disconnect(); }, FADE * 1000 + 100);
    }

    function apply(force = false) {
        const list = wanted && on() ? playlist(wanted) : [];
        if (!list.length) {
            if (current) { end(current); current = null; notify(); }
            return;
        }
        audio();
        master.gain.setTargetAtTime(LEVEL * userVolume(), ctx.currentTime, 0.1);
        const pick = list[index % list.length];
        const key = `${wanted}:${index % list.length}`;
        if (!force && current?.key === key) return;
        end(current);
        current = pick.style ? playStyle(pick.style) : playFile(pick.track);
        current.key = key;
        notify();
    }

    const listeners = new Set();
    function notify() { listeners.forEach(f => { try { f(api.nowPlaying); } catch { } }); }

    // Browsers only allow audio after a user gesture: start on the first click or key.
    const unlock = () => { if (wanted) apply(); };
    window.addEventListener('pointerdown', unlock, { once: true, capture: true });
    window.addEventListener('keydown', unlock, { once: true, capture: true });
    document.addEventListener('visibilitychange', () => {
        if (!ctx) return;
        if (document.hidden) ctx.suspend().catch(() => { }); else if (wanted && on()) ctx.resume().catch(() => { });
    });

    const api = {
        set(game) {
            if (game !== wanted) index = 0;
            wanted = game;
            try { apply(); } catch { }
        },
        stop() { wanted = null; try { apply(); } catch { } },
        refresh() { try { apply(); } catch { } },
        /** Skip to the next item in this game's playlist. */
        next() {
            index++;
            try { apply(true); } catch { }
            return api.nowPlaying;
        },
        setEnabled(enabled) {
            try { localStorage.setItem('bg_music', enabled ? 'on' : 'off'); } catch { }
            try { apply(); } catch { }
        },
        isEnabled() { try { return localStorage.getItem('bg_music') !== 'off'; } catch { return true; } },
        setVolume(v) {
            try { localStorage.setItem('bg_music_volume', String(Math.max(0, Math.min(1, v)))); } catch { }
            if (ctx && master) master.gain.setTargetAtTime(LEVEL * userVolume(), ctx.currentTime, 0.05);
        },
        volume: userVolume,
        /** Lower the music for a moment (win and loss tunes). */
        duck(seconds = 2.5) {
            if (!ctx || !duckGain) return;
            const t = ctx.currentTime;
            duckGain.gain.cancelScheduledValues(t);
            duckGain.gain.setTargetAtTime(0.2, t, 0.08);
            duckGain.gain.setTargetAtTime(1, t + seconds, 0.5);
        },
        onChange(f) { listeners.add(f); return () => listeners.delete(f); },
        /** What is playing: { title, author? } or null. */
        get nowPlaying() { return current && on() && wanted ? { title: current.title, author: current.author ?? null } : null; },
        /** Number of items in a game's playlist (composed + recorded). */
        playlistLength(game) { return playlist(game).length; },
        styleFor(game) { return STYLE_FOR[game] ?? null; },
        tracks: TRACKS,
    };
    return api;
})();
