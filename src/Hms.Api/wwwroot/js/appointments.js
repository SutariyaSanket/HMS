const APPOINTMENTS_PAGE_SIZE = 20;

const appointmentState = {
    page: 1,
    total: 0,
    timeZone: 'Asia/Kolkata',
    role: '',
    canManage: false,
    canCheckIn: false,
    reschedule: null,
    selectedSlot: null,
    rescheduleRequestId: 0,
    filters: {
        search: '',
        date: '',
        status: '',
        needsReschedule: false,
        doctorId: ''
    }
};

function canManageAppointments(role) {
    return role === 'Patient' || role === 'Receptionist' || role === 'Admin';
}

function appointmentWhen(appointment) {
    const date = formatDateInZone(appointment.startTime, appointmentState.timeZone);
    const start = formatTimeInZone(appointment.startTime, appointmentState.timeZone);
    const end = formatTimeInZone(appointment.endTime, appointmentState.timeZone);

    return `${date} · ${start} – ${end}`;
}

function canRescheduleAppointment(appointment) {
    return ['Scheduled', 'Rescheduled'].includes(appointment.status)
        || (appointment.status === 'CheckedIn' && appointment.needsReschedule);
}

function canCancelAppointment(appointment) {
    return ['Scheduled', 'CheckedIn', 'Rescheduled'].includes(appointment.status);
}

function appointmentSlip(appointment, button) {
    setBusy(button, true, 'Preparing...');
    printProtectedText(
        `/appointments/${encodeURIComponent(appointment.id)}/slip`,
        `Booking ${appointment.id}`)
        .catch((error) => setMessage('appointments-message', error.message, 'error'))
        .finally(() => setBusy(button, false));
}

function checkoutFollowUpLink(appointment) {
    const params = new URLSearchParams({
        followUpId: appointment.id,
        doctorId: appointment.doctorId
    });

    if (appointmentState.role !== 'Patient') {
        params.set('patientId', appointment.patientId);
    }

    return `/pages/book-appointment.html?${params.toString()}`;
}

function appendAction(container, label, className, handler) {
    const button = document.createElement('button');
    button.type = 'button';
    button.className = className || 'button secondary';
    button.textContent = label;
    button.addEventListener('click', handler);
    container.append(button);

    return button;
}

function renderAppointmentRows(items) {
    const body = document.getElementById('appointments-rows');
    body.replaceChildren();

    items.forEach((appointment) => {
        const row = document.createElement('tr');
        row.dataset.appointmentId = appointment.id;

        const patientCell = document.createElement('td');
        const patientName = document.createElement('div');
        patientName.textContent = appointment.patientName || '—';
        const patientMeta = document.createElement('div');
        patientMeta.className = 'muted';
        patientMeta.textContent = [appointment.patientUhid, appointment.patientPhone]
            .filter(Boolean).join(' · ');
        patientCell.append(patientName);
        if (patientMeta.textContent) {
            patientCell.append(patientMeta);
        }

        const doctorCell = document.createElement('td');
        doctorCell.textContent = appointment.doctorName || '—';
        const whenCell = document.createElement('td');
        whenCell.textContent = appointmentWhen(appointment);
        const statusCell = document.createElement('td');
        const badge = document.createElement('span');
        badge.className = `status-badge status-${(appointment.status || '').toLowerCase()}`;
        badge.textContent = appointment.status || '—';
        statusCell.append(badge);
        if (appointment.needsReschedule) {
            const flag = document.createElement('div');
            flag.className = 'status-badge status-rescheduled';
            flag.textContent = 'Needs reschedule';
            statusCell.append(flag);
        }
        const reasonCell = document.createElement('td');
        reasonCell.textContent = appointment.reason || '—';

        const actionCell = document.createElement('td');
        actionCell.className = 'actions';

        const isStaff = appointmentState.role === 'Receptionist'
            || appointmentState.role === 'Admin';

        if (appointmentState.canManage && canRescheduleAppointment(appointment)) {
            appendAction(actionCell, 'Reschedule', 'button secondary', () => openReschedule(appointment));
        }

        if (appointmentState.canManage && canCancelAppointment(appointment)) {
            appendAction(actionCell, 'Cancel', 'link-button danger', () => cancelAppointment(appointment));
        }

        if (appointmentState.canCheckIn && appointment.status === 'Scheduled') {
            appendAction(actionCell, 'Check in', 'button', () => checkInAppointment(appointment));
        }

        if (isStaff && appointment.status === 'Scheduled') {
            appendAction(actionCell, 'No-show', 'link-button danger', () => markNoShow(appointment));
        }

        if (appointmentState.role === 'Doctor' && appointment.hasSignedSummary) {
            const signed = document.createElement('a');
            signed.className = 'button secondary';
            signed.href = '/pages/doctor-queue.html?appointmentId=' + encodeURIComponent(appointment.id);
            signed.textContent = 'View / amend consultation';
            actionCell.append(signed);
        }

        if (isStaff && appointment.status === 'Completed') {
            const invoiceLink = document.createElement('a');
            invoiceLink.className = 'button secondary';
            invoiceLink.textContent = 'Visit bill';
            invoiceLink.href =
                `/pages/invoices.html?appointmentId=${encodeURIComponent(appointment.id)}`;
            actionCell.append(invoiceLink);
        }

        if (appointmentState.canManage && appointment.status === 'Completed') {
            const followUp = document.createElement('a');
            followUp.className = 'button secondary';
            followUp.textContent = 'Book follow-up';
            followUp.href = checkoutFollowUpLink(appointment);
            actionCell.append(followUp);
        }

        appendAction(actionCell, 'Print slip', 'button secondary', (event) => {
            appointmentSlip(appointment, event.currentTarget);
        });

        row.append(patientCell, doctorCell, whenCell, statusCell, reasonCell, actionCell);
        body.append(row);
    });
}

function renderAppointmentPager(total, page, pageSize) {
    const totalPages = Math.max(1, Math.ceil(total / pageSize));

    document.getElementById('appointments-summary').textContent =
        `Page ${page} of ${totalPages} · ${total} appointment${total === 1 ? '' : 's'}`;
    document.getElementById('appointments-prev').disabled = page <= 1;
    document.getElementById('appointments-next').disabled = page >= totalPages;
}

function syncAppointmentFiltersFromInputs() {
    appointmentState.filters.search = document.getElementById('appointment-search').value.trim();
    appointmentState.filters.date = document.getElementById('appointment-date-filter').value;
    appointmentState.filters.status = document.getElementById('status-filter').value;
    appointmentState.filters.needsReschedule = document.getElementById('needs-reschedule-filter').checked;
    appointmentState.page = 1;
}

async function loadAppointments(successMessage) {
    const table = document.getElementById('appointments-table');
    const pager = document.getElementById('appointments-pager');

    setMessage('appointments-message', 'Loading appointments…', 'loading');
    table.hidden = true;
    pager.hidden = true;

    try {
        const params = new URLSearchParams({
            page: String(appointmentState.page),
            pageSize: String(APPOINTMENTS_PAGE_SIZE)
        });

        if (appointmentState.filters.status) {
            params.set('status', appointmentState.filters.status);
        }
        if (appointmentState.filters.date) {
            params.set('date', appointmentState.filters.date);
        }
        if (appointmentState.filters.search) {
            params.set('search', appointmentState.filters.search);
        }
        if (appointmentState.filters.needsReschedule) {
            params.set('needsReschedule', 'true');
        }
        if (appointmentState.filters.doctorId) {
            params.set('doctorId', appointmentState.filters.doctorId);
        }

        const result = await api.get(`/appointments?${params.toString()}`);
        appointmentState.total = result.total;

        if (result.items.length === 0) {
            setMessage(
                'appointments-message',
                successMessage || 'No appointments found.',
                successMessage ? 'success' : 'empty');
            return;
        }

        renderAppointmentRows(result.items);
        setMessage('appointments-message', successMessage || '', successMessage ? 'success' : '');
        table.hidden = false;
        renderAppointmentPager(result.total, result.page, result.pageSize);
        pager.hidden = false;
    } catch (error) {
        setMessage('appointments-message', error.message, 'error');
    }
}

async function checkInAppointment(appointment) {
    try {
        const updated = await api.post(`/appointments/${encodeURIComponent(appointment.id)}/checkin`, {});
        await loadAppointments(
            `Checked in ${updated.patientName || appointment.patientName || 'patient'} · token ${updated.tokenNumber}.`);
    } catch (error) {
        await loadAppointments();
        setMessage('appointments-message', error.message, 'error');
    }
}

async function markNoShow(appointment) {
    const confirmed = await confirmDialog(
        `Record ${appointment.patientName || 'this patient'} as a no-show?`,
        { danger: true, confirmLabel: 'Record no-show' });
    if (!confirmed) {
        return;
    }

    try {
        await api.patch(`/appointments/${encodeURIComponent(appointment.id)}/status`, { status: 'NoShow' });
        await loadAppointments('Appointment marked as no-show.');
    } catch (error) {
        await loadAppointments();
        setMessage('appointments-message', error.message, 'error');
    }
}

async function cancelAppointment(appointment) {
    const reason = window.prompt(
        `Cancel appointment with ${appointment.doctorName || 'the doctor'} on ` +
        `${formatDateInZone(appointment.startTime, appointmentState.timeZone)}?\n\n` +
        'Reason for cancellation (optional):',
        '');

    if (reason === null) {
        return;
    }

    try {
        const query = reason.trim() ? `?reason=${encodeURIComponent(reason.trim())}` : '';
        await api.delete(`/appointments/${encodeURIComponent(appointment.id)}${query}`);

        if (appointmentState.reschedule?.id === appointment.id) {
            closeReschedule();
        }

        await loadAppointments('Appointment cancelled.');
    } catch (error) {
        await loadAppointments();
        setMessage('appointments-message', error.message, 'error');
    }
}

function selectRescheduleSlot(slot, button) {
    appointmentState.selectedSlot = {
        startTime: slot.startTime,
        endTime: slot.endTime
    };

    document.querySelectorAll('#reschedule-slots .slot-button').forEach((candidate) => {
        const selected = candidate === button;
        candidate.classList.toggle('selected', selected);
        candidate.setAttribute('aria-pressed', selected ? 'true' : 'false');
    });
    showFormError('reschedule-error', '');
}

async function loadRescheduleSlots() {
    const appointment = appointmentState.reschedule;
    const list = document.getElementById('reschedule-slots');
    const date = document.getElementById('reschedule-date').value;

    appointmentState.selectedSlot = null;
    list.replaceChildren();

    if (!appointment) {
        return;
    }

    if (!date) {
        setMessage('reschedule-slots-message', 'Choose a date to view free slots.', 'empty');
        return;
    }

    const requestId = ++appointmentState.rescheduleRequestId;
    setMessage('reschedule-slots-message', 'Loading free slots…', 'loading');

    try {
        const slots = await api.get(
            `/appointments/${encodeURIComponent(appointment.id)}/reschedule-slots?date=${encodeURIComponent(date)}`);

        if (requestId !== appointmentState.rescheduleRequestId
            || appointmentState.reschedule?.id !== appointment.id) {
            return;
        }

        const available = slots.filter((slot) => slot.status === 'Available');

        if (available.length === 0) {
            setMessage('reschedule-slots-message', 'No free slots for this date.', 'empty');
            return;
        }

        setMessage('reschedule-slots-message', '', '');

        available.forEach((slot) => {
            const button = document.createElement('button');
            button.type = 'button';
            button.className = 'slot-button';
            button.dataset.startTime = slot.startTime;
            button.dataset.endTime = slot.endTime;
            button.setAttribute('aria-pressed', 'false');
            button.textContent =
                `${formatTimeInZone(slot.startTime, appointmentState.timeZone)} – ` +
                `${formatTimeInZone(slot.endTime, appointmentState.timeZone)}`;
            button.addEventListener('click', () => selectRescheduleSlot(slot, button));
            list.append(button);
        });
    } catch (error) {
        if (requestId !== appointmentState.rescheduleRequestId) {
            return;
        }

        setMessage('reschedule-slots-message', error.message, 'error');
    }
}

async function openReschedule(appointment) {
    appointmentState.reschedule = appointment;
    appointmentState.selectedSlot = null;

    document.getElementById('reschedule-title').textContent =
        `Reschedule with ${appointment.doctorName || 'doctor'}`;
    document.getElementById('reschedule-summary').textContent =
        `${appointment.patientName || 'Patient'} · currently ${appointmentWhen(appointment)}`;
    document.getElementById('reschedule-date').value =
        dateValueInZone(appointment.startTime, appointmentState.timeZone);
    showFormError('reschedule-error', '');
    document.getElementById('reschedule-panel').hidden = false;

    await loadRescheduleSlots();
    document.getElementById('reschedule-panel').scrollIntoView({ behavior: 'smooth', block: 'nearest' });
}

function closeReschedule() {
    appointmentState.reschedule = null;
    appointmentState.selectedSlot = null;
    appointmentState.rescheduleRequestId += 1;
    document.getElementById('reschedule-panel').hidden = true;
    document.getElementById('reschedule-slots').replaceChildren();
    document.getElementById('reschedule-date').value = '';
    setMessage('reschedule-slots-message', '', '');
    showFormError('reschedule-error', '');
}

async function submitReschedule() {
    const appointment = appointmentState.reschedule;

    if (!appointment) {
        return;
    }

    showFormError('reschedule-error', '');

    if (!appointmentState.selectedSlot) {
        showFormError('reschedule-error', 'Choose a new slot.');
        return;
    }

    const button = document.getElementById('confirm-reschedule');
    setBusy(button, true, 'Saving...');

    try {
        await api.patch(
            `/appointments/${encodeURIComponent(appointment.id)}/reschedule`,
            { startTime: appointmentState.selectedSlot.startTime });

        closeReschedule();
        await loadAppointments('Appointment rescheduled.');
    } catch (error) {
        showFormError('reschedule-error', error.message);

        if (error.status === 409) {
            await loadRescheduleSlots();
            await loadAppointments();
        }
    } finally {
        setBusy(button, false);
    }
}

async function initAppointmentsPage() {
    const table = document.getElementById('appointments-table');

    if (!table || !(await requireAuth())) {
        return;
    }

    const user = getStoredUser();
    const knownRoles = ['Admin', 'Receptionist', 'Doctor', 'Patient', 'Nurse'];

    if (!user || !knownRoles.includes(user.role)) {
        setMessage('appointments-message', 'You do not have access to appointments.', 'error');
        return;
    }

    appointmentState.role = user.role;
    appointmentState.canManage = canManageAppointments(user.role);
    appointmentState.canCheckIn = ['Receptionist', 'Admin', 'Nurse'].includes(user.role);
    document.getElementById('appointments-title').textContent =
        user.role === 'Patient' ? 'My appointments' : 'Appointments';
    document.getElementById('appointments-subtitle').textContent =
        'Filter by visit date, status, reschedule need, reference, UHID, contact or patient name.';

    if (appointmentState.canManage) {
        document.getElementById('book-link').hidden = false;
    }

    try {
        const config = await api.get('/config/clinic');
        appointmentState.timeZone = config.timeZone || appointmentState.timeZone;
    } catch (error) {
        setMessage('appointments-message', error.message, 'error');
        return;
    }

    const params = new URLSearchParams(window.location.search);
    appointmentState.filters.search = params.get('search') || '';
    appointmentState.filters.date = params.get('date') || '';
    appointmentState.filters.status = params.get('status') || '';
    appointmentState.filters.needsReschedule = params.get('needsReschedule') === 'true';
    appointmentState.filters.doctorId = params.get('doctorId') || '';
    document.getElementById('appointment-search').value = appointmentState.filters.search;
    document.getElementById('appointment-date-filter').value = appointmentState.filters.date;
    document.getElementById('status-filter').value = appointmentState.filters.status;
    document.getElementById('needs-reschedule-filter').checked =
        appointmentState.filters.needsReschedule;

    let searchTimer = 0;
    document.getElementById('appointment-search').addEventListener('input', () => {
        window.clearTimeout(searchTimer);
        searchTimer = window.setTimeout(() => {
            syncAppointmentFiltersFromInputs();
            loadAppointments();
        }, 300);
    });
    ['appointment-date-filter', 'status-filter', 'needs-reschedule-filter'].forEach((id) => {
        document.getElementById(id).addEventListener('change', () => {
            syncAppointmentFiltersFromInputs();
            loadAppointments();
        });
    });
    document.getElementById('appointment-filter-clear').addEventListener('click', () => {
        document.getElementById('appointment-search').value = '';
        document.getElementById('appointment-date-filter').value = '';
        document.getElementById('status-filter').value = '';
        document.getElementById('needs-reschedule-filter').checked = false;
        appointmentState.filters.doctorId = '';
        syncAppointmentFiltersFromInputs();
        loadAppointments();
    });

    document.getElementById('appointments-prev').addEventListener('click', () => {
        if (appointmentState.page > 1) {
            appointmentState.page -= 1;
            loadAppointments();
        }
    });

    document.getElementById('appointments-next').addEventListener('click', () => {
        appointmentState.page += 1;
        loadAppointments();
    });

    document.getElementById('reschedule-date').addEventListener('change', () => {
        loadRescheduleSlots();
    });
    document.getElementById('confirm-reschedule').addEventListener('click', submitReschedule);
    document.getElementById('cancel-reschedule').addEventListener('click', closeReschedule);

    await loadAppointments();
}

window.addEventListener('pageshow', (event) => {
    if (event.persisted && appointmentState.role) {
        loadAppointments();
    }
});

document.addEventListener('DOMContentLoaded', initAppointmentsPage);
