const HMS_TOKEN_KEY = 'hms.token';
const HMS_USER_KEY = 'hms.user';
const HMS_LOGIN_PAGE = '/pages/login.html';
const HMS_PORTAL_LOGIN_PAGE = '/patient/login';

const hmsAuthState = {
    user: null,
    mode: null,
    checkPromise: null,
    csrfToken: null,
    csrfPromise: null
};

class ApiError extends Error {
    constructor(message, code, status) {
        super(message);
        this.name = 'ApiError';
        this.code = code;
        this.status = status;
    }
}

function getToken() {
    return localStorage.getItem(HMS_TOKEN_KEY);
}

function getStoredUser() {
    if (hmsAuthState.user) {
        return hmsAuthState.user;
    }

    if (!getToken()) {
        return null;
    }

    const raw = localStorage.getItem(HMS_USER_KEY);

    if (!raw) {
        return null;
    }

    try {
        return JSON.parse(raw);
    } catch {
        return null;
    }
}

function setSession(token, user) {
    localStorage.setItem(HMS_TOKEN_KEY, token);
    localStorage.setItem(HMS_USER_KEY, JSON.stringify(user));
    hmsAuthState.user = user;
    hmsAuthState.mode = 'bearer';
    hmsAuthState.csrfToken = null;
}

function clearLocalSession() {
    localStorage.removeItem(HMS_TOKEN_KEY);
    localStorage.removeItem(HMS_USER_KEY);
}

function clearSession() {
    clearLocalSession();
    hmsAuthState.user = null;
    hmsAuthState.mode = null;
    hmsAuthState.csrfToken = null;
    hmsAuthState.csrfPromise = null;
}

function isLoginPage() {
    const path = window.location.pathname;
    return path.endsWith('/login.html') || path === HMS_PORTAL_LOGIN_PAGE || path.endsWith('/login');
}

function loginPageForCurrentPath() {
    const path = window.location.pathname;

    if (path.endsWith('/book-appointment.html')) return HMS_LOGIN_PAGE + '?next=booking';

    if (path.startsWith('/pages/doctor-')) {
        return '/doctor/login';
    }

    if (path.startsWith('/pages/reception')) {
        return '/reception/login';
    }

    if (path.startsWith('/pages/reports')) {
        // Admin, LabTechnician and Pharmacist accounts sign in through the
        // shared email/password page so every role receives a verified session.
        return HMS_LOGIN_PAGE;
    }

    if (path.startsWith('/pages/dashboard')
        || path.startsWith('/pages/admin-')
        || path.startsWith('/pages/departments')
        || path.startsWith('/pages/users')
        || path.startsWith('/pages/audit')) {
        return '/admin/login';
    }

    if (path.startsWith('/pages/patient-dashboard')
        || path.startsWith('/pages/patient-history')) {
        return '/patient/login';
    }

    return HMS_LOGIN_PAGE;
}

function redirectToLogin() {
    if (isLoginPage()) {
        return;
    }

    window.location.href = loginPageForCurrentPath();
}

function redirectToPortalLogin() {
    if (isLoginPage()) {
        return;
    }

    window.location.href = HMS_PORTAL_LOGIN_PAGE;
}

// A different tab can end the shared cookie session without changing this page.
window.addEventListener('storage', event => {
    if (event.key === 'hms.signedOut' && hmsAuthState.user && !isLoginPage()) {
        handleUnauthorized();
    }
});
window.addEventListener('pagehide', event => {
    if (event.persisted && hmsAuthState.user) document.body.hidden = true;
});
window.addEventListener('pageshow', event => {
    if (event.persisted && document.body.hidden && hmsAuthState.user) location.reload();
});

function handleUnauthorized() {
    window.dispatchEvent(new Event('session-ended'));
    if (location.pathname.endsWith('/book-appointment.html')) {
        window.dispatchEvent(new Event('booking-session-expired'));
        clearSession();
        redirectToLogin();
        return;
    }
    const hadBearer = Boolean(getToken()) || hmsAuthState.mode === 'bearer';
    clearSession();

    if (isLoginPage()) {
        return;
    }

    window.location.href = hadBearer ? HMS_LOGIN_PAGE : HMS_PORTAL_LOGIN_PAGE;
}

function showSessionError(message) {
    let banner = document.getElementById('hms-session-error');

    if (!banner) {
        banner = document.createElement('p');
        banner.id = 'hms-session-error';
        banner.className = 'state';
        banner.dataset.tone = 'error';
        banner.setAttribute('role', 'alert');
        banner.style.margin = '1rem';
        document.body.prepend(banner);
    }

    banner.textContent = message;
    banner.hidden = !message;
}

/**
 * Verifies the current session through the server. A bearer token from the
 * appointment login is preferred when present; otherwise the portal cookie
 * session is used. A stale local token is discarded before the cookie probe.
 */
async function verifySession(optional = false) {
    const hadToken = Boolean(getToken());

    try {
        const endpoint = optional ? '/api/auth/session' : '/api/auth/me';
        let response = await fetch(endpoint, {
            credentials: 'same-origin',
            cache: 'no-store',
            headers: hadToken ? { Authorization: `Bearer ${getToken()}` } : {}
        });

        if ([204, 401].includes(response.status) && hadToken) {
            clearLocalSession();
            hmsAuthState.user = null;
            hmsAuthState.mode = null;
            response = await fetch(endpoint, {
                credentials: 'same-origin',
                cache: 'no-store'
            });
        }

        if (response.status === 204) return null;
        if (response.ok) {
            const user = await response.json();

            if (getToken()) {
                localStorage.setItem(HMS_USER_KEY, JSON.stringify(user));
                hmsAuthState.mode = 'bearer';
            } else {
                hmsAuthState.mode = 'cookie';
            }

            hmsAuthState.user = user;
            return user;
        }

        if (response.status === 401 || response.status === 403) {
            if (hadToken) {
                clearLocalSession();
            }
            hmsAuthState.user = null;
            hmsAuthState.mode = null;
            return null;
        }

        throw new ApiError('Could not verify your session. Try again shortly.', 'AUTH_CHECK_FAILED', response.status);
    } catch (error) {
        if (error instanceof ApiError) {
            throw error;
        }

        throw new ApiError('Cannot reach the server. Check your connection.', 'NETWORK_ERROR', 0);
    }
}

async function requireAuth() {
    if (hmsAuthState.user) {
        return true;
    }

    if (!hmsAuthState.checkPromise) {
        hmsAuthState.checkPromise = verifySession().finally(() => {
            hmsAuthState.checkPromise = null;
        });
    }

    try {
        const user = await hmsAuthState.checkPromise;
        showSessionError('');

        if (user) {
            return true;
        }

        redirectToLogin();
        return false;
    } catch (error) {
        showSessionError(error.message || 'Could not verify your session.');
        return false;
    }
}

/**
 * Used by public pages such as the homepage to reflect a signed-in user
 * without redirecting anonymous visitors.
 */
async function fetchSessionUser() {
    if (hmsAuthState.user) {
        return hmsAuthState.user;
    }

    try {
        return await verifySession(true);
    } catch {
        return null;
    }
}

async function getCsrfToken(force = false) {
    if (!force && hmsAuthState.csrfToken) {
        return hmsAuthState.csrfToken;
    }

    if (!force && hmsAuthState.csrfPromise) {
        return hmsAuthState.csrfPromise;
    }

    const promise = (async () => {
        const headers = {};
        const token = getToken();

        if (token) {
            headers.Authorization = `Bearer ${token}`;
        }

        let response;

        try {
            response = await fetch('/api/auth/csrf', {
                credentials: 'same-origin',
                cache: 'no-store',
                headers
            });
        } catch {
            throw new ApiError('Cannot reach the server. Check your connection.', 'NETWORK_ERROR', 0);
        }

        if (response.status === 401) {
            handleUnauthorized();
            throw new ApiError('Your session expired. Sign in again.', 'UNAUTHORIZED', 401);
        }

        if (!response.ok) {
            throw new ApiError('Could not prepare a secure request. Refresh and retry.', 'CSRF_ERROR', response.status);
        }

        const data = await response.json();
        hmsAuthState.csrfToken = data.requestToken;
        return data.requestToken;
    })();

    hmsAuthState.csrfPromise = promise.finally(() => {
        hmsAuthState.csrfPromise = null;
    });

    return promise;
}

async function apiRequest(path, options = {}) {
    const { method = 'GET', body, headers = {} } = options;
    const token = getToken();
    const requestHeaders = { ...headers };
    const upperMethod = method.toUpperCase();

    if (body !== undefined) {
        requestHeaders['Content-Type'] = 'application/json';
    }

    const anonymousAuthCall = path.startsWith('/auth/login') || path.startsWith('/auth/register');

    if (token) {
        requestHeaders['Authorization'] = `Bearer ${token}`;
    } else if (!['GET', 'HEAD', 'OPTIONS'].includes(upperMethod) && !anonymousAuthCall) {
        const csrfToken = await getCsrfToken();
        requestHeaders['X-CSRF-TOKEN'] = csrfToken;
    }

    let response;

    try {
        response = await fetch(`/api${path}`, {
            method,
            headers: requestHeaders,
            signal: options.signal,
            body: body === undefined ? undefined : JSON.stringify(body),
            credentials: 'same-origin',
            cache: 'no-store'
        });
    } catch {
        throw new ApiError('Cannot reach the server. Check your connection.', 'NETWORK_ERROR', 0);
    }

    const data = response.status === 204
        ? null
        : await response.json().catch(() => null);

    if (response.status === 401) {
        handleUnauthorized();

        throw new ApiError(
            data?.error || 'Your session expired. Sign in again.',
            data?.code || 'UNAUTHORIZED',
            response.status);
    }

    if (!response.ok) {
        const fieldErrors = data?.errors && typeof data.errors === 'object'
            ? Object.values(data.errors).flat().filter(Boolean)
            : [];
        const detail = data && data.detail && data.detail !== 'One or more validation errors occurred.'
            ? data.detail
            : null;
        const message = fieldErrors.length > 0
            ? fieldErrors[0]
            : (data?.error || detail || (response.status === 403
                ? 'You do not have permission to perform this action.'
                : 'The request failed.'));
        throw new ApiError(message, data?.code || 'SERVER_ERROR', response.status);
    }

    return data;
}

async function apiText(path) {
    const token = getToken();
    const headers = token ? { Authorization: `Bearer ${token}` } : {};
    let response;

    try {
        response = await fetch(`/api${path}`, {
            headers,
            credentials: 'same-origin',
            cache: 'no-store'
        });
    } catch {
        throw new ApiError('Cannot reach the server. Check your connection.', 'NETWORK_ERROR', 0);
    }

    if (response.status === 401) {
        handleUnauthorized();
        throw new ApiError('Your session expired. Sign in again.', 'UNAUTHORIZED', 401);
    }

    if (!response.ok) {
        let data = null;
        try {
            data = await response.json();
        } catch {
            data = null;
        }
        throw new ApiError(
            data?.error || data?.detail || 'The request failed.',
            data?.code || 'SERVER_ERROR',
            response.status);
    }

    return response.text();
}

async function signOut() {
    const token = getToken();
    try {
        if (token) {
            const result = await fetch('/api/auth/logout', {
                method: 'POST',
                headers: { Authorization: 'Bearer ' + token }
            });
            if (!result.ok && result.status !== 401) throw new Error();
        }
        // Revoking a bearer token does not end a separate portal cookie.
        const session = await fetch('/api/auth/session', { cache: 'no-store' });
        if (!session.ok) throw new Error();
        if (session.status !== 204) {
            const csrf = await fetch('/api/auth/csrf', { cache: 'no-store' });
            if (!csrf.ok) throw new Error();
            const result = await fetch('/api/auth/logout', {
                method: 'POST',
                headers: { 'X-CSRF-TOKEN': (await csrf.json()).requestToken }
            });
            if (!result.ok && result.status !== 401) throw new Error();
        }
    } catch {
        showSessionError('Sign out could not be confirmed. Check your connection and retry.');
        return false;
    }

    clearSession();
    localStorage.setItem('hms.signedOut', String(Date.now()));
    window.dispatchEvent(new Event('session-ended'));
    window.location.replace(token ? HMS_LOGIN_PAGE : HMS_PORTAL_LOGIN_PAGE);
    return true;
}

function escapeHtml(value) {
    return String(value)
        .replaceAll('&', '&amp;')
        .replaceAll('<', '&lt;')
        .replaceAll('>', '&gt;')
        .replaceAll('"', '&quot;')
        .replaceAll("'", '&#39;');
}

function printTextDocument(title, text) {
    const win = window.open('', '_blank');

    if (!win) {
        return false;
    }

    win.document.open();
    win.document.write(
        '<!DOCTYPE html><html lang="en"><head><meta charset="utf-8" />' +
        `<title>${escapeHtml(title)}</title>` +
        '<style>body{margin:0;padding:24px;font-family:ui-monospace,SFMono-Regular,Menlo,monospace;' +
        'font-size:14px;line-height:1.5;color:#16334d;background:#fff}' +
        'pre{margin:0;white-space:pre-wrap;word-break:break-word}' +
        '@media print{body{padding:0}}</style></head><body><pre>' +
        escapeHtml(text) +
        '</pre></body></html>');
    win.document.close();
    win.focus();
    win.print();
    return true;
}

async function printProtectedText(path, title) {
    const text = await apiText(path);
    if (!printTextDocument(title, text)) {
        throw new ApiError('Allow pop-ups to print this document.', 'POPUP_BLOCKED', 0);
    }
}

function downloadTextFile(filename, text, mimeType = 'text/plain;charset=utf-8') {
    const blob = new Blob([text], { type: mimeType });
    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = filename;
    document.body.append(link);
    link.click();
    link.remove();
    window.setTimeout(() => URL.revokeObjectURL(url), 1000);
}

// For selectors and history views that do not have their own pager.
// Respect the server's page size cap and the caller's existing filters.
async function getAllPages(path) {
    const url = new URL(path, location.origin);
    url.searchParams.set('pageSize', '50');
    const items = [];
    for (let page = 1; ; page++) {
        url.searchParams.set('page', String(page));
        const result = await apiRequest(url.pathname + url.search);
        items.push(...result.items);
        if (!result.items.length || !Number.isFinite(result.total) || items.length >= result.total) {
            return { items, total: items.length };
        }
    }
}

const api = {
    getAll: getAllPages,
    get: (path) => apiRequest(path),
    post: (path, body) => apiRequest(path, { method: 'POST', body }),
    put: (path, body) => apiRequest(path, { method: 'PUT', body }),
    patch: (path, body) => apiRequest(path, { method: 'PATCH', body }),
    delete: (path) => apiRequest(path, { method: 'DELETE' }),
    text: (path) => apiText(path)
};

function roleHomePath(role) {
    switch (role) {
        case 'Admin': return '/pages/dashboard.html';
        case 'Doctor': return '/pages/doctor-queue.html';
        case 'Receptionist': return '/pages/reception.html';
        case 'Nurse': return '/pages/nurse.html';
        case 'LabTechnician': return '/pages/reports.html';
        case 'Pharmacist': return '/pages/reports.html';
        case 'Patient': return '/pages/patient-dashboard.html';
        default: return '/pages/login.html';
    }
}

function redirectToHome(role) {
    window.location.href = roleHomePath(role);
}
