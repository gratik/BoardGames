// Shared Web Audio master bus with soft dynamics compression and safe mobile unlock (B-401, B-427).
let sharedCtx = null;
let masterGain = null;
let compressor = null;

export function getAudioBus() {
    if (sharedCtx) {
        if (sharedCtx.state === 'suspended') sharedCtx.resume().catch(() => {});
        return { ctx: sharedCtx, destination: masterGain };
    }
    const Ctor = window.AudioContext || window.webkitAudioContext;
    if (!Ctor) return null;
    try {
        sharedCtx = new Ctor();
        compressor = sharedCtx.createDynamicsCompressor();
        compressor.threshold.setValueAtTime(-16, sharedCtx.currentTime);
        compressor.knee.setValueAtTime(18, sharedCtx.currentTime);
        compressor.ratio.setValueAtTime(4, sharedCtx.currentTime);
        compressor.attack.setValueAtTime(0.004, sharedCtx.currentTime);
        compressor.release.setValueAtTime(0.12, sharedCtx.currentTime);
        masterGain = sharedCtx.createGain();
        masterGain.gain.setValueAtTime(0.85, sharedCtx.currentTime);
        masterGain.connect(compressor).connect(sharedCtx.destination);
        // Auto-suspend audio cleanly when tab hides (B-431).
        document.addEventListener('visibilitychange', () => {
            if (!sharedCtx) return;
            if (document.hidden) sharedCtx.suspend?.().catch(() => {});
            else if (sharedCtx.state === 'suspended') sharedCtx.resume?.().catch(() => {});
        });
        if (sharedCtx.state === 'suspended') sharedCtx.resume().catch(() => {});
        return { ctx: sharedCtx, destination: masterGain };
    } catch {
        return null;
    }
}

export function playBusTone(freq = 660, dur = 0.08, type = 'sine', volume = 0.14) {
    const bus = getAudioBus();
    if (!bus) return false;
    try {
        const { ctx, destination } = bus;
        const t = ctx.currentTime;
        const osc = ctx.createOscillator();
        const gain = ctx.createGain();
        osc.type = type;
        osc.frequency.setValueAtTime(freq, t);
        gain.gain.setValueAtTime(0.001, t);
        gain.gain.linearRampToValueAtTime(Math.max(0.01, Math.min(0.4, volume)), t + 0.008);
        gain.gain.exponentialRampToValueAtTime(0.001, t + Math.max(0.02, dur));
        osc.connect(gain).connect(destination);
        osc.start(t);
        osc.stop(t + Math.max(0.02, dur) + 0.02);
        // Subtle visual activity pulse on Sound button during audio playback (B-428).
        const sBtn = document.getElementById('sound');
        if (sBtn) {
            sBtn.classList.add('is-playing');
            clearTimeout(sBtn._bgDotTimer);
            sBtn._bgDotTimer = setTimeout(() => sBtn.classList.remove('is-playing'), Math.min(400, Math.round(dur * 1000) + 120));
        }
        return true;
    } catch {
        return false;
    }
}
