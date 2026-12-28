const hospitalAutoplayMs = 3000;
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
function loginPlaybackState(getState, signal) {
    const key = 'hms.loginCarousel';
    for (const link of document.querySelectorAll('.login-tab, .portal-links a')) {
        link.addEventListener('click', event => {
            if (event.defaultPrevented || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
            try {
                sessionStorage.setItem(key, JSON.stringify({ url: link.href, ...getState() }));
            } catch {
                // Navigation still works if the browser disallows storage.
            }
        }, { signal });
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

    hero.hidden = false;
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
    // The standalone appointment login keeps its original timing on every role tab.
    const interval = location.pathname.endsWith('/pages/login.html') ? 5000 : hospitalAutoplayMs;
    const lifetime = new AbortController();
    const { signal } = lifetime;
    let away = false;
    let generation = 0;
    let active = items.map((_, index) => index);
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

    function neighbor(index, step = 1) {
        const position = active.indexOf(index);
        return active[(position + step + active.length) % active.length];
    }

    function canPlay() {
        return !signal.aborted && !away && hero.isConnected && active.length > 1 &&
            !paused && !hovering && !focused && !touch && !document.hidden;
    }

    function schedule(deadline = 0) {
        clearTimeout(timer);
        nextAt = 0;
        if (current >= 0 && canPlay()) {
            const now = Date.now();
            nextAt = deadline || now + interval;
            timer = setTimeout(() => show(neighbor(current), true), Math.max(0, nextAt - now));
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

    // Resolve each image once. Preload past a broken file without retrying it on every loop.
    async function usable(index, priority, step = 1) {
        while (active.length && !signal.aborted) {
            const entry = slides[index];
            entry.ready ||= waitForImage(load(index, priority));
            await entry.ready;
            if (entry.img.naturalWidth) return index;
            if (!active.includes(index)) {
                index = entry.fallback;
                continue;
            }
            const fallback = neighbor(index, step);
            entry.fallback = fallback;
            entry.dot.hidden = entry.dot.disabled = true;
            active = active.filter(i => i !== index);
            if (active.length < 2) {
                clearTimeout(timer);
                controls.hidden = arrows.hidden = true;
                if (!active.length) hero.hidden = true;
            }
            index = fallback;
        }
        return -1;
    }

    async function show(index, automatic = false, deadline = 0, step = 1) {
        clearTimeout(timer);
        const version = ++generation;
        requested = index;
        // Keep the current banner visible until the replacement is ready.
        index = await usable(index, 'high', step);
        if (signal.aborted || version !== generation || index < 0) return;
        if (automatic && current >= 0 && !canPlay()) {
            requested = current;
            return;
        }
        const movingFocus = track.contains(document.activeElement);
        current = requested = index;
        slides.forEach(({ slide, dot }, i) => {
            slide.toggleAttribute('inert', i !== current);
            if (i === current) dot.setAttribute('aria-current', 'true');
            else dot.removeAttribute('aria-current');
        });
        if (movingFocus) slides[current].dot.focus({ preventScroll: true });
        if (!automatic) status.textContent = (current + 1) + ' of ' + count + '. ' + slides[current].img.alt;
        if (active.length > 1) usable(neighbor(current), 'low');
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
    }), signal);
    const initial = saved ? items.findIndex(item => item.src === saved.src) : 0;
    if (saved?.paused !== undefined) paused = saved.paused;
    show(Math.max(0, initial), true, initial >= 0 ? saved?.nextAt : 0);
    // Clean up detached components even if navigation occurs while an image is loading.
    const removal = new MutationObserver(() => {
        if (hero.isConnected) return;
        clearTimeout(timer);
        lifetime.abort();
        removal.disconnect();
        controls.remove();
        arrows.remove();
        status.remove();
        track.replaceChildren();
        delete hero.dataset.initialized;
    });
    removal.observe(document.body, { childList: true, subtree: true });
    if (count === 1) return;

    controls.hidden = arrows.hidden = false;
    setPaused(paused);
    const listen = (target, type, fn) => target.addEventListener(type, fn, { signal });
    listen(playback, 'click', () => setPaused(!paused));
    listen(reducedMotion, 'change', event => {
        if (event.matches) setPaused(true);
    });
    listen(arrows.querySelector('.previous'), 'click', () => show(neighbor(requested, -1), false, 0, -1));
    listen(arrows.querySelector('.next'), 'click', () => show(neighbor(requested)));
    listen(hero, 'keydown', event => {
        if (event.altKey || event.ctrlKey || event.metaKey) return;
        const destinations = {
            ArrowRight: neighbor(requested), ArrowLeft: neighbor(requested, -1),
            Home: active[0], End: active.at(-1)
        };
        if (!Object.hasOwn(destinations, event.key)) return;
        event.preventDefault();
        show(destinations[event.key], false, 0, ['ArrowLeft', 'End'].includes(event.key) ? -1 : 1);
        if (dots.contains(event.target)) slides[requested].dot.focus({ preventScroll: true });
    });

    // On login pages the toolbar is outside the artwork. Leaving focus on Play
    // must not immediately pause the slideshow again.
    const interactionArea = isLogin ? track : hero;
    listen(interactionArea, 'pointerenter', event => {
        hovering = event.pointerType === 'mouse';
        schedule();
    });
    listen(interactionArea, 'pointerleave', () => {
        hovering = false;
        schedule();
    });
    listen(interactionArea, 'focusin', () => {
        focused = true;
        schedule();
    });
    listen(interactionArea, 'focusout', event => {
        focused = interactionArea.contains(event.relatedTarget);
        schedule();
    });
    listen(document, 'visibilitychange', () => schedule());
    listen(window, 'pagehide', () => {
        away = true;
        clearTimeout(timer);
    });
    listen(window, 'pageshow', event => {
        if (event.persisted) {
            away = false;
            schedule();
        }
    });

    // Native vertical scrolling and pinch zoom remain available over the artwork.
    let swiped = false;
    listen(track, 'pointerdown', event => {
        swiped = false;
        if (event.pointerType === 'mouse' || !event.isPrimary) return;
        touch = event;
        event.target.setPointerCapture(event.pointerId);
        schedule();
    });
    listen(track, 'pointercancel', () => {
        touch = null;
        schedule();
    });
    listen(track, 'pointerup', event => {
        if (event.pointerId !== touch?.pointerId) return;
        const dx = event.clientX - touch.clientX;
        const dy = event.clientY - touch.clientY;
        touch = null;
        swiped = Math.abs(dx) > Math.max(36, Math.abs(dy) * 1.5);
        if (swiped) {
            const step = dx < 0 ? 1 : -1;
            show(neighbor(requested, step), false, 0, step);
        } else schedule();
    });
    listen(track, 'click', event => {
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
