// The quiz show's panel (ShowPanel.razor): buzzer keys, the falling value, sounds and Monty's voice.
// It only presses the panel's own buttons and dresses what the panel shows; the game keeps the time.
(() => {
    const VOICE_KEY = 'bg_show_voice';
    let cue = null, said = null, falling = null, fallingSince = 0;

    const line = () => { const d = panel()?.querySelector('[data-say]')?.dataset; return d ? { text: d.say, clips: d.clips } : null; };
    const panel = () => document.querySelector('.show');
    const voiceOn = () => { try { return localStorage.getItem(VOICE_KEY) !== 'off'; } catch { return true; } };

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
        if (on) say(line()); else hush();
        tick();
    });

    // Monty's recordings, one a line (tools/monty-voice). Where one can't be played, the browser reads the
    // rest of what he says instead.
    let playing = null, waiting = null; // the clip being played, and a line to follow it
    const muted = () => { try { return localStorage.getItem('ttt_muted') === 'true'; } catch { return false; } };
    const volume = () => { try { const v = parseFloat(localStorage.getItem('bg_sfx_volume')); return Number.isFinite(v) ? Math.min(1, Math.max(0, v)) : 1; } catch { return 1; } };

    function hush() {
        waiting = null;
        if (playing) { playing.onended = playing.onerror = null; playing.pause(); playing = null; }
        window.speechSynthesis?.cancel();
    }

    /** Says a line. A new question lets him finish the sentence he is on first; anything else cuts him short. */
    function say(line, patient = false) {
        if (patient && playing) { waiting = line; return; }
        hush();
        if (!line || muted()) return;
        const clips = (line.clips ?? '').split(' ').filter(Boolean);
        const next = n => {
            if (waiting) { const then = waiting; hush(); say(then); return; }
            if (n >= clips.length) { playing = null; return; }
            const audio = playing = new Audio(`audio/monty/${clips[n]}.mp3`);
            audio.volume = volume();
            audio.onplaying = () => { if (Number.isFinite(audio.duration)) window.bgMusic?.duck?.(audio.duration); };
            audio.onended = () => next(n + 1);
            const failed = () => { if (playing === audio) { playing = null; if (n === 0) readOut(line.text); } };
            audio.onerror = failed;
            // Refused because nobody has clicked yet: stay quiet rather than try another voice.
            audio.play().catch(e => {
                if (e.name === 'NotAllowedError') { if (playing === audio) playing = null; }
                else if (e.name !== 'AbortError') failed();
            });
        };
        if (clips.length) next(0); else readOut(line.text);
    }

    function readOut(text) {
        const synth = window.speechSynthesis;
        if (!synth || !text) return;
        const line = new SpeechSynthesisUtterance(text);
        line.lang = 'en-GB';
        line.voice = synth.getVoices().find(v => v.lang === 'en-GB') ?? null;
        line.rate = 1.08;
        line.volume = volume();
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
            if (said) hush();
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
        const now = line(), text = now?.text ?? null;
        if (text !== said) {
            said = text;
            const asks = cue?.endsWith(':ask');
            if (voiceOn() && now) say(now, asks); // with nothing new to say, he finishes what he was saying
        }
        const voice = show.querySelector('[data-show-voice]');
        if (voice) {
            voice.setAttribute('aria-pressed', voiceOn());
            const label = voiceOn() ? '🔊 Voice on' : '🔈 Voice off';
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
