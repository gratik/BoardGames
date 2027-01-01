// Shared PBR + Studio HDR + Interactive Orbit helper for all 35 standalone 3D Babylon.js cabinets.
import { createStudioEnvironment } from '../js/board3d/environment.js';
import { drawWoodGrain, drawNoise, buildMapsFromCanvas } from '../js/board3d/materials.js';

export function loadBabylon() {
    if (window.BABYLON) return Promise.resolve(window.BABYLON);
    return new Promise((resolve, reject) => {
        const s = document.createElement('script');
        s.src = '/lib/babylonjs/babylon.js';
        s.async = true;
        s.onload = () => (window.BABYLON ? resolve(window.BABYLON) : reject(new Error('Babylon missing')));
        s.onerror = () => reject(new Error('Failed to load Babylon'));
        document.head.appendChild(s);
    });
}

function makeProceduralTex(B, scene, key, size, drawFn, cache, mapOpts = null) {
    if (cache[key]) return cache[key];
    const dt = new B.DynamicTexture(`tex-${key}`, { width: size, height: size }, scene, true);
    const ctx = dt.getContext();
    drawFn(ctx, size);
    dt.update();
    const entry = { albedo: dt, normal: null, rough: null };
    if (mapOpts && typeof buildMapsFromCanvas === 'function') {
        try {
            const maps = buildMapsFromCanvas(B, scene, key, ctx, size, mapOpts);
            entry.normal = maps.normalTex;
            entry.rough = maps.roughTex;
        } catch { /* fallback to albedo only */ }
    }
    cache[key] = entry;
    return entry;
}

/** Classifies a semantic material name into calibrated real-world PBR parameters. */
function pbrProfile(name, hex) {
    const n = String(name || '').toLowerCase();
    if (/copper/.test(n)) return { metal: 0.90, rough: 0.30, coat: 0.22, tex: 'copper' };
    if (/brass|gold|bell|coin|hub|tick/.test(n)) return { metal: 0.92, rough: 0.24, coat: 0.25, tex: 'brass' };
    if (/aluminum|aluminium|bezel/.test(n)) return { metal: 0.86, rough: 0.28, coat: 0.18, tex: 'aluminum' };
    if (/knurl/.test(n)) return { metal: 0.90, rough: 0.28, coat: 0.20, tex: 'knurled' };
    if (/marble|vein/.test(n)) return { metal: 0.04, rough: 0.18, coat: 0.80, tex: 'marble' };
    if (/slate|stone|granite/.test(n)) return { metal: 0.04, rough: 0.62, coat: 0.14, tex: 'slate' };
    if (/leather/.test(n)) return { metal: 0.02, rough: 0.68, coat: 0.18, tex: 'leather' };
    if (/parchment|paper/.test(n)) return { metal: 0.0, rough: 0.90, coat: 0.0, tex: 'parchment' };
    if (/rubber|grip/.test(n)) return { metal: 0.0, rough: 0.86, coat: 0.05, tex: null };
    if (/bakelite/.test(n)) return { metal: 0.04, rough: 0.16, coat: 0.92, tex: null };
    if (/cork/.test(n)) return { metal: 0.0, rough: 0.88, coat: 0.0, tex: 'cork' };
    if (/linen|quilt|woven/.test(n)) return { metal: 0.0, rough: 0.92, coat: 0.0, tex: 'linen' };
    if (/frosted/.test(n)) return { metal: 0.05, rough: 0.42, coat: 0.65, tex: null, alpha: 0.58 };
    if (/chrome|silver|iron|steel|rail|prong/.test(n)) return { metal: 0.88, rough: 0.22, coat: 0.2, tex: null };
    if (/wood|oak|walnut|rim|tub|frame|column|trim|floor|shell|table|counter/.test(n) && !/felt|baize|water/.test(n)) {
        return { metal: 0.0, rough: 0.42, coat: 0.55, tex: 'wood', baseHex: hex };
    }
    if (/felt|baize|turf|carpet|cloth|plush/.test(n)) return { metal: 0.0, rough: 0.92, coat: 0.0, tex: 'felt', baseHex: hex };
    if (/porcelain|ceramic|ivory|pearl|balloon|duck/.test(n)) return { metal: 0.04, rough: 0.20, coat: 0.85, tex: null };
    if (/water|glass|acrylic|mirror|window/.test(n)) return { metal: 0.08, rough: 0.08, coat: 1.0, tex: null };
    return { metal: 0.06, rough: 0.48, coat: 0.15, tex: null };
}

export async function createEMScene(container, views, clearHex = [0.08, 0.04, 0.02]) {
    const B = await loadBabylon();
    // Dispose any lingering previous engine on rapid shelf switches to avoid WebGL context-limit warnings (B-043).
    if (window.__bgActiveEmEngine && typeof window.__bgActiveEmEngine.dispose === 'function') {
        try { window.__bgActiveEmEngine.dispose(); } catch { /* already disposed */ }
        window.__bgActiveEmEngine = null;
    }
    const glCanvas = document.createElement('canvas');
    glCanvas.className = 'claw3d-canvas';
    glCanvas.setAttribute('aria-label', 'Interactive 3D cabinet (drag to rotate, scroll to zoom, R to reset)');
    container.prepend(glCanvas);

    // Subtle floating orbit control pill (toggle left-drag rotation + R reset) so clicking games never conflicts.
    const orbitHud = document.createElement('div');
    orbitHud.className = 'em3d-orbit-hud';
    orbitHud.style.cssText = 'position:absolute;top:8px;right:8px;z-index:4;display:flex;gap:4px;pointer-events:auto;';
    const orbitBtn = document.createElement('button');
    orbitBtn.type = 'button';
    orbitBtn.textContent = '🔄 Rotate';
    orbitBtn.title = 'Toggle left-drag 3D cabinet rotation (right-drag always rotates)';
    orbitBtn.style.cssText = 'padding:3px 8px;border-radius:6px;border:1px solid rgba(255,255,255,0.3);background:rgba(10,14,22,0.72);color:#e2e8f0;font:700 11px ui-monospace,monospace;cursor:pointer;';
    const resetBtn = document.createElement('button');
    resetBtn.type = 'button';
    resetBtn.textContent = '⟲';
    resetBtn.title = 'Reset camera view (R)';
    resetBtn.style.cssText = 'padding:3px 7px;border-radius:6px;border:1px solid rgba(255,255,255,0.3);background:rgba(10,14,22,0.72);color:#e2e8f0;font:700 11px ui-monospace,monospace;cursor:pointer;';
    orbitHud.append(orbitBtn, resetBtn);
    if (getComputedStyle(container).position === 'static') container.style.position = 'relative';
    container.appendChild(orbitHud);

    const engine = new B.Engine(glCanvas, true, { preserveDrawingBuffer: true, stencil: false, antialias: true });
    window.__bgActiveEmEngine = engine;
    const scene = new B.Scene(engine);
    scene.clearColor = new B.Color4(clearHex[0], clearHex[1], clearHex[2], 1);

    // WebGL context-loss recovery notice (B-437) + active scene telemetry probe (B-439).
    const onCtxLost = (ev) => {
        ev.preventDefault();
        const toast = document.createElement('div');
        toast.setAttribute('role', 'alert');
        toast.style.cssText = 'position:absolute;bottom:10px;left:50%;transform:translateX(-50%);z-index:20;padding:6px 12px;border-radius:8px;background:#7f1d1d;color:#fef2f2;font:700 12px ui-monospace,monospace;';
        toast.textContent = '3D graphics context paused — tap R or reload for full view.';
        container.appendChild(toast);
    };
    glCanvas.addEventListener('webglcontextlost', onCtxLost, { once: true });
    window.bgBoard3dCaps = Object.assign(window.bgBoard3dCaps || {}, {
        lastScene: () => ({
            meshes: scene.meshes?.length ?? 0,
            materials: scene.materials?.length ?? 0,
            textures: scene.textures?.length ?? 0,
            drawCalls: scene.getEngine?.()?.getRenderWidth?.() ?? 0,
        }),
    });

    const isSoftware = /swiftshader|llvmpipe|software/i.test(engine.getGlInfo?.().renderer || '');
    const usePbr = !isSoftware && typeof B.PBRMaterial === 'function';

    // Procedural studio HDR reflections + ACES Filmic tone mapping (shared with board3d!).
    let studioEnv = null;
    if (usePbr) {
        try {
            studioEnv = createStudioEnvironment(B, scene, { floatTex: false }, 64, 'warm');
            scene.environmentTexture = studioEnv;
            scene.environmentIntensity = 0.78;
        } catch { studioEnv = null; }
        if (scene.imageProcessingConfiguration) {
            const ipc = scene.imageProcessingConfiguration;
            ipc.isEnabled = true;
            ipc.toneMappingEnabled = true;
            ipc.toneMappingType = B.ImageProcessingConfiguration.TONEMAPPING_ACES;
            ipc.exposure = 1.06;
            ipc.contrast = 1.08;
        }
    }

    const cam = new B.ArcRotateCamera('emcam', views[0].alpha, views[0].beta, views[0].radius, new B.Vector3(0, views[0].targetY, views[0].targetZ), scene);
    cam.fov = 0.62;
    cam.minZ = 0.2;
    cam.lowerBetaLimit = 0.14;
    cam.upperBetaLimit = Math.PI * 0.49;
    cam.lowerRadiusLimit = Math.max(4, views[0].radius * 0.55);
    cam.upperRadiusLimit = views[0].radius * 1.75;
    cam.wheelPrecision = 24;
    cam.pinchPrecision = 48; // tuned two-finger touch pinch zoom (B-017)
    cam.inertia = 0.86;
    cam.panningSensibility = 0;

    // Polite ARIA live announcement element when cycling camera presets (B-028).
    const liveAnnounce = document.createElement('span');
    liveAnnounce.setAttribute('role', 'status');
    liveAnnounce.setAttribute('aria-live', 'polite');
    liveAnnounce.style.cssText = 'position:absolute;width:1px;height:1px;overflow:hidden;clip:rect(0,0,0,0);white-space:nowrap;';
    container.appendChild(liveAnnounce);

    // Default: right-click (button 2) or middle-click (button 1) orbits; Orbit toggle enables left-click drag.
    cam.attachControl(glCanvas, false);
    const ptrInput = cam.inputs.attached.pointers;
    if (ptrInput) ptrInput.buttons = [2, 1];
    let orbitMode = false;
    const syncOrbitBtn = () => {
        if (ptrInput) ptrInput.buttons = orbitMode ? [0, 1, 2] : [2, 1];
        orbitBtn.style.background = orbitMode ? 'rgba(14,165,233,0.92)' : 'rgba(10,14,22,0.72)';
        orbitBtn.style.color = orbitMode ? '#04101c' : '#e2e8f0';
    };
    orbitBtn.addEventListener('click', (e) => { e.stopPropagation(); orbitMode = !orbitMode; syncOrbitBtn(); });

    const hemi = new B.HemisphericLight('hemi', new B.Vector3(0, 1, 0), scene);
    hemi.intensity = usePbr ? 0.48 : 0.90;
    hemi.groundColor = new B.Color3(0.42, 0.28, 0.18);
    const key = new B.DirectionalLight('key', new B.Vector3(-0.32, -1, 0.42), scene);
    key.position = new B.Vector3(4, 10, -6);
    key.intensity = usePbr ? 1.15 : 0.72;
    const rim = new B.DirectionalLight('rim', new B.Vector3(0.35, -0.5, -0.78), scene);
    rim.position = new B.Vector3(-5, 6, 8);
    const highContrast = typeof window !== 'undefined' && window.matchMedia?.('(prefers-contrast: more)')?.matches;
    rim.intensity = (usePbr ? 0.45 : 0.25) * (highContrast ? 1.85 : 1); // B-046

    const setLightRig = (preset = 'warm-arcade') => {
        const rigs = {
            'warm-arcade': { hemi: 0.48, key: 1.15, rim: 0.45, ground: [0.42, 0.28, 0.18], clear: [0.08, 0.04, 0.02] },
            'observatory-cool': { hemi: 0.36, key: 0.95, rim: 0.62, ground: [0.10, 0.14, 0.28], clear: [0.02, 0.03, 0.08] },
            'daylight-garden': { hemi: 0.78, key: 1.25, rim: 0.32, ground: [0.22, 0.32, 0.18], clear: [0.58, 0.74, 0.92] },
            'noir-crt': { hemi: 0.22, key: 0.78, rim: 0.85, ground: [0.08, 0.12, 0.10], clear: [0.03, 0.04, 0.06] },
        };
        const r = rigs[preset] || rigs['warm-arcade'];
        hemi.intensity = usePbr ? r.hemi : r.hemi + 0.32;
        hemi.groundColor = new B.Color3(...r.ground);
        key.intensity = r.key;
        rim.intensity = r.rim * (highContrast ? 1.85 : 1);
        scene.clearColor = new B.Color4(r.clear[0], r.clear[1], r.clear[2], 1);
    };

    // Optional soft PCF shadow generator on hardware GPUs for crisp grounded contact shading (#294).
    let shadowGen = null;
    if (usePbr && typeof B.ShadowGenerator === 'function') {
        try {
            shadowGen = new B.ShadowGenerator(1024, key);
            shadowGen.usePercentageCloserFiltering = true;
            shadowGen.filteringQuality = B.ShadowGenerator.QUALITY_MEDIUM;
            shadowGen.setDarkness(0.35);
        } catch { shadowGen = null; }
    }

    const addGround = (y = -1.6, size = 28) => {
        const g = B.MeshBuilder.CreateGround('studio-ground', { width: size, height: size }, scene);
        g.position.y = y;
        const gm = usePbr ? new B.PBRMaterial('ground-mat', scene) : new B.StandardMaterial('ground-mat', scene);
        if (usePbr) { gm.albedoColor = new B.Color3(0.06, 0.055, 0.05); gm.metallic = 0.05; gm.roughness = 0.88; }
        else { gm.diffuseColor = new B.Color3(0.06, 0.055, 0.05); }
        g.material = gm;
        g.receiveShadows = !!shadowGen;
        return g;
    };

    const texCache = {};

    const mat = (name, hex, opts = {}) => {
        if (usePbr) {
            const p = pbrProfile(name, hex);
            const m = new B.PBRMaterial(name, scene);
            m.albedoColor = B.Color3.FromHexString(hex);
            m.metallic = opts.metal ?? p.metal;
            m.roughness = opts.rough ?? p.rough;
            if (p.coat > 0 && m.clearCoat) {
                m.clearCoat.isEnabled = true;
                m.clearCoat.intensity = opts.coat ?? p.coat;
                m.clearCoat.roughness = Math.max(0.08, p.rough * 0.35);
            }
            if (p.tex === 'wood') {
                const maps = makeProceduralTex(B, scene, `wood-${hex}`, 256, (c, sz) => {
                    drawWoodGrain(c, sz, hex, '#2b1608', hex.charCodeAt(1) * 13 + 7, 72);
                }, texCache, { strength: 1.5, minRough: 0.30, maxRough: 0.56, invertRough: true, maxAniso: 4 });
                m.albedoTexture = maps.albedo;
                if (maps.normal) { m.bumpTexture = maps.normal; m.bumpTexture.level = 0.65; }
                if (maps.rough) { m.metallicTexture = maps.rough; m.useRoughnessFromMetallicTextureGreen = true; m.useRoughnessFromMetallicTextureAlpha = false; }
            } else if (p.tex === 'felt') {
                const maps = makeProceduralTex(B, scene, `felt-${hex}`, 256, (c, sz) => {
                    drawNoise(c, sz, hex, '#000000', hex.charCodeAt(2) * 17 + 3, 2800, 0.08);
                }, texCache, { strength: 1.9, minRough: 0.84, maxRough: 0.98, maxAniso: 4 });
                m.albedoTexture = maps.albedo;
                if (maps.normal) { m.bumpTexture = maps.normal; m.bumpTexture.level = 0.55; }
            } else if (p.tex === 'brass') {
                const maps = makeProceduralTex(B, scene, `brass-${hex}`, 256, (c, sz) => {
                    c.fillStyle = hex; c.fillRect(0, 0, sz, sz);
                    for (let y = 0; y < sz; y += 2) {
                        const a = 0.03 + (((y * 29) % 10) / 160);
                        c.fillStyle = y % 4 === 0 ? `rgba(255,248,220,${a})` : `rgba(80,55,15,${a})`;
                        c.fillRect(0, y, sz, 1);
                    }
                }, texCache, { strength: 0.9, minRough: 0.16, maxRough: 0.34, maxAniso: 4 });
                m.albedoTexture = maps.albedo;
                if (maps.normal) { m.bumpTexture = maps.normal; m.bumpTexture.level = 0.32; }
            } else if (p.tex === 'slate') {
                const maps = makeProceduralTex(B, scene, `slate-${hex}`, 256, (c, sz) => {
                    drawNoise(c, sz, hex, '#111827', hex.charCodeAt(1) * 19 + 5, 3200, 0.10);
                }, texCache, { strength: 2.1, minRough: 0.52, maxRough: 0.78, maxAniso: 4 });
                m.albedoTexture = maps.albedo;
                if (maps.normal) { m.bumpTexture = maps.normal; m.bumpTexture.level = 0.72; }
            } else if (p.tex === 'knurled') {
                const maps = makeProceduralTex(B, scene, `knurled-${hex}`, 128, (c, sz) => {
                    c.fillStyle = hex; c.fillRect(0, 0, sz, sz);
                    c.strokeStyle = 'rgba(0,0,0,0.35)'; c.lineWidth = 2;
                    for (let i = -sz; i < sz * 2; i += 8) {
                        c.beginPath(); c.moveTo(i, 0); c.lineTo(i + sz, sz); c.stroke();
                        c.beginPath(); c.moveTo(i + sz, 0); c.lineTo(i, sz); c.stroke();
                    }
                }, texCache, { strength: 2.4, minRough: 0.18, maxRough: 0.42, maxAniso: 4 });
                m.albedoTexture = maps.albedo;
                if (maps.normal) { m.bumpTexture = maps.normal; m.bumpTexture.level = 0.85; }
            } else if (p.tex === 'copper' || p.tex === 'leather' || p.tex === 'parchment' || p.tex === 'cork' || p.tex === 'linen') {
                const str = { copper: 1.6, leather: 1.9, parchment: 1.1, cork: 2.3, linen: 1.7 }[p.tex];
                const maps = makeProceduralTex(B, scene, `${p.tex}-${hex}`, 128, (c, sz) => {
                    drawNoise(c, sz, hex, p.tex === 'parchment' ? '#8c7355' : '#1f1610', p.tex.charCodeAt(0) * 11, 2000, 0.12);
                    if (p.tex === 'linen') {
                        c.fillStyle = 'rgba(255,255,255,0.06)';
                        for (let i = 0; i < sz; i += 6) { c.fillRect(i, 0, 2, sz); c.fillRect(0, i, sz, 2); }
                    }
                }, texCache, { strength: str, minRough: p.tex === 'copper' ? 0.22 : 0.65, maxRough: p.tex === 'copper' ? 0.46 : 0.96, maxAniso: 4 });
                m.albedoTexture = maps.albedo;
                if (maps.normal) { m.bumpTexture = maps.normal; m.bumpTexture.level = 0.6; }
            } else if (p.tex === 'marble' || p.tex === 'aluminum') {
                const maps = makeProceduralTex(B, scene, `${p.tex}-${hex}`, 128, (c, sz) => {
                    c.fillStyle = hex; c.fillRect(0, 0, sz, sz);
                    for (let i = 0; i < 16; i++) {
                        c.strokeStyle = p.tex === 'marble' ? 'rgba(90,90,100,0.22)' : 'rgba(255,255,255,0.09)';
                        c.lineWidth = p.tex === 'marble' ? 2 : 1;
                        c.beginPath(); c.moveTo(0, i * 8); c.bezierCurveTo(sz * 0.3, i * 8 + (i % 2 ? 12 : -12), sz * 0.7, i * 8 - 8, sz, i * 8); c.stroke();
                    }
                }, texCache, { strength: 0.9, minRough: 0.14, maxRough: 0.36, maxAniso: 4 });
                m.albedoTexture = maps.albedo;
                if (maps.normal) { m.bumpTexture = maps.normal; m.bumpTexture.level = 0.35; }
            }
            if (p.alpha !== undefined) m.alpha = opts.alpha ?? p.alpha;
            if (opts.emissive) {
                m.emissiveColor = B.Color3.FromHexString(opts.emissive);
                m.emissiveIntensity = 0.78;
            }
            return m;
        }
        const m = new B.StandardMaterial(name, scene);
        m.diffuseColor = B.Color3.FromHexString(hex);
        m.specularColor = opts.spec ? B.Color3.FromHexString(opts.spec) : new B.Color3(0.35, 0.3, 0.22);
        m.specularPower = opts.pow ?? 36;
        if (opts.emissive) m.emissiveColor = B.Color3.FromHexString(opts.emissive);
        return m;
    };

    const box = (n, w, h, d, x, y, z, m, parent = null) => {
        const mesh = B.MeshBuilder.CreateBox(n, { width: w, height: h, depth: d }, scene);
        mesh.position.set(x, y, z);
        mesh.material = m;
        if (parent) mesh.parent = parent;
        return mesh;
    };

    const cyl = (n, diameter, height, x, y, z, m, parent = null, tess = 20) => {
        const mesh = B.MeshBuilder.CreateCylinder(n, { diameter, height, tessellation: tess }, scene);
        mesh.position.set(x, y, z);
        mesh.material = m;
        if (parent) mesh.parent = parent;
        return mesh;
    };

    const onResize = () => engine.resize();
    window.addEventListener('resize', onResize);

    let viewIdx = 0;
    let lerpRaf = null;
    const reducedMotion = () => typeof window !== 'undefined' && window.matchMedia?.('(prefers-reduced-motion: reduce)')?.matches;
    const applyView = (instant = false) => {
        const v = views[viewIdx];
        if (lerpRaf) { cancelAnimationFrame(lerpRaf); lerpRaf = null; }
        liveAnnounce.textContent = `Camera view: ${v.name}`;
        if (instant || reducedMotion()) {
            cam.setTarget(new B.Vector3(0, v.targetY, v.targetZ));
            cam.alpha = v.alpha;
            cam.beta = v.beta;
            cam.radius = v.radius;
            cam.getViewMatrix(true);
            scene.render();
            return;
        }
        const a0 = cam.alpha, b0 = cam.beta, r0 = cam.radius;
        const ty0 = cam.target.y, tz0 = cam.target.z;
        const t0 = performance.now(), dur = 320;
        const step = (now) => {
            const p = Math.min(1, (now - t0) / dur);
            const e = 1 - (1 - p) * (1 - p);
            cam.setTarget(new B.Vector3(0, ty0 + (v.targetY - ty0) * e, tz0 + (v.targetZ - tz0) * e));
            cam.alpha = a0 + (v.alpha - a0) * e;
            cam.beta = b0 + (v.beta - b0) * e;
            cam.radius = r0 + (v.radius - r0) * e;
            scene.render();
            if (p < 1) lerpRaf = requestAnimationFrame(step);
            else lerpRaf = null;
        };
        lerpRaf = requestAnimationFrame(step);
    };
    resetBtn.addEventListener('click', (e) => { e.stopPropagation(); applyView(false); });
    const onDblClick = () => applyView(false);
    glCanvas.addEventListener('dblclick', onDblClick);
    const onKey = (e) => {
        if (e.target?.closest?.('input,textarea,select')) return;
        const k = e.key?.toLowerCase();
        if (k === 'r' && !e.ctrlKey && !e.metaKey) applyView(false);
        // Shift+Arrows keyboard-only 3D cabinet rotation (B-027).
        if (e.shiftKey) {
            if (k === 'arrowleft') { cam.alpha -= 0.14; scene.render(); }
            else if (k === 'arrowright') { cam.alpha += 0.14; scene.render(); }
            else if (k === 'arrowup') { cam.beta = Math.max(cam.lowerBetaLimit, cam.beta - 0.1); scene.render(); }
            else if (k === 'arrowdown') { cam.beta = Math.min(cam.upperBetaLimit, cam.beta + 0.1); scene.render(); }
        }
    };
    window.addEventListener('keydown', onKey);
    // IntersectionObserver off-screen pause tracking (B-024).
    let inViewport = true;
    const io = typeof IntersectionObserver === 'function'
        ? new IntersectionObserver((entries) => { inViewport = entries[0]?.isIntersecting ?? true; })
        : null;
    io?.observe(container);
    applyView(true);

    const addStudioTable = (y = -1.6, w = 14, d = 10) => {
        const slab = box('studio-table', w, 0.5, d, 0, y - 0.25, 0, mat('wood-walnut-table', '#3b2414'));
        slab.receiveShadows = !!shadowGen;
        return slab;
    };

    const addBrassPlaque = (text, x = 0, y = 0, z = 0, w = 2.4, h = 0.55) => {
        const dt = new B.DynamicTexture(`plaque-${text}`, { width: 512, height: 128 }, scene, true);
        const c = dt.getContext();
        c.fillStyle = '#c89b3c'; c.fillRect(0, 0, 512, 128);
        c.strokeStyle = '#6b4f15'; c.lineWidth = 10; c.strokeRect(8, 8, 496, 112);
        c.fillStyle = '#1f1606'; c.font = 'bold 46px Georgia, serif';
        c.textAlign = 'center'; c.textBaseline = 'middle';
        c.fillText(String(text || ''), 256, 66);
        dt.update();
        const pm = new B.StandardMaterial(`plaque-mat-${text}`, scene);
        pm.diffuseTexture = dt;
        const p = B.MeshBuilder.CreateBox(`plaque-box-${text}`, { width: w, height: h, depth: 0.08 }, scene);
        p.position.set(x, y, z);
        p.material = pm;
        return p;
    };

    const addGlassCover = (name, w, h, d, x, y, z, alpha = 0.16) => {
        const gm = mat(`glass-${name}`, '#dbeafe', { metal: 0.08, rough: 0.06, coat: 1.0 });
        gm.alpha = alpha;
        const pane = box(name, w, h, d, x, y, z, gm);
        pane.isPickable = false;
        return pane;
    };

    const addLedBeacon = (name, hex, x, y, z, diameter = 0.22) => {
        const bulb = B.MeshBuilder.CreateSphere(name, { diameter, segments: 12 }, scene);
        bulb.position.set(x, y, z);
        bulb.material = mat(`led-${name}`, hex, { emissive: hex });
        return bulb;
    };

    const createCoinMesh = (name, diameter = 0.42, height = 0.05, hex = '#d97706') => {
        const coin = B.MeshBuilder.CreateCylinder(name, { diameter, height, tessellation: 24 }, scene);
        coin.material = mat(`coin-brass-${name}`, hex);
        return coin;
    };

    const addScrewCorners = (w, d, y, z = 0, parent = null) => {
        const screwMat = mat('brass-screw', '#c89b3c');
        const hw = w / 2 - 0.16, hd = d / 2 - 0.16;
        return [[-hw, -hd], [hw, -hd], [-hw, hd], [hw, hd]].map(([sx, sz], i) => {
            const s = cyl(`screw-${i}`, 0.12, 0.04, sx, y, z + sz, screwMat, parent, 10);
            return s;
        });
    };

    const addContactShadow = (diameter = 4.2, y = -1.58, alpha = 0.36) => {
        const disc = B.MeshBuilder.CreateDisc('contact-shadow', { radius: diameter / 2, tessellation: 32 }, scene);
        disc.rotation.x = Math.PI / 2;
        disc.position.y = y;
        const sm = new B.StandardMaterial('contact-shadow-mat', scene);
        sm.diffuseColor = new B.Color3(0, 0, 0);
        sm.specularColor = new B.Color3(0, 0, 0);
        sm.alpha = alpha;
        disc.material = sm;
        disc.isPickable = false;
        return disc;
    };

    const createPawnMesh = (name, hex = '#d4a64a') => {
        const pts = [new B.Vector3(0, 0, 0), new B.Vector3(0.32, 0, 0), new B.Vector3(0.28, 0.14, 0), new B.Vector3(0.14, 0.45, 0), new B.Vector3(0.22, 0.62, 0), new B.Vector3(0.18, 0.78, 0), new B.Vector3(0, 0.86, 0)];
        const m = B.MeshBuilder.CreateLathe(name, { shape: pts, tessellation: 20 }, scene);
        m.material = mat(`wood-pawn-${name}`, hex);
        return m;
    };

    const createSpurGear = (name, teeth = 12, radius = 0.8, height = 0.16, hex = '#c89b3c') => {
        const root = new B.TransformNode(name, scene);
        cyl(`${name}-hub`, radius * 1.75, height, 0, 0, 0, mat(`brass-gear-${name}`, hex), root, Math.max(16, teeth * 2));
        for (let i = 0; i < teeth; i++) {
            const a = (i / teeth) * Math.PI * 2;
            const t = box(`${name}-t-${i}`, 0.18, height * 0.92, 0.24, Math.cos(a) * radius * 0.96, 0, Math.sin(a) * radius * 0.96, mat(`brass-tooth-${name}`, hex), root);
            t.rotation.y = -a;
        }
        return root;
    };

    const createDialRing = (name, radius = 1.4, hex = '#1f2937') => {
        const dt = new B.DynamicTexture(`dial-${name}`, { width: 256, height: 256 }, scene, true);
        const c = dt.getContext();
        c.fillStyle = hex; c.fillRect(0, 0, 256, 256);
        c.strokeStyle = '#fde68a'; c.lineWidth = 4;
        for (let i = 0; i < 12; i++) {
            const a = (i / 12) * Math.PI * 2;
            c.beginPath(); c.moveTo(128 + Math.cos(a) * 96, 128 + Math.sin(a) * 96); c.lineTo(128 + Math.cos(a) * 118, 128 + Math.sin(a) * 118); c.stroke();
        }
        dt.update();
        const disc = B.MeshBuilder.CreateDisc(name, { radius, tessellation: 36 }, scene);
        const dm = new B.StandardMaterial(`dial-mat-${name}`, scene); dm.diffuseTexture = dt;
        disc.material = dm; disc.rotation.x = Math.PI / 2;
        return disc;
    };

    const createPrismMesh = (name, size = 1.0) => {
        const prism = B.MeshBuilder.CreateCylinder(name, { diameter: size, height: size * 1.4, tessellation: 3 }, scene);
        prism.material = mat(`glass-prism-${name}`, '#e0f2fe', { metal: 0.08, rough: 0.05, coat: 1.0 });
        prism.material.alpha = 0.55;
        return prism;
    };

    const createCoiledCord = (name, length = 3.0, radius = 0.06, hex = '#111827') => {
        const pts = [];
        for (let i = 0; i <= 40; i++) {
            const u = i / 40, ang = u * Math.PI * 10;
            pts.push(new B.Vector3(u * length, Math.sin(ang) * 0.14, Math.cos(ang) * 0.14));
        }
        const tube = B.MeshBuilder.CreateTube(name, { path: pts, radius, tessellation: 8 }, scene);
        tube.material = mat(`rubber-cord-${name}`, hex);
        return tube;
    };

    const addSkyboxDome = (topHex = '#0f172a', bottomHex = '#475569') => {
        const dome = B.MeshBuilder.CreateSphere('skybox-dome', { diameter: 60, sideOrientation: B.Mesh.BACKSIDE }, scene);
        const dt = new B.DynamicTexture('sky-grad', { width: 16, height: 128 }, scene, true);
        const c = dt.getContext();
        const g = c.createLinearGradient(0, 0, 0, 128);
        g.addColorStop(0, topHex); g.addColorStop(1, bottomHex);
        c.fillStyle = g; c.fillRect(0, 0, 16, 128); dt.update();
        const sm = new B.StandardMaterial('sky-dome-mat', scene);
        sm.emissiveTexture = dt; sm.disableLighting = true; dome.material = sm;
        return dome;
    };

    const addDustMotes = (count = 24, radius = 4.5) => {
        const motes = [];
        const mm = mat('dust-mote', '#fef3c7', { emissive: '#fde68a' });
        for (let i = 0; i < count; i++) {
            const s = B.MeshBuilder.CreateSphere(`mote-${i}`, { diameter: 0.04, segments: 4 }, scene);
            s.position.set(Math.sin(i * 2.1) * radius, (i % 6) * 0.65 - 1.2, Math.cos(i * 1.7) * radius);
            s.material = mm; s.isPickable = false; motes.push(s);
        }
        return motes;
    };

    let glowLayer = null;
    const enableGlow = (intensity = 0.35) => {
        if (!usePbr || typeof B.GlowLayer !== 'function') return null;
        try { glowLayer = glowLayer || new B.GlowLayer('em-glow', scene); glowLayer.intensity = intensity; return glowLayer; }
        catch { return null; }
    };

    let currentScale = 1;
    const adaptScaling = (fps) => {
        if (fps < 28 && currentScale < 1.5) { currentScale = 1.5; engine.setHardwareScalingLevel(currentScale); }
        else if (fps > 50 && currentScale > 1) { currentScale = 1; engine.setHardwareScalingLevel(currentScale); }
    };

    const setSnapshotMode = (on) => {
        // Optional snapshot rendering for static/idle frames on capable Babylon engines (B-022).
        if (typeof engine.snapshotRenderingMode === 'number' && typeof B.Constants?.SNAPSHOTRENDERING_STANDARD === 'number') {
            engine.snapshotRenderingMode = B.Constants.SNAPSHOTRENDERING_STANDARD;
            engine.snapshotRendering = Boolean(on);
        }
    };

    return {
        B, engine, scene, cam, mat, box, cyl, addGround, addStudioTable, addBrassPlaque, addGlassCover, addLedBeacon, createCoinMesh, addScrewCorners, addContactShadow,
        createPawnMesh, createSpurGear, createDialRing, createPrismMesh, createCoiledCord, addSkyboxDome, addDustMotes, setLightRig, enableGlow, adaptScaling, setSnapshotMode,
        isTabVisible() { return typeof document === 'undefined' || !document.hidden; },
        isInViewport() { return inViewport; },
        castShadow(mesh) { if (shadowGen && mesh) shadowGen.addShadowCaster(mesh); },
        get cameraName() { return views[viewIdx].name; },
        cycleCamera() { viewIdx = (viewIdx + 1) % views.length; applyView(false); return views[viewIdx].name; },
        resetCamera() { applyView(false); },
        dispose() {
            if (lerpRaf) cancelAnimationFrame(lerpRaf);
            io?.disconnect();
            glowLayer?.dispose?.();
            window.removeEventListener('resize', onResize);
            window.removeEventListener('keydown', onKey);
            glCanvas.removeEventListener('dblclick', onDblClick);
            liveAnnounce.remove();
            if (studioEnv) { scene.environmentTexture = null; studioEnv.dispose(); }
            Object.values(texCache).forEach((entry) => {
                entry?.albedo?.dispose?.();
                entry?.normal?.dispose?.();
                entry?.rough?.dispose?.();
            });
            orbitHud.remove();
            scene.dispose();
            if (window.__bgActiveEmEngine === engine) window.__bgActiveEmEngine = null;
            engine.dispose();
            glCanvas.remove();
        },
    };
}
