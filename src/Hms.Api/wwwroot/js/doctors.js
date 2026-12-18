const DOCTOR_PAGE_SIZE = 20;
const doctorDirectoryState = { page: 1, departmentId: '', total: 0 };

function doctorUrl(id) {
    return `/pages/doctor-detail.html?id=${encodeURIComponent(id)}`;
}

async function loadDoctorDepartments() {
    const select = document.getElementById('department-filter');
    const departments = await api.get('/departments?page=1&pageSize=100');
    departments.items.forEach((department) => {
        const option = document.createElement('option');
        option.value = department.id;
        option.textContent = department.name;
        select.append(option);
    });
}

function renderDoctors(items) {
    const list = document.getElementById('doctors-list');
    const role = getStoredUser()?.role;
    const isAdmin = role === 'Admin';
    const canBook = ['Admin', 'Receptionist', 'Patient'].includes(role);
    list.replaceChildren();

    items.forEach((doctor) => {
        const card = document.createElement('article');
        card.className = 'card doctor-card';
        const heading = document.createElement('h2');
        heading.textContent = doctor.fullName;
        const specialization = document.createElement('p');
        specialization.textContent = doctor.specialization;
        const department = document.createElement('p');
        department.textContent = `Department: ${doctor.departmentName || '—'}`;
        const fee = document.createElement('p');
        fee.textContent = `Consultation fee: ${Number(doctor.consultationFee).toFixed(2)}`;
        const actions = document.createElement('div');
        actions.className = 'actions-row';
        const view = document.createElement('a');
        view.className = 'button secondary';
        view.href = doctorUrl(doctor.id);
        view.textContent = 'View profile';
        actions.append(view);
        if (canBook) {
            const book = document.createElement('a');
            book.className = 'button';
            book.href = `/pages/book-appointment.html?doctorId=${encodeURIComponent(doctor.id)}` +
                `&departmentId=${encodeURIComponent(doctor.departmentId)}`;
            book.textContent = 'Book appointment';
            actions.append(book);
        }
        if (isAdmin) {
            const edit = document.createElement('a');
            edit.className = 'button secondary';
            edit.href = `/pages/doctor-form.html?id=${encodeURIComponent(doctor.id)}`;
            edit.textContent = 'Edit';
            actions.append(edit);
        }
        card.append(heading, specialization, department, fee, actions);
        list.append(card);
    });
}

async function loadDoctors() {
    const list = document.getElementById('doctors-list');
    const pager = document.getElementById('doctors-pager');
    setMessage('doctors-message', 'Loading doctors…', 'loading');
    list.hidden = true;
    pager.hidden = true;
    try {
        const query = new URLSearchParams({
            page: String(doctorDirectoryState.page),
            pageSize: String(DOCTOR_PAGE_SIZE)
        });
        if (doctorDirectoryState.departmentId) query.set('departmentId', doctorDirectoryState.departmentId);
        const result = await api.get(`/doctors?${query.toString()}`);
        doctorDirectoryState.total = result.total;
        if (result.items.length === 0) {
            setMessage('doctors-message', 'No doctors found.', 'empty');
            return;
        }
        renderDoctors(result.items);
        setMessage('doctors-message', '', '');
        list.hidden = false;
        const pages = Math.max(1, Math.ceil(result.total / result.pageSize));
        document.getElementById('doctors-summary').textContent =
            `Page ${result.page} of ${pages} · ${result.total} doctor${result.total === 1 ? '' : 's'}`;
        document.getElementById('doctors-prev').disabled = result.page <= 1;
        document.getElementById('doctors-next').disabled = result.page >= pages;
        pager.hidden = false;
    } catch (error) {
        setMessage('doctors-message', error.message, 'error');
    }
}

async function initDoctorsPage() {
    const list = document.getElementById('doctors-list');
    if (!list || !requireAuth()) return;
    if (getStoredUser()?.role === 'Admin') document.getElementById('new-doctor').hidden = false;
    try {
        await loadDoctorDepartments();
        document.getElementById('department-filter').addEventListener('change', (event) => {
            doctorDirectoryState.departmentId = event.target.value;
            doctorDirectoryState.page = 1;
            loadDoctors();
        });
        document.getElementById('doctors-prev').addEventListener('click', () => {
            if (doctorDirectoryState.page > 1) { doctorDirectoryState.page -= 1; loadDoctors(); }
        });
        document.getElementById('doctors-next').addEventListener('click', () => {
            doctorDirectoryState.page += 1;
            loadDoctors();
        });
        await loadDoctors();
    } catch (error) {
        setMessage('doctors-message', error.message, 'error');
    }
}

document.addEventListener('DOMContentLoaded', initDoctorsPage);
