const HMS_CLINIC_TIMEZONE = 'Asia/Kolkata';
const HMS_HOLIDAYS_CACHE = { loaded: false, items: [] };

const NAV_LINKS = {
    Admin: [
        { label: 'Dashboard', href: '/pages/dashboard.html' },
        { label: 'Reception Desk', href: '/pages/reception.html' },
        { label: 'Patients', href: '/pages/patients.html' },
        { label: 'Doctors', href: '/pages/doctors.html' },
        { label: 'Departments', href: '/pages/departments.html' },
        { label: 'Schedules & Holidays', href: '/pages/admin-scheduling.html' },
        { label: 'Appointments', href: '/pages/appointments.html' },
        { label: 'Invoices', href: '/pages/invoices.html' },
        { label: 'Users', href: '/pages/users.html' },
        { label: 'Reports', href: '/pages/reports.html' }
    ],
    Receptionist: [
        { label: 'Reception Desk', href: '/pages/reception.html' },
        { label: 'Patients', href: '/pages/patients.html' },
        { label: 'Doctors', href: '/pages/doctors.html' },
        { label: 'Appointments', href: '/pages/appointments.html' },
        { label: 'Book Appointment', href: '/pages/book-appointment.html' },
        { label: 'Invoices', href: '/pages/invoices.html' }
    ],
    Doctor: [
        { label: 'Today Queue', href: '/pages/doctor-queue.html' },
        { label: 'My Schedule', href: '/pages/doctor-schedule.html' },
        { label: 'Patients', href: '/pages/patients.html' },
        { label: 'Doctors', href: '/pages/doctors.html' },
        { label: 'Appointments', href: '/pages/appointments.html' }
    ],
    Nurse: [
        { label: 'Nurse Station', href: '/pages/nurse.html' },
        { label: 'Doctors', href: '/pages/doctors.html' }
    ],
    Patient: [
        { label: 'Doctors', href: '/pages/doctors.html' },
        { label: 'Book Appointment', href: '/pages/book-appointment.html' },
        { label: 'My Appointments', href: '/pages/appointments.html' },
        { label: 'My History', href: '/pages/patient-history.html' },
        { label: 'My Invoices', href: '/pages/invoices.html' },
        { label: 'My Profile', href: '/pages/patient-detail.html?me=1' }
    ]
};

function roleHomePath(role) {
    switch (role) {
        case 'Admin': return '/pages/dashboard.html';
        case 'Doctor': return '/pages/doctor-queue.html';
        case 'Receptionist': return '/pages/reception.html';
        case 'Nurse': return '/pages/nurse.html';
        case 'Patient': return '/pages/doctors.html';
        default: return '/pages/login.html';
    }
}

function createNavLink(link, currentPath) {
    const anchor = document.createElement('a');
    anchor.href = link.href;
    anchor.textContent = link.label;
    anchor.className = 'nav-link';

    const linkPath = new URL(link.href, window.location.origin).pathname;

    if (currentPath === linkPath) {
        anchor.classList.add('active');
        anchor.setAttribute('aria-current', 'page');
    }

    return anchor;
}

function buildNav() {
    const host = document.getElementById('app-nav');

    if (!host || host.dataset.layoutBuilt === '1') {
        return;
    }

    if (!getToken()) {
        redirectToLogin();
        return;
    }

    const user = getStoredUser();

    if (!user) {
        clearSession();
        redirectToLogin();
        return;
    }

    host.dataset.layoutBuilt = '1';
    const currentPath = window.location.pathname;

    const main = document.querySelector('main');
    const shell = document.createElement('div');
    shell.className = 'app-shell';

    const sidebar = document.createElement('aside');
    sidebar.className = 'app-sidebar';
    sidebar.id = 'app-sidebar';

    const brand = document.createElement('a');
    brand.className = 'sidebar-brand';
    brand.href = roleHomePath(user.role);
    brand.setAttribute('aria-label', 'Sanjeevani Hospital home');
    const brandLogo = document.createElement('img');
    brandLogo.className = 'sidebar-brand-logo';
    brandLogo.src = '/img/logo.png';
    brandLogo.alt = 'Sanjeevani Hospital logo';
    brand.append(brandLogo);

    const nav = document.createElement('nav');
    nav.className = 'sidebar-nav';
    nav.setAttribute('aria-label', 'Main navigation');

    (NAV_LINKS[user.role] || []).forEach((link) => {
        nav.append(createNavLink(link, currentPath));
    });

    const logout = document.createElement('button');
    logout.type = 'button';
    logout.className = 'sidebar-logout';
    logout.textContent = 'Sign out';
    logout.addEventListener('click', () => {
        clearSession();
        window.location.href = HMS_LOGIN_PAGE;
    });

    sidebar.append(brand, nav, logout);

    const content = document.createElement('div');
    content.className = 'app-content';

    const topbar = document.createElement('header');
    topbar.className = 'app-topbar';

    const menuButton = document.createElement('button');
    menuButton.type = 'button';
    menuButton.className = 'topbar-menu-btn';
    menuButton.setAttribute('aria-label', 'Toggle navigation menu');
    menuButton.setAttribute('aria-expanded', 'false');
    menuButton.setAttribute('aria-controls', 'app-sidebar');
    menuButton.textContent = '\u2630';
    const title = document.createElement('span');
    title.className = 'topbar-title';
    title.textContent = document.title.replace(/\s*·.*$/, '') || 'Sanjeevani Hospital';

    const userPill = document.createElement('span');
    userPill.className = 'topbar-user';
    userPill.textContent = `${user.fullName || user.email || 'User'} · ${user.role || ''}`;

    topbar.append(menuButton, title, userPill);
    content.append(topbar);

    if (main) {
        main.classList.add('app-page');
        content.append(main);
    }

    shell.append(sidebar, content);

    const backdrop = document.createElement('div');
    backdrop.className = 'sidebar-backdrop';
    menuButton.addEventListener('click', () => {
        const open = sidebar.classList.toggle('open');
        menuButton.setAttribute('aria-expanded', String(open));
        backdrop.classList.toggle('visible', open);
    });
    backdrop.addEventListener('click', () => {
        sidebar.classList.remove('open');
        menuButton.setAttribute('aria-expanded', 'false');
        backdrop.classList.remove('visible');
    });

    host.replaceChildren(shell, backdrop);

    document.addEventListener('keydown', (event) => {
        if (event.key === 'Escape') {
            sidebar.classList.remove('open');
            menuButton.setAttribute('aria-expanded', 'false');
            backdrop.classList.remove('visible');
        }
    });
}

function setMessage(elementId, message, tone) {
    const element = document.getElementById(elementId);

    if (!element) {
        return;
    }

    element.textContent = message;
    element.hidden = !message;
    element.dataset.tone = tone || '';
}

function formatDate(value) {
    if (!value) {
        return '\u2014';
    }

    const date = new Date(value);

    if (Number.isNaN(date.getTime())) {
        return '\u2014';
    }

    return date.toLocaleDateString('en-GB', {
        day: '2-digit',
        month: '2-digit',
        year: 'numeric'
    });
}

function formatAmount(value) {
    const amount = Number(value);

    if (!Number.isFinite(amount)) {
        return '\u2014';
    }

    return `\u20B9${amount.toFixed(2)}`;
}

function formatTimeInZone(value, timeZone) {
    if (!value) {
        return '\u2014';
    }

    const date = new Date(value);

    if (Number.isNaN(date.getTime())) {
        return '\u2014';
    }

    try {
        return new Intl.DateTimeFormat('en-US', {
            timeZone: timeZone || HMS_CLINIC_TIMEZONE,
            hour: '2-digit',
            minute: '2-digit',
            hour12: true
        }).format(date);
    } catch {
        return '\u2014';
    }
}

function formatDateInZone(value, timeZone) {
    if (!value) {
        return '\u2014';
    }

    const date = new Date(value);

    if (Number.isNaN(date.getTime())) {
        return '\u2014';
    }

    try {
        const parts = new Intl.DateTimeFormat('en-GB', {
            timeZone: timeZone || HMS_CLINIC_TIMEZONE,
            day: '2-digit',
            month: '2-digit',
            year: 'numeric'
        }).formatToParts(date).reduce((result, part) => {
            if (part.type !== 'literal') {
                result[part.type] = part.value;
            }
            return result;
        }, {});

        return `${parts.day}/${parts.month}/${parts.year}`;
    } catch {
        return '\u2014';
    }
}

function dateValueInZone(value, timeZone) {
    const date = value instanceof Date ? value : new Date(value);

    if (Number.isNaN(date.getTime())) {
        return '';
    }

    try {
        const parts = new Intl.DateTimeFormat('en-GB', {
            timeZone: timeZone || HMS_CLINIC_TIMEZONE,
            year: 'numeric',
            month: '2-digit',
            day: '2-digit'
        }).formatToParts(date).reduce((result, part) => {
            if (part.type !== 'literal') {
                result[part.type] = part.value;
            }
            return result;
        }, {});

        return `${parts.year}-${parts.month}-${parts.day}`;
    } catch {
        return '';
    }
}

function setBusy(button, busy, busyText) {
    if (!button) {
        return;
    }

    if (busy) {
        button.disabled = true;
        button.dataset.originalText = button.textContent;
        button.textContent = busyText || 'Saving...';
    } else {
        button.disabled = false;
        if (button.dataset.originalText) {
            button.textContent = button.dataset.originalText;
            delete button.dataset.originalText;
        }
    }
}

function showToast(message, tone = 'success') {
    let region = document.getElementById('hms-toast-region');

    if (!region) {
        region = document.createElement('div');
        region.id = 'hms-toast-region';
        region.className = 'toast-region';
        region.setAttribute('aria-live', 'polite');
        document.body.append(region);
    }

    const toast = document.createElement('div');
    toast.className = `toast toast-${tone}`;
    toast.textContent = message;
    region.append(toast);

    window.setTimeout(() => {
        toast.classList.add('toast-hide');
        window.setTimeout(() => toast.remove(), 250);
    }, 3200);
}

function confirmDialog(message, options = {}) {
    return new Promise((resolve) => {
        const overlay = document.createElement('div');
        overlay.className = 'modal-backdrop';

        const dialog = document.createElement('div');
        dialog.className = 'modal-card';
        dialog.setAttribute('role', 'alertdialog');
        dialog.setAttribute('aria-modal', 'true');
        dialog.setAttribute('aria-labelledby', 'confirm-dialog-title');

        const title = document.createElement('h2');
        title.id = 'confirm-dialog-title';
        title.textContent = options.title || 'Please confirm';

        const text = document.createElement('p');
        text.textContent = message;

        const actions = document.createElement('div');
        actions.className = 'actions-row';

        const cancel = document.createElement('button');
        cancel.type = 'button';
        cancel.className = 'button secondary';
        cancel.textContent = options.cancelLabel || 'Cancel';

        const ok = document.createElement('button');
        ok.type = 'button';
        ok.className = `button ${options.danger ? 'danger' : ''}`;
        ok.textContent = options.confirmLabel || 'Confirm';

        const close = (value) => {
            overlay.remove();
            document.removeEventListener('keydown', onKey);
            resolve(value);
        };

        const onKey = (event) => {
            if (event.key === 'Escape') {
                close(false);
            }
        };

        cancel.addEventListener('click', () => close(false));
        ok.addEventListener('click', () => close(true));
        actions.append(cancel, ok);
        dialog.append(title, text, actions);
        overlay.append(dialog);
        document.body.append(overlay);
        document.addEventListener('keydown', onKey);
        cancel.focus();
    });
}

async function loadClinicHolidays(force = false) {
    if (HMS_HOLIDAYS_CACHE.loaded && !force) {
        return HMS_HOLIDAYS_CACHE.items;
    }

    try {
        const result = await api.get('/holidays?page=1&pageSize=50');
        HMS_HOLIDAYS_CACHE.items = result.items || [];
    } catch {
        HMS_HOLIDAYS_CACHE.items = [];
    }

    HMS_HOLIDAYS_CACHE.loaded = true;
    return HMS_HOLIDAYS_CACHE.items;
}

function isClinicHoliday(isoDate, holidays) {
    if (!isoDate) {
        return false;
    }

    const monthDay = isoDate.slice(5);

    return holidays.some((holiday) => {
        if (holiday.recurringAnnual) {
            return holiday.date.slice(5) === monthDay;
        }

        return holiday.date === isoDate;
    });
}

/**
 * Enhances a date input with a calendar that disables past dates, Sundays and holidays.
 */
async function enhanceClinicDateInput(input) {
    if (!input || input.dataset.clinicPicker === '1') {
        return;
    }

    input.dataset.clinicPicker = '1';
    input.readOnly = true;
    input.setAttribute('aria-haspopup', 'dialog');
    const holidays = await loadClinicHolidays();
    const today = dateValueInZone(new Date(), HMS_CLINIC_TIMEZONE);

    input.min = today;

    if (!input.value) {
        input.value = today;
    }

    const popup = document.createElement('div');
    popup.className = 'date-popup';
    popup.hidden = true;
    popup.setAttribute('role', 'dialog');
    popup.setAttribute('aria-label', 'Choose date');

    const header = document.createElement('div');
    header.className = 'date-popup-header';
    const prev = document.createElement('button');
    prev.type = 'button';
    prev.className = 'button secondary';
    prev.textContent = '\u2039';
    prev.setAttribute('aria-label', 'Previous month');
    const label = document.createElement('strong');
    const next = document.createElement('button');
    next.type = 'button';
    next.className = 'button secondary';
    next.textContent = '\u203A';
    next.setAttribute('aria-label', 'Next month');
    header.append(prev, label, next);

    const grid = document.createElement('div');
    grid.className = 'date-popup-grid';
    popup.append(header, grid);

    input.insertAdjacentElement('afterend', popup);

    let viewYear = Number(today.slice(0, 4));
    let viewMonth = Number(today.slice(5, 7));

    const render = () => {
        const first = new Date(Date.UTC(viewYear, viewMonth - 1, 1));
        const daysInMonth = new Date(Date.UTC(viewYear, viewMonth, 0)).getUTCDate();
        const startDay = first.getUTCDay();

        label.textContent = new Intl.DateTimeFormat('en-GB', {
            month: 'long',
            year: 'numeric',
            timeZone: 'UTC'
        }).format(first);

        grid.replaceChildren();

        ['Su', 'Mo', 'Tu', 'We', 'Th', 'Fr', 'Sa'].forEach((name) => {
            const head = document.createElement('span');
            head.className = 'date-popup-weekday';
            head.textContent = name;
            grid.append(head);
        });

        for (let i = 0; i < startDay; i++) {
            grid.append(document.createElement('span'));
        }

        for (let day = 1; day <= daysInMonth; day++) {
            const iso = `${viewYear}-${String(viewMonth).padStart(2, '0')}-${String(day).padStart(2, '0')}`;
            const jsDay = new Date(Date.UTC(viewYear, viewMonth - 1, day)).getUTCDay();
            const disabled = iso < today || jsDay === 0 || isClinicHoliday(iso, holidays);

            const button = document.createElement('button');
            button.type = 'button';
            button.className = 'date-popup-day';
            button.textContent = String(day);
            button.disabled = disabled;
            button.setAttribute('aria-label', iso);

            if (iso === input.value) {
                button.classList.add('selected');
                button.setAttribute('aria-pressed', 'true');
            }

            if (!disabled) {
                button.addEventListener('click', () => {
                    input.value = iso;
                    input.dispatchEvent(new Event('change', { bubbles: true }));
                    popup.hidden = true;
                });
            }

            grid.append(button);
        }
    };

    const open = () => {
        const selected = input.value || today;
        viewYear = Number(selected.slice(0, 4));
        viewMonth = Number(selected.slice(5, 7));
        render();
        popup.hidden = false;
    };

    prev.addEventListener('click', () => {
        viewMonth -= 1;
        if (viewMonth < 1) {
            viewMonth = 12;
            viewYear -= 1;
        }
        render();
    });

    next.addEventListener('click', () => {
        viewMonth += 1;
        if (viewMonth > 12) {
            viewMonth = 1;
            viewYear += 1;
        }
        render();
    });

    input.addEventListener('click', open);
    input.addEventListener('keydown', (event) => {
        if (event.key === 'Enter' || event.key === ' ') {
            event.preventDefault();
            open();
        }
    });

    document.addEventListener('click', (event) => {
        if (event.target !== input && !popup.contains(event.target)) {
            popup.hidden = true;
        }
    });
}

function showLoading(elementId, message = 'Loading...') {
    setMessage(elementId, message, 'loading');
}

document.addEventListener('DOMContentLoaded', buildNav);
