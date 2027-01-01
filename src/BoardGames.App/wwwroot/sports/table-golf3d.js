// Real 3D Babylon.js WebGL renderer for Table Golf (#225): felt green, oak rails, spinning windmill & ball.
import { createEMScene } from '../electromech/em3d-utils.js';

const VIEWS = [
    { name: 'Green View', alpha: -Math.PI / 2, beta: 0.92, radius: 9.2, targetY: 0.1, targetZ: 0.1 },
    { name: 'Low Putt', alpha: -Math.PI / 2, beta: 1.22, radius: 7.4, targetY: 0.25, targetZ: 0.4 },
    { name: 'Overhead', alpha: -Math.PI / 2, beta: 0.20, radius: 9.8, targetY: 0.0, targetZ: 0.0 },
];

const HOLES = [
    { cup: [260, 96], wall: { x: 165, y: 270, w: 190, h: 18 }, spin: false },
    { cup: [396, 106], wall: { x: 245, y: 170, w: 18, h: 210 }, spin: false },
    { cup: [260, 94], wall: { x: 195, y: 260, w: 130, h: 16 }, spin: true },
];
const mx = (x) => ((x - 260) / 220) * 2.5;
const mz = (y) => ((260 - y) / 220) * 2.5;

export async function mountGolf3D(container) {
    const ctx = await createEMScene(container, VIEWS, [0.06, 0.11, 0.07]);
    const { B, scene, mat, box, cyl } = ctx;

    const mOak = mat('gfOak', '#4b2a14', { spec: '#b87d44', pow: 28 });
    const mTurf = mat('gfTurf', '#1e5b37', { spec: '#4e9c72', pow: 10 });
    const mCup = mat('gfCup', '#090f0b', { spec: '#000000', pow: 4 });
    const mIvory = mat('gfIvory', '#f8fafc', { spec: '#ffffff', pow: 36 });
    const mGold = mat('gfGold', '#e0b354', { spec: '#fff7cc', pow: 84 });
    const mBall = mat('gfBall', '#ffffff', { spec: '#e2e8f0', pow: 112 });

    box('frame', 5.8, 0.28, 5.8, 0, -0.18, 0, mOak);
    box('green', 5.1, 0.10, 5.1, 0, -0.02, 0, mTurf);
    box('railL', 0.34, 0.42, 5.8, -2.73, 0.12, 0, mOak);
    box('railR', 0.34, 0.42, 5.8, 2.73, 0.12, 0, mOak);
    box('railT', 5.8, 0.42, 0.34, 0, 0.12, 2.73, mOak);
    box('railB', 5.8, 0.42, 0.34, 0, 0.12, -2.73, mOak);

    const cup = cyl('gfCupMesh', 0.44, 0.04, 0, 0.04, 0, mCup, null, 20);
    const cupRim = B.MeshBuilder.CreateTorus('gfRim', { diameter: 0.46, thickness: 0.04, tessellation: 24 }, scene);
    cupRim.material = mIvory;
    const pole = cyl('gfPole', 0.05, 0.9, 0, 0.48, 0, mGold, null, 8);
    const flag = box('gfFlag', 0.42, 0.24, 0.03, 0.21, 0.80, 0, mat('gfFlagMat', '#dc2626', { pow: 20 }));

    const wallMesh = box('gfWall', 2.0, 0.32, 0.24, 0, 0.18, 0, mOak);
    const bladeNode = new B.TransformNode('gfSpin', scene);
    box('gfB1', 1.35, 0.12, 0.12, 0, 0.48, 0, mIvory, bladeNode);
    box('gfB2', 0.12, 0.12, 1.35, 0, 0.48, 0, mIvory, bladeNode);

    const ball = B.MeshBuilder.CreateSphere('gfBallMesh', { diameter: 0.24, segments: 18 }, scene);
    ball.material = mBall;

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            const hi = Math.min(game.holeIdx ?? 0, HOLES.length - 1);
            const h = HOLES[hi];
            const cx = mx(h.cup[0]), cz = mz(h.cup[1]);
            cup.position.set(cx, 0.04, cz);
            cupRim.position.set(cx, 0.05, cz);
            pole.position.set(cx, 0.48, cz);
            flag.position.set(cx + 0.21, 0.80, cz);

            const wx = mx(h.wall.x + h.wall.w / 2);
            const wz = mz(h.wall.y + h.wall.h / 2);
            wallMesh.position.set(wx, 0.18, wz);
            wallMesh.scaling.set((h.wall.w / 220) * 1.25, 1, (h.wall.h / 220) * 10.4);
            bladeNode.setEnabled(h.spin);
            bladeNode.position.set(mx(260), 0.0, mz(268));
            bladeNode.rotation.y = game.ang ?? 0;

            ball.position.set(mx(game.ball.x), 0.15, mz(game.ball.y));
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
