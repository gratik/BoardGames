// Synthesized 1950s–1970s electromechanical arcade audio: brass chimes, bells, solenoids,
// flippers, nail clinks, wooden mallets, coin drops and mechanical reel clicks.
import { muted } from '../handhelds/beeps.js';

let ctx = null;

function audio() {
    if (muted() || typeof window === 'undefined') return null;
    const AC = window.AudioContext || window.webkitAudioContext;
    if (!AC) return null;
    if (!ctx) ctx = new AC();
    if (ctx.state === 'suspended') ctx.resume().catch(() => {});
    return ctx;
}

function tone(c, freq, dur, type = 'sine', gain = 0.14, delay = 0, freqEnd = null) {
    const t = c.currentTime + delay;
    const osc = c.createOscillator();
    const g = c.createGain();
    osc.type = type;
    osc.frequency.setValueAtTime(freq, t);
    if (freqEnd !== null) osc.frequency.exponentialRampToValueAtTime(Math.max(20, freqEnd), t + dur);
    g.gain.setValueAtTime(0.0001, t);
    g.gain.linearRampToValueAtTime(gain, t + 0.006);
    g.gain.exponentialRampToValueAtTime(0.0001, t + dur);
    osc.connect(g);
    g.connect(c.destination);
    osc.start(t);
    osc.stop(t + dur + 0.02);
}

function noiseBurst(c, dur, gain = 0.08, cutoff = 1200, delay = 0) {
    const len = Math.max(1, Math.floor(c.sampleRate * dur));
    const buf = c.createBuffer(1, len, c.sampleRate);
    const data = buf.getChannelData(0);
    for (let i = 0; i < len; i++) data[i] = (Math.random() * 2 - 1) * (1 - i / len);
    const src = c.createBufferSource();
    src.buffer = buf;
    const filter = c.createBiquadFilter();
    filter.type = 'bandpass';
    filter.frequency.value = cutoff;
    const g = c.createGain();
    const t = c.currentTime + delay;
    g.gain.setValueAtTime(gain, t);
    g.gain.exponentialRampToValueAtTime(0.0001, t + dur);
    src.connect(filter);
    filter.connect(g);
    g.connect(c.destination);
    src.start(t);
}

export function playChime(name) {
    const c = audio();
    if (!c) return;
    switch (name) {
        case 'chime':
            tone(c, 1046.5, 0.38, 'triangle', 0.16, 0);
            tone(c, 1318.5, 0.34, 'sine', 0.11, 0.06);
            tone(c, 2093, 0.25, 'sine', 0.06, 0);
            break;
        case 'bell':
            tone(c, 1568, 0.55, 'sine', 0.17, 0);
            tone(c, 3136, 0.35, 'sine', 0.07, 0);
            break;
        case 'jackpot':
            [880, 1108.7, 1318.5, 1760, 2217.5].forEach((f, i) => tone(c, f, 0.42, 'triangle', 0.14, i * 0.065));
            break;
        case 'solenoid':
            tone(c, 150, 0.07, 'square', 0.11, 0, 52);
            noiseBurst(c, 0.04, 0.09, 650);
            break;
        case 'flipper':
            tone(c, 210, 0.05, 'triangle', 0.13, 0, 75);
            noiseBurst(c, 0.03, 0.08, 1800);
            break;
        case 'bumper':
            tone(c, 220, 0.09, 'triangle', 0.16, 0, 90);
            tone(c, 987.8, 0.24, 'sine', 0.13, 0);
            noiseBurst(c, 0.03, 0.07, 1500);
            break;
        case 'clink':
            tone(c, 1900 + Math.random() * 500, 0.065, 'sine', 0.055, 0, 1400);
            break;
        case 'mallet':
            tone(c, 190, 0.09, 'triangle', 0.17, 0, 82);
            noiseBurst(c, 0.045, 0.11, 900);
            break;
        case 'drop':
            tone(c, 160, 0.14, 'sine', 0.14, 0, 62);
            noiseBurst(c, 0.06, 0.08, 500, 0.02);
            break;
        case 'miss':
            tone(c, 230, 0.22, 'sawtooth', 0.08, 0, 110);
            break;
        case 'ratchet':
            noiseBurst(c, 0.022, 0.045, 2200);
            break;
        case 'start':
            // Coin drop clink + upbeat mechanical chime fanfare
            tone(c, 2400, 0.09, 'sine', 0.08, 0, 1900);
            tone(c, 2800, 0.11, 'sine', 0.07, 0.045, 2200);
            [523.25, 659.25, 783.99, 1046.5].forEach((f, i) => tone(c, f, 0.28, 'triangle', 0.12, 0.11 + i * 0.07));
            break;
        case 'over':
            [493.88, 440, 392, 329.63].forEach((f, i) => tone(c, f, 0.30, 'triangle', 0.12, i * 0.09));
            break;
        default:
            break;
    }
}
