const DEPARTMENT_PAGE_SIZE = 20;

const departmentState = {
    page: 1,
    search: '',
    editingId: null
};

function isAdminUser() {
    return getStoredUser()?.role === 'Admin';
}

function resetDepartmentForm() {
    const form = document.getElementById('department-form');

    departmentState.editingId = null;
    form.reset();
    document.getElementById('department-form-title').textContent = 'New department';
    document.getElementById('department-cancel').hidden = true;
}

function startDepartmentEdit(department) {
    const form = document.getElementById('department-form');

    departmentState.editingId = department.id;
    form.elements.name.value = department.name;
    form.elements.description.value = department.description || '';
    document.getElementById('department-form-title').textContent = `Edit ${department.name}`;
    document.getElementById('department-cancel').hidden = false;
    form.elements.name.focus();
    window.scrollTo({ top: 0, behavior: 'smooth' });
}

function addDepartmentCell(row, text) {
    const cell = document.createElement('td');
    cell.textContent = text;

    return cell;
}

function renderDepartmentRows(items) {
    const body = document.getElementById('departments-rows');
    body.replaceChildren();

    items.forEach((department) => {
        const row = document.createElement('tr');
        const actions = document.createElement('td');
        actions.className = 'actions';

        const edit = document.createElement('button');
        edit.type = 'button';
        edit.className = 'link-button';
        edit.textContent = 'Edit';
        edit.addEventListener('click', () => startDepartmentEdit(department));

        const remove = document.createElement('button');
        remove.type = 'button';
        remove.className = 'link-button danger';
        remove.textContent = 'Delete';
        remove.addEventListener('click', () => deleteDepartment(department));

        actions.append(edit, remove);
        row.append(
            addDepartmentCell(row, department.name),
            addDepartmentCell(row, department.description || '—'),
            actions);
        body.append(row);
    });
}

async function deleteDepartment(department) {
    const confirmed = window.confirm(
        `Delete department "${department.name}"? This cannot be undone.`);

    if (!confirmed) {
        return;
    }

    try {
        await api.delete(`/departments/${encodeURIComponent(department.id)}`);
        setMessage('departments-message', `Deleted "${department.name}".`, 'success');

        if (departmentState.editingId === department.id) {
            resetDepartmentForm();
        }

        await loadDepartments();
    } catch (error) {
        setMessage('departments-message', error.message, 'error');
    }
}

async function loadDepartments() {
    const table = document.getElementById('departments-table');
    const pager = document.getElementById('departments-pager');

    setMessage('departments-message', 'Loading departments…', 'loading');
    table.hidden = true;
    pager.hidden = true;

    try {
        const query = new URLSearchParams({
            page: String(departmentState.page),
            pageSize: String(DEPARTMENT_PAGE_SIZE)
        });

        if (departmentState.search) {
            query.set('search', departmentState.search);
        }

        const result = await api.get(`/departments?${query.toString()}`);

        if (result.items.length === 0) {
            setMessage('departments-message', 'No departments found.', 'empty');
            return;
        }

        renderDepartmentRows(result.items);
        setMessage('departments-message', '', '');
        table.hidden = false;
        renderDepartmentPager(result.total, result.page, result.pageSize);
        pager.hidden = false;
    } catch (error) {
        setMessage('departments-message', error.message, 'error');
    }
}

function renderDepartmentPager(total, page, pageSize) {
    const totalPages = Math.max(1, Math.ceil(total / pageSize));

    document.getElementById('departments-summary').textContent =
        `Page ${page} of ${totalPages} · ${total} department${total === 1 ? '' : 's'}`;
    document.getElementById('departments-prev').disabled = page <= 1;
    document.getElementById('departments-next').disabled = page >= totalPages;
}

function initDepartmentsPage() {
    const form = document.getElementById('department-form');

    if (!form) {
        return;
    }

    const user = getStoredUser();

    if (!user) {
        return;
    }

    if (!isAdminUser()) {
        document.getElementById('departments-panel').hidden = true;
        setMessage('departments-message', 'Only administrators can manage departments.', 'error');
        return;
    }

    form.addEventListener('submit', async (event) => {
        event.preventDefault();

        const name = form.elements.name.value.trim();
        const description = form.elements.description.value.trim();

        if (!name) {
            setMessage('departments-message', 'Department name is required.', 'error');
            return;
        }

        const submit = form.querySelector('button[type="submit"]');
        submit.disabled = true;

        try {
            if (departmentState.editingId) {
                await api.put(
                    `/departments/${encodeURIComponent(departmentState.editingId)}`,
                    { name, description });
                setMessage('departments-message', `Saved "${name}".`, 'success');
            } else {
                await api.post('/departments', { name, description });
                setMessage('departments-message', `Created "${name}".`, 'success');
            }

            resetDepartmentForm();
            await loadDepartments();
        } catch (error) {
            setMessage('departments-message', error.message, 'error');
        } finally {
            submit.disabled = false;
        }
    });

    document.getElementById('department-cancel').addEventListener('click', () => {
        resetDepartmentForm();
        setMessage('departments-message', '', '');
    });

    const search = document.getElementById('department-search');
    let debounceTimer = 0;

    search.addEventListener('input', () => {
        window.clearTimeout(debounceTimer);
        debounceTimer = window.setTimeout(() => {
            departmentState.search = search.value.trim();
            departmentState.page = 1;
            loadDepartments();
        }, 300);
    });

    document.getElementById('departments-prev').addEventListener('click', () => {
        if (departmentState.page > 1) {
            departmentState.page -= 1;
            loadDepartments();
        }
    });

    document.getElementById('departments-next').addEventListener('click', () => {
        departmentState.page += 1;
        loadDepartments();
    });

    loadDepartments();
}

document.addEventListener('DOMContentLoaded', initDepartmentsPage);
