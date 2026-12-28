import { Game } from '../rules.js';
import { ink, gap, path, ellipse, limb, BARS, DIGITS } from '../lcd.js';

const TARGET = 99;

/** The bars that make up a number on a baker's sign. */
const numeral = (side, n) => [...DIGITS[n]].map(bar => side + '-bar-' + bar);

class PieNoon extends Game {
    constructor(options) {
        super(options);
        this.right = 0;
        this.restart();
    }

    get record() {
        return this.over && this.mode === 'a' && this.score > this.right ? this.score - this.right : null;
    }

    restart() {
        this.phase = 'wait';
        this.wait = 850 + Math.floor(this.rng() * 901);
        this.numbers = [0, 1].map(() => 1 + Math.floor(this.rng() * 9));
        this.moves = [null, null];
        this.poses = ['ready', 'ready'];
        this.sinceBeat = 0;
    }

    wants(i) { return this.numbers[i] >= this.numbers[1 - i] ? 'throw' : 'duck'; }

    advise() {
        if (this.phase !== 'up' || this.moves[0] || this.sinceBeat < 180) return null;
        return this.wants(0) === 'throw' ? 'ul' : 'll';
    }

    button(key) {
        const side = this.mode === 'a' || key[1] === 'l' ? 0 : 1;
        this.act(side, key[0] === 'u' ? 'throw' : 'duck');
    }

    act(i, move) {
        if (this.phase === 'result' || this.moves[i]) return;
        // A blind bid takes effect at the reveal, even if both players bid early.
        this.moves[i] = { move, at: this.phase === 'wait' ? 0 : this.sinceBeat, guess: this.phase === 'wait' };
    }

    beatMs() {
        if (this.phase === 'wait') return this.wait;
        if (this.phase === 'result') return 830;
        const first = Math.min(this.moves[0]?.at ?? Infinity, this.moves[1]?.at ?? Infinity);
        return Math.min(this.cpu, 900, first + 32);
    }

    beat() {
        const deadline = this.beatMs();
        if (this.phase === 'result') {
            if (Math.max(this.score, this.right) === TARGET) {
                this.over = true;
                this.sounds.push('fanfare');
            } else this.restart();
        } else if (this.phase === 'wait') {
            this.phase = 'up';
            this.sinceBeat = 0;
            this.cpu = this.mode === 'a' ? 354 + this.rng() * 300 - this.score : Infinity;
            this.sounds.push('tick');
        } else if (deadline === this.cpu) {
            const correct = this.wants(1);
            this.moves[1] = { at: this.cpu, move: this.rng() < 0.05 ? (correct === 'throw' ? 'duck' : 'throw') : correct };
            // Keep both reactions on the same clock after the machine acts.
            this.sinceBeat += deadline;
            this.cpu = Infinity;
        } else this.resolve();
    }

    resolve() {
        this.phase = 'result';
        this.sinceBeat = 0;
        const [a, b] = this.moves;
        if (!a && !b) return;
        const equal = this.numbers[0] === this.numbers[1];
        const together = a && b && a.at === b.at;
        if (together && a.move !== this.wants(0) && b.move !== this.wants(1)) {
            this.poses = [a.move + '-wrong', b.move + '-wrong'];
            // The other baker is paid for each mistake.
            this.award(b.guess ? 3 : 2, a.guess ? 3 : 2);
            return;
        }
        if (equal && a?.move === 'throw' && b?.move === 'throw' && Math.abs(a.at - b.at) <= 32) {
            this.poses = [a.move, b.move];
            this.award(1, 1);
            return;
        }
        // On the same tick prefer a correct move, then a dodge.
        let first = (a?.at ?? Infinity) <= (b?.at ?? Infinity) ? 0 : 1;
        if (together && (a.move !== this.wants(0) || (b.move === 'duck' && this.wants(1) === 'duck'))) first = 1;
        const { move, guess } = this.moves[first];
        this.poses[first] = move;
        const wrong = move !== this.wants(first);
        const winner = wrong ? 1 - first : first;
        // A guess risks more than it wins, or throwing blind every time would beat everyone.
        const points = wrong ? (guess ? 3 : 2) : move === 'throw' && !guess ? 3 : 2;
        if (wrong) this.poses[first] += '-wrong';
        else this.poses[1 - first] = move === 'throw' ? 'splat' : 'throw';
        this.award(winner ? 0 : points, winner ? points : 0);
    }

    award(left, right) {
        this.score = Math.min(TARGET, this.score + left);
        this.right = Math.min(TARGET, this.right + right);
        this.sounds.push(this.poses.includes('splat') ? 'splat' : 'point');
    }

    lit() {
        const ids = [];
        this.poses.forEach((pose, i) => {
            ids.push(i + '-' + pose.split('-')[0]);
            if (pose === 'duck' && this.poses[1 - i] === 'throw') ids.push(i + '-flying');
            if (pose.endsWith('-wrong')) ids.push(i + '-wrong');
            if (this.phase !== 'wait') ids.push(i + '-sign', ...numeral(i, this.numbers[i]));
        });
        return ids;
    }
}

export default {
    id: 'pie-noon',
    name: 'Pie Noon',
    tagline: 'Two raccoons face off on Bakery Street. Who gets a face full of custard?',
    like: { name: 'Judge', year: 1980 },
    pad: 'duel',
    target: TARGET,
    plate: '#a64336',
    how: [
        'Watch the signs. Throw if your number is higher. Duck if it is lower. The first move counts.',
        'A hit scores 3 points. A dodge scores 2. A wrong move gives the other baker 2 points.',
        'On a tie, throw. If both throw together, each scores 1 point.',
        'You can guess before the signs go up, and your first choice stands. A right guess scores 2 points. A wrong one gives away 3.',
        'The first to 99 wins.',
    ],
    games: { a: 'Play the left baker against the machine', b: 'Two players share the screen' },
    still: ['0-sign', ...numeral(0, 8), '1-sign', ...numeral(1, 3), '0-throw', '1-splat'],
    create: options => new PieNoon(options),
    art,
};


const pie = ink('M-24 0Q-20-7-15-6Q-12-13-5-11Q0-17 5-11Q13-13 16-6Q22-6 24 0L17 11H-17Z')
    + gap('M-19 0H19L17 4H-17ZM-9-5l3-5 3 1-3 5ZM2-9l3-1 3 5-3 1Z');

const face = ink('M-32-6Q-43-43-17-28Q-5-34 12-28Q34-45 27-12L39 3L33 5L38 11Q12 32-20 19L-38 9L-32 6L-41 3Z')
    + gap('M-30-14Q-36-31-23-24ZM17-24Q28-33 23-16ZM-33-3Q-13-26 5-10Q17-22 29-5Q16-13 9 4H1Q-10-12-33-3Z')
    + gap('M-13 0a5 6 0 1 0 10 0a5 6 0 1 0-10 0M14-1a4 5 0 1 0 8 0a4 5 0 1 0-8 0M-8 13Q4-2 23 9Q17 25-8 13Z')
    + ink('M-7 0a2 4 0 1 0 4 0a2 4 0 1 0-4 0M18-1h4v6h-4ZM3 8Q8 5 15 8Q10 18 3 8Z')
    // Puffy toque, with a folded band.
    + ink('M-25-26L-27-38C-49-41-38-66-21-58C-15-77 9-67 7-57C30-62 31-39 15-38L12-25Z')
    + gap('M-22-30L-23-37H12L10-30ZM-18-42Q-26-59-31-49Q-32-60-22-54L-14-42ZM-6-43Q-10-60-2-60L-2-43Z');

const custard = ink('M-36-5Q-64-28-27-17Q-31-41-9-23Q11-44 17-19Q52-35 33-8Q63 7 31 11Q30 39 17 19Q13 50 5 25Q-9 14-16 28Q-30 34-27 14Q-56 20-36-5Z')
    + gap('M-30-7Q-43-19-21-12Q-24-30-7-16Q10-32 13-12Q37-23 26-4Q48 4 25 6Q24 24 17 11Q8 10 10 27Q2 8-13 17Q-24 26-21 7Q-41 15-30-7Z')
    + ink('M-18-6l12 5-12 6v-4l6-2-6-2ZM18-6L6-1l12 6v-4l-6-2 6-2ZM-3 9Q1 2 6 9ZM39-25q9-18 14-9t-14 9M42 17q19 2 13 9t-13-9');

function baker(pose) {
    const low = pose === 'duck';
    const tossing = pose === 'throw';
    const hit = pose === 'splat';
    const tail = ink('M-23 58C-89 83-113 23-79 4C-55-10-48 18-62 27C-71 36-51 47-28 35Z')
        + gap('M-87 18Q-75 12-62 24L-66 31Q-79 22-91 30ZM-89 42L-65 38L-59 44L-81 53ZM-69 60L-50 46H-41L-52 65Z');
    const apron = ink('M-19 15Q-36 23-39 59Q-18 75 28 62Q30 32 17 15Z')
        + gap('M-8 24L15 21L22 57Q6 64-17 57Z') + ink('M-7 40H14Q6 58-7 40Z');
    const feet = ink('M-29 57L-39 74Q-46 89-17 83L-13 79L-20 74L-8 61ZM4 61L13 83H42Q46 72 26 72L23 55Z');
    const arm = tossing ? limb([[18,32],[48,37],[71,10]],14) + ink('M65 9L68-3L73 3L84-5Q91 8 73 16Z')
        + gap('M28 30L43 29L44 33L28 35Z') + ink('M84 14L118 7L94 17ZM86 24L105 20L96 26Z')
        : limb([[16,30],[33,59],[55,34]],13) + '<g transform="translate(56 23)">' + pie + '</g>';
    return tail + feet + (low ? '<g transform="translate(7 35) scale(1 .52)">' : '<g>') + apron + arm + '</g>'
        + '<g transform="' + (low ? 'translate(8 45) scale(.66) rotate(22)' : hit ? 'translate(-6 0) rotate(-14)' : tossing ? 'translate(10 0) rotate(8)' : '') + '">'
        + face + (hit ? custard : '') + '</g>';
}

function art() {
    const segments = {};
    let print = path('M0 0H480V300H0Z', '#f9ebce') + ellipse(240, 96, 35, 35, '#f5c26a')
        + path('M0 190L202 155V136L224 120L245 136V162L280 133V156L480 184V274H0Z', '#e4b793')
        + path('M0 234L240 208L480 234V300H0Z', '#ddc8ad')
        + path('M0 278H164M316 278H480M216 244H264M185 290L208 260M295 290L272 260', 'none', '#bf9c83', 4);
    for (const i of [0, 1]) {
        const wrap = body => '<g transform="translate(' + (i ? 480 : 0) + ' 0) scale(' + (i ? -1 : 1) + ' 1)">' + body + '</g>';
        print += wrap(path('M0 34H84V240H0Z', '#efcf99') + path('M0 69H69V222H0Z', '#a1c5c0')
            + path('M0 129H68M34 69V222', 'none', '#fff3d7', 6)
            + [0,1,2,3,4].map(j => '<g transform="translate(' + j*19 + ' 0)">' + path('M0 24H17L19 63Q10 80 0 63Z', j%2 ? '#fff5da' : '#ca6955') + '</g>').join('')
            + ellipse(106, 262, 82, 7, '#ba9b84'));
        for (const pose of ['ready', 'duck', 'throw', 'splat'])
            segments[i + '-' + pose] = wrap('<g transform="translate(101 176)">' + baker(pose) + '</g>');
        segments[i + '-flying'] = wrap('<g transform="translate(127 151) rotate(-12)">' + pie
            + ink('M29-6L71-4L29-1ZM29 3L57 6L29 8Z') + '</g>');
        segments[i + '-wrong'] = wrap(ink('M186 128L198 140L210 128L217 135L205 147L217 159L210 166L198 154L186 166L179 159L191 147L179 135Z'));
        segments[i + '-sign'] = wrap(limb([[74,208],[42,174],[57,118]],13)
            + ink('M54 126L87 77L93 82L60 132ZM76 14H150V93H76Z') + gap('M82 20H144V87H82Z'));
        for (const [bar, d] of Object.entries(BARS))
            segments[i + '-bar-' + bar] = '<g transform="translate(' + (i ? 351.5 : 97.5) + ' 25) scale(1.95)">' + ink(d) + '</g>';
    }
    return { print, segments, score: [197, 10] };
}
