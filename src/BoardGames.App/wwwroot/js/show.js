// The quiz show's panel (ShowPanel.razor): buzzer keys, the falling value, sounds and Monty's voice.
// It only presses the panel's own buttons and dresses what the panel shows; the game keeps the time.
(() => {
    const VOICE_KEY = 'bg_show_voice';
    let cue = null, said = null, falling = null, fallingSince = 0;

    const panel = () => document.querySelector('.show');
    const voiceOn = () => { try { return localStorage.getItem(VOICE_KEY) === 'on'; } catch { return false; } };

    // Any of the panel's buttons can name a key. The page needn't have the focus on it, so four people can
    // share a keyboard; but typing in a box, or a key pressed on some other button, is left alone.
    window.addEventListener('keydown', e => {
        const show = panel();
        if (!show || e.repeat || e.ctrlKey || e.altKey || e.metaKey) return;
        const at = e.target;
        if (at instanceof Element && (at.closest('input, select, textarea, [contenteditable], dialog, [role="dialog"]')
            || (e.key === ' ' && at.closest('button, a, summary') && !at.closest('.show-buzzer, .show-go')))) return;
        const key = e.key.toLowerCase();
        const button = [...show.querySelectorAll('button[data-key]')].find(b => b.dataset.key === key);
        if (!button) return;
        e.preventDefault(); // the space bar would scroll, or press the button a second time
        if (!button.disabled) button.click();
    }, true);
    window.addEventListener('keyup', e => {
        if (e.key === ' ' && e.target instanceof Element && e.target.closest('.show-buzzer, .show-go')) e.preventDefault();
    }, true);

    document.addEventListener('click', e => {
        if (!(e.target instanceof Element) || !e.target.closest('[data-show-voice]')) return;
        const on = !voiceOn();
        try { localStorage.setItem(VOICE_KEY, on ? 'on' : 'off'); } catch { }
        if (on) say(said); else window.speechSynthesis?.cancel();
        tick();
    });

    function say(text) {
        const synth = window.speechSynthesis;
        if (!synth || !text) return;
        synth.cancel();
        const line = new SpeechSynthesisUtterance(text);
        line.lang = 'en-GB';
        line.voice = synth.getVoices().find(v => v.lang === 'en-GB') ?? null;
        line.rate = 1.08;
        synth.speak(line);
    }

    // On a short screen the question or the buzzers can be below the fold: bring them up once the show is on.
    function keepInView(show) {
        const box = show.getBoundingClientRect();
        if (box.bottom <= innerHeight && box.top >= 0) return;
        const calm = matchMedia('(prefers-reduced-motion: reduce)').matches;
        show.scrollIntoView({ block: box.height < innerHeight - 80 ? 'nearest' : 'start', behavior: calm ? 'auto' : 'smooth' });
    }

    function tick() {
        const show = panel();
        if (!show) {
            if (said) window.speechSynthesis?.cancel();
            cue = said = falling = null;
            return;
        }
        if (show.dataset.cue !== cue) {
            const first = cue === null;
            cue = show.dataset.cue;
            const name = cue?.split(':')[1];
            if (!first) keepInView(show);
            if (name && !first) window.tttSound?.play(name, show.dataset.game);
        }
        const line = show.querySelector('[data-say]')?.dataset.say ?? null;
        if (line !== said) {
            said = line;
            if (voiceOn()) say(line);
        }
        const voice = show.querySelector('[data-show-voice]');
        if (voice) {
            voice.hidden = !window.speechSynthesis;
            voice.setAttribute('aria-pressed', voiceOn());
            const label = voiceOn() ? '🔊 Voice on' : '🔈 Voice';
            if (voice.firstChild && voice.firstChild.data !== label) voice.firstChild.data = label;
        }
        // The value on show, as KnowYourOnionsRules.ValueAt works it out.
        const value = show.querySelector('[data-falls]');
        if (value !== falling) { falling = value; fallingSince = performance.now(); }
        if (value?.firstChild) {
            const d = value.dataset, tenths = +d.from + (performance.now() - fallingSince) / 100;
            const gone = Math.min(1, Math.max(0, (tenths - d.holds) / (d.half - d.holds)));
            const text = (Math.round(d.worth * (1 - gone / 2) / 50) * 50).toLocaleString('en-US');
            if (value.firstChild.data !== text) value.firstChild.data = text;
        }
    }
    setInterval(tick, 100);
})();
