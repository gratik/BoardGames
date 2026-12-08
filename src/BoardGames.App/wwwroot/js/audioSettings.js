// Settings behind the on-screen sound bar (Components/Game/SoundControls.razor): effects, music and
// ambience each have an on/off switch and a volume, saved in localStorage. The global Mute
// ('ttt_muted', header button) still silences everything.
window.bgAudio = (function () {
    const get = (k, d) => { try { return localStorage.getItem(k) ?? d; } catch { return d; } };
    const set = (k, v) => { try { localStorage.setItem(k, String(v)); } catch { } };
    const vol = (k, d) => { const v = parseFloat(get(k, d)); return Number.isFinite(v) ? Math.max(0, Math.min(1, v)) : d; };
    const watchers = new Map();
    let nextId = 1;

    const NAMES = {
        Chess: 'Chess', Othello: 'Othello', Draughts: 'Draughts', ConnectFour: 'Connect Four', Battleship: 'Battleship',
    };

    return {
        settings() {
            const np = window.bgMusic?.nowPlaying;
            return {
                effectsOn: get('bg_sfx', 'on') !== 'off', effectsVolume: vol('bg_sfx_volume', 1),
                musicOn: get('bg_music', 'on') !== 'off', musicVolume: vol('bg_music_volume', 0.6),
                ambientOn: get('bg_ambient', 'on') !== 'off', ambientVolume: vol('bg_ambient_volume', 1),
                title: np?.title ?? null, author: np?.author ?? null,
            };
        },
        setEffects(on) { set('bg_sfx', on ? 'on' : 'off'); },
        setEffectsVolume(v) { set('bg_sfx_volume', v); },
        setMusic(on) { window.bgMusic?.setEnabled(on); },
        setMusicVolume(v) { window.bgMusic?.setVolume(v); },
        nextTrack() { window.bgMusic?.next(); },
        setAmbient(on) { window.bgAmbience?.setEnabled(on); },
        setAmbientVolume(v) { set('bg_ambient_volume', v); window.bgAmbience?.refresh(); },
        /** Calls dotnet.OnMusicChanged(title, author) whenever the track changes; returns an id for unwatch. */
        watch(dotnet) {
            const id = nextId++;
            const off = window.bgMusic?.onChange(np => dotnet.invokeMethodAsync('OnMusicChanged', np?.title ?? null, np?.author ?? null).catch(() => { }));
            watchers.set(id, off);
            return id;
        },
        unwatch(id) { watchers.get(id)?.(); watchers.delete(id); },
        /** Every recorded track, for the credits list. */
        credits() {
            const tracks = window.bgMusic?.tracks ?? {};
            return Object.entries(tracks).flatMap(([game, list]) => list.map(t => ({
                game: NAMES[game] ?? game, title: t.title, author: t.author, licence: t.licence, url: t.url,
            })));
        },
    };
})();
