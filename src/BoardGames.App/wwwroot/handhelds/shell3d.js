// Lazy-loaded interactive 3D Babylon.js PBR cabinet showcase for Handhelds (43) and Tabletops (21) (#295).
import { createEMScene } from '../electromech/em3d-utils.js';

function cleanHex(val, fallback) {
    const s = String(val || '').trim();
    return /^#[0-9a-f]{6}$/i.test(s) ? s : fallback;
}

export function openCabinetShowcase3D({ kind = 'handheld', name = 'Cabinet', shell = {}, screenSrc = null }) {
    const existing = document.getElementById('shell3d-overlay');
    if (existing) existing.remove();

    const ov = document.createElement('div');
    ov.id = 'shell3d-overlay';
    ov.setAttribute('role', 'dialog');
    ov.setAttribute('aria-modal', 'true');
    ov.setAttribute('aria-label', `${name} 3D cabinet showcase`);
    ov.style.cssText = 'position:fixed;inset:0;z-index:900;background:rgba(6,8,14,0.88);backdrop-filter:blur(8px);display:grid;place-items:center;padding:1rem;';

    const card = document.createElement('div');
    card.style.cssText = 'width:min(100%,640px);border-radius:16px;border:2px solid rgba(255,255,255,0.22);background:#0d1118;overflow:hidden;box-shadow:0 28px 64px rgba(0,0,0,0.75);';

    const bar = document.createElement('div');
    bar.style.cssText = 'display:flex;align-items:center;justify-content:space-between;gap:0.6rem;padding:0.65rem 0.9rem;border-bottom:1px solid rgba(255,255,255,0.12);color:#f3f4f6;font:700 0.9rem ui-monospace,monospace;';
    bar.innerHTML = `<span>🧊 ${name} · ${shell.label || kind}</span>`;
    const closeBtn = document.createElement('button');
    closeBtn.type = 'button'; closeBtn.textContent = '✕ Close';
    closeBtn.style.cssText = 'padding:0.28rem 0.65rem;border-radius:6px;border:1px solid rgba(255,255,255,0.28);background:#1f2937;color:#f9fafb;font:700 0.78rem ui-monospace,monospace;cursor:pointer;';
    bar.appendChild(closeBtn);

    const stage = document.createElement('div');
    stage.style.cssText = 'position:relative;width:100%;height:380px;background:#090c12;';
    const hint = document.createElement('div');
    hint.textContent = 'Drag right-mouse (or toggle Rotate) to spin 360° · Scroll to zoom · R to reset · Esc to close';
    hint.style.cssText = 'padding:0.45rem 0.85rem;text-align:center;color:#9ca3af;font:600 0.74rem ui-monospace,monospace;border-top:1px solid rgba(255,255,255,0.08);';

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

        if (kind === 'tabletop') {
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
            ctx.scene.render();
            raf = requestAnimationFrame(loop);
        };
        raf = requestAnimationFrame(loop);
    }).catch(() => {
        stage.innerHTML = '<p style="padding:2rem;text-align:center;color:#9ca3af;">3D WebGL unavailable in this browser.</p>';
    });
}
