// Real 3D Babylon.js WebGL renderer for Claw Crane (#177), modelled after illuminated blue/white
// Marwey glass claw machines with dual-axis X/Y gantry rails, an articulated 3-prong chrome claw,
// glowing LED corner pillars, a tilting 3D joystick + red DROP button, and real 3D plush prizes.
import { CAB } from './games/claw-crane.js';

function loadBabylon() {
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

// Logical game coords -> 3D world space (cabinet interior: X in [-2.6, 2.6], Z in [-1.9, 1.9], Y in [0, 5.2])
const mapX = (x) => ((x - (CAB.xMin + CAB.xMax) / 2) / ((CAB.xMax - CAB.xMin) / 2)) * 2.25;
const mapZ = (z) => -z * 2.05; // game z=-0.78 (back) -> +1.60 (+Z away from camera); z=+0.78 (front) -> -1.60 (-Z toward camera)
const mapY = (y) => 0.45 + ((CAB.yFloor - y) / (CAB.yFloor - CAB.yTop)) * 3.85;

const VIEWS = [
    { name: 'Front 3/4', alpha: -Math.PI / 2 + 0.22, beta: 1.24, radius: 11.8, targetY: 2.35 },
    { name: 'Side Depth', alpha: -0.05, beta: 1.24, radius: 11.2, targetY: 2.35 },
    { name: 'Top Aim', alpha: -Math.PI / 2, beta: 0.26, radius: 11.0, targetY: 0.8 },
];

export async function mountClaw3D(container) {
    const B = await loadBabylon();
    const glCanvas = document.createElement('canvas');
    glCanvas.className = 'claw3d-canvas';
    glCanvas.setAttribute('aria-hidden', 'true');
    container.prepend(glCanvas);

    const engine = new B.Engine(glCanvas, true, { preserveDrawingBuffer: true, stencil: false, antialias: true });
    const scene = new B.Scene(engine);
    scene.clearColor = new B.Color4(0.05, 0.08, 0.16, 1);

    let viewIdx = 0;
    const cam = new B.ArcRotateCamera('cam', VIEWS[0].alpha, VIEWS[0].beta, VIEWS[0].radius, new B.Vector3(0, VIEWS[0].targetY, 0), scene);
    cam.fov = 0.62;
    cam.minZ = 0.2;

    // Bright clean arcade interior lighting (matches illuminated Marwey glass case)
    const hemi = new B.HemisphericLight('hemi', new B.Vector3(0, 1, 0), scene);
    hemi.intensity = 0.82;
    hemi.groundColor = new B.Color3(0.32, 0.38, 0.56);

    const key = new B.DirectionalLight('key', new B.Vector3(-0.35, -1, 0.45), scene);
    key.position = new B.Vector3(4, 10, -5);
    key.intensity = 0.85;

    const rim = new B.DirectionalLight('rim', new B.Vector3(0.45, -0.5, -0.6), scene);
    rim.intensity = 0.42;
    rim.diffuse = new B.Color3(0.75, 0.88, 1.0);

    const mat = (name, hex, opts = {}) => {
        const m = new B.StandardMaterial(name, scene);
        m.diffuseColor = B.Color3.FromHexString(hex);
        m.specularColor = opts.spec ? B.Color3.FromHexString(opts.spec) : new B.Color3(0.28, 0.28, 0.3);
        m.specularPower = opts.pow ?? 36;
        if (opts.emissive) m.emissiveColor = B.Color3.FromHexString(opts.emissive);
        if (opts.alpha !== undefined) m.alpha = opts.alpha;
        return m;
    };

    const mWhite = mat('white', '#eef2f7', { spec: '#ffffff', pow: 64 });
    const mBlue = mat('blue', '#1e40af', { spec: '#93c5fd', pow: 56 });
    const mLed = mat('led', '#60a5fa', { emissive: '#3b82f6' });
    const mChrome = mat('chrome', '#d7dfe8', { spec: '#ffffff', pow: 128 });
    const mDark = mat('dark', '#111827', { spec: '#374151', pow: 28 });
    const mRedBtn = mat('redBtn', '#ef4444', { emissive: '#7f1d1d', spec: '#fecaca', pow: 96 });
    const mGlass = mat('glass', '#dbeafe', { alpha: 0.14, spec: '#ffffff', pow: 128 });
    const mChute = mat('chute', '#93c5fd', { alpha: 0.30, spec: '#ffffff', pow: 96 });
    const mEye = mat('eye', '#111827', { spec: '#ffffff', pow: 96 });
    const mFloor = mat('floor', '#5f84b0', { spec: '#dbeafe', pow: 14 });
    const mMarquee = mat('marquee', '#1d4ed8', { emissive: '#1e3a8a', spec: '#bfdbfe' });
    const mTarget = mat('target', '#ef4444', { emissive: '#dc2626', alpha: 0.72 });

    // ── Cabinet Base, Glass Box, Marquee & Glowing Blue LED Corner Strips ──
    const box = (name, w, h, d, x, y, z, material) => {
        const mesh = B.MeshBuilder.CreateBox(name, { width: w, height: h, depth: d }, scene);
        mesh.position.set(x, y, z);
        mesh.material = material;
        return mesh;
    };

    // Prize deck floor & royal-blue lower cabinet body
    box('deckFloor', 5.6, 0.18, 4.4, 0, -0.09, 0, mFloor);
    box('lowerBase', 5.7, 1.35, 4.5, 0, -0.85, 0, mBlue);
    // Front lower control apron lip holding joystick & DROP button
    box('apron', 5.4, 0.32, 1.05, 0, -0.22, -2.52, mWhite);
    box('apronTrim', 5.45, 0.08, 1.08, 0, -0.40, -2.52, mBlue);

    // 3D Red Ball-Top Joystick & Glowing Red DROP Button on the cabinet deck!
    const stickPivot = new B.TransformNode('stickPivot', scene);
    stickPivot.position.set(-1.05, -0.06, -2.52);
    const stickShaft = B.MeshBuilder.CreateCylinder('shaft', { height: 0.56, diameter: 0.1 }, scene);
    stickShaft.position.y = 0.28;
    stickShaft.material = mChrome;
    stickShaft.parent = stickPivot;
    const stickBall = B.MeshBuilder.CreateSphere('ball', { diameter: 0.38 }, scene);
    stickBall.position.y = 0.58;
    stickBall.material = mRedBtn;
    stickBall.parent = stickPivot;
    const stickCollar = B.MeshBuilder.CreateCylinder('collar', { height: 0.06, diameter: 0.44 }, scene);
    stickCollar.position.set(-1.05, -0.04, -2.52);
    stickCollar.material = mDark;

    const dropBtnMesh = B.MeshBuilder.CreateCylinder('dropBtn', { height: 0.14, diameter: 0.46 }, scene);
    dropBtnMesh.position.set(0.65, -0.01, -2.52);
    dropBtnMesh.material = mRedBtn;

    // 4 white aluminum corner posts + bright glowing blue LED strips (Marwey signature!)
    for (const [sx, sz] of [[-2.78, -2.18], [2.78, -2.18], [-2.78, 2.18], [2.78, 2.18]]) {
        box('post', 0.22, 5.15, 0.22, sx, 2.58, sz, mWhite);
        box('ledStrip', 0.08, 4.95, 0.08, sx + (sx > 0 ? -0.1 : 0.1), 2.58, sz + (sz > 0 ? -0.1 : 0.1), mLed);
    }

    // Illuminated top canopy marquee header
    box('canopy', 5.85, 0.72, 4.65, 0, 5.38, 0, mMarquee);
    box('canopyLed', 5.9, 0.08, 4.7, 0, 5.0, 0, mLed);

    // Back wall + tinted transparent acrylic glass side panes
    box('backWall', 5.4, 5.0, 0.08, 0, 2.5, 2.18, mat('backPanel', '#e0ecff', { alpha: 0.55, spec: '#ffffff' }));
    box('leftGlass', 0.06, 5.0, 4.2, -2.74, 2.5, 0, mGlass);
    box('rightGlass', 0.06, 5.0, 4.2, 2.74, 2.5, 0, mGlass);

    // Front-left glass Prize Chute drop box!
    const chX = mapX(CAB.chuteX);
    const chZ = mapZ(CAB.chuteZ);
    box('chuteWallR', 0.08, 1.38, 1.25, chX + 0.66, 0.69, chZ - 0.12, mChute);
    box('chuteWallB', 1.36, 1.38, 0.08, chX, 0.69, chZ + 0.52, mChute);
    box('chuteWell', 1.28, 0.08, 1.22, chX, 0.02, chZ - 0.10, mDark);
    box('chuteRimR', 0.10, 0.08, 1.28, chX + 0.66, 1.38, chZ - 0.12, mWhite);
    box('chuteRimB', 1.38, 0.08, 0.10, chX, 1.38, chZ + 0.52, mWhite);

    // Subtle glowing aim target ring projected straight below the claw onto the floor!
    const targetRing = B.MeshBuilder.CreateTorus('targetRing', { diameter: 0.85, thickness: 0.055, tessellation: 28 }, scene);
    targetRing.position.set(0, 0.06, 0);
    targetRing.material = mTarget;

    // ── Dual-Axis 3D Gantry Rails (Z-axis moving bridge + X-axis motorized trolley) ──
    box('railL', 0.12, 0.12, 4.2, -2.48, 4.78, 0, mChrome);
    box('railR', 0.12, 0.12, 4.2, 2.48, 4.78, 0, mChrome);

    const bridge = B.MeshBuilder.CreateBox('bridge', { width: 5.05, height: 0.14, depth: 0.18 }, scene);
    bridge.position.y = 4.72;
    bridge.material = mChrome;

    const trolley = B.MeshBuilder.CreateBox('trolley', { width: 0.64, height: 0.34, depth: 0.56 }, scene);
    trolley.position.y = 4.62;
    trolley.material = mWhite;

    // Cable + articulated 3-prong chrome steel claw
    const clawRoot = new B.TransformNode('clawRoot', scene);
    const cable = B.MeshBuilder.CreateCylinder('cable', { height: 1, diameter: 0.055 }, scene);
    cable.material = mChrome;

    const hub = B.MeshBuilder.CreateCylinder('clawHub', { height: 0.42, diameter: 0.32 }, scene);
    hub.material = mChrome;
    hub.parent = clawRoot;
    const hubCap = B.MeshBuilder.CreateCylinder('clawCap', { height: 0.14, diameter: 0.44 }, scene);
    hubCap.position.y = 0.18;
    hubCap.material = mDark;
    hubCap.parent = clawRoot;

    const fingers = [];
    for (let i = 0; i < 3; i++) {
        const pivot = new B.TransformNode(`prong_${i}`, scene);
        pivot.parent = clawRoot;
        pivot.rotation.y = (i * Math.PI * 2) / 3;
        pivot.position.set(Math.sin(pivot.rotation.y) * 0.16, -0.14, Math.cos(pivot.rotation.y) * 0.16);

        const arm = B.MeshBuilder.CreateBox('arm', { width: 0.06, height: 0.52, depth: 0.08 }, scene);
        arm.position.set(0, -0.22, 0.12);
        arm.rotation.x = -0.45;
        arm.material = mChrome;
        arm.parent = pivot;

        const tip = B.MeshBuilder.CreateBox('tip', { width: 0.065, height: 0.42, depth: 0.08 }, scene);
        tip.position.set(0, -0.58, 0.16);
        tip.rotation.x = 0.52;
        tip.material = mChrome;
        tip.parent = pivot;

        const pad = B.MeshBuilder.CreateSphere('pad', { diameter: 0.10 }, scene);
        pad.position.set(0, -0.74, 0.04);
        pad.material = mDark;
        pad.parent = pivot;

        fingers.push(pivot);
    }

    // ── Real 3D Modeled Plush Prize Builders (ZERO labeled spheres!) ──
    function buildPlush(p) {
        const root = new B.TransformNode(`prize_${p.id}`, scene);
        const bodyMat = mat(`pm_${p.id}`, p.color, {
            spec: p.kind === 'star' || p.kind === 'robot' ? '#fff7cc' : '#332e2b',
            pow: p.kind === 'star' || p.kind === 'robot' ? 72 : 8,
        });
        const accMat = mat(`pa_${p.id}`, p.accent, { spec: '#2b2724', pow: 6 });
        const sph = (w, h, d, x, y, z, m) => {
            const s = B.MeshBuilder.CreateSphere('sp', { diameterX: w, diameterY: h, diameterZ: d, segments: 12 }, scene);
            s.position.set(x, y, z);
            s.material = m;
            s.parent = root;
            return s;
        };

        if (p.kind === 'bear' || p.kind === 'monkey') {
            // Plump seated torso + cream belly patch
            sph(0.62, 0.62, 0.52, 0, 0.28, 0, bodyMat);
            sph(0.42, 0.42, 0.24, 0, 0.28, -0.20, accMat);
            // Head + ears + snout
            sph(0.58, 0.52, 0.52, 0, 0.72, 0, bodyMat);
            sph(0.24, 0.24, 0.14, -0.25, 0.94, 0.02, bodyMat);
            sph(0.24, 0.24, 0.14, 0.25, 0.94, 0.02, bodyMat);
            if (p.kind === 'monkey') {
                sph(0.14, 0.14, 0.09, -0.25, 0.94, -0.04, accMat);
                sph(0.14, 0.14, 0.09, 0.25, 0.94, -0.04, accMat);
                sph(0.44, 0.34, 0.22, 0, 0.68, -0.20, accMat);
            } else {
                sph(0.24, 0.18, 0.20, 0, 0.65, -0.24, accMat);
            }
            // Button eyes + nose
            sph(0.08, 0.08, 0.08, -0.11, 0.76, -0.25, mEye);
            sph(0.08, 0.08, 0.08, 0.11, 0.76, -0.25, mEye);
            sph(0.09, 0.07, 0.08, 0, 0.69, -0.32, mEye);
            // Seated arms & rounded feet
            sph(0.20, 0.34, 0.22, -0.34, 0.32, -0.05, bodyMat);
            sph(0.20, 0.34, 0.22, 0.34, 0.32, -0.05, bodyMat);
            sph(0.22, 0.18, 0.32, -0.19, 0.08, -0.16, bodyMat);
            sph(0.22, 0.18, 0.32, 0.19, 0.08, -0.16, bodyMat);
        } else if (p.kind === 'bunny') {
            sph(0.56, 0.60, 0.50, 0, 0.28, 0, bodyMat);
            sph(0.42, 0.40, 0.20, 0, 0.28, -0.18, accMat);
            sph(0.52, 0.48, 0.48, 0, 0.70, 0, bodyMat);
            // Tall bunny ears
            const earL = sph(0.16, 0.54, 0.12, -0.15, 1.06, 0.02, bodyMat); earL.rotation.z = 0.16;
            const earR = sph(0.16, 0.54, 0.12, 0.15, 1.06, 0.02, bodyMat); earR.rotation.z = -0.16;
            // Fluffy cotton tail
            sph(0.22, 0.22, 0.22, 0, 0.18, 0.26, accMat);
            sph(0.07, 0.07, 0.07, -0.10, 0.73, -0.23, mEye);
            sph(0.07, 0.07, 0.07, 0.10, 0.73, -0.23, mEye);
            sph(0.09, 0.07, 0.07, 0, 0.65, -0.24, mat('bnose', '#db2777'));
        } else if (p.kind === 'chick') {
            sph(0.68, 0.66, 0.60, 0, 0.34, 0, bodyMat);
            sph(0.24, 0.32, 0.34, -0.34, 0.34, 0, accMat);
            sph(0.24, 0.32, 0.34, 0.34, 0.34, 0, accMat);
            const beak = B.MeshBuilder.CreateCylinder('beak', { height: 0.18, diameterTop: 0, diameterBottom: 0.16, tessellation: 10 }, scene);
            beak.rotation.x = -Math.PI / 2;
            beak.position.set(0, 0.36, -0.32);
            beak.material = mat('beak', '#f97316');
            beak.parent = root;
            sph(0.08, 0.08, 0.08, -0.14, 0.44, -0.27, mEye);
            sph(0.08, 0.08, 0.08, 0.14, 0.44, -0.27, mEye);
            sph(0.14, 0.18, 0.12, 0, 0.72, 0, accMat);
        } else if (p.kind === 'star') {
            // Gleaming 5-point 3D star plush!
            sph(0.46, 0.46, 0.28, 0, 0.44, 0, bodyMat);
            for (let i = 0; i < 5; i++) {
                const a = (i * Math.PI * 2) / 5;
                const cone = B.MeshBuilder.CreateCylinder('pt', { height: 0.46, diameterTop: 0.04, diameterBottom: 0.28, tessellation: 6 }, scene);
                cone.position.set(Math.sin(a) * 0.34, 0.44 + Math.cos(a) * 0.34, 0);
                cone.rotation.z = -a;
                cone.material = bodyMat;
                cone.parent = root;
            }
            sph(0.07, 0.07, 0.07, -0.10, 0.48, -0.14, mEye);
            sph(0.07, 0.07, 0.07, 0.10, 0.48, -0.14, mEye);
        } else {
            // Retro 3D tin toy robot
            const torso = B.MeshBuilder.CreateBox('rt', { width: 0.56, height: 0.52, depth: 0.42 }, scene);
            torso.position.y = 0.26; torso.material = bodyMat; torso.parent = root;
            const head = B.MeshBuilder.CreateBox('rh', { width: 0.46, height: 0.38, depth: 0.38 }, scene);
            head.position.y = 0.72; head.material = bodyMat; head.parent = root;
            const visor = B.MeshBuilder.CreateBox('rv', { width: 0.34, height: 0.16, depth: 0.06 }, scene);
            visor.position.set(0, 0.74, -0.20); visor.material = mat('visor', '#38bdf8', { emissive: '#0ea5e9' }); visor.parent = root;
            const ant = B.MeshBuilder.CreateCylinder('ra', { height: 0.24, diameter: 0.04 }, scene);
            ant.position.y = 1.02; ant.material = mChrome; ant.parent = root;
            sph(0.11, 0.11, 0.11, 0, 1.15, 0, mRedBtn);
            sph(0.14, 0.30, 0.14, -0.36, 0.30, 0, mChrome);
            sph(0.14, 0.30, 0.14, 0.36, 0.30, 0, mChrome);
        }
        return root;
    }

    const prizeNodes = new Map();

    function sync(game) {
        if (!game) return;
        const aliveIds = new Set();
        for (const p of game.prizes) {
            aliveIds.add(p.id);
            let node = prizeNodes.get(p.id);
            if (!node) {
                node = buildPlush(p);
                prizeNodes.set(p.id, node);
            }
            node.position.set(mapX(p.x), Math.max(0.02, mapY(p.y) - 0.42), mapZ(p.z));
            node.rotation.y = p.rotY;
            node.rotation.z = p.tilt;
        }
        for (const [id, node] of prizeNodes.entries()) {
            if (!aliveIds.has(id)) {
                node.dispose(false, true);
                prizeNodes.delete(id);
            }
        }

        // Gantry rails, winch carriage, cable & articulated claw
        const wx = mapX(game.x);
        const wz = mapZ(game.z);
        const wy = mapY(game.y);

        bridge.position.z = wz;
        trolley.position.set(wx, 4.62, wz);

        const cableTop = 4.50;
        const cableLen = Math.max(0.2, cableTop - wy);
        cable.scaling.y = cableLen;
        cable.position.set(wx, wy + cableLen / 2, wz);

        clawRoot.position.set(wx, wy, wz);
        clawRoot.rotation.z = game.swayX * 1.4;
        clawRoot.rotation.x = game.swayZ * 1.4;

        // Open/close all 3 articulated claw arms smoothly
        const spreadAngle = -0.18 + (1 - game.clawOpen) * 0.56;
        for (const pivot of fingers) {
            pivot.rotation.x = -spreadAngle;
        }

        // Project glowing floor aim target ring directly beneath claw while aiming
        targetRing.position.set(wx, 0.06, wz);
        targetRing.setEnabled(game.phase === 'aim' && !game.over);

        // Physically tilt 3D joystick & depress red DROP button!
        stickPivot.rotation.z = game.moveLeft ? 0.34 : game.moveRight ? -0.34 : 0;
        stickPivot.rotation.x = game.moveUp ? 0.34 : game.moveDown ? -0.34 : 0;
        dropBtnMesh.position.y = game.phase === 'drop' ? -0.06 : -0.01;
    }

    const onResize = () => engine.resize();
    window.addEventListener('resize', onResize);
    requestAnimationFrame(() => engine.resize());

    return {
        render(game) {
            sync(game);
            scene.render();
        },
        cycleCamera() {
            viewIdx = (viewIdx + 1) % VIEWS.length;
            const v = VIEWS[viewIdx];
            cam.setTarget(new B.Vector3(0, v.targetY, 0));
            cam.alpha = v.alpha;
            cam.beta = v.beta;
            cam.radius = v.radius;
            cam.getViewMatrix(true);
            scene.render();
            return v.name;
        },
        get cameraName() { return VIEWS[viewIdx].name; },
        dispose() {
            window.removeEventListener('resize', onResize);
            engine.dispose();
            glCanvas.remove();
        },
    };
}
