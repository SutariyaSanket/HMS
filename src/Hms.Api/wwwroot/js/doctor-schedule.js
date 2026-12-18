const scheduleState = {
    timeZone: 'Asia/Kolkata',
    loading: false
};

function scheduleStatusBadge(status) {
    const badge = document.createElement('span');
    badge.className = `status-badge status-${(status || '').toLowerCase()}`;
    badge.textContent = status || '—';

    return badge;
}

function scheduleCell(text) {
    const cell = document.createElement('td');
    cell.textContent = text || '—';

    return cell;
}

function renderScheduleRows(bodyId, items, includeDate, allowAddRecord) {
    const body = document.getElementById(bodyId);
    body.replaceChildren();

    items.forEach((appointment) => {
        const row = document.createElement('tr');
        row.dataset.appointmentId = appointment.id;

        const timeCell = document.createElement('td');
        if (includeDate) {
            const date = formatDateInZone(appointment.startTime, scheduleState.timeZone);
            const start = formatTimeInZone(appointment.startTime, scheduleState.timeZone);
            const end = formatTimeInZone(appointment.endTime, scheduleState.timeZone);
            timeCell.textContent = `${date} · ${start} – ${end}`;
        } else {
            const start = formatTimeInZone(appointment.startTime, scheduleState.timeZone);
            const end = formatTimeInZone(appointment.endTime, scheduleState.timeZone);
            timeCell.textContent = `${start} – ${end}`;
        }

        const patientCell = scheduleCell(appointment.patientName);
        const reasonCell = scheduleCell(appointment.reason);
        const statusCell = document.createElement('td');
        statusCell.append(scheduleStatusBadge(appointment.status));

        const actionCell = document.createElement('td');
        actionCell.className = 'actions';

        const canAddRecord = allowAddRecord
            && ['Scheduled', 'Completed'].includes(appointment.status);

        if (canAddRecord) {
            const addRecord = document.createElement('a');
            addRecord.className = 'button secondary';
            addRecord.href =
                `/pages/record-form.html?appointmentId=${encodeURIComponent(appointment.id)}`;
            addRecord.textContent = 'Add record';
            actionCell.append(addRecord);
        }

        if (appointment.status === 'Scheduled') {
            const complete = document.createElement('button');
            complete.type = 'button';
            complete.className = 'button';
            complete.textContent = 'Mark completed';
            complete.addEventListener('click', () => markCompleted(appointment, complete));
            actionCell.append(complete);
        }

        if (actionCell.children.length === 0) {
            actionCell.textContent = '—';
        }

        row.append(timeCell, patientCell, reasonCell, statusCell, actionCell);
        body.append(row);
    });
}

function renderScheduleSection(sectionId, tableId, emptyId, items, includeDate, allowAddRecord) {
    const section = document.getElementById(sectionId);
    const table = document.getElementById(tableId);
    const empty = document.getElementById(emptyId);

    section.hidden = false;

    if (items.length === 0) {
        table.hidden = true;
        empty.hidden = false;
        return;
    }

    renderScheduleRows(
        `${tableId.replace('-table', '-rows')}`,
        items,
        includeDate,
        allowAddRecord);
    empty.hidden = true;
    table.hidden = false;
}

async function loadSchedule(successMessage) {
    if (scheduleState.loading) {
        return;
    }

    scheduleState.loading = true;
    setMessage('schedule-message', 'Loading schedule…', 'loading');

    try {
        const [config, appointments] = await Promise.all([
            api.get('/config/clinic'),
            api.get('/appointments/schedule')
        ]);

        scheduleState.timeZone = config.timeZone || scheduleState.timeZone;

        const today = dateValueInZone(new Date(), scheduleState.timeZone);
        const todaysAppointments = appointments.filter(
            (appointment) => dateValueInZone(appointment.startTime, scheduleState.timeZone) === today);
        const upcomingAppointments = appointments.filter(
            (appointment) => dateValueInZone(appointment.startTime, scheduleState.timeZone) > today);

        renderScheduleSection(
            'today-section',
            'today-table',
            'today-empty',
            todaysAppointments,
            false,
            true);
        renderScheduleSection(
            'upcoming-section',
            'upcoming-table',
            'upcoming-empty',
            upcomingAppointments,
            true,
            false);

        setMessage('schedule-message', successMessage || '', successMessage ? 'success' : '');
    } catch (error) {
        setMessage('schedule-message', error.message, 'error');
    } finally {
        scheduleState.loading = false;
    }
}

async function markCompleted(appointment, button) {
    setBusy(button, true, 'Saving...');
    showFormError('schedule-message', '');

    try {
        await api.patch(
            `/appointments/${encodeURIComponent(appointment.id)}/status`,
            { status: 'Completed' });

        await loadSchedule('Appointment marked completed.');
    } catch (error) {
        setMessage('schedule-message', error.message, 'error');
        setBusy(button, false);
    }
}

async function initDoctorSchedulePage() {
    const section = document.getElementById('today-section');

    if (!section || !requireAuth()) {
        return;
    }

    if (getStoredUser()?.role !== 'Doctor') {
        setMessage('schedule-message', 'This page is for doctors only.', 'error');
        return;
    }

    document.getElementById('refresh-schedule').addEventListener('click', () => loadSchedule());

    await loadSchedule();
}

window.addEventListener('pageshow', (event) => {
    if (event.persisted && getStoredUser()?.role === 'Doctor') {
        loadSchedule();
    }
});

document.addEventListener('DOMContentLoaded', initDoctorSchedulePage);
