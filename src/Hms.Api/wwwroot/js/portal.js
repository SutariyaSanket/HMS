const workspaceLink = document.getElementById('workspace-link');

if (workspaceLink) {
    try {
        localStorage.removeItem('hms.token');
        localStorage.removeItem('hms.user');
    } catch (error) {
        // The portal cookie remains the verified session.
    }

    const workspacePath = new URL(workspaceLink.href, window.location.origin).pathname;
    window.location.replace(workspacePath);
}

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
