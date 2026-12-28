async function setupPortalLinks() {
    // Browsing hospital information must also work when storage is unavailable.
    let user = null;
    try {
        user = typeof fetchSessionUser === 'function'
            ? await fetchSessionUser()
            : (getToken() && getStoredUser());
    } catch (error) {
        if (error.name !== 'SecurityError') throw error;
    }
    if (!user) return;

    const account = document.querySelector('.sign-in');
    if (!account) return;
    account.href = roleHomePath(user.role);
    const label = account.querySelector('span');
    if (label) label.textContent = 'My workspace';
    const findDoctor = document.querySelector('a[href="/pages/login.html?next=doctors"]');
    if (findDoctor) findDoctor.href = '/pages/doctors.html';
    if (['Patient', 'Receptionist', 'Admin'].includes(user.role)) {
        document.querySelectorAll('a[href="/pages/login.html?next=booking"]').forEach(link => {
            link.href = '/pages/book-appointment.html';
        });
    }
}

function setupNavigation() {
    const header = document.querySelector('.site-header');
    const toggle = header.querySelector('.nav-toggle');
    const nav = header.querySelector('nav');

    function setMenu(open) {
        nav.classList.toggle('open', open);
        toggle.setAttribute('aria-expanded', String(open));
    }

    toggle.addEventListener('click', () => setMenu(!nav.classList.contains('open')));
    document.addEventListener('click', event => {
        if (!toggle.contains(event.target)) setMenu(false);
    });
    header.addEventListener('focusout', event => {
        if (!header.contains(event.relatedTarget)) setMenu(false);
    });
    header.addEventListener('keydown', event => {
        if (event.key === 'Escape' && nav.classList.contains('open')) {
            setMenu(false);
            toggle.focus();
        }
    });

    function updateLocation() {
        const hash = location.hash || '#home-view';
        for (const link of nav.querySelectorAll('a[href^="#"]')) {
            if (link.hash === hash) link.setAttribute('aria-current', 'location');
            else link.removeAttribute('aria-current');
        }
    }
    window.addEventListener('hashchange', updateLocation);
    updateLocation();
}

setupNavigation();
document.querySelectorAll('.facility-photo img').forEach(enableImageFallback);
if (typeof getToken === 'function') setupPortalLinks();
