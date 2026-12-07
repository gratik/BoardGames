window.tttEffects = {
    /** The system's "reduce motion" accessibility setting. */
    prefersReducedMotion: function () {
        return !!window.matchMedia?.('(prefers-reduced-motion: reduce)').matches;
    },

    /** Page-wide classes for the colour palette and reduced motion (see app.css). */
    setPageMode: function (palette, reduceMotion) {
        const root = document.documentElement;
        root.classList.toggle('palette-colour-blind', palette === 'colourBlind');
        root.classList.toggle('palette-high-contrast', palette === 'highContrast');
        root.classList.toggle('reduce-motion', !!reduceMotion);
    },

    triggerConfetti: function () {
        const duration = 3 * 1000;
        const animationEnd = Date.now() + duration;
        const defaults = { startVelocity: 30, spread: 360, ticks: 60, zIndex: 1000 };

        function randomInRange(min, max) {
            return Math.random() * (max - min) + min;
        }

        const interval = setInterval(function() {
            const timeLeft = animationEnd - Date.now();

            if (timeLeft <= 0) {
                return clearInterval(interval);
            }

            const particleCount = 50 * (timeLeft / duration);
            
            // Create some particles
            for(let i = 0; i < 5; i++) {
                createParticle(randomInRange(0.1, 0.9), randomInRange(0.1, 0.5));
            }
        }, 250);
    }
};

function createParticle(x, y) {
    const colors = ['#1976d2', '#d32f2f', '#ffeb3b', '#4caf50', '#ff9800'];
    const div = document.createElement('div');
    div.style.position = 'fixed';
    div.style.left = (x * 100) + 'vw';
    div.style.top = (y * 100) + 'vh';
    div.style.width = '10px';
    div.style.height = '10px';
    div.style.backgroundColor = colors[Math.floor(Math.random() * colors.length)];
    div.style.borderRadius = '50%';
    div.style.pointerEvents = 'none';
    div.style.zIndex = '9999';
    document.body.appendChild(div);

    const angle = Math.random() * Math.PI * 2;
    const velocity = 5 + Math.random() * 5;
    const vx = Math.cos(angle) * velocity;
    const vy = Math.sin(angle) * velocity;
    let opacity = 1;

    function update() {
        const left = parseFloat(div.style.left);
        const top = parseFloat(div.style.top);
        div.style.left = (left + vx * 0.1) + 'vw';
        div.style.top = (top + vy * 0.1 + 0.5) + 'vh';
        opacity -= 0.01;
        div.style.opacity = opacity;

        if (opacity > 0) {
            requestAnimationFrame(update);
        } else {
            div.remove();
        }
    }
    requestAnimationFrame(update);
}
