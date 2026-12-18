const APPOINTMENTS_PAGE_SIZE = 20;

const appointmentState = {
    page: 1,
    total: 0,
    status: '',
    timeZone: 'Asia/Kolkata',
    role: '',
    canManage: false,
    reschedule: null,
    selectedSlot: null,
    rescheduleRequestId: 0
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

function renderAppointmentRows(items) {
    const body = document.getElementById('appointments-rows');
    body.replaceChildren();

    items.forEach((appointment) => {
        const row = document.createElement('tr');
        row.dataset.appointmentId = appointment.id;

        const patientCell = document.createElement('td');
        patientCell.textContent = appointment.patientName || '—';
        const doctorCell = document.createElement('td');
        doctorCell.textContent = appointment.doctorName || '—';
        const whenCell = document.createElement('td');
        whenCell.textContent = appointmentWhen(appointment);
        const statusCell = document.createElement('td');
        const badge = document.createElement('span');
        badge.className = `status-badge status-${(appointment.status || '').toLowerCase()}`;
        badge.textContent = appointment.status || '—';
        statusCell.append(badge);
        const reasonCell = document.createElement('td');
        reasonCell.textContent = appointment.reason || '—';

        const actionCell = document.createElement('td');
        actionCell.className = 'actions';

        const isStaff = appointmentState.role === 'Receptionist'
            || appointmentState.role === 'Admin';

        if (isStaff && appointment.status === 'Completed') {
            const invoiceLink = document.createElement('a');
            invoiceLink.className = 'button secondary';
            invoiceLink.textContent = 'Create invoice';
            invoiceLink.href =
                `/pages/invoice-form.html?appointmentId=${encodeURIComponent(appointment.id)}`;
            actionCell.append(invoiceLink);
        } else if (appointmentState.canManage && appointment.status === 'Scheduled') {
            const reschedule = document.createElement('button');
            reschedule.type = 'button';
            reschedule.className = 'button secondary';
            reschedule.textContent = 'Reschedule';
            reschedule.addEventListener('click', () => openReschedule(appointment));

            const cancel = document.createElement('button');
            cancel.type = 'button';
            cancel.className = 'link-button danger';
            cancel.textContent = 'Cancel';
            cancel.addEventListener('click', () => cancelAppointment(appointment));

            actionCell.append(reschedule, cancel);
        } else {
            actionCell.textContent = '—';
        }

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

        if (appointmentState.status) {
            params.set('status', appointmentState.status);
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

async function cancelAppointment(appointment) {
    const confirmed = window.confirm(
        `Cancel appointment with ${appointment.doctorName || 'the doctor'} on ` +
        `${formatDateInZone(appointment.startTime, appointmentState.timeZone)}?`);

    if (!confirmed) {
        return;
    }

    try {
        await api.delete(`/appointments/${encodeURIComponent(appointment.id)}`);

        if (appointmentState.reschedule?.id === appointment.id) {
            closeReschedule();
        }

        await loadAppointments('Appointment cancelled.');

        if (appointmentState.reschedule) {
            await loadRescheduleSlots();
        }
    } catch (error) {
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
            `/doctors/${encodeURIComponent(appointment.doctorId)}/slots?date=${encodeURIComponent(date)}`);

        if (requestId !== appointmentState.rescheduleRequestId
            || appointmentState.reschedule?.id !== appointment.id) {
            return;
        }

        if (slots.length === 0) {
            setMessage('reschedule-slots-message', 'No free slots for this date.', 'empty');
            return;
        }

        setMessage('reschedule-slots-message', '', '');

        slots.forEach((slot) => {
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
        }
    } finally {
        setBusy(button, false);
    }
}

async function initAppointmentsPage() {
    const table = document.getElementById('appointments-table');

    if (!table || !requireAuth()) {
        return;
    }

    const user = getStoredUser();
    const knownRoles = ['Admin', 'Receptionist', 'Doctor', 'Patient'];

    if (!user || !knownRoles.includes(user.role)) {
        setMessage('appointments-message', 'You do not have access to appointments.', 'error');
        return;
    }

    appointmentState.role = user.role;
    appointmentState.canManage = canManageAppointments(user.role);
    document.getElementById('appointments-title').textContent =
        user.role === 'Patient' ? 'My appointments' : 'Appointments';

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

    document.getElementById('status-filter').addEventListener('change', (event) => {
        appointmentState.status = event.target.value;
        appointmentState.page = 1;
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
