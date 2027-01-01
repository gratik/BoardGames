// Breadbin Maze (Commodore 64, 1982 style) — flip-screen treasure mansion explorer (B-565).
export function createBreadbinMaze({ mode = 'a' } = {}) {
    const W = 320, H = 200;
    const GW = 8, GH = 5;
    let px = 0, py = 2, room = 1, score = 0, gems = 0, over = false;
    let gem = { x: 6, y: 1 };
    let keyItem = { x: 3, y: 4, got: false };
    let pen = null;
    let message = 'Collect the golden gem & silver key, then exit through the cyan right doorway!';
    function wallsFor(r) {
        return r % 2 === 1
            ? new Set(['2,1', '2,2', '5,2', '5,3'])
            : new Set(['3,0', '3,1', '4,3', '4,4']);
    }
    function draw() {
        if (!pen) return;
        pen.fillStyle = '#312e81';
        pen.fillRect(0, 0, W, H);
        pen.fillStyle = '#1e1b4b';
        pen.fillRect(16, 16, W - 32, H - 32);
        const tw = (W - 32) / GW, th = (H - 32) / GH;
        const walls = wallsFor(room);
        for (let y = 0; y < GH; y++) {
            for (let x = 0; x < GW; x++) {
                const bx = 16 + x * tw, by = 16 + y * th;
                if (walls.has(`${x},${y}`)) {
                    pen.fillStyle = '#6366f1';
                    pen.fillRect(bx + 2, by + 2, tw - 4, th - 4);
                    pen.fillStyle = '#a5b4fc';
                    pen.fillRect(bx + 4, by + 4, tw - 8, 4);
                } else {
                    pen.strokeStyle = 'rgba(165, 180, 252, 0.14)';
                    pen.strokeRect(bx, by, tw, th);
                }
            }
        }
        // Exit doorway on far right middle
        pen.fillStyle = keyItem.got ? '#4ade80' : '#0ea5e9';
        pen.fillRect(W - 22, 16 + 2 * th + 4, 8, th - 8);
        // Gem
        if (gem) {
            pen.fillStyle = '#fbbf24';
            const gx = 16 + gem.x * tw + tw / 2, gy = 16 + gem.y * th + th / 2;
            pen.beginPath(); pen.moveTo(gx, gy - 9); pen.lineTo(gx + 9, gy); pen.lineTo(gx, gy + 9); pen.lineTo(gx - 9, gy); pen.closePath(); pen.fill();
        }
        // Key
        if (!keyItem.got) {
            pen.fillStyle = '#e2e8f0';
            const kx = 16 + keyItem.x * tw + tw / 2, ky = 16 + keyItem.y * th + th / 2;
            pen.beginPath(); pen.arc(kx - 4, ky, 5, 0, Math.PI * 2); pen.fill();
            pen.fillRect(kx, ky - 2, 10, 4);
        }
        // Explorer
        const ex = 16 + px * tw + tw / 2, ey = 16 + py * th + th / 2;
        pen.fillStyle = '#38bdf8';
        pen.fillRect(ex - 8, ey - 8, 16, 16);
        pen.fillStyle = '#fef08a';
        pen.fillRect(ex - 4, ey - 5, 8, 5);
        pen.fillStyle = '#e0e7ff';
        pen.font = 'bold 10px monospace';
        pen.fillText(`ROOM ${room}  GEMS ${gems}`, 20, 12);
    }
    function nextRoom() {
        const target = mode === 'b' ? 5 : 3;
        if (room >= target) {
            over = true; score += 200;
            message = `Escaped the mansion with ${gems} gems! Score ${score}.`;
            return;
        }
        room += 1; px = 0; py = 2;
        gem = { x: (room % 2 === 0 ? 5 : 6), y: (room % 2 === 0 ? 2 : 1) };
        keyItem = { x: (room % 2 === 0 ? 2 : 3), y: (room % 2 === 0 ? 4 : 0), got: false };
        message = `Entered Room ${room}! Find the key and gem.`;
    }
    return {
        get score() { return score; },
        get scoreLabel() { return 'Score'; },
        get roundLabel() { return over ? 'Escaped' : `Room ${room}`; },
        get over() { return over; },
        get message() { return message; },
        move(dx, dy, playBeep) {
            if (over) return false;
            const nx = px + dx, ny = py + dy;
            if (nx === GW && ny === 2 && keyItem.got) {
                nextRoom(); playBeep?.(720, 0.1); draw(); return true;
            }
            if (nx < 0 || nx >= GW || ny < 0 || ny >= GH) return false;
            if (wallsFor(room).has(`${nx},${ny}`)) return false;
            px = nx; py = ny;
            if (gem && px === gem.x && py === gem.y) {
                gems += 1; score += 100; gem = null;
                playBeep?.(660, 0.08); message = 'Treasure gem claimed! +100.';
            }
            if (!keyItem.got && px === keyItem.x && py === keyItem.y) {
                keyItem.got = true; score += 50;
                playBeep?.(520, 0.08); message = 'Door unlocked! Exit through the green right gate.';
            }
            draw();
            return true;
        },
        key(k, playBeep) {
            if (k === 'ArrowLeft' || k === 'a') this.move(-1, 0, playBeep);
            if (k === 'ArrowRight' || k === 'd') this.move(1, 0, playBeep);
            if (k === 'ArrowUp' || k === 'w') this.move(0, -1, playBeep);
            if (k === 'ArrowDown' || k === 's') this.move(0, 1, playBeep);
        },
        step() {},
        draw,
        mount(host) {
            const c = document.createElement('canvas'); c.width = W; c.height = H; pen = c.getContext('2d');
            c.addEventListener('pointerdown', (e) => {
                const b = c.getBoundingClientRect();
                const cx = (e.clientX - b.left) / b.width * W;
                const cy = (e.clientY - b.top) / b.height * H;
                const tw = (W - 32) / GW, th = (H - 32) / GH;
                const dx = (cx - (16 + px * tw + tw / 2));
                const dy = (cy - (16 + py * th + th / 2));
                if (Math.abs(dx) > Math.abs(dy)) this.move(dx > 0 ? 1 : -1, 0);
                else this.move(0, dy > 0 ? 1 : -1);
            });
            host.appendChild(c); draw();
        },
    };
}

export const GAME = {
    id: 'breadbin-maze', system: 'c64', name: 'Breadbin Maze',
    tagline: 'Commodore 64 style: explore flip-screen treasure mansion rooms for gems and keys.',
    games: { a: '3 Rooms', b: '5 Rooms' },
    how: ['Move with arrow keys or tap toward the direction you want to step.', 'Grab the silver key to turn the right doorway green, plus bonus gems.', 'Original open-source Commodore 64 museum game.'],
    controls: 'Arrow keys / WASD or tap directional side.',
    about: '100% original open-source tribute to 1982 Commodore 64 flip-screen adventure mazes.',
    create: createBreadbinMaze,
};
