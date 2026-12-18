const HMS_TOKEN_KEY = 'hms.token';
const HMS_USER_KEY = 'hms.user';
const HMS_LOGIN_PAGE = '/pages/login.html';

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
}

function clearSession() {
    localStorage.removeItem(HMS_TOKEN_KEY);
    localStorage.removeItem(HMS_USER_KEY);
}

function redirectToLogin() {
    if (!window.location.pathname.endsWith('/login.html')) {
        window.location.href = HMS_LOGIN_PAGE;
    }
}

function requireAuth() {
    if (!getToken()) {
        redirectToLogin();
        return false;
    }

    return true;
}

async function apiRequest(path, options = {}) {
    const { method = 'GET', body, headers = {} } = options;
    const token = getToken();
    const requestHeaders = { ...headers };

    if (body !== undefined) {
        requestHeaders['Content-Type'] = 'application/json';
    }

    if (token) {
        requestHeaders['Authorization'] = `Bearer ${token}`;
    }

    let response;

    try {
        response = await fetch(`/api${path}`, {
            method,
            headers: requestHeaders,
            body: body === undefined ? undefined : JSON.stringify(body)
        });
    } catch {
        throw new ApiError('Cannot reach the server. Check your connection.', 'NETWORK_ERROR', 0);
    }

    const data = await response.json().catch(() => null);

    if (response.status === 401) {
        clearSession();
        redirectToLogin();

        throw new ApiError(
            data?.error || 'Your session expired. Sign in again.',
            data?.code || 'UNAUTHORIZED',
            response.status);
    }

    if (!response.ok) {
        const fieldErrors = data?.errors && typeof data.errors === 'object'
            ? Object.values(data.errors).flat().filter(Boolean)
            : [];
        const detail = data?.detail && data.detail !== 'One or more validation errors occurred.'
            ? data.detail
            : null;
        const message = fieldErrors.length > 0
            ? fieldErrors[0]
            : (data?.error || detail || 'The request failed.');
        throw new ApiError(message, data?.code || 'SERVER_ERROR', response.status);
    }

    return data;
}

const api = {
    get: (path) => apiRequest(path),
    post: (path, body) => apiRequest(path, { method: 'POST', body }),
    put: (path, body) => apiRequest(path, { method: 'PUT', body }),
    patch: (path, body) => apiRequest(path, { method: 'PATCH', body }),
    delete: (path) => apiRequest(path, { method: 'DELETE' })
};

const roleHome = {
    Admin: '/',
    Doctor: '/',
    Receptionist: '/',
    Patient: '/'
};

function redirectToHome(role) {
    window.location.href = roleHome[role] || '/';
}
