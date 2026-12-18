function showFormError(elementId, message) {
    const element = document.getElementById(elementId);

    if (!element) {
        return;
    }

    element.textContent = message;
    element.hidden = !message;
}

function setBusy(button, busy, busyText) {
    if (!button) {
        return;
    }

    if (busy) {
        button.dataset.label = button.textContent;
        button.textContent = busyText;
    } else if (button.dataset.label) {
        button.textContent = button.dataset.label;
    }

    button.disabled = busy;
}

function wireLoginForm() {
    const form = document.getElementById('login-form');

    if (!form) {
        return;
    }

    form.addEventListener('submit', async (event) => {
        event.preventDefault();

        const button = form.querySelector('button[type="submit"]');
        showFormError('form-error', '');
        setBusy(button, true, 'Signing in...');

        try {
            const response = await api.post('/auth/login', {
                email: form.email.value,
                password: form.password.value
            });

            setSession(response.token, response.user);
            redirectToHome(response.user.role);
        } catch (error) {
            showFormError('form-error', error.message);
        } finally {
            setBusy(button, false);
        }
    });
}

function wireRegisterForm() {
    const form = document.getElementById('register-form');

    if (!form) {
        return;
    }

    form.addEventListener('submit', async (event) => {
        event.preventDefault();

        const button = form.querySelector('button[type="submit"]');
        showFormError('form-error', '');
        setBusy(button, true, 'Creating account...');

        try {
            const response = await api.post('/auth/register', {
                email: form.email.value,
                password: form.password.value,
                fullName: form.fullName.value,
                dateOfBirth: form.dateOfBirth.value,
                gender: form.gender.value,
                phone: form.phone.value,
                address: form.address.value,
                bloodGroup: form.bloodGroup.value || null
            });

            setSession(response.token, response.user);
            redirectToHome(response.user.role);
        } catch (error) {
            showFormError('form-error', error.message);
        } finally {
            setBusy(button, false);
        }
    });
}

function wireHome() {
    if (!document.getElementById('home-view')) {
        return;
    }

    if (!requireAuth()) {
        return;
    }

    const user = getStoredUser();

    if (!user) {
        clearSession();
        redirectToLogin();
        return;
    }

    window.location.href = typeof roleHomePath === 'function'
        ? roleHomePath(user.role)
        : '/';
}

document.addEventListener('DOMContentLoaded', () => {
    wireLoginForm();
    wireRegisterForm();
    wireHome();
});
