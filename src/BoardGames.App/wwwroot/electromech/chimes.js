// Rich synthesized 1950s–1970s electromechanical arcade audio:
// Gottlieb/Bally-style metallic xylophone chime bars (inharmonic overtones), dual-coil solenoids,
// spring plungers, steel-on-brass clinks, coin bounces, leather flapper ticks, wooden mallets
// and mechanical score-reel advance clacks. Polyphony-guarded so cascades shimmer without clipping.
import { muted } from '../handhelds/beeps.js';

let ctx = null;
const lastPlayed = new Map();
let activeVoices = 0;
const MAX_VOICES = 20;

const MIN_INTERVAL_MS = {
    clink: 35,
    ratchet: 40,
    reel: 55,
    bumper: 45,
    chime: 45,
};

function audio() {
    if (muted() || typeof window === 'undefined') return null;
    const AC = window.AudioContext || window.webkitAudioContext;
    if (!AC) return null;
    if (!ctx) ctx = new AC();
    if (ctx.state === 'suspended') ctx.resume().catch(() => {});
    return ctx;
}

function canPlay(name) {
    if (activeVoices >= MAX_VOICES) return false;
    const min = MIN_INTERVAL_MS[name] ?? 0;
    if (!min) return true;
    const now = performance.now();
    const prev = lastPlayed.get(name) ?? 0;
    if (now - prev < min) return false;
    lastPlayed.set(name, now);
    return true;
}

function trackVoice(osc, dur) {
    activeVoices++;
    osc.onended = () => { activeVoices = Math.max(0, activeVoices - 1); };
    setTimeout(() => { activeVoices = Math.max(0, activeVoices - 1); }, Math.ceil((dur + 0.15) * 1000));
}

function tone(c, freq, dur, type = 'sine', gain = 0.12, delay = 0, freqEnd = null) {
    const t = c.currentTime + delay;
    const osc = c.createOscillator();
    const g = c.createGain();
    osc.type = type;
    osc.frequency.setValueAtTime(freq, t);
    if (freqEnd !== null) osc.frequency.exponentialRampToValueAtTime(Math.max(24, freqEnd), t + dur);
    g.gain.setValueAtTime(0.0001, t);
    g.gain.linearRampToValueAtTime(gain, t + 0.004);
    g.gain.exponentialRampToValueAtTime(0.0001, t + dur);
    osc.connect(g);
    g.connect(c.destination);
    trackVoice(osc, dur + delay);
    osc.start(t);
    osc.stop(t + dur + 0.03);
}

/** Synthesizes a real tuned metal chime bar using inharmonic xylophone overtones (1 : 2.76 : 5.4). */
function chimeBar(c, baseFreq, gain = 0.12, dur = 0.52, delay = 0) {
    tone(c, baseFreq, dur, 'sine', gain, delay);
    tone(c, baseFreq * 2.756, dur * 0.42, 'sine', gain * 0.34, delay);
    tone(c, baseFreq * 5.404, dur * 0.18, 'sine', gain * 0.12, delay);
}

function noiseBurst(c, dur, gain = 0.08, cutoff = 1200, q = 1.4, delay = 0) {
    const len = Math.max(1, Math.floor(c.sampleRate * dur));
    const buf = c.createBuffer(1, len, c.sampleRate);
    const data = buf.getChannelData(0);
    for (let i = 0; i < len; i++) data[i] = (Math.random() * 2 - 1) * Math.pow(1 - i / len, 1.8);
    const src = c.createBufferSource();
    src.buffer = buf;
    const filter = c.createBiquadFilter();
    filter.type = 'bandpass';
    filter.frequency.value = cutoff;
    filter.Q.value = q;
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
    if (!canPlay(name)) return;
    const c = audio();
    if (!c) return;
    const jitter = 0.96 + Math.random() * 0.08;
    switch (name) {
        case 'chime':
            chimeBar(c, 783.99, 0.10, 0.46, 0);     // G5
            chimeBar(c, 1046.5, 0.11, 0.52, 0.045); // C6
            break;
        case 'bell':
            chimeBar(c, 1567.98, 0.13, 0.68, 0);    // G6 brass counter bell
            noiseBurst(c, 0.025, 0.06, 4200, 2.5);
            break;
        case 'jackpot':
            [523.25, 659.25, 783.99, 1046.5, 1318.5].forEach((f, i) => chimeBar(c, f, 0.10, 0.56, i * 0.065));
            noiseBurst(c, 0.04, 0.09, 550, 1.2);
            break;
        case 'solenoid':
            // Punchy coil pull + wooden cabinet thump
            tone(c, 135, 0.085, 'triangle', 0.16, 0, 46);
            noiseBurst(c, 0.045, 0.11, 680, 1.2);
            break;
        case 'plunger':
            tone(c, 120, 0.14, 'sawtooth', 0.06, 0, 280);
            noiseBurst(c, 0.06, 0.08, 1350, 1.8);
            break;
        case 'flipper':
            tone(c, 215, 0.055, 'triangle', 0.15, 0, 68);
            noiseBurst(c, 0.032, 0.10, 1900, 2.0);
            break;
        case 'bumper':
            // Heavy coil kick + tuned chime ring
            tone(c, 175, 0.095, 'triangle', 0.17, 0, 60);
            chimeBar(c, 987.77 * jitter, 0.09, 0.34, 0);
            noiseBurst(c, 0.032, 0.08, 1450, 1.6);
            break;
        case 'clink':
            // Steel marble off brass nail
            chimeBar(c, 1850 * jitter, 0.04, 0.14, 0);
            noiseBurst(c, 0.015, 0.03, 4600, 3.0);
            break;
        case 'mallet':
            // Hollow hardwood whack
            tone(c, 185 * jitter, 0.095, 'triangle', 0.18, 0, 74);
            tone(c, 420 * jitter, 0.045, 'sine', 0.09, 0, 190);
            noiseBurst(c, 0.05, 0.12, 880, 1.3);
            break;
        case 'drop':
            // Coin / ball bouncing down wooden chute
            tone(c, 155, 0.13, 'sine', 0.14, 0, 56);
            chimeBar(c, 2100 * jitter, 0.04, 0.12, 0.02);
            chimeBar(c, 1820 * jitter, 0.03, 0.10, 0.08);
            noiseBurst(c, 0.055, 0.07, 520, 1.2, 0.01);
            break;
        case 'miss':
            tone(c, 220, 0.24, 'sawtooth', 0.065, 0, 98);
            tone(c, 110, 0.28, 'triangle', 0.09, 0, 62);
            break;
        case 'ratchet':
            // Crisp leather flapper / relay detent click
            tone(c, 520 * jitter, 0.024, 'triangle', 0.05, 0, 210);
            noiseBurst(c, 0.024, 0.055, 2400, 2.2);
            break;
        case 'reel':
            // Score-reel drum advance clack
            tone(c, 340, 0.026, 'square', 0.035, 0, 150);
            noiseBurst(c, 0.018, 0.04, 1750, 2.0);
            break;
        case 'start':
            // Real coin drop bounce + relay clack + 4-chime fanfare
            chimeBar(c, 2450, 0.055, 0.16, 0);
            chimeBar(c, 2920, 0.045, 0.14, 0.05);
            tone(c, 140, 0.07, 'triangle', 0.12, 0.10, 52);
            [523.25, 659.25, 783.99, 1046.5].forEach((f, i) => chimeBar(c, f, 0.09, 0.42, 0.14 + i * 0.07));
            break;
        case 'over':
            [523.25, 440, 392, 329.63].forEach((f, i) => chimeBar(c, f, 0.09, 0.42, i * 0.11));
            break;
        default:
            break;
    }
}
