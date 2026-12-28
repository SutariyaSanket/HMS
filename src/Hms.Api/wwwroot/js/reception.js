const receptionState = {
    patient: null,
    emergencyRegistration: null,
    selectedSlot: null,
    timeZone: 'Asia/Kolkata',
    doctors: [],
    duplicateTimer: 0,
    searchVersion: 0,
    appointments: [],
    invoicesByAppointment: new Map(),
    bucket: 'expected',
    search: '',
    searchTimer: 0,
    loadToken: 0,
    payingInvoice: null,
    slipAppointment: null,
    lastAutoSearch: ''
};

const RECEPTION_BUCKETS = {
    expected: ['Scheduled', 'Rescheduled'],
    waiting: ['CheckedIn'],
    active: ['InConsultation'],
    completed: ['Completed'],
    other: ['Cancelled', 'NoShow']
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

    const actions = document.getElementById('selected-patient-actions');
    const issue = document.getElementById('issue-registration-code');
    const canLink = Boolean(patient) && !patient.userId;
    if (actions) actions.hidden = !canLink;
    if (issue) {
        issue.hidden = !canLink;
        issue.disabled = false;
    }
    hideIssuedRegistrationCode();
}

async function issueRegistrationCodeForSelected() {
    const patient = receptionState.patient;
    if (!patient || patient.userId) {
        return;
    }

    const button = document.getElementById('issue-registration-code');
    setBusy(button, true, 'Checking identity...');
    showFormError('registration-code-error', '');

    try {
        const result = await requestRegistrationCode(patient);
        if (result) {
            showIssuedRegistrationCode(result);
            showToast('Registration code issued. Share it privately with the patient.');
        }
    } catch (error) {
        if (error.status === 409) {
            setSelectedPatient({ ...patient, userId: patient.userId || 'linked' });
            setMessage(
                'patient-search-message',
                'This patient already has a linked account. Registration codes are only for unlinked walk-in profiles.',
                'error');
        } else {
            showFormError('registration-code-error', error.message);
        }
    } finally {
        if (button) {
            setBusy(button, false);
            button.hidden = Boolean(receptionState.patient?.userId);
        }
    }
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
        select.textContent = 'Select for booking';
        select.addEventListener('click', () => {
            setSelectedPatient(patient);
            renderPatientResults(items);
        });

        row.append(info, select);
        host.append(row);
    });
}

async function searchPatients(query) {
    const version = ++receptionState.searchVersion;
    document.getElementById('patient-results').replaceChildren();
    if (!query) {
        setMessage('patient-search-message', 'Search existing records before registering a walk-in.', '');
        return;
    }
    setMessage('patient-search-message', 'Searching patients...', 'loading');

    try {
        const params = new URLSearchParams({ page: '1', pageSize: '10' });
        if (query) {
            params.set('search', query);
        }
        const result = await api.get(`/patients?${params.toString()}`);
        if (version !== receptionState.searchVersion) return;
        if (!result.items.length && /^[a-f0-9]{24}$/i.test(query)) {
            const visits = await api.get('/appointments?search='+encodeURIComponent(query)+'&pageSize=1');
            if (visits.items.length) {
                const patient = await api.get('/patients/'+encodeURIComponent(visits.items[0].patientId));
                if (version !== receptionState.searchVersion) return;
                result.items.push(patient);
            }
        }
        renderPatientResults(result.items);
    } catch (error) {
        if (version === receptionState.searchVersion) setMessage('patient-search-message', error.message, 'error');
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
        const result = receptionState.emergencyRegistration
            ? { items: await api.post('/emergency-requests/lookup', { search: phone.trim() }) }
            : await api.get(`/patients?search=${encodeURIComponent(phone.trim())}`);
        if (document.getElementById('reg-phone').value.trim() !== phone.trim()) return;
        const digits = value => value.replace(/\D/g, '').slice(-10);
        const existing = result.items.find(item => digits(item.phone || '') === digits(phone));
        if (existing) {
            warning.textContent =
                `Phone already registered to ${existing.fullName} (UHID ${existing.uhid || '—'}). Select that patient instead.`;
            warning.hidden = false;
        }
    } catch {
        // Registration still validates uniqueness on the server.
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
        form.reset();
        document.getElementById('register-details').open = false;
        if (receptionState.emergencyRegistration) {
            receptionState.emergencyRegistration(patient);
            receptionState.emergencyRegistration = null;
            return;
        }
        showToast(`Patient registered: ${patient.fullName} (${patient.uhid})`);
        document.getElementById('appointment-search').value = patient.phone;
        receptionState.search = patient.phone;
        document.getElementById('desk-title').textContent = 'Matching appointments';
        await Promise.all([searchPatients(patient.phone),loadTodayAppointments()]);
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

    const result = await api.getAll('/departments');
    (result.items || []).forEach((department) => {
        if (department.type === 'OPD' && department.isActive !== false) {
            const option = document.createElement('option');
            option.value = department.id;
            option.textContent = `${department.name} (${department.code})`;
            select.append(option);
        }
    });
}

async function loadDoctors() {
    const result = await api.getAll('/doctors');
    receptionState.doctors = result.items.filter(doctor => doctor.isActive !== false);
    document.dispatchEvent(new Event('desk-doctors'));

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
    const result = await api.getAll(
        `/doctors?departmentId=${encodeURIComponent(departmentId)}`);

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
        showToast(`Appointment booked. Token ${appointment.tokenNumber}, reference ${appointment.id}.`);
        await loadTodayAppointments();
        await loadSlots();
    } catch (error) {
        showFormError('book-error', error.message);
    } finally {
        setBusy(button, false);
    }
}

function renderTokenSlip(appointment) {
    receptionState.slipAppointment = appointment;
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

async function printSlip(appointment) {
    try {
        await printProtectedText(
            `/appointments/${encodeURIComponent(appointment.id)}/slip`,
            'Booking slip');
    } catch (error) {
        showToast(error.message, 'error');
    }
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
        receptionState.bucket = 'waiting';
        syncBucketTabs();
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

function bucketForStatus(status) {
    return Object.keys(RECEPTION_BUCKETS).find(
        (bucket) => RECEPTION_BUCKETS[bucket].includes(status)) || 'other';
}

function syncBucketTabs() {
    const items = receptionState.appointments;
    Object.keys(RECEPTION_BUCKETS).forEach((bucket) => {
        const count = items.filter((item) => bucketForStatus(item.status) === bucket).length;
        const countEl = document.getElementById(`bucket-${bucket}-count`);
        if (countEl) countEl.textContent = String(count);
    });

    document.querySelectorAll('#appointment-buckets .bucket-tab').forEach((tab) => {
        const selected = tab.dataset.bucket === receptionState.bucket;
        tab.setAttribute('aria-selected', selected ? 'true' : 'false');
        tab.classList.toggle('active', selected);
    });
}

async function loadInvoicesForAppointments(items) {
    const map = new Map();
    const completed = items.filter((item) => item.status === 'Completed');
    await Promise.allSettled(completed.map(async (appointment) => {
        try {
            const result = await api.get(
                `/invoices?appointmentId=${encodeURIComponent(appointment.id)}&page=1&pageSize=10`);
            const invoice = (result.items || []).find(
                (candidate) => candidate.appointmentId === appointment.id);
            if (invoice) map.set(appointment.id, invoice);
        } catch {
            map.set(appointment.id, null);
        }
    }));
    return map;
}

function invoiceActionCell(appointment, actionCell) {
    const invoice = receptionState.invoicesByAppointment.get(appointment.id);

    if (invoice === null) {
        actionCell.append('Billing unavailable. Refresh to retry.');
        return;
    }
    if (!invoice) {
        const create = document.createElement('a');
        create.className = 'button secondary';
        create.href = `/pages/invoice-form.html?appointmentId=${encodeURIComponent(appointment.id)}`;
        create.textContent = 'Create invoice';
        actionCell.append(create);
        return;
    }

    if (invoice.status === 'Unpaid') {
        const pay = document.createElement('button');
        pay.type = 'button';
        pay.className = 'button';
        pay.textContent = 'Collect payment';
        pay.addEventListener('click', () => openPayPanel(invoice));
        actionCell.append(pay);
    } else if (invoice.status === 'Paid') {
        const receipt = document.createElement('button');
        receipt.type = 'button';
        receipt.className = 'button secondary';
        receipt.textContent = 'Print receipt';
        receipt.addEventListener('click', () => printReceipt(invoice, receipt));
        actionCell.append(receipt);

        const download = document.createElement('button');
        download.type = 'button';
        download.className = 'link-button';
        download.textContent = 'Download receipt';
        download.addEventListener('click', () => downloadReceipt(invoice, download));
        actionCell.append(download);
    }

    const view = document.createElement('a');
    view.className = 'link-button';
    view.href = `/pages/invoice-print.html?id=${encodeURIComponent(invoice.id)}`;
    view.textContent = 'View bill';
    actionCell.append(view);
}

async function printReceipt(invoice, button) {
    setBusy(button, true, 'Preparing...');
    try {
        await printProtectedText(
            `/invoices/${encodeURIComponent(invoice.id)}/receipt`,
            'Payment receipt');
    } catch (error) {
        showToast(error.message, 'error');
    } finally {
        setBusy(button, false);
    }
}

async function downloadReceipt(invoice, button) {
    setBusy(button, true, 'Preparing...');
    try {
        const text = await api.text(`/invoices/${encodeURIComponent(invoice.id)}/receipt`);
        downloadTextFile(`receipt-${invoice.id}.txt`, text);
    } catch (error) {
        showToast(error.message, 'error');
    } finally {
        setBusy(button, false);
    }
}

function renderTodayAppointments(items) {
    const table = document.getElementById('today-table');
    const body = document.getElementById('today-rows');
    const empty = document.getElementById('today-empty');
    body.replaceChildren();

    const visible = items.filter(
        (appointment) => bucketForStatus(appointment.status) === receptionState.bucket);

    if (visible.length === 0) {
        table.hidden = true;
        empty.hidden = false;
        empty.textContent = items.length === 0
            ? (receptionState.search
                ? 'No appointments match this search.'
                : 'No appointments for today yet.')
            : 'No appointments in this bucket.';
        return;
    }

    empty.hidden = true;
    table.hidden = false;

    const today = todayClinicIso();

    visible.forEach((appointment) => {
        const row = document.createElement('tr');

        const tokenCell = document.createElement('td');
        const token = document.createElement('span');
        token.className = 'queue-token';
        token.textContent = String(appointment.tokenNumber || '—');
        tokenCell.append(token);

        const timeCell = document.createElement('td');
        const appointmentDate = dateValueInZone(appointment.startTime, receptionState.timeZone);
        const timeText = formatTimeInZone(appointment.startTime, receptionState.timeZone);
        timeCell.textContent = appointmentDate === today
            ? timeText
            : `${formatDateInZone(appointment.startTime, receptionState.timeZone)} · ${timeText}`;

        const patientCell = document.createElement('td');
        const name = document.createElement('strong');
        name.textContent = appointment.patientName || '—';
        const meta = document.createElement('span');
        meta.className = 'muted';
        meta.textContent = ` · ${appointment.patientUhid || '—'} · ${appointment.patientPhone || '—'}`;
        patientCell.append(name, meta);
        if (appointment.needsReschedule) {
            patientCell.append(document.createElement('br'), badge('Needs reschedule', 'status-rescheduled'));
        }

        const doctorCell = document.createElement('td');
        doctorCell.textContent = appointment.doctorName || '—';

        const statusCell = document.createElement('td');
        statusCell.append(badge(appointment.status, `status-${(appointment.status || '').toLowerCase()}`));

        const paymentCell = document.createElement('td');
        const invoice = receptionState.invoicesByAppointment.get(appointment.id);
        if (invoice) {
            paymentCell.textContent = `${invoice.status}${invoice.paymentMethod ? ` · ${invoice.paymentMethod}` : ''} · ${formatAmount(invoice.totalAmount)}`;
        } else {
            paymentCell.textContent = `${appointment.paymentStatus || 'Pending'} · ${formatAmount(appointment.fee)}`;
        }

        const actionCell = document.createElement('td');
        actionCell.className = 'actions';

        const slip = document.createElement('button');
        slip.type = 'button';
        slip.className = 'link-button';
        slip.textContent = 'Print slip';
        slip.addEventListener('click', () => printSlip(appointment));
        actionCell.append(slip);

        const link = '/pages/appointments.html?search='+encodeURIComponent(appointment.id);
        if (['Scheduled', 'Rescheduled'].includes(appointment.status)) {
            if (appointment.needsReschedule || appointmentDate !== today) {
                const review = document.createElement('a');
                review.className = 'button secondary';
                review.href = link;
                review.textContent = appointment.needsReschedule ? 'Review & reschedule' : 'Manage booking';
                actionCell.append(review);
            } else if (appointmentDate === today) {
                const checkin = document.createElement('button');
                checkin.type = 'button';
                checkin.className = 'button secondary';
                checkin.textContent = 'Check in';
                checkin.addEventListener('click', () => checkInAppointment(appointment, checkin));
                actionCell.append(checkin);
            }

            const cancel = document.createElement('button');
            cancel.type = 'button';
            cancel.className = 'link-button danger';
            cancel.textContent = 'Cancel';
            cancel.addEventListener('click', () => cancelAppointment(appointment));
            if (Date.parse(appointment.startTime) - Date.now() >= 7200000) actionCell.append(cancel);
        }

        if (appointment.status === 'CheckedIn' || appointment.status === 'InConsultation') {
            actionCell.prepend(document.createTextNode(appointment.needsReschedule ? 'Review required · '
                : appointment.status === 'CheckedIn' ? 'Awaiting doctor · ' : 'Consultation underway · '));
            if (appointment.needsReschedule) {
                const move = document.createElement('a');
                move.href = link;
                move.textContent = 'Reschedule';
                actionCell.append(move);
            }
        }
        if (['Cancelled','NoShow'].includes(appointment.status)) {
            const again = document.createElement('a');
            again.href = '/pages/book-appointment.html?'+new URLSearchParams({
                patientId:appointment.patientId,doctorId:appointment.doctorId
            });
            again.textContent = 'Book again';
            actionCell.append(again);
        }
        if (appointment.status === 'Completed') {
            invoiceActionCell(appointment, actionCell);
        }

        if (actionCell.children.length === 0) {
            actionCell.textContent = '—';
        }

        row.append(tokenCell, timeCell, patientCell, doctorCell, statusCell, paymentCell, actionCell);
        body.append(row);
    });
}

async function checkInAppointment(appointment, button) {
    setBusy(button, true, 'Checking in...');
    try {
        await api.post(`/appointments/${encodeURIComponent(appointment.id)}/checkin`);
        showToast(`${appointment.patientName} checked in.`);
        receptionState.bucket = 'waiting';
        syncBucketTabs();
        await loadTodayAppointments();
    } catch (error) {
        await loadTodayAppointments();
        setMessage('today-message', error.message, 'error');
    } finally {
        setBusy(button, false);
    }
}

async function cancelAppointment(appointment) {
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
}

function openPayPanel(invoice) {
    receptionState.payingInvoice = invoice;
    document.getElementById('reception-pay-summary').textContent =
        `${invoice.patientName || 'Patient'} · ${formatAmount(invoice.totalAmount)} · ` +
        `Bill ${String(invoice.id).slice(-8).toUpperCase()}`;
    document.getElementById('reception-payment-method').value = 'Cash';
    showFormError('reception-pay-error', '');
    document.getElementById('reception-pay-panel').hidden = false;
    document.getElementById('reception-pay-panel').scrollIntoView({ behavior: 'smooth', block: 'nearest' });
}

function closePayPanel() {
    receptionState.payingInvoice = null;
    document.getElementById('reception-pay-panel').hidden = true;
    showFormError('reception-pay-error', '');
}

async function confirmReceptionPayment() {
    const invoice = receptionState.payingInvoice;
    if (!invoice) return;

    const button = document.getElementById('reception-confirm-pay');
    const paymentMethod = document.getElementById('reception-payment-method').value;
    showFormError('reception-pay-error', '');
    setBusy(button, true, 'Saving...');

    try {
        await api.patch(`/invoices/${encodeURIComponent(invoice.id)}/pay`, { paymentMethod });
        closePayPanel();
        showToast(`Payment collected by ${paymentMethod}.`);
        await loadTodayAppointments();
    } catch (error) {
        showFormError('reception-pay-error', error.message);
        if (error.status === 409) {
            await loadTodayAppointments();
            closePayPanel();
        }
    } finally {
        setBusy(button, false);
    }
}

async function loadTodayAppointments() {
    const table = document.getElementById('today-table');
    const empty = document.getElementById('today-empty');
    const token = ++receptionState.loadToken;
    table.hidden = true;
    empty.hidden = true;
    setMessage('today-message', 'Loading appointments...', 'loading');

    try {
        const query = new URLSearchParams();
        if (receptionState.search) {
            query.set('search', receptionState.search);
        } else {
            query.set('date', todayClinicIso());
        }
        const result = await api.getAll(`/appointments?${query.toString()}`);
        if (token !== receptionState.loadToken) return;

        const items = result.items || [];
        const invoices = await loadInvoicesForAppointments(items);
        if (token !== receptionState.loadToken) return;

        receptionState.appointments = items;
        receptionState.invoicesByAppointment = invoices;

        if (receptionState.search
            && receptionState.lastAutoSearch !== receptionState.search) {
            const currentHasItems = items.some(
                (item) => bucketForStatus(item.status) === receptionState.bucket);
            if (!currentHasItems && items.length > 0) {
                receptionState.bucket = bucketForStatus(items[0].status);
            }
            receptionState.lastAutoSearch = receptionState.search;
        }

        syncBucketTabs();
        renderTodayAppointments(items);
        setMessage('today-message', '', '');
    } catch (error) {
        if (token !== receptionState.loadToken) return;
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
    if (!(await requireAuth())) {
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

    startEmergencyPanel();
    const dateInput = document.getElementById('book-date');
    await enhanceClinicDateInput(dateInput);
    dateInput.min = todayClinicIso();

    document.getElementById('appointment-search').addEventListener('input', (event) => {
        window.clearTimeout(receptionState.searchTimer);
        setSelectedPatient(null);
        receptionState.appointments = [];
        receptionState.lastAutoSearch = '';
        receptionState.searchVersion++;
        receptionState.loadToken++;
        document.getElementById('patient-results').replaceChildren();
        document.getElementById('today-table').hidden = true;
        receptionState.searchTimer = window.setTimeout(() => {
            receptionState.search = event.target.value.trim();
            document.getElementById('desk-title').textContent = receptionState.search
                ? 'Matching appointments' : "Today's appointments";
            searchPatients(receptionState.search);
            loadTodayAppointments();
        }, 300);
    });

    document.getElementById('appointment-buckets').addEventListener('click', (event) => {
        const tab = event.target.closest('[data-bucket]');
        if (!tab) return;
        receptionState.bucket = tab.dataset.bucket;
        syncBucketTabs();
        renderTodayAppointments(receptionState.appointments);
    });

    document.getElementById('reg-phone').addEventListener('input', (event) => {
        window.clearTimeout(receptionState.duplicateTimer);
        const value = event.target.value;
        receptionState.duplicateTimer = window.setTimeout(() => checkDuplicatePhone(value), 350);
    });

    document.getElementById('walkin-registration').addEventListener('submit', registerPatient);
    document.getElementById('book-department').addEventListener('change', loadBookDoctors);
    document.getElementById('book-doctor').addEventListener('change', loadSlots);
    dateInput.addEventListener('change', loadSlots);
    document.getElementById('book-form').addEventListener('submit', bookAppointment);
    document.getElementById('walkin-form').addEventListener('submit', createWalkIn);
    document.getElementById('refresh-desk').addEventListener('click', loadTodayAppointments);
    document.getElementById('load-today').addEventListener('click', loadTodayAppointments);
    document.getElementById('print-slip').addEventListener('click', () => {
        if (receptionState.slipAppointment) {
            printSlip(receptionState.slipAppointment);
        } else {
            window.print();
        }
    });
    document.getElementById('close-slip').addEventListener('click', () => {
        document.getElementById('token-slip').hidden = true;
    });
    document.getElementById('reception-confirm-pay').addEventListener('click', confirmReceptionPayment);
    document.getElementById('reception-cancel-pay').addEventListener('click', closePayPanel);
    document.getElementById('issue-registration-code').addEventListener(
        'click', issueRegistrationCodeForSelected);
    document.getElementById('registration-code-copy').addEventListener(
        'click', copyIssuedRegistrationCode);
    document.getElementById('registration-code-hide').addEventListener(
        'click', hideIssuedRegistrationCode);

    syncBucketTabs();
    await Promise.all([searchPatients(''), loadDepartments(), loadDoctors(), loadTodayAppointments()]);
}

document.addEventListener('DOMContentLoaded', initReceptionPage);
