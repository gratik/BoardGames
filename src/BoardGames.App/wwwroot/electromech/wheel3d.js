// Real 3D Babylon.js renderer for Fortune Wheel (#198): Big Six vertical carnival wheel on a
// walnut A-frame stand, 12 coloured wedges, perimeter brass pegs, and clicking leather flapper.
import { createEMScene } from './em3d-utils.js';

const VIEWS = [
    { name: 'Midway View', alpha: -Math.PI / 2, beta: 1.38, radius: 9.2, targetY: 0.3, targetZ: 0.0 },
    { name: 'Flapper Close', alpha: -Math.PI / 2, beta: 1.15, radius: 6.2, targetY: 1.9, targetZ: 0.0 },
    { name: 'Angle Stand', alpha: -0.92, beta: 1.30, radius: 9.8, targetY: 0.2, targetZ: 0.0 },
];

const COLORS = [
    '#3b73b5', '#2b8a63', '#70492e', '#d84b36', '#3b73b5', '#7f3e98',
    '#e59f34', '#2b8a63', '#70492e', '#f3cb60', '#3b73b5', '#d84b36',
];

export async function mountWheel3D(container) {
    const ctx = await createEMScene(container, VIEWS, [0.16, 0.04, 0.06]);
    const { B, scene, mat, box, cyl } = ctx;

    const mWalnut = mat('wwal', '#3b1f10', { spec: '#b87d44', pow: 28 });
    const mBrass = mat('wbrass', '#e0b34c', { spec: '#fff7cc', pow: 96 });
    const mLeather = mat('wleath', '#1e1612', { spec: '#524036', pow: 14 });
    const mBulb = mat('wbulb', '#fef08a', { emissive: '#e5b932', pow: 8 });
    const mCurtain = mat('wcurt', '#59161e', { spec: '#8f303a', pow: 8 });

    // Midway curtain backdrop & string bulbs
    box('backdrop', 8.5, 7.6, 0.2, 0, 0.3, 1.3, mCurtain);
    for (let i = -3; i <= 3; i++) {
        const b = B.MeshBuilder.CreateSphere(`wb${i}`, { diameter: 0.22, segments: 10 }, scene);
        b.position.set(i * 1.1, 3.45, 0.8);
        b.material = mBulb;
    }

    // Heavy walnut A-frame pedestal stand
    box('standBase', 4.6, 0.26, 1.2, 0, -2.75, 0.15, mWalnut);
    const legL = box('legL', 0.36, 4.0, 0.32, -1.05, -0.95, 0.45, mWalnut);
    legL.rotation.z = -0.34;
    const legR = box('legR', 0.36, 4.0, 0.32, 1.05, -0.95, 0.45, mWalnut);
    legR.rotation.z = 0.34;

    // Rotating wheel assembly
    const wheel = new B.TransformNode('bigSixWheel', scene);
    wheel.position.set(0, 0.45, 0.0);

    const outer = B.MeshBuilder.CreateTorus('wRim', { diameter: 4.95, thickness: 0.22, tessellation: 40 }, scene);
    outer.rotation.x = Math.PI / 2;
    outer.material = mWalnut;
    outer.parent = wheel;

    const labels = ['50', '100', '25', '200', '50', '2×', '75', '150', '25', '500', '100', '75'];
    const tex = new B.DynamicTexture('wheelTex', 1024, scene, true);
    const tctx = tex.getContext();
    tctx.save();
    tctx.translate(512, 512);
    tctx.scale(1, -1);
    const slice = (Math.PI * 2) / COLORS.length;
    COLORS.forEach((hex, i) => {
        const a0 = i * slice;
        tctx.fillStyle = hex;
        tctx.beginPath();
        tctx.moveTo(0, 0);
        tctx.arc(0, 0, 504, a0, a0 + slice);
        tctx.closePath();
        tctx.fill();
        tctx.strokeStyle = '#f3d280';
        tctx.lineWidth = 6;
        tctx.stroke();

        tctx.save();
        tctx.rotate(a0 + slice / 2);
        tctx.fillStyle = hex === '#f3cb60' ? '#241405' : '#fff7e0';
        tctx.font = 'bold 58px Georgia, serif';
        tctx.textAlign = 'right';
        tctx.textBaseline = 'middle';
        tctx.fillText(labels[i], 438, 0);
        tctx.restore();
    });
    tctx.restore();
    tex.update();

    const mWheelFace = new B.StandardMaterial('wheelFaceMat', scene);
    mWheelFace.diffuseTexture = tex;
    mWheelFace.emissiveTexture = tex;
    mWheelFace.emissiveColor = new B.Color3(0.32, 0.30, 0.26);
    mWheelFace.specularColor = new B.Color3(0.28, 0.24, 0.16);
    mWheelFace.specularPower = 32;

    const disc = B.MeshBuilder.CreateDisc('wdisc', { radius: 2.42, tessellation: 48 }, scene);
    disc.position.set(0, 0, -0.09);
    disc.material = mWheelFace;
    disc.parent = wheel;

    COLORS.forEach((_, i) => {
        const peg = cyl(`wpeg${i}`, 0.13, 0.36, Math.cos(i * slice) * 2.38, Math.sin(i * slice) * 2.38, -0.14, mBrass, wheel, 10);
        peg.rotation.x = Math.PI / 2;
    });

    const hub = cyl('whub', 0.96, 0.38, 0, 0, -0.10, mBrass, wheel, 24);
    hub.rotation.x = Math.PI / 2;

    // Bolted leather flapper at 12 o'clock
    const flapper = new B.TransformNode('flapper', scene);
    flapper.position.set(0, 2.86, -0.22);
    box('flapBlade', 0.22, 0.72, 0.08, 0, -0.24, 0, mLeather, flapper);
    const rivet = cyl('flapRivet', 0.18, 0.14, 0, 0, -0.05, mBrass, flapper, 12);
    rivet.rotation.x = Math.PI / 2;

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            wheel.rotation.z = -game.angle;
            flapper.rotation.z = game.flapperKick * 0.55;
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
