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
    if (/brass|gold|bell|coin|hub|tick/.test(n)) return { metal: 0.92, rough: 0.24, coat: 0.25, tex: 'brass' };
    if (/slate|stone|granite|marble/.test(n)) return { metal: 0.04, rough: 0.62, coat: 0.14, tex: 'slate' };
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
    const scene = new B.Scene(engine);
    scene.clearColor = new B.Color4(clearHex[0], clearHex[1], clearHex[2], 1);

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
    cam.inertia = 0.86;
    cam.panningSensibility = 0;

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
    rim.intensity = usePbr ? 0.45 : 0.25;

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
            }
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
    const applyView = () => {
        const v = views[viewIdx];
        cam.setTarget(new B.Vector3(0, v.targetY, v.targetZ));
        cam.alpha = v.alpha;
        cam.beta = v.beta;
        cam.radius = v.radius;
        cam.getViewMatrix(true);
        scene.render();
    };
    resetBtn.addEventListener('click', (e) => { e.stopPropagation(); applyView(); });
    const onDblClick = () => applyView();
    glCanvas.addEventListener('dblclick', onDblClick);
    const onKey = (e) => {
        if (e.key?.toLowerCase() === 'r' && !e.ctrlKey && !e.metaKey && !e.target?.closest?.('input,textarea,select')) {
            applyView();
        }
    };
    window.addEventListener('keydown', onKey);
    applyView();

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

    return {
        B, engine, scene, cam, mat, box, cyl, addGround, addStudioTable, addBrassPlaque, addGlassCover, addLedBeacon, createCoinMesh, addScrewCorners, addContactShadow,
        isTabVisible() { return typeof document === 'undefined' || !document.hidden; },
        castShadow(mesh) { if (shadowGen && mesh) shadowGen.addShadowCaster(mesh); },
        get cameraName() { return views[viewIdx].name; },
        cycleCamera() { viewIdx = (viewIdx + 1) % views.length; applyView(); return views[viewIdx].name; },
        resetCamera() { applyView(); },
        dispose() {
            window.removeEventListener('resize', onResize);
            window.removeEventListener('keydown', onKey);
            glCanvas.removeEventListener('dblclick', onDblClick);
            if (studioEnv) { scene.environmentTexture = null; studioEnv.dispose(); }
            Object.values(texCache).forEach((entry) => {
                entry?.albedo?.dispose?.();
                entry?.normal?.dispose?.();
                entry?.rough?.dispose?.();
            });
            orbitHud.remove();
            scene.dispose();
            engine.dispose();
            glCanvas.remove();
        },
    };
}
