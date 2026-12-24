document.querySelectorAll('.reveal-password, .toggle-password').forEach((button) => {
    button.addEventListener('click', () => {
        const input = document.getElementById(button.dataset.target);

        if (!input) {
            return;
        }

        const show = input.type === 'password';
        input.type = show ? 'text' : 'password';
        button.setAttribute('aria-label', show ? 'Hide password' : 'Show password');

        if (!button.querySelector('svg')) {
            button.textContent = show ? 'Hide' : 'Show';
        }
    });
});

document.querySelectorAll('[data-login-slider]').forEach((slider) => {
    const slides = Array.from(slider.querySelectorAll('[data-slide]'));
    const dots = Array.from(slider.querySelectorAll('[data-slide-dot]'));
    const previous = slider.querySelector('[data-slider-prev]');
    const next = slider.querySelector('[data-slider-next]');
    const pauseButton = slider.querySelector('[data-slider-pause]');

    if (slides.length === 0) {
        return;
    }

    let current = 0;
    let paused = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    let timer = null;

    function showSlide(index) {
        current = (index + slides.length) % slides.length;

        slides.forEach((slide, slideIndex) => {
            slide.classList.toggle('is-active', slideIndex === current);
        });

        dots.forEach((dot, dotIndex) => {
            if (dotIndex === current) {
                dot.setAttribute('aria-current', 'true');
            } else {
                dot.removeAttribute('aria-current');
            }
        });
    }

    function schedule() {
        clearInterval(timer);

        if (!paused && slides.length > 1) {
            timer = setInterval(() => showSlide(current + 1), 5000);
        }
    }

    function updatePauseButton() {
        if (!pauseButton) {
            return;
        }

        pauseButton.classList.toggle('is-paused', paused);
        pauseButton.setAttribute('aria-label', paused ? 'Play slideshow' : 'Pause slideshow');
    }

    previous?.addEventListener('click', () => {
        showSlide(current - 1);
        schedule();
    });

    next?.addEventListener('click', () => {
        showSlide(current + 1);
        schedule();
    });

    dots.forEach((dot, index) => {
        dot.addEventListener('click', () => {
            showSlide(index);
            schedule();
        });
    });

    pauseButton?.addEventListener('click', () => {
        paused = !paused;
        updatePauseButton();
        schedule();
    });

    showSlide(0);
    updatePauseButton();
    schedule();
});
