// Real 3D Babylon.js WebGL renderer for Penny Pusher (#189), modelled after classic British
// Harry Levy two-tier "2p / Penny Falls" cabinets with an angled brass pegboard drop chute,
// bolted clear acrylic rear backstop, reciprocating upper shelf, stationary lower bed,
// frosted side guide rails opening into red-lit house loss chutes, and real 3D copper/brass/ruby coins.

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

// Logical 2D coordinates (W=480, H=600) -> 3D world space
// X in [-2.6, 2.6], Z from back (+2.5) to front cliff (-2.2), Upper tier Y = +0.56, Lower tier Y = 0
const mapX = (x) => ((x - 240) / 190) * 2.35;
const mapZ = (y) => (300 - y) * 0.0112;

const BACKSTOP_Z = mapZ(148);
const RAIL_SPLIT_Z = mapZ(352);
const PAYOUT_Z = mapZ(502);
const TIER_Y = 0.56;

const VIEWS = [
    { name: 'Player View', alpha: -Math.PI / 2, beta: 0.90, radius: 7.5, targetY: 0.35, targetZ: -0.1 },
    { name: 'Side Tier', alpha: -0.45, beta: 1.12, radius: 7.8, targetY: 0.45, targetZ: 0.1 },
    { name: 'Top View', alpha: -Math.PI / 2, beta: 0.25, radius: 8.6, targetY: 0.0, targetZ: -0.15 },
];

export async function mountPenny3D(container) {
    const B = await loadBabylon();
    const glCanvas = document.createElement('canvas');
    glCanvas.className = 'claw3d-canvas';
    glCanvas.setAttribute('aria-hidden', 'true');
    container.prepend(glCanvas);

    const engine = new B.Engine(glCanvas, true, { preserveDrawingBuffer: true, stencil: false, antialias: true });
    const scene = new B.Scene(engine);
    scene.clearColor = new B.Color4(0.08, 0.04, 0.02, 1);

    let viewIdx = 0;
    const cam = new B.ArcRotateCamera('pcam', VIEWS[0].alpha, VIEWS[0].beta, VIEWS[0].radius, new B.Vector3(0, VIEWS[0].targetY, VIEWS[0].targetZ), scene);
    cam.fov = 0.62;
    cam.minZ = 0.2;

    const hemi = new B.HemisphericLight('hemi', new B.Vector3(0, 1, 0), scene);
    hemi.intensity = 0.85;
    hemi.groundColor = new B.Color3(0.45, 0.24, 0.12);

    const key = new B.DirectionalLight('key', new B.Vector3(-0.3, -1, 0.4), scene);
    key.position = new B.Vector3(3, 8, -4);
    key.intensity = 0.82;
    key.diffuse = new B.Color3(1.0, 0.92, 0.78);

    const rim = new B.DirectionalLight('rim', new B.Vector3(0.5, -0.4, -0.6), scene);
    rim.intensity = 0.35;
    rim.diffuse = new B.Color3(1.0, 0.82, 0.55);

    const mat = (name, hex, opts = {}) => {
        const m = new B.StandardMaterial(name, scene);
        m.diffuseColor = B.Color3.FromHexString(hex);
        m.specularColor = opts.spec ? B.Color3.FromHexString(opts.spec) : new B.Color3(0.55, 0.45, 0.30);
        m.specularPower = opts.pow ?? 48;
        if (opts.emissive) m.emissiveColor = B.Color3.FromHexString(opts.emissive);
        if (opts.alpha !== undefined) m.alpha = opts.alpha;
        return m;
    };

    const mBed = mat('bed', '#4f2812', { spec: '#c98850', pow: 28 });
    const mShelf = mat('shelf', '#9c8f7d', { spec: '#ffffff', pow: 64 });
    const mBrass = mat('brass', '#d9ad4f', { spec: '#fff7cc', pow: 96 });
    const mCopper = mat('copper', '#9c5228', { spec: '#f5be8e', pow: 68 });
    const mCopperDark = mat('copperD', '#7c3f1c', { spec: '#dda372', pow: 58 });
    const mGoldCoin = mat('goldC', '#d4a02c', { spec: '#fff3b8', pow: 96 });
    const mRuby = mat('ruby', '#c82020', { emissive: '#470808', spec: '#ffc4b8', pow: 112 });
    const mPeg = mat('peg', '#f5cb5c', { spec: '#ffffff', pow: 120 });
    const mAcrylic = mat('acrylic', '#e2effc', { alpha: 0.42, spec: '#ffffff', pow: 96 });
    const mChute = mat('chute', '#0a0503', { spec: '#22140a' });
    const mLossGlow = mat('lossGlow', '#7f1d1d', { emissive: '#991b1b', alpha: 0.55 });
    const mBack = mat('pegBack', '#b47422', { emissive: '#382006', spec: '#f3d280', pow: 24 });
    const mChrome = mat('chrome', '#d7dfe8', { spec: '#ffffff', pow: 128 });

    const box = (name, w, h, d, x, y, z, material) => {
        const mesh = B.MeshBuilder.CreateBox(name, { width: w, height: h, depth: d }, scene);
        mesh.position.set(x, y, z);
        mesh.material = material;
        return mesh;
    };

    // Lower stationary bed (Tier 0) + recessed brass payout cliff lip
    box('lowerBed', 4.68, 0.22, 4.10, 0, -0.11, (BACKSTOP_Z + PAYOUT_Z) / 2, mBed);
    box('frontLip', 4.78, 0.28, 0.16, 0, -0.10, PAYOUT_Z - 0.04, mBrass);
    box('payoutTray', 5.2, 0.16, 1.35, 0, -0.85, PAYOUT_Z - 0.65, mChute);

    // Side dark recessed house loss troughs flanking lower bed
    box('lossWellL', 0.95, 0.35, 2.0, -2.85, -0.52, (RAIL_SPLIT_Z + PAYOUT_Z) / 2, mChute);
    box('lossWellR', 0.95, 0.35, 2.0, 2.85, -0.52, (RAIL_SPLIT_Z + PAYOUT_Z) / 2, mChute);
    box('lossStripL', 0.08, 0.14, 1.75, -2.42, -0.02, (RAIL_SPLIT_Z + PAYOUT_Z) / 2, mLossGlow);
    box('lossStripR', 0.08, 0.14, 1.75, 2.42, -0.02, (RAIL_SPLIT_Z + PAYOUT_Z) / 2, mLossGlow);

    // Upper reciprocating metallic pusher shelf (Tier 1)
    const shelfNode = new B.TransformNode('shelfNode', scene);
    const shelfDeck = box('shelfDeck', 4.30, TIER_Y, 2.15, 0, TIER_Y / 2, 0, mShelf);
    shelfDeck.parent = shelfNode;
    const shelfFront = box('shelfFront', 4.34, TIER_Y + 0.02, 0.12, 0, TIER_Y / 2, -1.07, mBrass);
    shelfFront.parent = shelfNode;

    // Stationary frosted acrylic rear backstop bar with 2 chrome hex bolts!
    box('backstop', 4.50, 0.42, 0.12, 0, TIER_Y + 0.22, BACKSTOP_Z, mAcrylic);
    for (const bx of [-0.95, 0.95]) {
        const bolt = B.MeshBuilder.CreateCylinder('bolt', { height: 0.22, diameter: 0.16, tessellation: 6 }, scene);
        bolt.rotation.x = Math.PI / 2;
        bolt.position.set(bx, TIER_Y + 0.22, BACKSTOP_Z - 0.04);
        bolt.material = mChrome;
    }

    // Angled rear fairground pegboard drop chute + brass pegs + sliding coin drop slot
    const pegBoard = box('pegBoard', 4.52, 1.65, 0.16, 0, TIER_Y + 1.15, BACKSTOP_Z + 0.36, mBack);
    pegBoard.rotation.x = -0.34;
    for (let row = 0; row < 2; row++) {
        const count = row === 0 ? 7 : 6;
        const span = 3.3;
        const startX = -span / 2 + (row === 0 ? 0 : 0.28);
        const step = row === 0 ? span / (count - 1) : (span - 0.56) / (count - 1);
        for (let i = 0; i < count; i++) {
            const p = B.MeshBuilder.CreateCylinder('peg', { height: 0.22, diameter: 0.12, tessellation: 10 }, scene);
            p.rotation.x = Math.PI / 2 - 0.34;
            p.position.set(startX + i * step, TIER_Y + 1.38 - row * 0.42, BACKSTOP_Z + 0.22 + (row === 0 ? 0.18 : 0.02));
            p.material = mPeg;
        }
    }

    // Sliding brass drop slot at top of pegboard
    const slotMesh = B.MeshBuilder.CreateCylinder('slot', { height: 0.38, diameterTop: 0.46, diameterBottom: 0.18, tessellation: 4 }, scene);
    slotMesh.position.set(0, TIER_Y + 2.02, BACKSTOP_Z + 0.52);
    slotMesh.material = mBrass;

    // Frosted white/clear acrylic side guide rails above the house loss slots
    const railLen = Math.abs(BACKSTOP_Z - RAIL_SPLIT_Z) + 0.25;
    box('sideRailL', 0.22, 0.92, railLen, -2.26, 0.44, (BACKSTOP_Z + RAIL_SPLIT_Z) / 2, mAcrylic);
    box('sideRailR', 0.22, 0.92, railLen, 2.26, 0.44, (BACKSTOP_Z + RAIL_SPLIT_Z) / 2, mAcrylic);

    // Coin pool (reusable real 3D cylinder meshes per coin ID)
    const coinMeshes = new Map();
    const getCoinMat = (c) => {
        if (c.kind === 'prize') return mRuby;
        if (c.kind === 'brass') return mGoldCoin;
        return c.tone > 0 ? mCopper : mCopperDark;
    };

    function createCoinMesh(c) {
        const d = (c.r / 13.5) * 0.295;
        const m = B.MeshBuilder.CreateCylinder(`coin_${c.id}`, {
            height: c.kind === 'prize' ? 0.088 : 0.058,
            diameter: d,
            tessellation: c.kind === 'prize' ? 10 : 20,
        }, scene);
        m.material = getCoinMat(c);
        return m;
    }

    function sync(game) {
        if (!game) return;
        const frontZ = mapZ(game.shelfY);
        shelfNode.position.z = frontZ + 1.07;
        slotMesh.position.x = mapX(game.dropX);

        const alive = new Set();
        const all = [...game.deck, ...game.tumbles.map((t, i) => ({ ...t, id: `t_${i}`, _tumble: true }))];
        for (const c of all) {
            alive.add(c.id);
            let mesh = coinMeshes.get(c.id);
            if (!mesh) {
                mesh = createCoinMesh(c);
                coinMeshes.set(c.id, mesh);
            }
            const x = mapX(c.x);
            const z = mapZ(c.y);
            const microY = ((typeof c.id === 'number' ? c.id : 0) % 7) * 0.0018;
            let y = 0.03 + microY;
            let tiltX = 0;
            if (c._tumble) {
                y = Math.max(-0.78, -c.age * 1.9);
                tiltX = c.age * 5.2;
            } else if (c.tier === 'upper') {
                y = TIER_Y + 0.03 + microY;
            } else if (c.tier === 'fall') {
                y = TIER_Y + 0.05 + Math.max(0, (162 - c.y) / 110) * 1.85;
                tiltX = Math.PI / 2 - 0.34;
            } else if (c.tier === 'drop') {
                y = Math.max(0.03, TIER_Y * (1 - c.dropT / 0.16));
                tiltX = c.dropT * 4.5;
            }
            mesh.position.set(x, y, z);
            mesh.rotation.set(tiltX, c.angle * 0.5, 0);
        }
        for (const [id, mesh] of coinMeshes.entries()) {
            if (!alive.has(id)) {
                mesh.dispose();
                coinMeshes.delete(id);
            }
        }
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
            cam.setTarget(new B.Vector3(0, v.targetY, v.targetZ));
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
