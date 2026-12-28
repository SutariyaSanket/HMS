// Resolve configuration paths against wwwroot, including from nested pages.
const hospitalAssets = new URL('../', document.currentScript.src);

// A picture selects a supported format, but a failed WebP request still needs
// an explicit retry with the original PNG. This also covers cached failures.
function enableImageFallback(img) {
    function retryOriginal() {
        const sources = img.parentElement.querySelectorAll('source');
        if (!sources.length) return;
        sources.forEach(source => source.remove());
        img.src = img.getAttribute('src');
    }

    img.addEventListener('error', retryOriginal, { once: true });
    if (img.hasAttribute('src') && img.complete && !img.naturalWidth) retryOriginal();
}

// Role tabs are real links. Carry just the artwork and playback clock through
// the next navigation, leaving the sign-in forms and browser history alone.
function loginPlaybackState(getState) {
    const key = 'hms.loginCarousel';
    for (const link of document.querySelectorAll('.login-tab, .portal-links a')) {
        link.addEventListener('click', event => {
            if (event.defaultPrevented || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
            try {
                sessionStorage.setItem(key, JSON.stringify({ url: link.href, ...getState() }));
            } catch {
                // Navigation still works if the browser disallows storage.
            }
        });
    }

    try {
        const state = JSON.parse(sessionStorage.getItem(key));
        sessionStorage.removeItem(key);
        if (state?.url === location.href) return state;
    } catch {
        // Start with the first slide when there is no usable saved state.
    }
}

function setupCarousel(hero, items) {
    if (hero.dataset.initialized) return;
    hero.dataset.initialized = 'true';
    if (!items.length) {
        hero.hidden = true;
        return;
    }

    hero.setAttribute('aria-roledescription', 'carousel');
    let track = hero.querySelector('.hero-track');
    if (!track) {
        track = document.createElement('div');
        track.className = 'hero-track';
        hero.append(track);
    }
    // These controls are scoped to this carousel, outside any form.
    hero.insertAdjacentHTML('beforeend', `
            <div class="hero-controls" hidden>
                <button type="button" class="playback" aria-label="Pause slideshow">
                    <svg class="pause" viewBox="0 0 24 24" aria-hidden="true"><path d="M8 5v14M16 5v14"/></svg>
                    <svg class="play" viewBox="0 0 24 24" aria-hidden="true"><path d="M6 4l13 8-13 8Z"/></svg>
                </button>
                <div class="dots" role="group" aria-label="Choose a banner"></div>
            </div>
            <div class="arrows" hidden>
                <button type="button" class="previous" aria-label="Previous banner">
                    <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M15 5l-7 7 7 7"/></svg>
                </button>
                <button type="button" class="next" aria-label="Next banner">
                    <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M9 5l7 7-7 7"/></svg>
                </button>
            </div>
            <span class="sr-only" role="status" aria-atomic="true"></span>`);
    const controls = hero.querySelector('.hero-controls');
    const dots = hero.querySelector('.dots');
    const arrows = hero.querySelector('.arrows');
    const playback = hero.querySelector('.playback');
    const status = hero.querySelector('[role="status"]');
    const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
    const count = items.length;
    const interval = 5000;
    const isLogin = hero.closest('.login-showcase') !== null;
    let current = -1;
    let requested = 0;
    let timer;
    let nextAt = 0;
    let paused = reducedMotion.matches;
    let hovering = false;
    let focused = false;
    let touch = null;

    track.id ||= hero.id + '-slides';
    hero.querySelectorAll('button').forEach(button => button.setAttribute('aria-controls', track.id));

    // Reuse the static homepage image only when it is still the configured first slide.
    const intro = track.firstElementChild;
    const reuseIntro = intro
        && intro.querySelector('img').getAttribute('src') === items[0].src
        && intro.querySelector('source[media]')?.getAttribute('srcset') === items[0].mobileSrc
        && intro.querySelector('source:not([media])')?.getAttribute('srcset') === items[0].webpSrc;
    if (intro && !reuseIntro) intro.remove();

    const slides = items.map((item, index) => {
        const slide = index === 0 && reuseIntro ? intro : document.createElement('div');
        slide.className = 'hero-slide';
        slide.toggleAttribute('inert', slide !== intro);
        slide.setAttribute('role', 'group');
        slide.setAttribute('aria-roledescription', 'slide');
        slide.setAttribute('aria-label', (index + 1) + ' of ' + count);

        const picture = slide.querySelector('picture') || document.createElement('picture');
        const img = picture.querySelector('img') || document.createElement('img');
        img.alt = item.alt;
        img.draggable = false;
        img.decoding = 'async';
        if (slide !== intro) picture.append(img);
        enableImageFallback(img);
        if (item.href && !hero.hasAttribute('data-image-only')) {
            const link = document.createElement('a');
            // Do not reload a login page and discard a partly filled form.
            link.href = hero.dataset.selfLink && new URL(item.href, location.href).pathname === location.pathname
                ? hero.dataset.selfLink : item.href;
            link.append(picture);
            slide.append(link);
        } else if (slide !== intro) {
            slide.append(picture);
        }
        if (slide !== intro) track.append(slide);

        const dot = document.createElement('button');
        dot.type = 'button';
        dot.setAttribute('aria-label', 'Show banner ' + (index + 1) + ' of ' + count);
        dot.setAttribute('aria-controls', track.id);
        dot.addEventListener('click', () => show(index));
        dots.append(dot);
        return { slide, picture, img, dot };
    });

    // Load only the requested artwork and its successor, even when jumping by dot.
    function load(index, priority) {
        const { img, picture } = slides[index];
        if (img.hasAttribute('src')) return img;
        const item = items[index];
        img.fetchPriority = priority;
        if (item.webpSrc) {
            const source = document.createElement('source');
            source.type = 'image/webp';
            source.srcset = new URL(item.webpSrc, hospitalAssets).href;
            picture.prepend(source);
        }
        if (item.mobileSrc) {
            const source = document.createElement('source');
            source.media = '(max-width: 760px)';
            if (item.mobileSrc.endsWith('.webp')) source.type = 'image/webp';
            source.srcset = new URL(item.mobileSrc, hospitalAssets).href;
            picture.prepend(source);
        }
        img.src = new URL(item.src, hospitalAssets).href;
        return img;
    }

    function schedule(deadline = 0) {
        clearTimeout(timer);
        nextAt = 0;
        if (current >= 0 && count > 1 && !paused && !hovering && !focused && !touch && !document.hidden) {
            const now = Date.now();
            nextAt = deadline || now + interval;
            timer = setTimeout(() => show(current + 1, true), Math.max(0, nextAt - now));
        }
    }

    async function waitForImage(img) {
        if (!img.complete) {
            await new Promise(resolve => {
                function done() {
                    if (!img.complete) return;
                    img.removeEventListener('load', done);
                    img.removeEventListener('error', done);
                    resolve();
                }
                img.addEventListener('load', done);
                img.addEventListener('error', done);
            });
        }
        if (img.naturalWidth && img.decode) await img.decode().catch(() => {});
    }

    async function show(index, automatic = false, deadline = 0) {
        clearTimeout(timer);
        index = (index + count) % count;
        requested = index;
        const img = load(index, 'high');
        // Keep the current banner visible until the replacement is ready.
        await waitForImage(img);
        if (requested !== index) return;
        if (!img.naturalWidth) {
            slides[index].dot.disabled = true;
            const next = slides.findIndex(({ dot }, i) => i > index && !dot.disabled);
            const fallback = next === -1 ? slides.findIndex(({ dot }) => !dot.disabled) : next;
            if (fallback !== -1) return show(fallback, automatic);
            hero.hidden = true;
            return;
        }
        const movingFocus = track.contains(document.activeElement);
        current = index;
        slides.forEach(({ slide, dot }, i) => {
            slide.toggleAttribute('inert', i !== current);
            if (i === current) dot.setAttribute('aria-current', 'true');
            else dot.removeAttribute('aria-current');
        });
        if (movingFocus) slides[current].dot.focus({ preventScroll: true });
        if (!automatic) status.textContent = (current + 1) + ' of ' + count + '. ' + img.alt;
        load((current + 1) % count, 'low');
        schedule(deadline);
    }

    function setPaused(value) {
        paused = value;
        playback.classList.toggle('is-paused', paused);
        playback.setAttribute('aria-label', paused ? 'Play slideshow' : 'Pause slideshow');
        schedule();
    }

    const saved = isLogin && loginPlaybackState(() => ({
        src: items[requested].src, paused, nextAt
    }));
    const initial = saved ? items.findIndex(item => item.src === saved.src) : 0;
    if (saved?.paused) paused = true;
    show(Math.max(0, initial), true, initial >= 0 ? saved?.nextAt : 0);
    if (count === 1) return;

    controls.hidden = arrows.hidden = false;
    setPaused(paused);
    playback.addEventListener('click', () => setPaused(!paused));
    reducedMotion.addEventListener('change', event => {
        if (event.matches) setPaused(true);
    });
    arrows.querySelector('.previous').addEventListener('click', () => show(requested - 1));
    arrows.querySelector('.next').addEventListener('click', () => show(requested + 1));
    hero.addEventListener('keydown', event => {
        if (event.altKey || event.ctrlKey || event.metaKey) return;
        const destinations = {
            ArrowRight: requested + 1, ArrowLeft: requested - 1, Home: 0, End: count - 1
        };
        if (!Object.hasOwn(destinations, event.key)) return;
        event.preventDefault();
        show(destinations[event.key]);
        if (dots.contains(event.target)) slides[requested].dot.focus({ preventScroll: true });
    });

    // On login pages the toolbar is outside the artwork. Leaving focus on Play
    // must not immediately pause the slideshow again.
    const interactionArea = isLogin ? track : hero;
    interactionArea.addEventListener('pointerenter', event => {
        hovering = event.pointerType === 'mouse';
        schedule();
    });
    interactionArea.addEventListener('pointerleave', () => {
        hovering = false;
        schedule();
    });
    interactionArea.addEventListener('focusin', () => {
        focused = true;
        schedule();
    });
    interactionArea.addEventListener('focusout', event => {
        focused = interactionArea.contains(event.relatedTarget);
        schedule();
    });
    document.addEventListener('visibilitychange', () => schedule());
    window.addEventListener('pagehide', () => clearTimeout(timer));

    // Native vertical scrolling and pinch zoom remain available over the artwork.
    let swiped = false;
    track.addEventListener('pointerdown', event => {
        swiped = false;
        if (event.pointerType === 'mouse' || !event.isPrimary) return;
        touch = event;
        event.target.setPointerCapture(event.pointerId);
        schedule();
    });
    track.addEventListener('pointercancel', () => {
        touch = null;
        schedule();
    });
    track.addEventListener('pointerup', event => {
        if (event.pointerId !== touch?.pointerId) return;
        const dx = event.clientX - touch.clientX;
        const dy = event.clientY - touch.clientY;
        touch = null;
        swiped = Math.abs(dx) > Math.max(36, Math.abs(dy) * 1.5);
        if (swiped) show(requested + (dx < 0 ? 1 : -1));
        else schedule();
    });
    track.addEventListener('click', event => {
        if (swiped && event.detail) event.preventDefault();
    });
}

function initHospitalCarousel(hero, index = 0) {
    hero.id ||= 'hospital-carousel-' + index;
    if (typeof hospitalBanners === 'undefined') {
        const fallback = hero.querySelector('img');
        if (fallback) enableImageFallback(fallback);
        else hero.hidden = true;
        return;
    }

    const visibility = 'ShowOn' + hero.dataset.carousel;
    const items = hospitalBanners
        .filter(item => item.active !== false && item[visibility] !== false)
        .sort((a, b) => a.order - b.order);
    setupCarousel(hero, items);
}

// Signed-in views can defer initialization until their role check completes.
document.querySelectorAll('[data-carousel]:not([data-defer])').forEach(initHospitalCarousel);
