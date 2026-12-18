const receptionState = {
    patient: null,
    selectedSlot: null,
    timeZone: 'Asia/Kolkata',
    doctors: [],
    duplicateTimer: 0,
    searching: false
};

function todayClinicIso() {
    return dateValueInZone(new Date(), receptionState.timeZone);
}

function setSelectedPatient(patient) {
    receptionState.patient = patient;
    const label = document.getElementById('selected-patient');
    label.textContent = patient
        ? `Selected patient: ${patient.fullName} (UHID ${patient.uhid || '—'}, ${patient.phone})`
        : 'No patient selected.';
    setMessage('book-error', '', '');
    setMessage('walkin-error', '', '');
}

function renderPatientResults(items) {
    const host = document.getElementById('patient-results');
    host.replaceChildren();

    if (items.length === 0) {
        setMessage('patient-search-message', 'No patients found. Register new patient below.', 'empty');
        return;
    }

    setMessage('patient-search-message', '', '');

    items.forEach((patient) => {
        const row = document.createElement('div');
        row.className = 'patient-result';
        row.classList.toggle('selected', receptionState.patient?.id === patient.id);

        const info = document.createElement('div');
        const name = document.createElement('strong');
        name.textContent = patient.fullName;
        const meta = document.createElement('span');
        meta.className = 'muted';
        meta.textContent = ` · ${patient.uhid || '—'} · ${patient.phone}`;
        info.append(name, meta);

        const select = document.createElement('button');
        select.type = 'button';
        select.className = 'button secondary';
        select.textContent = 'Select';
        select.addEventListener('click', () => {
            setSelectedPatient(patient);
            renderPatientResults(items);
        });

        row.append(info, select);
        host.append(row);
    });
}

async function searchPatients(query) {
    if (receptionState.searching) {
        return;
    }

    receptionState.searching = true;
    setMessage('patient-search-message', 'Searching patients...', 'loading');

    try {
        const params = new URLSearchParams({ page: '1', pageSize: '10' });
        if (query) {
            params.set('search', query);
        }
        const result = await api.get(`/patients?${params.toString()}`);
        renderPatientResults(result.items || []);
    } catch (error) {
        setMessage('patient-search-message', error.message, 'error');
    } finally {
        receptionState.searching = false;
    }
}

async function checkDuplicatePhone(phone) {
    const warning = document.getElementById('duplicate-phone-warning');
    warning.hidden = true;
    warning.textContent = '';

    if (!phone || phone.trim().length < 10) {
        return;
    }

    try {
        const existing = await api.get(`/patients/lookup?phone=${encodeURIComponent(phone.trim())}`);
        if (existing) {
            warning.textContent =
                `Phone already registered to ${existing.fullName} (UHID ${existing.uhid || '—'}). Select that patient instead.`;
            warning.hidden = false;
        }
    } catch {
        // 404 means no duplicate.
    }
}

async function registerPatient(event) {
    event.preventDefault();
    const form = event.currentTarget;
    const errorEl = 'register-error';
    showFormError(errorEl, '');

    const phone = form.elements.phone.value.trim();
    const fullName = form.elements.fullName.value.trim();
    const dob = form.elements.dateOfBirth.value;
    const gender = form.elements.gender.value;

    if (!fullName || !dob || !gender || !phone) {
        showFormError(errorEl, 'Full name, date of birth, gender and phone are required.');
        return;
    }

    if (new Date(dob) > new Date()) {
        showFormError(errorEl, 'Date of birth cannot be in the future.');
        return;
    }

    const warning = document.getElementById('duplicate-phone-warning');
    if (!warning.hidden) {
        showFormError(errorEl, 'This phone number is already registered. Select the existing patient.');
        return;
    }

    const emergencyName = form.elements.emergencyName.value.trim();
    const emergencyPhone = form.elements.emergencyPhone.value.trim();

    if ((emergencyName && !emergencyPhone) || (!emergencyName && emergencyPhone)) {
        showFormError(errorEl, 'Emergency contact needs both a name and phone.');
        return;
    }

    const payload = {
        fullName,
        dateOfBirth: dob,
        gender,
        phone,
        address: form.elements.address.value.trim() || null,
        bloodGroup: form.elements.bloodGroup.value || null,
        allergies: form.elements.allergies.value.trim() || null,
        emergencyContact: emergencyName
            ? { name: emergencyName, phone: emergencyPhone }
            : null
    };

    const button = form.querySelector('button[type="submit"]');
    setBusy(button, true, 'Registering...');

    try {
        const patient = await api.post('/patients', payload);
        setSelectedPatient(patient);
        showToast(`Patient registered: ${patient.fullName} (${patient.uhid})`);
        form.reset();
        document.getElementById('register-details').open = false;
        await searchPatients(patient.phone);
    } catch (error) {
        showFormError(errorEl, error.message);
    } finally {
        setBusy(button, false);
    }
}

async function loadDepartments() {
    const select = document.getElementById('book-department');
    const placeholder = document.createElement('option');
    placeholder.value = '';
    placeholder.textContent = 'Choose department';
    select.replaceChildren(placeholder);

    const result = await api.get('/departments?page=1&pageSize=50');
    (result.items || []).forEach((department) => {
        if (department.type === 'OPD') {
            const option = document.createElement('option');
            option.value = department.id;
            option.textContent = `${department.name} (${department.code})`;
            select.append(option);
        }
    });
}

async function loadDoctors() {
    const result = await api.get('/doctors?page=1&pageSize=50');
    receptionState.doctors = result.items || [];

    const walkin = document.getElementById('walkin-doctor');
    const placeholder = document.createElement('option');
    placeholder.value = '';
    placeholder.textContent = 'Choose doctor';
    walkin.replaceChildren(placeholder);

    receptionState.doctors.forEach((doctor) => {
        const option = document.createElement('option');
        option.value = doctor.id;
        option.textContent = `${doctor.fullName} · ${doctor.departmentName || doctor.departmentCode}`;
        walkin.append(option);
    });
}

async function loadBookDoctors() {
    const departmentId = document.getElementById('book-department').value;
    const select = document.getElementById('book-doctor');
    const placeholder = document.createElement('option');
    placeholder.value = '';
    placeholder.textContent = 'Choose doctor';
    select.replaceChildren(placeholder);
    document.getElementById('slot-list').replaceChildren();
    receptionState.selectedSlot = null;

    if (!departmentId) {
        select.disabled = true;
        return;
    }

    select.disabled = false;
    const result = await api.get(
        `/doctors?page=1&pageSize=50&departmentId=${encodeURIComponent(departmentId)}`);

    (result.items || []).forEach((doctor) => {
        const option = document.createElement('option');
        option.value = doctor.id;
        option.textContent = `${doctor.fullName} · ${doctor.specialization}`;
        select.append(option);
    });
}

function selectBookingSlot(slot, button) {
    receptionState.selectedSlot = { startTime: slot.startTime, endTime: slot.endTime };
    document.querySelectorAll('#slot-list .slot-button').forEach((candidate) => {
        const selected = candidate === button;
        candidate.classList.toggle('selected', selected);
        candidate.setAttribute('aria-pressed', selected ? 'true' : 'false');
    });
    showFormError('book-error', '');
}

async function loadSlots() {
    const doctorId = document.getElementById('book-doctor').value;
    const date = document.getElementById('book-date').value;
    const list = document.getElementById('slot-list');
    list.replaceChildren();
    receptionState.selectedSlot = null;

    if (!doctorId || !date) {
        setMessage('slot-message', 'Choose a doctor and date to view slots.', 'empty');
        return;
    }

    setMessage('slot-message', 'Loading slots...', 'loading');

    try {
        const slots = await api.get(
            `/doctors/${encodeURIComponent(doctorId)}/slots?date=${encodeURIComponent(date)}`);

        if (slots.length === 0) {
            setMessage('slot-message', 'No slots for this date (holiday, off day or no session).', 'empty');
            return;
        }

        setMessage('slot-message', '', '');

        slots.forEach((slot) => {
            const button = document.createElement('button');
            button.type = 'button';
            button.className = 'slot-button';
            button.textContent =
                `${formatTimeInZone(slot.startTime, receptionState.timeZone)} ` +
                `(${slot.status})`;
            button.title = slot.reason || slot.status;

            if (slot.status !== 'Available') {
                button.disabled = true;
            } else {
                button.addEventListener('click', () => selectBookingSlot(slot, button));
            }

            list.append(button);
        });
    } catch (error) {
        setMessage('slot-message', error.message, 'error');
    }
}

async function bookAppointment(event) {
    event.preventDefault();
    showFormError('book-error', '');

    if (!receptionState.patient) {
        showFormError('book-error', 'Select or register a patient first.');
        return;
    }

    const doctorId = document.getElementById('book-doctor').value;
    const reason = document.getElementById('book-reason').value.trim();

    if (!doctorId) {
        showFormError('book-error', 'Choose a doctor.');
        return;
    }

    if (!receptionState.selectedSlot) {
        showFormError('book-error', 'Choose an available slot.');
        return;
    }

    if (!reason) {
        showFormError('book-error', 'Reason is required.');
        return;
    }

    const button = document.getElementById('book-submit');
    setBusy(button, true, 'Booking...');

    try {
        const appointment = await api.post('/appointments', {
            patientId: receptionState.patient.id,
            doctorId,
            startTime: receptionState.selectedSlot.startTime,
            reason,
            type: 'WalkIn'
        });
        showToast(`Appointment booked. Token ${appointment.tokenNumber}.`);
        await loadTodayAppointments();
        await loadSlots();
    } catch (error) {
        showFormError('book-error', error.message);
    } finally {
        setBusy(button, false);
    }
}

function renderTokenSlip(appointment) {
    document.getElementById('slip-token').textContent = String(appointment.tokenNumber || '—');
    document.getElementById('slip-patient').textContent =
        `${appointment.patientName || ''} (${appointment.patientUhid || ''})`;
    document.getElementById('slip-doctor').textContent = appointment.doctorName || '—';
    document.getElementById('slip-date').textContent =
        formatDateInZone(appointment.startTime, receptionState.timeZone);
    document.getElementById('slip-time').textContent =
        formatTimeInZone(appointment.startTime, receptionState.timeZone);
    document.getElementById('slip-type').textContent = appointment.type || '—';
    document.getElementById('token-slip').hidden = false;
    document.getElementById('token-slip').scrollIntoView({ behavior: 'smooth', block: 'center' });
}

async function createWalkIn(event) {
    event.preventDefault();
    showFormError('walkin-error', '');

    if (!receptionState.patient) {
        showFormError('walkin-error', 'Select or register a patient first.');
        return;
    }

    const doctorId = document.getElementById('walkin-doctor').value;
    const reason = document.getElementById('walkin-reason').value.trim();

    if (!doctorId) {
        showFormError('walkin-error', 'Choose a doctor.');
        return;
    }

    const button = document.getElementById('walkin-submit');
    setBusy(button, true, 'Creating token...');

    try {
        const appointment = await api.post('/appointments/walk-in', {
            patientId: receptionState.patient.id,
            doctorId,
            reason: reason || 'Walk-in consultation'
        });
        showToast(`Walk-in token ${appointment.tokenNumber} issued.`);
        renderTokenSlip(appointment);
        event.target.reset();
        await loadTodayAppointments();
    } catch (error) {
        showFormError('walkin-error', error.message);
    } finally {
        setBusy(button, false);
    }
}

function badge(text, cls) {
    const span = document.createElement('span');
    span.className = `status-badge ${cls || ''}`;
    span.textContent = text || '—';
    return span;
}

function renderTodayAppointments(items) {
    const table = document.getElementById('today-table');
    const body = document.getElementById('today-rows');
    const empty = document.getElementById('today-empty');
    body.replaceChildren();

    if (items.length === 0) {
        table.hidden = true;
        empty.hidden = false;
        return;
    }

    empty.hidden = true;
    table.hidden = false;

    items.forEach((appointment) => {
        const row = document.createElement('tr');

        const tokenCell = document.createElement('td');
        const token = document.createElement('span');
        token.className = 'queue-token';
        token.textContent = String(appointment.tokenNumber || '—');
        tokenCell.append(token);

        const timeCell = document.createElement('td');
        timeCell.textContent = formatTimeInZone(appointment.startTime, receptionState.timeZone);

        const patientCell = document.createElement('td');
        patientCell.textContent = `${appointment.patientName || '—'} · ${appointment.patientPhone || ''}`;

        const doctorCell = document.createElement('td');
        doctorCell.textContent = appointment.doctorName || '—';

        const statusCell = document.createElement('td');
        statusCell.append(badge(appointment.status, `status-${(appointment.status || '').toLowerCase()}`));

        const paymentCell = document.createElement('td');
        paymentCell.textContent = `${appointment.paymentStatus || 'Pending'} · ${formatAmount(appointment.fee)}`;

        const actionCell = document.createElement('td');
        actionCell.className = 'actions';

        if (['Scheduled', 'Rescheduled'].includes(appointment.status)) {
            const checkin = document.createElement('button');
            checkin.type = 'button';
            checkin.className = 'button secondary';
            checkin.textContent = 'Check in';
            checkin.addEventListener('click', async () => {
                try {
                    await api.post(`/appointments/${encodeURIComponent(appointment.id)}/checkin`);
                    showToast('Patient checked in.');
                    await loadTodayAppointments();
                } catch (error) {
                    setMessage('today-message', error.message, 'error');
                }
            });
            actionCell.append(checkin);

            const cancel = document.createElement('button');
            cancel.type = 'button';
            cancel.className = 'link-button danger';
            cancel.textContent = 'Cancel';
            cancel.addEventListener('click', async () => {
                const ok = await confirmDialog(
                    `Cancel appointment for ${appointment.patientName}?`,
                    { danger: true, confirmLabel: 'Cancel appointment', cancelLabel: 'Keep' });
                if (!ok) return;
                try {
                    await api.delete(`/appointments/${encodeURIComponent(appointment.id)}?reason=Reception%20cancelled`);
                    showToast('Appointment cancelled.');
                    await loadTodayAppointments();
                } catch (error) {
                    setMessage('today-message', error.message, 'error');
                }
            });
            actionCell.append(cancel);
        }

        if (appointment.paymentStatus === 'Pending'
            && !['Cancelled', 'NoShow'].includes(appointment.status)) {
            const mode = document.createElement('select');
            mode.setAttribute('aria-label', `Payment mode for ${appointment.patientName}`);
            ['Cash', 'UPI', 'Card', 'Insurance'].forEach((value) => {
                const option = document.createElement('option');
                option.value = value;
                option.textContent = value;
                mode.append(option);
            });
            const pay = document.createElement('button');
            pay.type = 'button';
            pay.className = 'button secondary';
            pay.textContent = 'Collect';
            pay.addEventListener('click', async () => {
                try {
                    await api.patch(
                        `/appointments/${encodeURIComponent(appointment.id)}/payment`,
                        { paymentMode: mode.value });
                    showToast('Payment recorded.');
                    await loadTodayAppointments();
                } catch (error) {
                    setMessage('today-message', error.message, 'error');
                }
            });
            actionCell.append(mode, pay);
        }

        const slip = document.createElement('button');
        slip.type = 'button';
        slip.className = 'link-button';
        slip.textContent = 'Token slip';
        slip.addEventListener('click', () => renderTokenSlip(appointment));
        actionCell.append(slip);

        if (appointment.needsReschedule) {
            patientCell.append(document.createElement('br'));
            patientCell.append(badge('Needs reschedule', 'status-rescheduled'));
        }

        row.append(tokenCell, timeCell, patientCell, doctorCell, statusCell, paymentCell, actionCell);
        body.append(row);
    });
}

async function loadTodayAppointments() {
    const table = document.getElementById('today-table');
    const empty = document.getElementById('today-empty');
    table.hidden = true;
    empty.hidden = true;
    setMessage('today-message', 'Loading appointments...', 'loading');

    try {
        const date = todayClinicIso();
        const result = await api.get(
            `/appointments?date=${encodeURIComponent(date)}&page=1&pageSize=50`);
        setMessage('today-message', '', '');
        renderTodayAppointments(result.items || []);
    } catch (error) {
        setMessage('today-message', error.message, 'error');
    }
}

function showFormError(id, message) {
    const element = document.getElementById(id);
    if (!element) return;
    element.textContent = message;
    element.hidden = !message;
}

async function initReceptionPage() {
    if (!requireAuth()) {
        return;
    }

    const user = getStoredUser();
    if (!user || !['Admin', 'Receptionist'].includes(user.role)) {
        setMessage('today-message', 'This page is for reception staff and administrators.', 'error');
        return;
    }

    try {
        const config = await api.get('/config/clinic');
        receptionState.timeZone = config.timeZone || receptionState.timeZone;
    } catch {
        // default
    }

    const dateInput = document.getElementById('book-date');
    await enhanceClinicDateInput(dateInput);
    dateInput.min = todayClinicIso();

    document.getElementById('patient-search').addEventListener('input', (event) => {
        window.clearTimeout(receptionState.searchTimer);
        receptionState.searchTimer = window.setTimeout(
            () => searchPatients(event.target.value.trim()), 250);
    });

    document.getElementById('reg-phone').addEventListener('input', (event) => {
        window.clearTimeout(receptionState.duplicateTimer);
        const value = event.target.value;
        receptionState.duplicateTimer = window.setTimeout(() => checkDuplicatePhone(value), 350);
    });

    document.getElementById('register-form').addEventListener('submit', registerPatient);
    document.getElementById('book-department').addEventListener('change', loadBookDoctors);
    document.getElementById('book-doctor').addEventListener('change', loadSlots);
    dateInput.addEventListener('change', loadSlots);
    document.getElementById('book-form').addEventListener('submit', bookAppointment);
    document.getElementById('walkin-form').addEventListener('submit', createWalkIn);
    document.getElementById('refresh-desk').addEventListener('click', loadTodayAppointments);
    document.getElementById('load-today').addEventListener('click', loadTodayAppointments);
    document.getElementById('print-slip').addEventListener('click', () => window.print());
    document.getElementById('close-slip').addEventListener('click', () => {
        document.getElementById('token-slip').hidden = true;
    });

    await Promise.all([searchPatients(''), loadDepartments(), loadDoctors(), loadTodayAppointments()]);
}

document.addEventListener('DOMContentLoaded', initReceptionPage);
