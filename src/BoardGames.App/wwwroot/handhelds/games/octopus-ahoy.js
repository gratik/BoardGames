import { Game } from '../rules.js';
import { ink, gap, path, ellipse } from '../lcd.js';

const corners = ['ul', 'ur', 'll', 'lr'];

class OctopusAhoy extends Game {
    constructor(options) {
        super(options);
        this.row = [this.pick(corners)];
        this.restart();
    }

    restart() {
        if (this.mode === 'b' && this.listening) this.row = [this.pick(corners)];
        this.phase = 'gap';
        this.index = 0;
        this.reply = null;
        this.memory = [];
    }

    beatMs() {
        switch (this.phase) {
            case 'gap': return this.index ? 160 : 420;
            case 'show': return Math.max(290, 630 - 18 * this.score);
            case 'speed': return Math.max(600, 1500 - 12 * this.score);
            case 'answer': return 2300;
            case 'done': return 260;
        }
    }

    beat() {
        if (this.phase === 'gap') {
            const signal = this.row[this.index];
            this.memory.push(signal);
            this.sounds.push(signal);
            this.phase = this.mode === 'a' ? 'show' : 'speed';
        } else if (this.phase === 'show') {
            if (++this.index === this.row.length) {
                this.phase = 'answer';
                this.index = 0;
            } else this.phase = 'gap';
        } else if (this.phase === 'done') {
            this.restart();
        } else this.fail();
    }

    fail() {
        this.miss(['arm-' + this.row[this.index]]);
    }

    button(key) {
        if (!this.listening) return;
        this.sounds.push(key);
        this.delay = key === this.row[this.index] && this.reply === key && this.sinceBeat < 220 ? 60 : 0;
        this.reply = key;
        this.sinceBeat = 0;
        if (key !== this.row[this.index]) return this.fail();
        if (++this.index < this.row.length) return;
        this.score++;
        if (this.mode === 'b') this.row = [];
        this.row.push(this.pick(corners));
        this.phase = 'done';
    }

    get listening() { return this.phase === 'answer' || this.phase === 'speed'; }

    advise() {
        return this.listening && !this.hold && !this.over && this.sinceBeat >= 260 ? this.memory[this.index] : null;
    }

    lit() {
        const ids = ['master', 'boat', this.listening || this.phase === 'done' ? 'you' : 'watch'];
        const raised = this.phase === 'show' || this.phase === 'speed' || this.hold;
        for (const c of corners) {
            if (!raised || c !== this.row[this.index]) ids.push('rest-' + c);
            else if (!this.hold) ids.push('arm-' + c);
        }
        if (this.reply && this.sinceBeat >= this.delay && this.sinceBeat < 220) ids.push('deck-' + this.reply);
        return ids;
    }
}

const patterns = {
    ul: gap('M9 6H18V38H9ZM26 6H35V38H26Z'),
    ur: gap('M24 5L42 22L24 39L6 22Z'),
    ll: gap('M7 17H20V5H30V17H44V27H30V39H20V27H7Z'),
    lr: gap('M11 22a14 14 0 1 0 28 0a14 14 0 1 0-28 0') + ink('M19 22a6 6 0 1 0 12 0a6 6 0 1 0-12 0'),
};
function flag(c) {
    return ink('M-3-4H3V68H-3ZM0 0Q18-3 37 0L68 5L53 22L68 39Q33 46 0 44Z') + patterns[c];
}

function art() {
    const segments = {};
    const mirror = (side, body) => '<g transform="translate(' + (side === 'l' ? 480 : 0) + ' 0) scale(' + (side === 'l' ? -1 : 1) + ' 1)">' + body + '</g>';
    const at = (x,y,body) => '<g transform="translate(' + x + ' ' + y + ')">' + body + '</g>';
    let print = path('M0 0H480V300H0Z', '#f7efd6') + ellipse(343, 93, 29, 29, '#ffcf7c')
        + path('M0 163Q74 120 152 159T291 161T480 145V300H0Z', '#a3d7d5')
        + path('M0 210Q58 194 127 214T280 212T480 216V300H0Z', '#83bfc9')
        + path('M0 282Q48 266 127 281T280 280T480 283V300H0Z', '#68a9b8')
        + path('M120 74q12-10 23 1q8-13 23-9M297 63q8-7 16 1q7-9 17-6', 'none', '#70959e', 3);
    for (const side of ['l','r']) {
        print += mirror(side, path('M421 153L430 100H448L457 153Z', '#fff9e6')
            + path('M426 122H452L454 135H424ZM425 102V89L439 79L453 89V102Z', '#d96850')
            + path('M431 91H447V99H431Z', '#ffdf86')
            + path('M389 159Q402 141 420 148Q430 137 449 146L480 134V168Z', '#71999b')
            + path('M299 288H380M398 278H446M314 195H357M415 174H460', 'none', '#dfefe2', 4));
    }
    for (const c of corners) {
        const up = c[0] === 'u';
        segments['rest-' + c] = mirror(c[1], up
            ? ink('M273 138C307 140 285 95 317 95C344 95 334 124 320 115Q330 104 317 105C304 106 321 153 276 156Z')
                + gap('M295 132h5v5h-5ZM298 120h5v5h-5ZM301 109h4v4h-4Z')
            : ink('M270 164C313 146 338 205 355 182C366 168 346 166 351 178C333 173 351 151 366 166C389 199 340 219 312 190Q295 175 270 182Z')
                + gap('M313 178h5v5h-5ZM325 187h5v5h-5ZM338 193h4v4h-4Z'));
        const arm = up ? ink('M265 145C312 154 312 107 361 93C386 85 399 113 380 117C364 120 376 102 359 112C321 137 323 186 265 170Z')
            + gap('M302 153h7v6h-7ZM315 139h6v6h-6ZM326 125h6v5h-6ZM339 113h5v5h-5Z')
            : ink('M265 152C315 133 329 182 368 208C397 219 399 249 375 250C355 250 366 230 354 225C307 203 313 172 262 181Z')
            + gap('M308 169h7v6h-7ZM321 185h6v6h-6ZM335 199h6v6h-6ZM350 211h5v5h-5Z');
        segments['arm-' + c] = mirror(c[1], arm + at(378, up ? 46 : 184, flag(c)));
        segments['deck-' + c] = mirror(c[1], at(up ? 295 : 310, up ? 207 : 225,
            '<g transform="scale(.75)">' + flag(c) + '</g>') + ink(up ? 'M279 257L293 249H298L290 260Z' : 'M279 262L312 269V274H279Z'));
    }
    const curls = ink('M249 148C305 134 300 177 324 163C338 151 316 146 319 157C292 137 351 119 344 160C332 201 292 161 276 173C309 182 292 213 274 207C255 202 270 184 279 195Q277 184 242 184Z')
        + gap('M289 158h5v5h-5ZM301 165h5v5h-5ZM313 169h5v5h-5Z');
    segments.master = curls + mirror('l', curls)
        + ink('M199 131C189 91 210 79 240 81C280 79 292 110 281 139L288 159Q241 204 192 159Z')
        + gap('M209 128a11 15 0 1 0 22 0a11 15 0 1 0-22 0M249 128a11 15 0 1 0 22 0a11 15 0 1 0-22 0M225 157Q239 140 255 157Q240 178 225 157Z')
        + ink('M218 131a5 8 0 1 0 10 0a5 8 0 1 0-10 0M252 131a5 8 0 1 0 10 0a5 8 0 1 0-10 0M232 157Q240 149 248 157Q240 165 232 157Z')
        + ink('M201 103L199 91C161 73 213 56 238 67C269 54 301 78 275 91L271 101Q237 115 201 103Z')
        + gap('M203 94Q233 99 273 91V96Q235 105 203 99ZM234 70H240V76H246V80H240V87L247 82Q247 90 237 92Q226 89 226 82L234 87V80H228V76H234Z');
    segments.boat = ink('M165 253Q244 262 315 248L297 275Q236 291 184 277ZM205 255V231H262L272 255ZM198 233L205 226H266L272 233ZM214 226L211 211H225V226Z')
        + gap('M212 237H224V249H212ZM230 237H242V249H230ZM248 237H258L263 249H248ZM181 261Q241 271 300 257L297 262Q238 277 184 266Z');
    segments.watch = '<text class="ink" x="240" y="39" text-anchor="middle" font-size="26" font-weight="900">WATCH</text>';
    segments.you = '<text class="ink" x="240" y="39" text-anchor="middle" font-size="26" font-weight="900">YOUR GO</text>';
    return { print, segments, score: [19, 10], misses: [377, 6] };
}

export default {
    id: 'octopus-ahoy',
    name: 'Octopus Ahoy',
    tagline: 'The harbour master has eight arms. Can you keep up with four of them?',
    like: { name: 'Flagman', year: 1980 },
    pad: 'corners',
    arrows: false,
    memory: true,
    plate: '#216d83',
    missMark: ink('M1 12a11 11 0 1 0 22 0a11 11 0 1 0-22 0') + gap('M7 12a5 5 0 1 0 10 0a5 5 0 1 0-10 0'),
    games: { a: 'Repeat the row', b: 'Race the signal' },
    how: [
        'Watch the pennants. When it is your go, press the matching corners to signal from your boat.',
        'In Game A, repeat the whole row for 1 point. Each new row adds one signal. After a miss, try the same row again.',
        'In Game B, answer each signal for 1 point. The harbour master gets quicker.',
        'A wrong or late signal costs a miss. Three misses end the game.',
    ],
    still: ['master', 'boat', 'you', 'arm-ul', 'rest-ur', 'rest-ll', 'rest-lr', 'deck-ul'],
    create: options => new OctopusAhoy(options),
    art,
};
