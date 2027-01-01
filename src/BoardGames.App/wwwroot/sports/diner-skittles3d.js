// Real 3D Babylon.js WebGL renderer for Diner Skittles (#227): maple alley, gutters, 10 pins & ball.
import { createEMScene } from '../electromech/em3d-utils.js';

const VIEWS = [
    { name: 'Bowler View', alpha: -Math.PI / 2, beta: 1.08, radius: 9.2, targetY: 0.2, targetZ: 0.3 },
    { name: 'Pin Deck', alpha: -0.62, beta: 1.15, radius: 7.4, targetY: 0.25, targetZ: 1.4 },
    { name: 'Overhead', alpha: -Math.PI / 2, beta: 0.24, radius: 9.8, targetY: 0.0, targetZ: 0.1 },
];

const mx = (x) => ((x - 260) / 134) * 1.55;
const mz = (y) => ((260 - y) / 220) * 2.85;

export async function mountSkittles3D(container) {
    const ctx = await createEMScene(container, VIEWS, [0.09, 0.05, 0.02]);
    const { B, scene, mat, box, cyl } = ctx;

    const mMaple = mat('skMaple', '#9d703b', { spec: '#ffeed1', pow: 48 });
    const mGutter = mat('skGut', '#1a0f08', { spec: '#000000', pow: 4 });
    const mOak = mat('skOak', '#4a2a14', { spec: '#b87d44', pow: 28 });
    const mPin = mat('skPin', '#f8fafc', { spec: '#ffffff', pow: 64 });
    const mStripe = mat('skStr', '#dc2626', { spec: '#fecaca', pow: 40 });
    const mBall = mat('skBall', '#1d4ed8', { spec: '#dbeafe', pow: 128 });

    box('base', 4.4, 0.26, 6.6, 0, -0.22, 0, mOak);
    box('gutL', 0.44, 0.14, 6.4, -1.82, -0.06, 0, mGutter);
    box('gutR', 0.44, 0.14, 6.4, 1.82, -0.06, 0, mGutter);
    box('lane', 3.16, 0.20, 6.2, 0, -0.02, 0, mMaple);

    const pinNodes = Array.from({ length: 10 }, (_, i) => {
        const root = new B.TransformNode(`spin${i}`, scene);
        cyl(`spb${i}`, 0.24, 0.56, 0, 0.28, 0, mPin, root, 14);
        cyl(`sps${i}`, 0.25, 0.09, 0, 0.40, 0, mStripe, root, 14);
        const top = B.MeshBuilder.CreateSphere(`spt${i}`, { diameter: 0.20, segments: 10 }, scene);
        top.position.set(0, 0.62, 0); top.material = mPin; top.parent = root;
        return root;
    });

    const ball = B.MeshBuilder.CreateSphere('skBallMesh', { diameter: 0.44, segments: 18 }, scene);
    ball.material = mBall;

    return {
        get cameraName() { return ctx.cameraName; },
        cycleCamera() { return ctx.cycleCamera(); },
        render(game) {
            (game.pins ?? []).forEach((p, i) => {
                const n = pinNodes[i];
                if (!n) return;
                n.position.set(mx(p.x), p.up ? 0.08 : 0.18, mz(p.y));
                n.rotation.x = p.up ? 0 : Math.PI / 2.05;
            });
            if (game.ball) {
                ball.setEnabled(true);
                ball.position.set(mx(game.ball.x), 0.30, mz(game.ball.y));
            } else {
                ball.setEnabled(true);
                ball.position.set(0, 0.30, mz(468));
            }
            scene.render();
        },
        dispose() { ctx.dispose(); },
    };
}
