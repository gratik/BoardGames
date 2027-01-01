// Lazy-loaded interactive 3D Babylon.js PBR cabinet showcase for Handhelds (43) and Tabletops (21) (#295).
import { createEMScene } from '../electromech/em3d-utils.js';

function cleanHex(val, fallback) {
    const s = String(val || '').trim();
    return /^#[0-9a-f]{6}$/i.test(s) ? s : fallback;
}

export function openCabinetShowcase3D({ kind = 'handheld', name = 'Cabinet', shell = {}, screenSrc = null }) {
    const returnFocusTo = document.activeElement; // B-306 restore focus on close
    const existing = document.getElementById('shell3d-overlay');
    if (existing) existing.remove();

    const reducedMotion = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches;
    const ov = document.createElement('div');
    ov.id = 'shell3d-overlay';
    ov.setAttribute('role', 'dialog');
    ov.setAttribute('aria-modal', 'true');
    ov.setAttribute('aria-label', `${name} 3D cabinet showcase`);
    ov.style.cssText = `position:fixed;inset:0;z-index:900;background:rgba(6,8,14,0.88);backdrop-filter:blur(8px);display:grid;place-items:center;padding:1rem;${reducedMotion ? '' : 'opacity:0;transition:opacity 180ms ease;'}`;
    if (!reducedMotion) requestAnimationFrame(() => { ov.style.opacity = '1'; });

    const card = document.createElement('div');
    card.style.cssText = `width:min(100%,640px);border-radius:16px;border:2px solid rgba(255,255,255,0.22);background:#0d1118;overflow:hidden;box-shadow:0 28px 64px rgba(0,0,0,0.75);${reducedMotion ? '' : 'transform:scale(0.96);transition:transform 180ms ease;'}`;
    if (!reducedMotion) requestAnimationFrame(() => { card.style.transform = 'scale(1)'; });

    const bar = document.createElement('div');
    bar.style.cssText = 'display:flex;align-items:center;justify-content:space-between;gap:0.6rem;padding:0.65rem 0.9rem;border-bottom:1px solid rgba(255,255,255,0.12);color:#f3f4f6;font:700 0.9rem ui-monospace,monospace;';
    bar.innerHTML = `<span>🧊 ${name} · ${shell.label || kind}</span>`;
    const snapBtn = document.createElement('button');
    snapBtn.type = 'button'; snapBtn.textContent = '📷'; snapBtn.title = 'Save PNG snapshot';
    snapBtn.setAttribute('aria-label', 'Save PNG snapshot');
    snapBtn.style.cssText = 'padding:0.28rem 0.55rem;border-radius:6px;border:1px solid rgba(255,255,255,0.28);background:#1f2937;color:#f9fafb;font:700 0.78rem ui-monospace,monospace;cursor:pointer;';
    const closeBtn = document.createElement('button');
    closeBtn.type = 'button'; closeBtn.textContent = '✕ Close';
    closeBtn.style.cssText = 'padding:0.28rem 0.65rem;border-radius:6px;border:1px solid rgba(255,255,255,0.28);background:#1f2937;color:#f9fafb;font:700 0.78rem ui-monospace,monospace;cursor:pointer;';
    const spinBtn = document.createElement('button');
    spinBtn.type = 'button'; spinBtn.textContent = '↻ Turntable';
    spinBtn.setAttribute('aria-pressed', 'false');
    spinBtn.style.cssText = 'padding:0.28rem 0.65rem;border-radius:6px;border:1px solid rgba(255,255,255,0.28);background:#1f2937;color:#f9fafb;font:700 0.78rem ui-monospace,monospace;cursor:pointer;';
    const barActions = document.createElement('div');
    barActions.style.cssText = 'display:flex;gap:0.4rem;';
    barActions.append(snapBtn, spinBtn, closeBtn);
    bar.appendChild(barActions);

    let turntable = false;
    spinBtn.addEventListener('click', () => {
        turntable = !turntable;
        spinBtn.setAttribute('aria-pressed', String(turntable));
        spinBtn.style.background = turntable ? '#0284c7' : '#1f2937';
    });

    const stage = document.createElement('div');
    stage.style.cssText = 'position:relative;width:100%;height:380px;background:#090c12;';
    const hint = document.createElement('div');
    hint.textContent = 'Drag right-mouse (or toggle Rotate) to spin 360° · Scroll to zoom · R to reset · Esc to close';
    hint.style.cssText = 'padding:0.45rem 0.85rem;text-align:center;color:#9ca3af;font:600 0.74rem ui-monospace,monospace;border-top:1px solid rgba(255,255,255,0.08);transition:opacity 240ms ease;';
    // Auto-hide drag hint after first pointer drag (B-308).
    stage.addEventListener('pointermove', (ev) => {
        if (ev.buttons) { hint.style.opacity = '0.2'; }
    }, { once: true });
    // Downloadable PNG snapshot (B-309).
    snapBtn.addEventListener('click', () => {
        const gl = stage.querySelector('canvas');
        if (!gl) return;
        try {
            const a = document.createElement('a');
            a.download = `${String(name).toLowerCase().replace(/[^a-z0-9]+/g, '-')}-3d.png`;
            a.href = gl.toDataURL('image/png');
            a.click();
        } catch { /* tainted or blocked */ }
    });

    card.append(bar, stage, hint);
    ov.appendChild(card);
    document.body.appendChild(ov);

    let ctx = null;
    let raf = null;
    const cleanup = () => {
        if (raf) cancelAnimationFrame(raf);
        window.removeEventListener('keydown', onKey);
        ctx?.dispose();
        ov.remove();
        if (returnFocusTo && typeof returnFocusTo.focus === 'function') returnFocusTo.focus();
    };
    const onKey = (e) => { if (e.key === 'Escape') cleanup(); };
    closeBtn.addEventListener('click', cleanup);
    ov.addEventListener('click', (e) => { if (e.target === ov) cleanup(); });
    window.addEventListener('keydown', onKey);

    const views = kind === 'tabletop'
        ? [
            { name: 'Hero 3/4', alpha: -Math.PI / 2 + 0.52, beta: 1.18, radius: 11.4, targetY: 0.4, targetZ: 0 },
            { name: 'Front Deck', alpha: -Math.PI / 2, beta: 1.38, radius: 11.0, targetY: 0.4, targetZ: 0 },
            { name: 'Back Case', alpha: Math.PI / 2 - 0.35, beta: 1.18, radius: 11.6, targetY: 0.4, targetZ: 0 },
        ]
        : kind === 'vectrex'
        ? [
            { name: 'Vectrex 3/4', alpha: -Math.PI / 2 + 0.48, beta: 1.24, radius: 12.2, targetY: 0.25, targetZ: 0 },
            { name: 'CRT Front', alpha: -Math.PI / 2, beta: 1.44, radius: 11.4, targetY: 0.25, targetZ: 0 },
            { name: 'Rear Vent', alpha: Math.PI / 2 - 0.38, beta: 1.22, radius: 12.4, targetY: 0.25, targetZ: 0 },
        ]
        : [
            { name: 'Handheld 3/4', alpha: -Math.PI / 2 + 0.42, beta: 1.24, radius: 9.8, targetY: 0, targetZ: 0 },
            { name: 'Faceplate', alpha: -Math.PI / 2, beta: 1.48, radius: 9.2, targetY: 0, targetZ: 0 },
            { name: 'Rear Casing', alpha: Math.PI / 2 - 0.28, beta: 1.32, radius: 10.2, targetY: 0, targetZ: 0 },
        ];

    createEMScene(stage, views, [0.04, 0.05, 0.08]).then((c) => {
        ctx = c;
        const { B, scene, mat, box, cyl } = ctx;
        const gl = stage.querySelector('.claw3d-canvas');
        if (gl) { gl.style.width = '100%'; gl.style.height = '100%'; gl.style.display = 'block'; }
        ctx.addGround?.(-3.0, 22);

        if (kind === 'vectrex') {
            // Iconic 1982 GCE Vectrex tall charcoal CRT cabinet + docked 4-button controller pod (#304).
            const mChar = mat('iron-shell', '#1e2125');
            const mDark = mat('iron-bezel', '#0c0e10');
            const mTrim = mat('brass-trim', '#b9aa76');
            const mSilver = mat('chrome-plate', '#b7bec6');
            const mLed = mat('led-red', '#ef4444', { emissive: '#ef4444' });
            const tint = cleanHex(shell.overlay, '#4ade80');
            const mOverlay = mat('glass-crt', tint, { emissive: tint });

            // Deep tall CRT housing + rear tube hump + top carry handle recess
            const body = box('vx-body', 4.3, 5.4, 3.6, 0, 0.3, 0.55, mChar);
            ctx.castShadow?.(body);
            box('vx-rear', 3.4, 4.1, 1.3, 0, 0.45, 2.75, mDark);
            box('vx-base', 4.5, 0.45, 3.9, 0, -2.55, 0.5, mDark);
            // Gold header pinstripe + recessed speaker louvers
            box('vx-strip', 4.2, 0.08, 0.08, 0, 2.38, -1.27, mTrim);
            for (const sx of [-1.45, -1.1, 1.1, 1.45]) {
                box(`vx-spk-${sx}`, 0.22, 0.35, 0.08, sx, 2.66, -1.27, mDark);
            }
            // Front power LED + bezel + curved 3:4 phosphor CRT screen
            box('vx-bezel', 3.65, 4.05, 0.26, 0, 0.22, -1.28, mDark);
            const led = B.MeshBuilder.CreateSphere('vx-led', { diameter: 0.14 }, scene);
            led.position.set(1.45, -1.56, -1.42); led.material = mLed;
            const scr = box('vx-screen', 2.75, 3.45, 0.08, 0, 0.28, -1.40, mOverlay);
            if (screenSrc) {
                try {
                    const tex = new B.Texture(screenSrc, scene);
                    const sm = new B.StandardMaterial('vx-scr-tex', scene);
                    sm.emissiveTexture = tex; sm.diffuseTexture = tex; sm.disableLighting = true;
                    scr.material = sm;
                } catch { /* ignore */ }
            }
            // Docked detachable 4-button controller pod with brushed silver deck & analog stick
            const pod = box('vx-pod', 4.2, 0.62, 1.85, 0, -2.1, -2.1, mChar);
            ctx.castShadow?.(pod);
            box('vx-pod-deck', 3.95, 0.08, 1.62, 0, -1.78, -2.1, mSilver);
            cyl('vx-stick-base', 0.66, 0.12, -1.15, -1.72, -2.1, mDark, null, 20);
            cyl('vx-stick-shaft', 0.12, 0.56, -1.15, -1.44, -2.1, mSilver, null, 12);
            const knob = B.MeshBuilder.CreateSphere('vx-knob', { diameter: 0.34 }, scene);
            knob.position.set(-1.15, -1.16, -2.1); knob.material = mDark;
            [0.25, 0.72, 1.19, 1.66].forEach((bx, idx) => {
                cyl(`vx-btn-${idx}`, 0.36, 0.16, bx, -1.71, -2.1, idx === 3 ? mat('btn-blue', '#93c5fd') : mDark, null, 20);
            });
            // Coiled cord hint connecting pod to front bay
            cyl('vx-cord', 0.1, 0.85, -1.6, -2.25, -1.25, mDark, null, 10).rotation.x = Math.PI / 2;
        } else if (kind === 'tabletop') {
            const mBody = mat('wood-body', cleanHex(shell.body, '#2f3542'));
            const mDark = mat('trim-dark', cleanHex(shell.bodyDark, '#15181e'));
            const mTrim = mat('gold-trim', cleanHex(shell.trim, '#f0a32e'));
            const mGlass = mat('glass-scr', '#09161b', { emissive: '#0e4c5c' });
            const mBtn = mat('btn-red', '#e8442b', { spec: '#ff9d8a' });
            const mBtn2 = mat('btn-gold', '#f0a93c', { spec: '#ffe08f' });

            // Mini-arcade cabinet silhouette
            const body = box('cab-body', 4.6, 5.0, 3.6, 0, 0.2, 0.5, mBody);
            ctx.castShadow?.(body);
            box('cab-base', 4.6, 1.3, 5.2, 0, -1.65, -0.35, mDark);
            box('cab-marquee', 4.4, 0.85, 0.28, 0, 2.25, -1.35, mTrim);
            const screen = box('cab-screen', 3.4, 2.6, 0.16, 0, 0.55, -1.34, mGlass);
            if (screenSrc) {
                try {
                    const tex = new B.Texture(screenSrc, scene);
                    const sm = new B.StandardMaterial('scr-tex', scene);
                    sm.emissiveTexture = tex; sm.diffuseTexture = tex; sm.disableLighting = true;
                    screen.material = sm;
                } catch { /* ignore */ }
            }
            // Control deck joystick + twin buttons
            cyl('stick-base', 0.6, 0.16, -1.15, -0.94, -2.05, mDark, null, 20);
            cyl('stick-shaft', 0.12, 0.72, -1.15, -0.62, -2.05, mat('chrome', '#cbd5e1'), null, 12);
            const knob = B.MeshBuilder.CreateSphere('knob', { diameter: 0.44 }, scene);
            knob.position.set(-1.15, -0.22, -2.05); knob.material = mBtn;
            cyl('b1', 0.55, 0.22, 0.75, -0.94, -1.9, mBtn2, null, 20);
            cyl('b2', 0.55, 0.22, 1.48, -0.94, -2.18, mBtn, null, 20);
        } else {
            const mBody = mat('plastic-body', cleanHex(shell.body, '#3f7f6b'));
            const mPlate = mat('chrome-plate', cleanHex(shell.plate, '#dedcd4'));
            const mAcc = mat('trim-acc', cleanHex(shell.accent, '#2f5f50'));
            const mBtn = mat('btn-rubber', cleanHex(shell.btn, '#d43628'));
            const mLcd = mat('glass-lcd', '#cdd5c2', { emissive: '#545e4b' });

            const isDual = shell.type === 'multiscreen';
            const caseH = isDual ? 4.8 : 3.45;
            const shellBox = box('hh-body', 6.2, caseH, 0.62, 0, 0, 0, mBody);
            ctx.castShadow?.(shellBox);
            box('hh-plate', 4.15, caseH - 0.52, 0.12, 0, 0, -0.32, mPlate);
            box('hh-bezel', 3.65, caseH - 1.1, 0.12, 0, 0.08, -0.36, mAcc);
            const lcd = box('hh-lcd', 3.2, caseH - 1.45, 0.06, 0, 0.08, -0.40, mLcd);
            if (screenSrc) {
                try {
                    const tex = new B.Texture(screenSrc, scene);
                    const lm = new B.StandardMaterial('hh-scr-tex', scene);
                    lm.emissiveTexture = tex; lm.diffuseTexture = tex; lm.disableLighting = true;
                    lcd.material = lm;
                } catch { /* ignore */ }
            }
            if (isDual) {
                box('hh-hinge', 6.28, 0.34, 0.72, 0, 0, 0.02, mat('iron-hinge', '#23262b'));
            }
            // Rubber arcade buttons flanking faceplate
            cyl('b-left-1', 0.78, 0.22, -2.55, isDual ? -0.9 : -0.35, -0.36, mBtn, null, 24).rotation.x = Math.PI / 2;
            cyl('b-right-1', 0.78, 0.22, 2.55, isDual ? -0.9 : -0.35, -0.36, mBtn, null, 24).rotation.x = Math.PI / 2;
            cyl('b-right-2', 0.78, 0.22, 2.55, isDual ? 0.9 : 0.65, -0.36, mBtn, null, 24).rotation.x = Math.PI / 2;
            // Rear kickstand detail
            box('stand', 1.4, 1.2, 0.08, 0, -0.5, 0.34, mAcc);
        }

        // Start in interactive orbit mode immediately for showcase!
        const loop = () => {
            if (ctx.isTabVisible?.() !== false) {
                if (turntable) ctx.cam.alpha += 0.008;
                ctx.scene.render();
            }
            raf = requestAnimationFrame(loop);
        };
        raf = requestAnimationFrame(loop);
    }).catch(() => {
        stage.innerHTML = '<p style="padding:2rem;text-align:center;color:#9ca3af;">3D WebGL unavailable in this browser.</p>';
    });
}
