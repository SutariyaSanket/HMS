const PATIENTS_PAGE_SIZE = 20;

const STAFF_ROLES = ['Admin', 'Receptionist', 'Doctor'];

function isStaff(role) {
    return STAFF_ROLES.includes(role);
}

function canEditPatients(role) {
    return role === 'Admin' || role === 'Receptionist';
}

function patientDetailUrl(id) {
    return `/pages/patient-detail.html?id=${encodeURIComponent(id)}`;
}

function patientFormUrl(id) {
    return id
        ? `/pages/patient-form.html?id=${encodeURIComponent(id)}`
        : '/pages/patient-form.html';
}

function addCell(row, text) {
    const cell = document.createElement('td');
    cell.textContent = text;

    return cell;
}

function renderPatientRows(items, role) {
    const body = document.getElementById('patients-rows');
    body.replaceChildren();

    items.forEach((patient) => {
        const row = document.createElement('tr');
        row.append(
            addCell(row, patient.fullName),
            addCell(row, patient.phone),
            addCell(row, formatDate(patient.dateOfBirth)),
            addCell(row, patient.gender),
            addCell(row, patient.bloodGroup || '—'));

        const actions = document.createElement('td');
        actions.className = 'actions';

        const view = document.createElement('a');
        view.href = patientDetailUrl(patient.id);
        view.textContent = 'View';
        actions.append(view);

        if (canEditPatients(role)) {
            const edit = document.createElement('a');
            edit.href = patientFormUrl(patient.id);
            edit.textContent = 'Edit';
            actions.append(edit);
        }

        if (role === 'Admin') {
            const remove = document.createElement('button');
            remove.type = 'button';
            remove.className = 'link-button danger';
            remove.textContent = 'Delete';
            remove.addEventListener('click', () => deletePatient(patient));
            actions.append(remove);
        }

        row.append(actions);
        body.append(row);
    });
}

async function deletePatient(patient) {
    const confirmed = window.confirm(`Delete patient "${patient.fullName}"? This cannot be undone.`);

    if (!confirmed) {
        return;
    }

    try {
        await api.delete(`/patients/${encodeURIComponent(patient.id)}`);
        setMessage('list-message', `Deleted "${patient.fullName}".`, 'success');
        await loadPatients();
    } catch (error) {
        setMessage('list-message', error.message, 'error');
    }
}

const patientListState = {
    page: 1,
    search: '',
    total: 0
};

async function loadPatients() {
    const table = document.getElementById('patients-table');
    const pager = document.getElementById('list-pager');
    const role = getStoredUser()?.role;

    setMessage('list-message', 'Loading patients…', 'loading');
    table.hidden = true;
    pager.hidden = true;

    try {
        const query = new URLSearchParams({
            page: String(patientListState.page),
            pageSize: String(PATIENTS_PAGE_SIZE)
        });

        if (patientListState.search) {
            query.set('search', patientListState.search);
        }

        const result = await api.get(`/patients?${query.toString()}`);

        patientListState.total = result.total;

        if (result.items.length === 0) {
            setMessage('list-message', 'No patients found.', 'empty');
            return;
        }

        renderPatientRows(result.items, role);
        setMessage('list-message', '', '');
        table.hidden = false;
        renderPager(result.total, result.page, result.pageSize);
        pager.hidden = false;
    } catch (error) {
        setMessage('list-message', error.message, 'error');
    }
}

function renderPager(total, page, pageSize) {
    const summary = document.getElementById('pager-summary');
    const prev = document.getElementById('pager-prev');
    const next = document.getElementById('pager-next');

    const totalPages = Math.max(1, Math.ceil(total / pageSize));

    summary.textContent = `Page ${page} of ${totalPages} · ${total} patient${total === 1 ? '' : 's'}`;
    prev.disabled = page <= 1;
    next.disabled = page >= totalPages;
}

function initPatientsPage() {
    const table = document.getElementById('patients-table');

    if (!table) {
        return;
    }

    const user = getStoredUser();

    if (!user) {
        return;
    }

    if (user.role === 'Patient') {
        window.location.href = '/pages/patient-detail.html?me=1';
        return;
    }

    if (!isStaff(user.role)) {
        setMessage('list-message', 'You do not have access to patient records.', 'error');
        return;
    }

    if (canEditPatients(user.role)) {
        const addButton = document.getElementById('new-patient-button');
        addButton.hidden = false;
        addButton.addEventListener('click', () => {
            window.location.href = patientFormUrl();
        });
    }

    const searchInput = document.getElementById('patient-search');
    let debounceTimer = 0;

    searchInput.addEventListener('input', () => {
        window.clearTimeout(debounceTimer);
        debounceTimer = window.setTimeout(() => {
            patientListState.search = searchInput.value.trim();
            patientListState.page = 1;
            loadPatients();
        }, 300);
    });

    document.getElementById('pager-prev').addEventListener('click', () => {
        if (patientListState.page > 1) {
            patientListState.page -= 1;
            loadPatients();
        }
    });

    document.getElementById('pager-next').addEventListener('click', () => {
        patientListState.page += 1;
        loadPatients();
    });

    loadPatients();
}

function initPatientDetailPage() {
    const container = document.getElementById('patient-detail');

    if (!container) {
        return;
    }

    const user = getStoredUser();

    if (!user) {
        return;
    }

    const params = new URLSearchParams(window.location.search);
    const id = params.get('id');
    const wantsSelf = params.get('me') === '1' || (user.role === 'Patient' && !id);

    loadPatientDetail(wantsSelf ? null : id, user);
}

async function loadPatientDetail(id, user) {
    setMessage('detail-message', 'Loading patient…', 'loading');
    document.getElementById('patient-detail').hidden = true;

    try {
        const patient = id
            ? await api.get(`/patients/${encodeURIComponent(id)}`)
            : await api.get('/patients/me');

        renderPatientDetail(patient, user);
        setMessage('detail-message', '', '');
        document.getElementById('patient-detail').hidden = false;
    } catch (error) {
        setMessage('detail-message', error.message, 'error');
    }
}

function renderPatientDetail(patient, user) {
    const fields = {
        name: patient.fullName,
        userId: patient.userId || 'Walk-in (no linked account)',
        dob: formatDate(patient.dateOfBirth),
        gender: patient.gender,
        phone: patient.phone,
        address: patient.address || '—',
        bloodGroup: patient.bloodGroup || '—',
        emergencyContact: patient.emergencyContact
            ? `${patient.emergencyContact.name} · ${patient.emergencyContact.phone}`
            : '—'
    };

    Object.entries(fields).forEach(([key, value]) => {
        const element = document.getElementById(`detail-${key}`);

        if (element) {
            element.textContent = value;
        }
    });

    const actions = document.getElementById('detail-actions');
    actions.replaceChildren();

    const canEdit = canEditPatients(user.role) || user.role === 'Patient';

    if (canEdit) {
        const edit = document.createElement('a');
        edit.className = 'button secondary';
        edit.href = patientFormUrl(patient.id);
        edit.textContent = 'Edit';
        actions.append(edit);
    }

    if (user.role === 'Admin') {
        const remove = document.createElement('button');
        remove.type = 'button';
        remove.className = 'button danger';
        remove.textContent = 'Delete';
        remove.addEventListener('click', async () => {
            const confirmed = window.confirm(
                `Delete patient "${patient.fullName}"? This cannot be undone.`);

            if (!confirmed) {
                return;
            }

            try {
                await api.delete(`/patients/${encodeURIComponent(patient.id)}`);
                window.location.href = '/pages/patients.html';
            } catch (error) {
                setMessage('detail-message', error.message, 'error');
            }
        });
        actions.append(remove);
    }

    if (isStaff(user.role)) {
        const back = document.createElement('a');
        back.className = 'button secondary';
        back.href = '/pages/patients.html';
        back.textContent = 'Back to list';
        actions.append(back);
    }
}

function initPatientFormPage() {
    const form = document.getElementById('patient-form');

    if (!form) {
        return;
    }

    const user = getStoredUser();

    if (!user) {
        return;
    }

    const params = new URLSearchParams(window.location.search);
    const id = params.get('id');

    if (user.role === 'Doctor') {
        setMessage('form-error', 'Doctors cannot modify patient records.', 'error');
        form.hidden = true;
        return;
    }

    if (user.role === 'Patient' && !id) {
        setMessage('form-error', 'Only staff can register new patients.', 'error');
        form.hidden = true;
        return;
    }

    const isEdit = Boolean(id);

    document.getElementById('form-title').textContent = isEdit
        ? 'Edit patient'
        : 'Register walk-in patient';

    if (isEdit) {
        prefillPatientForm(id);
    }

    form.addEventListener('submit', async (event) => {
        event.preventDefault();

        const payload = collectPatientForm(form);

        if (!payload) {
            return;
        }

        const submitButton = form.querySelector('button[type="submit"]');
        setMessage('form-error', '', '');
        submitButton.disabled = true;

        try {
            const patient = isEdit
                ? await api.put(`/patients/${encodeURIComponent(id)}`, payload)
                : await api.post('/patients', payload);

            window.location.href = patientDetailUrl(patient.id);
        } catch (error) {
            setMessage('form-error', error.message, 'error');
        } finally {
            submitButton.disabled = false;
        }
    });
}

async function prefillPatientForm(id) {
    setMessage('form-error', 'Loading patient…', 'loading');

    try {
        const patient = await api.get(`/patients/${encodeURIComponent(id)}`);
        const form = document.getElementById('patient-form');

        form.elements.fullName.value = patient.fullName;
        form.elements.dateOfBirth.value = (patient.dateOfBirth || '').slice(0, 10);
        form.elements.gender.value = patient.gender;
        form.elements.phone.value = patient.phone;
        form.elements.address.value = patient.address || '';
        form.elements.bloodGroup.value = patient.bloodGroup || '';
        form.elements.emergencyName.value = patient.emergencyContact?.name || '';
        form.elements.emergencyPhone.value = patient.emergencyContact?.phone || '';

        setMessage('form-error', '', '');
    } catch (error) {
        setMessage('form-error', error.message, 'error');
        document.getElementById('patient-form').hidden = true;
    }
}

function collectPatientForm(form) {
    const fullName = form.elements.fullName.value.trim();
    const dateOfBirth = form.elements.dateOfBirth.value;
    const gender = form.elements.gender.value;
    const phone = form.elements.phone.value.trim();
    const address = form.elements.address.value.trim();
    const bloodGroup = form.elements.bloodGroup.value.trim();
    const emergencyName = form.elements.emergencyName.value.trim();
    const emergencyPhone = form.elements.emergencyPhone.value.trim();

    if (!fullName || !dateOfBirth || !gender || !phone) {
        setMessage('form-error', 'Full name, date of birth, gender and phone are required.', 'error');
        return null;
    }

    if (new Date(dateOfBirth) > new Date()) {
        setMessage('form-error', 'Date of birth cannot be in the future.', 'error');
        return null;
    }

    if ((emergencyName && !emergencyPhone) || (!emergencyName && emergencyPhone)) {
        setMessage(
            'form-error',
            'Emergency contact needs both a name and a phone number.',
            'error');

        return null;
    }

    return {
        fullName,
        dateOfBirth,
        gender,
        phone,
        address: address || null,
        bloodGroup: bloodGroup || null,
        emergencyContact: emergencyName && emergencyPhone
            ? { name: emergencyName, phone: emergencyPhone }
            : null
    };
}

document.addEventListener('DOMContentLoaded', () => {
    initPatientsPage();
    initPatientDetailPage();
    initPatientFormPage();
});
