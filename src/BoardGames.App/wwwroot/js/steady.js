// The steady-hand controls. run (Timberstack, Mind the Teeth): a marker swings to and fro along a bar with a green steady zone in the
// middle, and the player pushes the block out in three taps (Space, Enter, a click or a tap anywhere),
// each timed to catch the marker in the green. Resolves with the three pushes as digits, each how far the
// marker was from the centre (0 dead centre to 9 the end of its swing), or -1 if the player let go (Escape
// or the Let go button). The rules (TimberstackRules.ShakeOf) turn the pushes into how much the tower shakes.
// lower (Grumpy Donkey): something comes down on a rope, faster and faster, and one tap stops it as near the
// donkey's back as you dare. Resolves with one digit, 0 just touching to 9 stopped far too high or let down with a bump.
// drop (Rattletrap): a marble swings to and fro over a mark, and one tap lets it go. Resolves with 0 to 20: how far to the
// left (0) or right (20) of the mark it was, 10 being dead on.
window.bgSteady = (() => {
    const SETTLE = 350; // ms: the second half of a double click on the board isn't a push
    let current = null;

    const css = `
.steady-backdrop { position: fixed; inset: 0; z-index: 900; display: flex; align-items: flex-end; justify-content: center;
    padding-bottom: max(6vh, 24px); background: rgba(10, 8, 4, 0.18); cursor: pointer; touch-action: manipulation; user-select: none; }
.steady-card { width: min(460px, 92vw); background: var(--surface, #fff); color: var(--text-primary, #1a202c); border-radius: 14px;
    box-shadow: 0 10px 40px rgba(0,0,0,0.35); padding: 14px 18px 16px; font: 15px/1.35 system-ui, "Segoe UI", sans-serif; }
.steady-title { display: flex; justify-content: space-between; align-items: baseline; gap: 8px; font-weight: 650; }
.steady-feel { font-weight: 500; color: var(--text-secondary, #4a5568); font-size: 13.5px; }
.steady-bar { position: relative; height: 34px; margin: 12px 0 10px; border-radius: 17px; overflow: hidden;
    background: linear-gradient(90deg, #c8322b 0%, #e0a020 22%, #e0a020 78%, #c8322b 100%); }
.steady-zone { position: absolute; top: 0; bottom: 0; background: #3a9d4a; }
.steady-tick { position: absolute; top: 3px; bottom: 3px; width: 3px; margin-left: -1.5px; border-radius: 2px; background: rgba(255,255,255,0.9); }
.steady-marker { position: absolute; top: -2px; bottom: -2px; width: 8px; margin-left: -4px; border-radius: 4px; background: #1b1308;
    box-shadow: 0 0 0 2px #fff; }
.steady-rope { position: relative; height: min(300px, 38vh); margin: 12px auto 10px; width: 150px; border-radius: 12px; overflow: hidden;
    background: linear-gradient(180deg, #c8322b 0%, #e0a020 45%, #e0a020 100%); }
.steady-rope .steady-zone { left: 0; right: 0; top: auto; bottom: auto; }
.steady-back { position: absolute; left: 0; right: 0; bottom: 0; height: 12%; background: #7a6a5a; border-top: 5px solid #c0392b; }
.steady-line { position: absolute; left: 50%; top: 0; width: 3px; margin-left: -1.5px; background: #f3e8d0; }
.steady-load { position: absolute; left: 50%; width: 64px; height: 26px; margin-left: -32px; border-radius: 6px; background: #1b1308; box-shadow: 0 0 0 2px #fff; }
.steady-foot { display: flex; justify-content: space-between; align-items: center; gap: 10px; }
.steady-pips { display: flex; gap: 6px; }
.steady-pip { width: 14px; height: 14px; border-radius: 50%; border: 2px solid var(--text-muted, #64748b); }
.steady-pip.good { background: #3a9d4a; border-color: #3a9d4a; }
.steady-pip.bad { background: #c8322b; border-color: #c8322b; }
.steady-hint { font-size: 13px; color: var(--text-secondary, #4a5568); flex: 1; }
.steady-letgo { font: inherit; font-size: 13px; padding: 5px 10px; border-radius: 8px; border: 1px solid var(--text-muted, #64748b);
    background: transparent; color: inherit; cursor: pointer; }
`;

    function addStyle() {
        if (document.getElementById('steady-style')) return;
        const s = document.createElement('style');
        s.id = 'steady-style';
        s.textContent = css;
        document.head.appendChild(s);
    }

    function el(tag, cls, parent, text) {
        const e = document.createElement(tag);
        if (cls) e.className = cls;
        if (text) e.textContent = text;
        if (parent) parent.appendChild(e);
        return e;
    }

    return {
        /**
         * Shows the control. opts: zone (the steady zone's half-width, a share of the swing), swing (the
         * marker's speed in radians a second) and feel (how the block feels, e.g. "snug").
         */
        run: opts => new Promise(resolve => {
            if (current) current.finish(-1);
            addStyle();
            const zone = Math.max(0.05, Math.min(0.6, opts?.zone ?? 0.3));
            const swing = Math.max(0.5, opts?.swing ?? 3);

            const backdrop = el('div', 'steady-backdrop', document.body);
            const card = el('div', 'steady-card', backdrop);
            card.setAttribute('role', 'dialog');
            card.setAttribute('aria-label', opts?.title ?? 'A steady hand');
            const title = el('div', 'steady-title', card);
            el('span', '', title, opts?.title ?? 'Catch the marker in the green');
            el('span', 'steady-feel', title, opts?.feel ?? '');
            const bar = el('div', 'steady-bar', card);
            const z = el('div', 'steady-zone', bar);
            z.style.left = `${50 - zone * 50}%`;
            z.style.width = `${zone * 100}%`;
            const marker = el('div', 'steady-marker', bar);
            const foot = el('div', 'steady-foot', card);
            const pips = el('div', 'steady-pips', foot);
            const pipEls = [0, 1, 2].map(() => el('span', 'steady-pip', pips));
            const hint = el('div', 'steady-hint', foot, 'Space or tap: 3 pushes');
            hint.setAttribute('aria-live', 'polite');
            const letGo = el('button', 'steady-letgo', foot, 'Let go');
            letGo.type = 'button';

            const pushes = [];
            const opened = performance.now();
            let t0 = performance.now(), raf = 0, done = false, x = 0;
            // Start the swing at a random point so the first push can't be learned by rote.
            const phase = Math.random() * Math.PI * 2;
            const frame = now => {
                x = Math.sin((now - t0) / 1000 * swing + phase);
                marker.style.left = `${50 + x * 47}%`;
                raf = requestAnimationFrame(frame);
            };
            raf = requestAnimationFrame(frame);

            const finish = value => {
                if (done) return;
                done = true;
                cancelAnimationFrame(raf);
                window.removeEventListener('keydown', onKey, true);
                backdrop.remove();
                if (current?.finish === finish) current = null;
                resolve(value);
            };
            const push = () => {
                if (done || pushes.length >= 3 || performance.now() - opened < SETTLE) return;
                // Where the marker is right now (the frame may be a few ms old).
                const now = Math.sin((performance.now() - t0) / 1000 * swing + phase);
                const d = Math.min(9, Math.floor(Math.abs(now) * 10));
                pushes.push(d);
                const good = (d + 0.5) / 10 <= zone;
                pipEls[pushes.length - 1].classList.add(good ? 'good' : 'bad');
                const tick = el('div', 'steady-tick', bar);
                tick.style.left = `${50 + now * 47}%`;
                hint.textContent = good ? opts?.good ?? 'Steady!' : opts?.bad ?? 'A wobble…';
                if (pushes.length === 3) {
                    setTimeout(() => finish(pushes[0] * 100 + pushes[1] * 10 + pushes[2]), 450);
                }
            };
            const onKey = e => {
                if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); finish(-1); return; }
                if (e.key === ' ' || e.key === 'Enter') { e.preventDefault(); e.stopPropagation(); if (!e.repeat) push(); }
            };
            window.addEventListener('keydown', onKey, true);
            backdrop.addEventListener('pointerdown', e => { if (e.target === letGo) return; e.preventDefault(); push(); });
            letGo.addEventListener('click', e => { e.stopPropagation(); finish(-1); });
            // Nobody waits forever: give up after two idle minutes.
            setTimeout(() => finish(-1), 120000);
            current = { finish };
            card.tabIndex = -1;
            card.focus({ preventScroll: true });
        }),

        /**
         * Something lowered on a rope. opts: zone (the green's height above the back, a share of the way down),
         * swing (lengths of the way down a second, to begin with; it speeds up), title, feel, good and bad.
         */
        lower: opts => new Promise(resolve => {
            if (current) current.finish(-1);
            addStyle();
            const zone = Math.max(0.02, Math.min(1, opts?.zone ?? 0.3)), speed = Math.max(0.1, opts?.swing ?? 0.4);
            const backdrop = el('div', 'steady-backdrop', document.body);
            const card = el('div', 'steady-card', backdrop);
            card.setAttribute('role', 'dialog');
            card.setAttribute('aria-label', opts?.title ?? 'A steady hand');
            const title = el('div', 'steady-title', card);
            el('span', '', title, opts?.title ?? 'Stop it in the green');
            el('span', 'steady-feel', title, opts?.feel ?? '');
            const rope = el('div', 'steady-rope', card);
            const z = el('div', 'steady-zone', rope);
            z.style.bottom = '12%';
            z.style.height = `${zone * 80}%`;
            el('div', 'steady-back', rope);
            const line = el('div', 'steady-line', rope), load = el('div', 'steady-load', rope);
            const foot = el('div', 'steady-foot', card);
            const hint = el('div', 'steady-hint', foot, 'Space or tap to start lowering, and again to stop');
            hint.setAttribute('aria-live', 'polite');
            const letGo = el('button', 'steady-letgo', foot, 'Let go');
            letGo.type = 'button';

            // gone: how far down it has come, 0 the top to 1 the donkey's back.
            const opened = performance.now();
            let started = 0, raf = 0, done = false, stopped = false;
            const goneAt = now => { const t = (now - started) / 1000; return speed * t * (1 + 0.9 * t); };
            const show = gone => {
                const y = Math.min(1, gone) * 80;
                load.style.bottom = `${92 - y}%`;
                load.style.marginBottom = '0';
                line.style.height = `${Math.max(0, y - 1)}%`;
            };
            show(0);
            const finish = value => {
                if (done) return;
                done = true;
                cancelAnimationFrame(raf);
                window.removeEventListener('keydown', onKey, true);
                backdrop.remove();
                if (current?.finish === finish) current = null;
                resolve(value);
            };
            const stop = gone => {
                if (stopped) return;
                stopped = true;
                cancelAnimationFrame(raf);
                show(gone);
                const d = gone >= 1 ? 9 : Math.min(9, Math.floor((1 - gone) * 10));
                const good = gone < 1 && (d + 0.5) / 10 <= zone;
                hint.textContent = gone >= 1 ? 'Bump!' : good ? opts?.good ?? 'Gently does it' : opts?.bad ?? 'Dropped from too high';
                setTimeout(() => finish(d), 550);
            };
            const frame = now => {
                const gone = goneAt(now);
                if (gone >= 1.02) { stop(1); return; }
                show(gone);
                raf = requestAnimationFrame(frame);
            };
            const tap = () => {
                if (done || stopped || performance.now() - opened < SETTLE) return;
                if (!started) { started = performance.now(); hint.textContent = 'Stop it just above the back'; raf = requestAnimationFrame(frame); return; }
                stop(goneAt(performance.now()));
            };
            const onKey = e => {
                if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); finish(-1); return; }
                if (e.key === ' ' || e.key === 'Enter') { e.preventDefault(); e.stopPropagation(); if (!e.repeat) tap(); }
            };
            window.addEventListener('keydown', onKey, true);
            backdrop.addEventListener('pointerdown', e => { if (e.target === letGo) return; e.preventDefault(); tap(); });
            letGo.addEventListener('click', e => { e.stopPropagation(); finish(-1); });
            setTimeout(() => finish(-1), 120000);
            current = { finish };
            card.tabIndex = -1;
            card.focus({ preventScroll: true });
        }),

        /** A marble let go over a mark. opts: zone (the green's half-width, a share of the swing), swing (radians a second), title, feel, good and bad. */
        drop: opts => new Promise(resolve => {
            if (current) current.finish(-1);
            addStyle();
            const zone = Math.max(0.05, Math.min(0.9, opts?.zone ?? 0.3)), swing = Math.max(0.5, opts?.swing ?? 2.6);
            const backdrop = el('div', 'steady-backdrop', document.body);
            const card = el('div', 'steady-card', backdrop);
            card.setAttribute('role', 'dialog');
            card.setAttribute('aria-label', opts?.title ?? 'A steady hand');
            const title = el('div', 'steady-title', card);
            el('span', '', title, opts?.title ?? 'Stop the marble over the mark');
            const bar = el('div', 'steady-bar', card);
            const z = el('div', 'steady-zone', bar);
            z.style.left = `${50 - zone * 47}%`;
            z.style.width = `${zone * 94}%`;
            el('div', 'steady-tick', bar).style.left = '50%';
            const marker = el('div', 'steady-marker', bar);
            Object.assign(marker.style, { width: '26px', height: '26px', marginLeft: '-13px', top: '4px', bottom: 'auto', borderRadius: '50%', background: 'radial-gradient(circle at 35% 30%, #bfe3ff, #2f7fd6 55%, #12406f)' });
            const foot = el('div', 'steady-foot', card);
            const hint = el('div', 'steady-hint', foot, opts?.feel || 'Space or tap to let it go');
            hint.setAttribute('aria-live', 'polite');
            const letGo = el('button', 'steady-letgo', foot, 'Not yet');
            letGo.type = 'button';

            let raf = 0, done = false, stopped = false;
            const t0 = performance.now(), phase = Math.random() * Math.PI * 2;
            const xAt = now => Math.sin((now - t0) / 1000 * swing + phase);
            const frame = now => { marker.style.left = `${50 + xAt(now) * 47}%`; raf = requestAnimationFrame(frame); };
            raf = requestAnimationFrame(frame);
            const finish = value => {
                if (done) return;
                done = true;
                cancelAnimationFrame(raf);
                window.removeEventListener('keydown', onKey, true);
                backdrop.remove();
                if (current?.finish === finish) current = null;
                resolve(value);
            };
            const tap = () => {
                if (done || stopped) return;
                stopped = true;
                cancelAnimationFrame(raf);
                const x = xAt(performance.now());
                marker.style.left = `${50 + x * 47}%`;
                hint.textContent = Math.abs(x) <= zone ? opts?.good ?? 'On the mark!' : opts?.bad ?? 'A little off…';
                setTimeout(() => finish(Math.max(0, Math.min(20, 10 + Math.round(x * 10)))), 350);
            };
            const onKey = e => {
                if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); finish(-1); return; }
                if (e.key === ' ' || e.key === 'Enter') { e.preventDefault(); e.stopPropagation(); if (!e.repeat) tap(); }
            };
            window.addEventListener('keydown', onKey, true);
            backdrop.addEventListener('pointerdown', e => { if (e.target === letGo) return; e.preventDefault(); tap(); });
            letGo.addEventListener('click', e => { e.stopPropagation(); finish(-1); });
            setTimeout(() => finish(-1), 120000);
            current = { finish };
            card.tabIndex = -1;
            card.focus({ preventScroll: true });
        }),
    };
})();
