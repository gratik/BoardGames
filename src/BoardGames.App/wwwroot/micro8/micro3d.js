// Six distinct, realistic, rotatable 3D Babylon.js PBR home microcomputer models (B-537..B-541).
// Reuses createEMScene (HDR studio reflections, ACES tone mapping, tangent-space PBR normal/roughness maps, PCF shadows, R/V/Rotate).
import { createEMScene } from '../electromech/em3d-utils.js';

function addKeyRows(B, scene, mat, box, startX, endX, startZ, rows, y, keyMat, keyH = 0.14, specialFn = null) {
    const stepZ = 0.34;
    for (let r = 0; r < rows; r++) {
        const cols = 11 - (r === 0 ? 0 : r === rows - 1 ? 3 : 0);
        const span = endX - startX;
        const stepX = span / Math.max(1, cols - 1);
        for (let c = 0; c < cols; c++) {
            const x = startX + c * stepX;
            const z = startZ + r * stepZ;
            const m = specialFn ? specialFn(r, c, keyMat) : keyMat;
            box(`k-${r}-${c}`, Math.min(0.28, stepX * 0.8), keyH, 0.24, x, y, z, m);
        }
    }
}

export async function mountMicro3D(container, systemId, screenSrc = null) {
    const views = [
        { name: 'Desk 3/4', alpha: -Math.PI / 2 + 0.56, beta: 1.12, radius: 13.0, targetY: 0.75, targetZ: 0.0 },
        { name: 'Keyboard Close', alpha: -Math.PI / 2 + 0.12, beta: 0.72, radius: 9.2, targetY: -0.2, targetZ: -1.1 },
        { name: 'Rear Ports', alpha: Math.PI / 2 - 0.32, beta: 1.16, radius: 13.2, targetY: 0.7, targetZ: 0.2 },
    ];

    const ctx = await createEMScene(container, views, [0.035, 0.04, 0.06]);
    const { B, scene, mat, box, cyl } = ctx;
    ctx.addGround?.(-1.25, 32);

    // Subtle desk mat underneath the computer + monitor setup
    box('felt-deskmat', 11.4, 0.06, 7.6, 0, -1.21, 0.1, mat('felt-desk', '#1b1f27'));

    const mBlack = mat('iron-dark', '#181a1f');
    const mSilver = mat('chrome-strip', '#cbd5e1');
    const mLed = mat('led-red', '#ef4444', { emissive: '#ef4444' });

    let monColor = '#27272a';
    let scrFallback = '#081812';
    let monW = 4.6;
    let monH = 3.8;
    let monX = 0;

    if (systemId === 'bbc') {
        // BBC Micro Model B (1981): cream wedge + dark recessed strip + iconic RED f0-f9 function keys!
        const mCream = mat('plastic-cream', '#dfd4bc');
        const mKey = mat('iron-key', '#272421');
        const mRed = mat('btn-bbc-red', '#b91c1c');
        const wedge = box('bbc-base', 5.8, 0.62, 3.8, 0, -0.88, -1.35, mCream);
        ctx.castShadow?.(wedge);
        box('bbc-rear-hump', 5.8, 0.42, 1.5, 0, -0.5, -0.22, mCream);
        box('bbc-key-well', 5.3, 0.1, 2.0, 0, -0.56, -1.85, mBlack);
        addKeyRows(B, scene, mat, box, -2.35, 2.35, -2.45, 4, -0.45, mKey, 0.14);
        // Iconic row of 10 bright red function keys along top edge
        for (let i = 0; i < 10; i++) {
            box(`bbc-f-${i}`, 0.34, 0.16, 0.24, -1.85 + i * 0.41, -0.31, -0.68, mRed);
        }
        // Spacebar & power LED
        box('bbc-space', 2.4, 0.14, 0.24, 0, -0.45, -1.08, mKey);
        const led = B.MeshBuilder.CreateSphere('bbc-led', { diameter: 0.11 }, scene);
        led.position.set(2.45, -0.55, -0.8); led.material = mLed;
        monColor = '#2b2623'; scrFallback = '#06140f';
    } else if (systemId === 'oric') {
        // Oric Atmos (1984): sleek crimson-red upper deck & satin-black base!
        const mCrimson = mat('plastic-atmos', '#dc2626');
        const base = box('oric-base', 4.6, 0.56, 2.7, 0, -0.92, -1.35, mBlack);
        ctx.castShadow?.(base);
        box('oric-top', 4.55, 0.26, 1.1, 0, -0.54, -0.56, mCrimson);
        box('oric-side-l', 0.26, 0.24, 2.68, -2.16, -0.58, -1.35, mCrimson);
        box('oric-side-r', 0.26, 0.24, 2.68, 2.16, -0.58, -1.35, mCrimson);
        addKeyRows(B, scene, mat, box, -1.82, 1.82, -2.18, 4, -0.58, mBlack, 0.14);
        box('oric-space', 1.9, 0.14, 0.22, 0, -0.58, -0.98, mBlack);
        monColor = '#18181b'; scrFallback = '#110b1c';
    } else if (systemId === 'spectrum') {
        // ZX Spectrum 48K (1982): tiny matte charcoal wedge + iconic 4-stripe RAINBOW slash + rubber keys!
        const mRubber = mat('felt-rubber', '#475569');
        const body = box('spec-body', 3.9, 0.44, 2.5, 0, -0.96, -1.35, mBlack);
        ctx.castShadow?.(body);
        box('spec-upper', 3.9, 0.16, 0.65, 0, -0.68, -0.45, mBlack);
        // Classic 4-stripe diagonal rainbow corner emblem (red, yellow, green, cyan)
        ['#ef4444', '#facc15', '#22c55e', '#06b6d4'].forEach((hex, idx) => {
            const stripe = box(`spec-rb-${idx}`, 0.16, 0.04, 0.72, 1.18 + idx * 0.17, -0.59, -0.45, mat(`rb-${idx}`, hex));
            stripe.rotation.y = 0.42;
        });
        addKeyRows(B, scene, mat, box, -1.56, 1.56, -2.12, 4, -0.68, mRubber, 0.10);
        monColor = '#1e293b'; scrFallback = '#081224';
    } else if (systemId === 'atari800xl') {
        // Atari 800XL (1983): two-tone putty-cream & espresso-brown ribbed rear + brushed silver console strip!
        const mPutty = mat('plastic-putty', '#d6cbb5');
        const mBrown = mat('wood-espresso', '#3b2416');
        const body = box('xl-body', 5.4, 0.56, 3.2, 0, -0.90, -1.35, mPutty);
        ctx.castShadow?.(body);
        // Iconic espresso-brown ribbed top rear deck + brushed silver strip
        box('xl-rear-brown', 5.38, 0.28, 1.25, 0, -0.54, -0.38, mBrown);
        box('xl-silver-bar', 5.36, 0.09, 0.34, 0, -0.40, -1.04, mSilver);
        for (let i = 0; i < 4; i++) {
            box(`xl-fn-${i}`, 0.28, 0.1, 0.18, 1.2 + i * 0.36, -0.34, -1.04, mSilver);
        }
        addKeyRows(B, scene, mat, box, -2.1, 1.85, -2.35, 4, -0.55, mBrown, 0.14);
        box('xl-space', 2.2, 0.14, 0.22, -0.1, -0.55, -1.18, mBrown);
        monColor = '#2e2118'; scrFallback = '#170f06';
    } else if (systemId === 'c64') {
        // Commodore 64 (1982): thick rounded taupe "breadbin" wedge + chunky dark brown keys + classic 1702 CRT!
        const mTaupe = mat('plastic-breadbin', '#b8a993');
        const mDarkBr = mat('wood-c64-key', '#332419');
        const mFunc = mat('plastic-c64-fn', '#6e6357');
        const body = box('c64-body', 5.4, 0.78, 3.0, 0, -0.80, -1.35, mTaupe);
        ctx.castShadow?.(body);
        box('c64-lip', 5.38, 0.18, 0.55, 0, -0.38, -0.12, mTaupe);
        addKeyRows(B, scene, mat, box, -2.15, 1.55, -2.25, 4, -0.34, mDarkBr, 0.16);
        for (let i = 0; i < 4; i++) {
            box(`c64-f-${i}`, 0.36, 0.16, 0.28, 2.05, -0.34, -2.12 + i * 0.42, mFunc);
        }
        box('c64-space', 2.2, 0.16, 0.24, -0.3, -0.34, -1.06, mDarkBr);
        const led = B.MeshBuilder.CreateSphere('c64-led', { diameter: 0.13 }, scene);
        led.position.set(2.25, -0.36, -0.35); led.material = mLed;
        monColor = '#bfb19a'; scrFallback = '#191642';
    } else {
        // Amstrad CPC 464 (1984): wide dark slab + built-in right-side cassette deck + RGB primary keycaps + GT65 green CRT!
        const mSlab = mat('iron-cpc', '#26292e');
        const body = box('cpc-body', 6.4, 0.54, 2.9, 0, -0.92, -1.35, mSlab);
        ctx.castShadow?.(body);
        // Built-in cassette deck bay on right wing
        box('cpc-tape', 1.65, 0.18, 1.9, 2.15, -0.60, -1.25, mBlack);
        box('cpc-tape-win', 1.15, 0.06, 0.72, 2.15, -0.50, -1.15, mat('glass-tape', '#334155'));
        ['#ef4444', '#22c55e', '#3b82f6'].forEach((hex, idx) => {
            box(`cpc-tbtn-${idx}`, 0.24, 0.14, 0.26, 1.7 + idx * 0.34, -0.50, -1.96, mat(`tb-${idx}`, hex));
        });
        // Iconic primary-coloured special keycaps across left keyboard
        const mKey = mat('iron-cpc-k', '#3f444c');
        const mBlue = mat('btn-cpc-b', '#2563eb');
        const mGreen = mat('btn-cpc-g', '#16a34a');
        const mRed = mat('btn-cpc-r', '#dc2626');
        addKeyRows(B, scene, mat, box, -2.75, 0.92, -2.25, 4, -0.58, mKey, 0.14, (r, c, def) => {
            if (c === 0) return mBlue;
            if (c === 10) return mGreen;
            if (r === 0 && c >= 8) return mRed;
            return def;
        });
        box('cpc-space', 2.0, 0.14, 0.22, -0.85, -0.58, -1.06, mKey);
        monColor = '#2b2e33'; scrFallback = '#041a0d';
    }

    // Matching period CRT monitor perched directly behind the microcomputer
    const mon = box('crt-body', monW, monH, 3.1, monX, 1.05, 1.95, mat('plastic-crt', monColor));
    ctx.castShadow?.(mon);
    box('crt-stand', monW * 0.62, 0.38, 2.1, monX, -1.0, 1.9, mBlack);
    box('crt-bezel', monW - 0.55, monH - 0.72, 0.2, monX, 1.15, 0.38, mBlack);
    const scr = box('crt-screen', monW - 0.95, monH - 1.12, 0.08, monX, 1.15, 0.28, mat('glass-scr', scrFallback, { emissive: scrFallback }));
    if (screenSrc) {
        try {
            const tex = new B.Texture(screenSrc, scene);
            const sm = new B.StandardMaterial('crt-live-tex', scene);
            sm.emissiveTexture = tex;
            sm.diffuseTexture = tex;
            sm.disableLighting = true;
            scr.material = sm;
        } catch { /* fallback to solid phosphor tint */ }
    }
    // Monitor power LED
    const mled = B.MeshBuilder.CreateSphere('crt-led', { diameter: 0.12 }, scene);
    mled.position.set(monX + monW * 0.34, -0.45, 0.32);
    mled.material = mLed;

    // Gentle idle animation loop so orbit/zoom stay silky-smooth
    let raf = null;
    const loop = () => {
        scene.render();
        raf = requestAnimationFrame(loop);
    };
    raf = requestAnimationFrame(loop);

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        resetCamera() { ctx.resetCamera(); },
        dispose() {
            if (raf) cancelAnimationFrame(raf);
            ctx.dispose();
        },
    };
}
