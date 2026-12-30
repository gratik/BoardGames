import { Game } from '../rules.js';
import { ink, gap, ellipse, line, path, numberSegments, numberLit, LOWER } from '../lcd.js';

// Blackjack, the traditional card game, against a magpie who collects buttons. One pack, shuffled for every hand;
// the dealer stands on every 17. Twenty hands, and the score is the buttons you walk away with.
export const START = 200;
export const HANDS = 20;
const STAKES = [10, 20, 50, 100];
const SLOTS = 6;
const HURRY = 10_000; // Game B: how long there is to make up your mind

/** The best total for a hand, and whether an ace in it still counts eleven. A card is 0 to 51, by suit then rank. */
export function total(cards) {
    const hard = cards.reduce((sum, c) => sum + Math.min(10, c % 13 + 1), 0);
    const soft = cards.some((c) => c % 13 === 0) && hard + 10 <= 21;
    return { points: soft ? hard + 10 : hard, soft };
}

const natural = (cards) => cards.length === 2 && total(cards).points === 21;

export class MagpiesTable extends Game {
    constructor(options) {
        super(options);
        this.score = START;
        this.stake = STAKES[0];
        this.hand = 0;
        this.you = [];
        this.split = [];
        this.finished = [];
        this.dealer = [];
        this.insured = false;
        this.insurance = 0;
        this.splitAces = false;
        this.splitActive = false;
        /** 'stake' between hands, 'yours' while you choose, 'hers' while the magpie draws. */
        this.stage = 'stake';
        this.result = null;
        this.left = HURRY;
    }

    beatMs() { return 620; }

    passing(ms) {
        if (this.mode !== 'b' || !['yours', 'insurance'].includes(this.stage)) return;
        this.left -= ms;
        if (this.left <= 0) {
            if (this.stage === 'insurance') this.afterInsurance();
            else this.stand();
        }
    }

    /** A whole pack in a fair order. */
    shuffle() {
        const pack = Array.from({ length: 52 }, (_, i) => i);
        for (let i = pack.length - 1; i > 0; i--) {
            const j = Math.floor(this.rng() * (i + 1));
            [pack[i], pack[j]] = [pack[j], pack[i]];
        }
        return pack;
    }

    button(b) {
        if (this.stage === 'stake') {
            if (b === 'card') this.deal();
            if (b === 'stake') this.raise();
        } else if (this.stage === 'insurance') {
            if (b === 'stake') this.takeInsurance();
            if (b === 'card' || b === 'stand' || b === 'double') this.afterInsurance();
        } else if (this.stage === 'yours') {
            if (b === 'card') this.draw();
            if (b === 'stand') this.stand();
            if (b === 'double') this.double();
            if (b === 'stake') this.splitPair();
        }
    }

    raise() {
        const next = STAKES[(STAKES.indexOf(this.stake) + 1) % STAKES.length];
        this.stake = next <= this.score ? next : STAKES[0];
        this.result = null;
        this.sounds.push('tick');
    }

    deal() {
        this.pack = this.shuffle();
        this.hand++;
        this.bet = this.stake;
        this.score -= this.bet;
        this.you = [this.pack.pop(), this.pack.pop()];
        this.split = [];
        this.finished = [];
        this.splitAces = false;
        this.splitActive = false;
        this.insured = false;
        this.insurance = 0;
        this.dealer = [this.pack.pop(), this.pack.pop()];
        this.result = null;
        this.stage = 'yours';
        this.left = HURRY;
        this.sounds.push('drop');
        if (natural(this.you)) this.settle();
        else if (this.dealer[0] % 13 === 0) this.stage = 'insurance';
        else if (natural(this.dealer)) this.settle();
    }

    draw() {
        this.you.push(this.pack.pop());
        this.left = HURRY;
        this.sounds.push('tick');
        const { points } = total(this.you);
        if (points >= 21) this.stand();
    }

    /** Twice the stake, one more card and no more. */
    double() {
        if (this.splitActive || this.you.length !== 2 || this.score < this.bet) return;
        this.score -= this.bet;
        this.bet *= 2;
        this.draw();
        if (this.stage === 'yours') this.stand();
    }

    canSplit() {
        return !this.splitActive && this.you.length === 2 && this.score >= this.bet && this.you[0] % 13 === this.you[1] % 13;
    }

    splitPair() {
        if (!this.canSplit()) return;
        this.score -= this.bet;
        this.sounds.push('stage');
        const [left, right] = this.you;
        this.splitAces = left % 13 === 0;
        this.splitActive = true;
        this.you = [left, this.pack.pop()];
        this.split = [[right, this.pack.pop()]];
        this.left = HURRY;
        if (this.splitAces || total(this.you).points === 21) this.stand();
    }

    takeInsurance() {
        const stake = Math.floor(this.bet / 2);
        if (stake <= 0 || this.score < stake || this.insured) return;
        this.score -= stake;
        this.insurance = stake;
        this.insured = true;
        this.sounds.push('tick');
        this.afterInsurance();
    }

    afterInsurance() {
        if (natural(this.dealer)) { this.settle(); return; }
        this.stage = 'yours';
        this.left = HURRY;
    }

    stand() {
        if (this.split.length > 0) {
            this.finished.push([...this.you]);
            this.you = this.split.shift();
            this.left = HURRY;
            this.sounds.push('tick');
            if (!this.splitAces && total(this.you).points < 21) return;
        }
        // The dealer only draws if at least one hand can still win.
        if (total(this.you).points > 21 && this.finished.every(hand => total(hand).points > 21)) {
            this.settle();
            return;
        }
        this.stage = 'hers';
        this.sinceBeat = 0;
    }

    // The magpie turns her card over and draws, one card a beat.
    beat() {
        if (this.stage !== 'hers') return;
        if (total(this.dealer).points >= 17) { this.settle(); return; }
        this.dealer.push(this.pack.pop());
        this.sounds.push('tick');
    }

    settle() {
        const hands = [...this.finished, this.you];
        const her = total(this.dealer).points;
        const hers = natural(this.dealer);
        let back = 0;
        let blackjacks = 0;
        this.stage = 'stake';
        if (this.insured && hers) this.score += this.insurance * 3;
        for (const hand of hands) {
            const you = total(hand).points;
            const mine = !this.splitActive && hand.length === 2 && natural(hand);
            if (mine && !hers) { back += this.bet * 2.5; blackjacks++; }
            else if (you > 21 || (hers && !mine) || (her <= 21 && her > you)) back += 0;
            else if (you === her) back += this.bet;
            else back += this.bet * 2;
        }
        const wager = this.bet * hands.length;
        this.pay(blackjacks > 0 && hands.length === 1 ? 'blackjack' : back > wager ? 'win' : back < wager ? 'lose' : 'draw', back);
        if (this.stake > this.score) this.stake = STAKES[0];
        if (this.hand >= HANDS || this.score < STAKES[0]) { this.over = true; this.sounds.push('over'); }
    }

    pay(result, back) {
        this.result = result;
        this.score += back;
        this.sounds.push({ blackjack: 'forgiven', win: 'home', draw: 'point', lose: 'miss' }[result]);
    }

    lit() {
        const hidden = this.stage === 'yours' || this.stage === 'insurance';
        // A long hand slides along: the last few cards show, and the total counts them all.
        const show = (who, cards) => cards.slice(-SLOTS).flatMap((c, i) => (who === 'her' && hidden && i === 1
            ? [`her-card-${i}`, `her-back-${i}`]
            : [`${who}-card-${i}`, `${who}-rank-${i}-${c % 13}`, `${who}-suit-${i}-${Math.floor(c / 13)}`]));
        const blink = this.left > 3000 || this.sinceBeat < this.beatMs() / 2;
        return [
            ...show('her', this.dealer), ...show('you', this.you),
            ...(this.dealer.length ? numberLit('her-total', total(hidden ? this.dealer.slice(0, 1) : this.dealer).points, 2) : []),
            ...(this.you.length ? numberLit('you-total', total(this.you).points, 2) : []),
            ...numberLit('stake', this.stage === 'stake' ? this.stake : this.bet, 3), ...numberLit('hand', Math.max(1, this.hand), 2),
            ...(this.result ? [this.result] : this.stage === 'insurance' ? ['insurance'] : this.stage === 'yours' && blink ? ['choose'] : []),
            this.result === 'lose' ? 'magpie-pleased' : 'magpie',
        ];
    }

    /** What a careful player would do: for the machine playing itself. */
    advise() {
        if (this.stage === 'stake') return 'card';
        if (this.stage === 'insurance') return 'card';
        if (this.stage !== 'yours') return null;
        const { points, soft } = total(this.you);
        const up = total(this.dealer.slice(0, 1)).points;
        const canDouble = !this.splitActive && this.you.length === 2 && this.score >= this.bet;
        if (this.canSplit() && (this.you[0] % 13 === 0 || this.you[0] % 13 === 7)) return 'stake';
        if (canDouble && !soft && (points === 11 || (points === 10 && up < 10))) return 'double';
        if (soft) return points >= 19 || (points === 18 && up < 9) ? 'stand' : 'card';
        if (points >= 17) return 'stand';
        return points >= 13 && up < 7 ? 'stand' : 'card';
    }
}

const at = (x, y, body) => `<g transform="translate(${x} ${y})">${body}</g>`;
const word = (x, y, text, size = 26) => `<text class="ink" x="${x}" y="${y}" font-size="${size}" font-weight="800" text-anchor="middle" font-family="ui-monospace, Menlo, Consolas, monospace">${text}</text>`;
const RANKS = ['A', '2', '3', '4', '5', '6', '7', '8', '9', '10', 'J', 'Q', 'K'];
const SUITS = [
    ink('M0-13C5-5 14 0 14 6 14 13 5 14 2 9L5 15H-5L-2 9C-5 14-14 13-14 6-14 0-5-5 0-13Z'),
    ink('M0 14C-5 6-14 1-14-6-14-14-3-14 0-6 3-14 14-14 14-6 14 1 5 6 0 14Z'),
    ink('M0-15L11 0 0 15-11 0Z'),
    ink('M-6-7a6 6 0 1 1 12 0 6 6 0 0 1-1 3 6 6 0 1 1-3 10L5 14H-5L-2 6a6 6 0 1 1-3-10 6 6 0 0 1-1-3Z'),
];
const cardFace = ink('M-29-40H29C32-40 33-38 33-36V36C33 38 32 40 29 40H-29C-32 40-33 38-33 36V-36C-33-38-32-40-29-40Z') + gap('M-30-37H30V37H-30Z');
const cardBack = ink('M-25-32H25V32H-25Z') + gap('M0-26L20 0 0 26-20 0ZM0-15L-11 0 0 15 11 0Z');

/** The dealer: a magpie in a bow tie behind the table, whose edge is at 0. */
const magpie = (beak) => ink('M-40 0C-46-30-34-52-16-60-24-82-10-98 8-98 24-98 34-86 32-72 30-62 26-58 22-56 40-46 46-24 40 0Z')
    + gap('M-14-44C-22-30-22-12-16 0H16C24-14 22-34 12-46Z') + gap('M8-84a5 5 0 1 0 10 0 5 5 0 1 0-10 0Z') + ink('M11-84a2 2 0 1 0 4 0 2 2 0 1 0-4 0Z')
    + beak + ink('M-12-50L0-44 12-50V-36L0-42-12-36Z') + ink('M-38-12L-92-34-86-20-96-14-60-4Z');
const shut = ink('M28-84L58-74 28-68Z');
const open = ink('M28-86L58-88 32-76ZM30-74L54-66 28-66Z');

function art() {
    const segments = { ...numberSegments('her-total', 412, 122, 2), ...numberSegments('you-total', 412, LOWER + 24, 2), ...numberSegments('stake', 90, LOWER + 246, 3), ...numberSegments('hand', 330, LOWER + 246, 2) };
    const x = (i) => 56 + i * 73;
    for (const [who, y] of [['her', 222], ['you', LOWER + 114]]) {
        for (let i = 0; i < SLOTS; i++) {
            segments[`${who}-card-${i}`] = at(x(i), y, cardFace);
            RANKS.forEach((rank, r) => { segments[`${who}-rank-${i}-${r}`] = word(x(i), y - 3, rank, 34); });
            SUITS.forEach((suit, s) => { segments[`${who}-suit-${i}-${s}`] = at(x(i), y + 19, suit); });
        }
    }
    segments['her-back-1'] = at(x(1), 222, cardBack);
    segments.magpie = at(210, 164, magpie(shut));
    segments['magpie-pleased'] = at(210, 164, magpie(open)) + line([[282, 80], [294, 72]], 4) + line([[284, 98], [298, 98]], 4);
    segments.blackjack = word(210, LOWER + 200, 'BLACKJACK!');
    segments.win = word(210, LOWER + 200, 'YOU WIN');
    segments.lose = word(210, LOWER + 200, 'SHE WINS');
    segments.draw = word(210, LOWER + 200, 'A DRAW');
    segments.choose = word(210, LOWER + 200, 'YOUR TURN');
    segments.insurance = word(210, LOWER + 200, 'INSURANCE?');

    const g = LOWER;
    const label = (lx, ly, text) => `<text x="${lx}" y="${ly}" font-size="13" font-weight="700" fill="#f3ead2" text-anchor="middle" font-family="var(--font)">${text}</text>`;
    const button = (cx, cy, r, colour) => ellipse(cx, cy, r, r, colour) + [[-1, -1], [1, -1], [-1, 1], [1, 1]].map(([a, b]) => ellipse(cx + a * r * 0.27, cy + b * r * 0.27, r * 0.13, r * 0.13, '#5b4632')).join('');
    const print = `
        <rect width="480" height="300" fill="#d9e3e6"/>${path('M0 0H480V50H0Z', '#efe6d2')}
        ${path('M20 50C60 90 60 130 20 164H0V50ZM460 50C420 90 420 130 460 164H480V50Z', '#b7c8ce')}
        ${path('M116 62H304V68H116Z', '#a98b63')}${button(330, 98, 13, '#d99a5b')}${button(358, 84, 9, '#7fa7a0')}${button(94, 92, 11, '#c26f6a')}
        ${path('M0 164H480V300H0Z', '#7fae93')}${path('M0 164H480V174H0Z', '#8a6a4c')}
        ${path('M404 114H462V160H404Z', '#f3ead2')}
        <rect y="${g}" width="480" height="300" fill="#7fae93"/>
        ${path(`M404 ${g + 16}H462V${g + 62}H404Z`, '#f3ead2')}
        ${path(`M96 ${g + 174}H324V${g + 208}H96Z`, '#a5c9b1')}
        ${path(`M0 ${g + 222}H480V${g + 300}H0Z`, '#8a6a4c')}
        ${path(`M80 ${g + 240}H162V${g + 282}H80ZM320 ${g + 240}H380V${g + 282}H320Z`, '#f3ead2')}
        ${label(121, g + 295, 'STAKE')}${label(350, g + 295, `HAND OF ${HANDS}`)}
        ${button(40, g + 258, 17, '#d99a5b')}${button(204, g + 256, 13, '#c26f6a')}${button(230, g + 268, 10, '#7fa7a0')}${button(436, g + 260, 16, '#7fa7a0')}`;
    return { print, segments, score: [26, 10] };
}

export default {
    id: 'magpies-table',
    name: 'The Magpie’s Table',
    tagline: 'Blackjack for buttons, against a dealer who likes shiny things.',
    about: 'Blackjack is a traditional card game. The magpie, her table and the drawings are our own, and the buttons are only for play.',
    screens: 2,
    pad: 'cards',
    /** The cards decide, so there are no misses, and a good player can lose. */
    luck: true,
    plate: '#2f6b57',
    missMark: '',
    how: [
        'You have 200 buttons and 20 hands. Your score is what you walk away with.',
        'Stake changes the stake between hands: 10, 20, 50 or 100. Card deals.',
        'Get closer to 21 than the magpie without going over. Court cards count 10, and an ace 11 or 1. Card takes another, Stand stops.',
        'Double doubles the stake for exactly one more card, on your first two cards only.',
        'The magpie draws to 16 and stands on every 17. A win pays the stake, and an ace with a ten or a court card, dealt straight off, pays one and a half times. A draw gives the stake back.',
        'In Game B you have ten seconds for each choice, or you stand.',
        'Stake splits a matching pair once. Each hand costs the original stake. Split aces get one more card each. Split hands cannot double, and 21 pays as an ordinary win.',
        'When offered insurance, press Stake to bet half your stake that the dealer has blackjack. It pays 2 to 1. Any other button declines. Game B declines after ten seconds.',
    ],
    games: { a: 'Take your time', b: 'Ten seconds to choose' },
    still: ['magpie', 'her-card-0', 'her-rank-0-9', 'her-suit-0-0', 'her-card-1', 'her-back-1', 'you-card-0', 'you-rank-0-0', 'you-suit-0-1', 'you-card-1', 'you-rank-1-6', 'you-suit-1-3',
        ...numberLit('her-total', 10, 2), ...numberLit('you-total', 18, 2), ...numberLit('stake', 20, 3), ...numberLit('hand', 7, 2), 'choose'],
    create: (options) => new MagpiesTable(options),
    art,
};
