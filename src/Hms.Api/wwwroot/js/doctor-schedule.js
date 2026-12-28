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

        if (['CheckedIn', 'InConsultation'].includes(appointment.status)) {
            const openQueue = document.createElement('a');
            openQueue.className = 'button';
            openQueue.href = '/pages/doctor-queue.html';
            openQueue.textContent = 'Open in queue';
            actionCell.append(openQueue);
        }

        if (appointment.hasSignedSummary) {
            const openConsultation = document.createElement('a');
            openConsultation.className = 'button';
            openConsultation.href =
                `/pages/doctor-queue.html?appointmentId=${encodeURIComponent(appointment.id)}`;
            openConsultation.textContent = 'View / amend consultation';
            actionCell.append(openConsultation);
        }

        if (appointment.status === 'Scheduled') {
            const history = document.createElement('a');
            history.className = 'button secondary';
            history.href =
                `/pages/patient-history.html?patientId=${encodeURIComponent(appointment.patientId)}`;
            history.textContent = 'Patient history';
            actionCell.append(history);
        }

        const canAddRecord = allowAddRecord
            && !appointment.hasSignedSummary && ['Scheduled', 'Completed'].includes(appointment.status);

        if (canAddRecord) {
            const addRecord = document.createElement('a');
            addRecord.className = 'button secondary';
            addRecord.href =
                `/pages/record-form.html?appointmentId=${encodeURIComponent(appointment.id)}`;
            addRecord.textContent = 'Legacy record';
            actionCell.append(addRecord);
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

async function initDoctorSchedulePage() {
    const section = document.getElementById('today-section');

    if (!section || !(await requireAuth())) {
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
