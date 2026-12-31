// Penny Pusher (#184): Moving brass pusher shelf cascades coins and prize chips over the ledge.
const W = 480;
const H = 600;

function seedDeck(rng, frenzy) {
    const coins = [];
    for (let i = 0; i < 26; i++) {
        coins.push({
            x: 92 + rng() * (W - 184),
            y: 190 + rng() * 270,
            r: i < (frenzy ? 6 : 3) ? 16 : 13,
            prize: i < (frenzy ? 6 : 3),
            pts: i < (frenzy ? 6 : 3) ? 150 : 25,
            vy: 0,
            vx: 0,
        });
    }
    return coins;
}

export const GAME = {
    id: 'penny-pusher',
    name: 'Penny Pusher',
    tagline: 'Time brass coin drops behind the moving pusher shelf and cascade prize discs over the ledge.',
    games: { a: '20 Coins', b: 'Prize Frenzy' },
    labels: { left: '◀ Slot', fire: 'Drop Coin', right: 'Slot ▶' },
    how: [
        'Slide the overhead brass slot left and right across the upper shelf.',
        'Drop coins (Space or click) as the shelf pulls back to pack maximum pushing power.',
        'Push coins and ruby prize discs over the bottom lip—avoid the side loss chutes!',
    ],
    scores: 'Brass coin 25 · Ruby prize disc 150 (+1 bonus coin).',
    controls: '← / → move drop slot · Space / click drops coin · P pauses.',
    about: 'An original homage to seaside boardwalk coin-cascade pusher cabinets.',
    create({ mode = 'a', rng = Math.random } = {}) {
        const frenzy = mode === 'b';
        const g = {
            score: 0,
            over: false,
            coinsLeft: frenzy ? 28 : 20,
            dropX: 240,
            shelfPhase: 0,
            shelfY: 230,
            prevShelfY: 230,
            moveLeft: false,
            moveRight: false,
            cooldown: 0,
            flash: 0,
            flashText: '',
            deck: seedDeck(rng, frenzy),
            sounds: [],
            get counterLabel() { return 'Coins'; },
            get counter() { return this.coinsLeft; },
            hold(btn, down) {
                if (btn === 'left') this.moveLeft = down;
                if (btn === 'right') this.moveRight = down;
                if (btn === 'fire' && down) this.drop();
            },
            press(btn) {
                if (btn === 'fire') this.drop();
            },
            pointer(nx, _ny, _down, event) {
                this.dropX = Math.max(88, Math.min(W - 88, nx * W));
                if (event === 'down') this.drop();
            },
            drop() {
                if (this.over || this.coinsLeft <= 0 || this.cooldown > 0) return;
                this.coinsLeft--;
                this.cooldown = 0.22;
                const isPrize = frenzy && this.coinsLeft % 5 === 0;
                this.deck.push({
                    x: this.dropX + (rng() - 0.5) * 10,
                    y: Math.max(122, this.shelfY - 22),
                    r: isPrize ? 16 : 13,
                    prize: isPrize,
                    pts: isPrize ? 150 : 25,
                    vy: 90,
                    vx: (rng() - 0.5) * 18,
                });
                this.sounds.push('clink');
            },
            tick(dt) {
                if (this.over) return;
                if (this.flash > 0) this.flash = Math.max(0, this.flash - dt);
                if (this.cooldown > 0) this.cooldown = Math.max(0, this.cooldown - dt);
                if (this.moveLeft) this.dropX = Math.max(88, this.dropX - 210 * dt);
                if (this.moveRight) this.dropX = Math.min(W - 88, this.dropX + 210 * dt);

                this.prevShelfY = this.shelfY;
                this.shelfPhase += dt * 1.9;
                this.shelfY = 212 + Math.sin(this.shelfPhase) * 62;
                const pushDy = Math.max(0, this.shelfY - this.prevShelfY);

                // Moving pusher shelf nudges coins below its front lip forward.
                for (const c of this.deck) {
                    if (pushDy > 0 && c.y >= this.shelfY - 12 && c.y <= this.shelfY + 40) {
                        c.y += pushDy * 1.15;
                        c.vx += (rng() - 0.5) * 8;
                    }
                    c.x += c.vx * dt;
                    c.y += c.vy * dt;
                    c.vx *= 0.88;
                    c.vy *= 0.84;
                }

                // Pairwise coin-to-coin nudging (creates satisfying cascading piles).
                for (let i = 0; i < this.deck.length; i++) {
                    for (let j = i + 1; j < this.deck.length; j++) {
                        const a = this.deck[i], b = this.deck[j];
                        const dx = b.x - a.x, dy = b.y - a.y;
                        const dist = Math.hypot(dx, dy);
                        const minD = a.r + b.r - 2;
                        if (dist < minD && dist > 0.001) {
                            const nx = dx / dist, ny = dy / dist;
                            const push = (minD - dist) * 0.52;
                            a.x -= nx * push; a.y -= ny * push;
                            b.x += nx * push; b.y += ny * push;
                            if (Math.abs(ny) > 0.3) {
                                const transfer = (b.y > a.y ? 1 : -1) * push * 0.35;
                                if (b.y > a.y) b.y += transfer; else a.y += transfer;
                            }
                        }
                    }
                }

                const alive = [];
                for (const c of this.deck) {
                    // Side loss chutes
                    if (c.x < 58 || c.x > W - 58) {
                        this.sounds.push('drop');
                        continue;
                    }
                    // Bottom payout ledge!
                    if (c.y >= 498) {
                        this.score += c.pts;
                        if (c.prize) {
                            this.coinsLeft += 1;
                            this.flash = 1.0;
                            this.flashText = 'PRIZE +150 (+1 COIN)!';
                            this.sounds.push('jackpot');
                        } else {
                            this.sounds.push('chime');
                        }
                        continue;
                    }
                    if (c.y < 118) c.y = 118;
                    alive.push(c);
                }
                this.deck = alive;

                if (this.coinsLeft <= 0 && pushDy <= 0.01 && this.deck.every((c) => c.y < 490)) {
                    // Allow one final push cycle before ending if user has zero coins left.
                    if (this.shelfPhase > Math.PI * 2) {
                        this.over = true;
                        this.sounds.push('over');
                    }
                }
                if (this.coinsLeft <= 0 && this.deck.length === 0) {
                    this.over = true;
                    this.sounds.push('over');
                }
            },
            draw(ctx) {
                const bg = ctx.createLinearGradient(0, 0, 0, H);
                bg.addColorStop(0, '#23160f');
                bg.addColorStop(0.55, '#4c2c18');
                bg.addColorStop(1, '#261409');
                ctx.fillStyle = bg;
                ctx.fillRect(0, 0, W, H);

                // Side loss gutters
                ctx.fillStyle = '#0c0704';
                ctx.fillRect(0, 90, 56, H - 90);
                ctx.fillRect(W - 56, 90, 56, H - 90);
                ctx.fillStyle = 'rgba(216,75,54,0.45)';
                ctx.font = 'bold 11px ui-monospace, monospace';
                ctx.textAlign = 'center';
                ctx.fillText('LOST', 28, 320);
                ctx.fillText('LOST', W - 28, 320);

                // Brass payout deck & red lip
                ctx.fillStyle = '#6f4627';
                ctx.fillRect(56, 110, W - 112, 390);
                ctx.fillStyle = '#c89b44';
                ctx.fillRect(56, 496, W - 112, 12);

                // Lower payout tray glow
                ctx.fillStyle = '#140c07';
                ctx.fillRect(56, 508, W - 112, 74);
                ctx.fillStyle = '#ffe9a8';
                ctx.font = 'bold 14px ui-monospace, monospace';
                ctx.fillText('PAYOUT TRAY', 240, 550);

                // Moving brass pusher shelf
                const shelfGrad = ctx.createLinearGradient(0, this.shelfY - 46, 0, this.shelfY);
                shelfGrad.addColorStop(0, '#8c661c');
                shelfGrad.addColorStop(0.85, '#e8bf60');
                shelfGrad.addColorStop(1, '#fff1b5');
                ctx.fillStyle = shelfGrad;
                ctx.fillRect(58, this.shelfY - 46, W - 116, 46);
                ctx.strokeStyle = '#3a2208';
                ctx.lineWidth = 2;
                ctx.strokeRect(58, this.shelfY - 46, W - 116, 46);

                // Coins & ruby prize discs
                for (const c of this.deck) {
                    ctx.fillStyle = 'rgba(0,0,0,0.35)';
                    ctx.beginPath();
                    ctx.arc(c.x + 2, c.y + 4, c.r, 0, Math.PI * 2);
                    ctx.fill();

                    const cg = ctx.createRadialGradient(c.x - 4, c.y - 4, 2, c.x, c.y, c.r);
                    if (c.prize) {
                        cg.addColorStop(0, '#ffd4cc');
                        cg.addColorStop(0.55, '#d84b36');
                        cg.addColorStop(1, '#6b120d');
                    } else {
                        cg.addColorStop(0, '#fff4be');
                        cg.addColorStop(0.6, '#d4a64a');
                        cg.addColorStop(1, '#7a5410');
                    }
                    ctx.fillStyle = cg;
                    ctx.beginPath();
                    ctx.arc(c.x, c.y, c.r, 0, Math.PI * 2);
                    ctx.fill();
                    ctx.strokeStyle = c.prize ? '#ffe9a8' : '#573a0a';
                    ctx.lineWidth = 2;
                    ctx.stroke();
                }

                // Overhead brass drop slot
                ctx.fillStyle = '#d4a64a';
                ctx.fillRect(56, 54, W - 112, 16);
                ctx.fillStyle = '#ffe9a8';
                ctx.beginPath();
                ctx.moveTo(this.dropX - 18, 52);
                ctx.lineTo(this.dropX + 18, 52);
                ctx.lineTo(this.dropX, 88);
                ctx.closePath();
                ctx.fill();

                if (this.flash > 0) {
                    ctx.fillStyle = '#ffe9a8';
                    ctx.font = 'bold 20px Georgia, serif';
                    ctx.fillText(this.flashText, 240, 142);
                }
            },
        };
        return g;
    },
};
