// Rotor Step Demo (rotor-step) — educational 3-rotor polyalphabetic stepping cipher (B-077).
const ALPH = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ';

export function createRotorStep({ mode = 'a' } = {}) {
    let r1 = 0, r2 = 0, r3 = 0, score = 0, steps = 0, over = false;
    let lastIn = '-', lastOut = '-';
    let message = 'Press any key or button to step the 3-rotor cipher wheel and encode letters.';

    function encode(ch) {
        const i = ALPH.indexOf(ch.toUpperCase());
        if (i < 0) return null;
        // Odometer-style stepping across 3 educational rotors
        r1 = (r1 + 1) % 26;
        if (r1 === 0) r2 = (r2 + 1) % 26;
        if (r1 === 0 && r2 === 0) r3 = (r3 + 1) % 26;
        const shift = (r1 + r2 * 3 + r3 * 5 + (mode === 'b' ? 7 : 0)) % 26;
        const out = ALPH[(i + shift) % 26];
        lastIn = ALPH[i]; lastOut = out;
        steps += 1; score += 25;
        message = `${lastIn} → ${lastOut} (Rotors ${String(r1).padStart(2, '0')}-${String(r2).padStart(2, '0')}-${String(r3).padStart(2, '0')})`;
        if (steps >= 10) over = true;
        return out;
    }

    return {
        get score() { return score; },
        get scoreLabel() { return 'Encoded'; },
        get roundLabel() { return over ? 'Sent' : `Step ${steps}/10`; },
        get over() { return over; },
        get rotors() { return [r1, r2, r3]; },
        get lastOut() { return lastOut; },
        get message() { return message; },
        encode,
        mount(host, { redraw, playTone }) {
            host.innerHTML = '';
            const panel = document.createElement('div');
            panel.style.cssText = 'display:flex;gap:0.65rem;justify-content:center;font:800 1.4rem ui-monospace,monospace;';
            for (const val of [r1, r2, r3]) {
                const drum = document.createElement('span');
                drum.style.cssText = 'padding:0.45rem 0.7rem;border-radius:8px;background:#111827;border:2px solid #d4a64a;color:#fef08a;';
                drum.textContent = String(val).padStart(2, '0');
                panel.appendChild(drum);
            }
            const lamp = document.createElement('div');
            lamp.style.cssText = 'text-align:center;font:800 1.25rem ui-monospace,monospace;color:#fde68a;';
            lamp.textContent = `LAMP: ${lastIn} → ${lastOut}`;
            host.append(panel, lamp);
            if (over) return;
            const grid = document.createElement('div');
            grid.className = 'sc-choices';
            for (const ch of ['A', 'E', 'H', 'M', 'S', 'Z']) {
                const b = document.createElement('button');
                b.type = 'button'; b.className = 'sc-btn'; b.textContent = `Key ${ch}`;
                b.addEventListener('click', () => { playTone?.(420, 0.05); this.encode(ch); redraw(); });
                grid.appendChild(b);
            }
            host.appendChild(grid);
        },
    };
}

export const GAME = {
    id: 'rotor-step',
    name: 'Rotor Cipher',
    tagline: 'Step three linked rotating cipher drums and watch every keypress change shift.',
    games: { a: 'Standard Wheel', b: 'Offset Ring' },
    how: [
        'Each keypress advances rotor 1 like an odometer before encrypting the letter.',
        'Because the shift moves on every letter, typing the same key twice gives different ciphertext.',
        'Encode 10 letters to complete the educational rotor demonstration.',
    ],
    controls: 'Click any letter key to step the brass drums and illuminate the lampboard.',
    about: '100% original educational demo of 1920s–1940s electro-mechanical stepping rotor ciphers.',
    create: createRotorStep,
};
