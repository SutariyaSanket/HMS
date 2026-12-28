const usersState = { search: '', timer: 0 };

function renderUsers(items) {
    const table = document.getElementById('users-table');
    const empty = document.getElementById('users-empty');
    const body = document.getElementById('users-rows');
    body.replaceChildren();

    if (items.length === 0) {
        table.hidden = true;
        empty.hidden = false;
        return;
    }

    empty.hidden = true;
    table.hidden = false;

    items.forEach((user) => {
        const row = document.createElement('tr');
        row.append(Object.assign(document.createElement('td'), { textContent: user.fullName }));
        row.append(Object.assign(document.createElement('td'), { textContent: user.email }));
        row.append(Object.assign(document.createElement('td'), { textContent: user.role }));
        row.append(Object.assign(document.createElement('td'), { textContent: user.isActive ? 'Active' : 'Inactive' }));

        const actions = document.createElement('td');
        actions.className = 'actions';
        const toggle = document.createElement('button');
        toggle.type = 'button';
        toggle.className = `link-button ${user.isActive ? 'danger' : ''}`;
        toggle.textContent = user.isActive ? 'Deactivate' : 'Activate';
        toggle.addEventListener('click', async () => {
            if (user.isActive) {
                const ok = await confirmDialog(
                    `Deactivate login for ${user.fullName}?`,
                    { danger: true, confirmLabel: 'Deactivate' });
                if (!ok) return;
            }
            try {
                await api.patch(`/users/${encodeURIComponent(user.id)}/active`, { isActive: !user.isActive });
                showToast(`User ${user.isActive ? 'deactivated' : 'activated'}.`);
                await loadUsers();
            } catch (error) {
                setMessage('users-message', error.message, 'error');
            }
        });
        actions.append(toggle);
        row.append(actions);
        body.append(row);
    });
}

async function loadUsers() {
    setMessage('users-message', 'Loading users...', 'loading');
    try {
        const query = new URLSearchParams();
        if (usersState.search) query.set('search', usersState.search);
        const result = await api.getAll(`/users?${query.toString()}`);
        renderUsers(result.items || []);
        setMessage('users-message', '', '');
    } catch (error) {
        setMessage('users-message', error.message, 'error');
    }
}

async function createUser(event) {
    event.preventDefault();
    showFormError('user-error', '');
    const fullName = document.getElementById('user-name').value.trim();
    const email = document.getElementById('user-email').value.trim();
    const role = document.getElementById('user-role').value;
    const password = document.getElementById('user-password').value;

    if (!fullName || !email || !password) {
        showFormError('user-error', 'Full name, email and password are required.');
        return;
    }
    if (password.length < 8) {
        showFormError('user-error', 'Password must be at least 8 characters.');
        return;
    }

    const form = event.currentTarget;
    const button = form.querySelector('button[type="submit"]');
    setBusy(button, true, 'Creating...');
    try {
        const created = await api.post('/users', { fullName, email, role, password });
        showToast(`User created: ${created?.fullName || fullName}.`);
        form.reset();
        await loadUsers();
    } catch (error) {
        showFormError('user-error', error.message);
    } finally {
        setBusy(button, false);
    }
}

async function initUsersPage() {
    if (!(await requireAuth())) return;
    const user = getStoredUser();
    if (!user || user.role !== 'Admin') {
        setMessage('users-message', 'This page is for administrators only.', 'error');
        return;
    }

    document.getElementById('user-form').addEventListener('submit', createUser);
    document.getElementById('user-search').addEventListener('input', (event) => {
        window.clearTimeout(usersState.timer);
        usersState.timer = window.setTimeout(() => {
            usersState.search = event.target.value.trim();
            loadUsers();
        }, 250);
    });
    await loadUsers();
}

document.addEventListener('DOMContentLoaded', initUsersPage);
