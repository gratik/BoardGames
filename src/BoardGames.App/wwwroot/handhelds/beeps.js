// The little piezo speaker: one square-wave voice, no audio files. It follows the app's own sound
// settings (the header's Mute, and Effects and its volume in the sound bar).
const TUNES = {
    tick: [[620, 28, 0.35]],
    point: [[1180, 55]],
    home: [[1180, 50], [1570, 80]],
    miss: [[330, 140], [262, 140], [196, 260]],
    forgiven: [[784, 80], [988, 80], [1175, 80], [1568, 180]],
    start: [[880, 70], [1175, 110]],
    over: [[392, 160], [330, 160], [262, 160], [196, 360]],
};

let ctx = null;

function stored(key) {
    try { return localStorage.getItem(key); } catch { return null; }
}

export const muted = () => stored('ttt_muted') === 'true';

export function setMuted(on) {
    try { localStorage.setItem('ttt_muted', on ? 'true' : 'false'); } catch { /* storage blocked: it lasts for this page */ }
}

export function beep(name) {
    if (muted() || stored('bg_sfx') === 'off') return;
    const set = parseFloat(stored('bg_sfx_volume'));
    const volume = 0.07 * (Number.isFinite(set) ? Math.max(0, Math.min(1, set)) : 1);
    ctx ??= new (window.AudioContext || window.webkitAudioContext)();
    if (ctx.state === 'suspended') ctx.resume();
    let at = ctx.currentTime;
    for (const [pitch, ms, loud = 1] of TUNES[name] ?? []) {
        const osc = ctx.createOscillator();
        const gain = ctx.createGain();
        osc.type = 'square';
        osc.frequency.value = pitch;
        gain.gain.setValueAtTime(volume * loud, at);
        gain.gain.setValueAtTime(volume * loud, at + ms / 1000 * 0.8);
        gain.gain.linearRampToValueAtTime(0, at + ms / 1000);
        osc.connect(gain).connect(ctx.destination);
        osc.start(at);
        osc.stop(at + ms / 1000);
        at += ms / 1000;
    }
}
