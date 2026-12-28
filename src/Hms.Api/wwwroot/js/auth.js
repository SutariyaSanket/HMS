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

// Only accept named portal destinations from the public homepage.
const requestedPage = new URLSearchParams(window.location.search).get('next');

function finishSignIn(response) {
    setSession(response.token, response.user);
    const role = response.user.role;

    if (requestedPage === 'booking' && ['Patient', 'Receptionist', 'Admin'].includes(role)) {
        window.location.href = '/pages/book-appointment.html';
    } else if (requestedPage === 'doctors') {
        window.location.href = '/pages/doctors.html';
    } else {
        redirectToHome(role);
    }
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

            finishSignIn(response);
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
                bloodGroup: form.bloodGroup.value || null,
                registrationCode: form.elements.registrationCode?.value.trim() || null
            });

            finishSignIn(response);
        } catch (error) {
            showFormError('form-error', error.message);
        } finally {
            setBusy(button, false);
        }
    });
}

document.addEventListener('DOMContentLoaded', () => {
    if (requestedPage === 'booking' || requestedPage === 'doctors') {
        const link = document.querySelector('.auth-footer a');
        if (link) link.search = '?next=' + requestedPage;
        if (document.getElementById('login-form')) {
            document.querySelector('.auth-subtitle').textContent = requestedPage === 'booking'
                ? 'Sign in to book an appointment.'
                : 'Sign in to find a doctor.';
        }
    }

    wireLoginForm();
    wireRegisterForm();
});
