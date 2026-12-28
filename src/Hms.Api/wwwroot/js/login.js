// The selected view controls presentation only. Authentication and role
// routing still use the account returned by the existing sign-in endpoint.
const loginParams = new URLSearchParams(location.search);
const portal = loginParams.get('portal') === 'admin' ? 'admin' : 'patient';
const heading = document.getElementById('login-heading');

if (portal === 'admin') {
    document.querySelector('[data-carousel]').dataset.carousel = 'AdminLogin';
    heading.textContent = 'Admin Login';
    document.title = 'Admin Login · Sanjeevani Hospital';
    document.querySelector('.auth-subtitle').textContent = 'Sign in to your hospital workspace.';
    document.querySelector('.auth-footer').hidden = true;
}

for (const link of document.querySelectorAll('.portal-links a')) {
    if (link.dataset.portal === portal) link.setAttribute('aria-current', 'page');
    else link.removeAttribute('aria-current');
    const next = loginParams.get('next');
    if (next === 'doctors' || next === 'booking') link.search += '&next=' + next;
}

const passwordField = document.getElementById('password');
const reveal = document.querySelector('.reveal-password');
reveal.addEventListener('click', () => {
    const show = passwordField.type === 'password';
    passwordField.type = show ? 'text' : 'password';
    reveal.setAttribute('aria-label', show ? 'Hide password' : 'Show password');
});
