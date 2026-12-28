const WEEK_DAYS = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];
let editingDoctorId = null;

function appendAvailabilityRow(value = { dayOfWeek: 1, startTime: '09:00', endTime: '17:00' }) {
    const row = document.createElement('div');
    row.className = 'availability-row';
    const day = document.createElement('select');
    day.setAttribute('aria-label', 'Day of week');
    WEEK_DAYS.forEach((name, index) => {
        const option = document.createElement('option');
        option.value = String(index);
        option.textContent = name;
        day.append(option);
    });
    day.value = String(value.dayOfWeek);
    const start = document.createElement('input');
    start.type = 'time'; start.required = true; start.setAttribute('aria-label', 'Start time');
    start.value = value.startTime || '09:00';
    const end = document.createElement('input');
    end.type = 'time'; end.required = true; end.setAttribute('aria-label', 'End time');
    end.value = value.endTime || '17:00';
    const remove = document.createElement('button');
    remove.type = 'button'; remove.className = 'button secondary'; remove.textContent = 'Remove';
    remove.addEventListener('click', () => row.remove());
    row.append(day, start, end, remove);
    document.getElementById('availability-rows').append(row);
}

function collectAvailability() {
    return Array.from(document.querySelectorAll('.availability-row')).map((row) => ({
        dayOfWeek: Number(row.children[0].value),
        startTime: row.children[1].value,
        endTime: row.children[2].value
    }));
}

function availabilityError(rows) {
    for (const row of rows) {
        if (!row.startTime || !row.endTime || row.startTime >= row.endTime) {
            return 'Each availability range must have a start time before its end time.';
        }
    }
    const byDay = new Map();
    rows.forEach((row) => {
        if (!byDay.has(row.dayOfWeek)) byDay.set(row.dayOfWeek, []);
        byDay.get(row.dayOfWeek).push(row);
    });
    for (const ranges of byDay.values()) {
        ranges.sort((a, b) => a.startTime.localeCompare(b.startTime));
        for (let index = 1; index < ranges.length; index++) {
            if (ranges[index].startTime < ranges[index - 1].endTime) {
                return 'Availability ranges on the same day must not overlap.';
            }
        }
    }
    return '';
}

async function populateDoctorDepartments(selectedId = '') {
    const select = document.getElementById('department');
    const result = await api.getAll('/departments');
    select.replaceChildren();
    result.items.forEach((department) => {
        const option = document.createElement('option');
        option.value = department.id;
        option.textContent = department.name;
        select.append(option);
    });
    if (selectedId) select.value = selectedId;
    if (result.items.length === 0) throw new Error('Create a department before adding a doctor.');
}

async function loadDoctorForEdit(id) {
    const doctor = await api.get(`/doctors/${encodeURIComponent(id)}`);
    document.getElementById('doctor-form-title').textContent = `Edit ${doctor.fullName}`;
    document.getElementById('doctor-submit').textContent = 'Save changes';
    document.getElementById('account-fields').hidden = true;
    document.getElementById('full-name').required = false;
    document.getElementById('email').required = false;
    document.getElementById('password').required = false;
    document.getElementById('registration-no').value = doctor.registrationNo || '';
    document.getElementById('gender').value = doctor.gender || '';
    document.getElementById('experience-years').value = String(doctor.experienceYears || 0);
    document.getElementById('phone').value = doctor.phone || '';
    document.getElementById('room').value = doctor.room || '';
    document.getElementById('specialization').value = doctor.specialization;
    document.getElementById('qualification').value = doctor.qualification;
    document.getElementById('fee').value = String(doctor.consultationFee);
    document.getElementById('slot-minutes').value = String(doctor.slotMinutes);
    document.getElementById('doctor-active').checked = doctor.isActive !== false;
    document.getElementById('doctor-active-row').hidden = false;
    await populateDoctorDepartments(doctor.departmentId);
    document.getElementById('availability-rows').replaceChildren();
    doctor.availability.forEach(appendAvailabilityRow);
}

async function initDoctorForm() {
    const form = document.getElementById('doctor-form');
    if (!form || !(await requireAuth())) return;
    if (getStoredUser()?.role !== 'Admin') {
        setMessage('doctor-form-message', 'Only administrators can manage doctors.', 'error');
        return;
    }
    form.hidden = false;
    editingDoctorId = new URLSearchParams(window.location.search).get('id');
    document.getElementById('add-availability').addEventListener('click', () => appendAvailabilityRow());
    (async () => {
        try {
            await populateDoctorDepartments();
            if (editingDoctorId) await loadDoctorForEdit(editingDoctorId);
        } catch (error) {
            setMessage('doctor-form-message', error.message, 'error');
            form.hidden = true;
        }
    })();
    form.addEventListener('submit', async (event) => {
        event.preventDefault();
        showFormError('doctor-form-message', '');
        const availability = collectAvailability();
        const validation = availabilityError(availability);
        if (validation) { setMessage('doctor-form-message', validation, 'error'); return; }
        const experienceYears = Number(form.elements.experienceYears.value || 0);
        if (!Number.isInteger(experienceYears) || experienceYears < 0 || experienceYears > 80) {
            setMessage('doctor-form-message', 'Experience must be a whole number from 0 to 80.', 'error');
            return;
        }
        const body = {
            registrationNo: form.elements.registrationNo.value.trim() || null,
            gender: form.elements.gender.value || null,
            phone: form.elements.phone.value.trim() || null,
            room: form.elements.room.value.trim() || null,
            departmentId: form.elements.departmentId.value,
            specialization: form.elements.specialization.value.trim(),
            qualification: form.elements.qualification.value.trim(),
            experienceYears,
            consultationFee: Number(form.elements.consultationFee.value),
            slotMinutes: Number(form.elements.slotMinutes.value),
            availability
        };
        if (!editingDoctorId) {
            body.fullName = form.elements.fullName.value.trim();
            body.email = form.elements.email.value.trim();
            body.password = form.elements.password.value;
        } else {
            body.isActive = document.getElementById('doctor-active').checked;
        }
        const submit = document.getElementById('doctor-submit');
        submit.disabled = true;
        try {
            const doctor = editingDoctorId
                ? await api.put(`/doctors/${encodeURIComponent(editingDoctorId)}`, body)
                : await api.post('/doctors', body);
            window.location.href = `/pages/doctor-detail.html?id=${encodeURIComponent(doctor.id)}`;
        } catch (error) {
            setMessage('doctor-form-message', error.message, 'error');
        } finally {
            submit.disabled = false;
        }
    });
}

document.addEventListener('DOMContentLoaded', initDoctorForm);
