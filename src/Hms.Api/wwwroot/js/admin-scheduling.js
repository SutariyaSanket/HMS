const DAY_NAMES = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];
const schedulingState = {
    days: [],
    timeZone: 'Asia/Kolkata',
    editingHolidayId: null
};

function appendSessionRow(dayContainer, session) {
    const row = document.createElement('div');
    row.className = 'prescription-row schedule-session-row';

    const fields = [
        { key: 'start', type: 'time', value: session?.start || '09:00', label: 'Start' },
        { key: 'end', type: 'time', value: session?.end || '13:00', label: 'End' },
        { key: 'slotMinutes', type: 'number', value: session?.slotMinutes || 20, label: 'Slot minutes', min: 5, max: 120 },
        { key: 'maxPatients', type: 'number', value: session?.maxPatients || 20, label: 'Max patients', min: 1, max: 500 }
    ];

    fields.forEach((def) => {
        const input = document.createElement('input');
        input.type = def.type;
        input.dataset.key = def.key;
        input.value = String(def.value);
        input.setAttribute('aria-label', def.label);
        if (def.min) input.min = String(def.min);
        if (def.max) input.max = String(def.max);
        row.append(input);
    });

    const remove = document.createElement('button');
    remove.type = 'button';
    remove.className = 'link-button danger';
    remove.textContent = 'Remove';
    remove.addEventListener('click', () => row.remove());
    row.append(remove);
    dayContainer.append(row);
}

function renderScheduleDays(days) {
    schedulingState.days = days;
    const sorted = [...days].sort((a, b) => a.dayOfWeek - b.dayOfWeek);
    const host = document.getElementById('schedule-days');
    host.replaceChildren();

    sorted.forEach((day) => {
        const wrap = document.createElement('div');
        wrap.className = 'card-inner schedule-day';
        wrap.dataset.day = String(day.dayOfWeek);

        const heading = document.createElement('div');
        heading.className = 'card-header';
        const title = document.createElement('h3');
        title.textContent = DAY_NAMES[day.dayOfWeek];
        const offLabel = document.createElement('label');
        offLabel.className = 'checkbox-label';
        const off = document.createElement('input');
        off.type = 'checkbox';
        off.className = 'day-off';
        off.checked = Boolean(day.isOff);
        offLabel.append(off, document.createTextNode(' Off day'));
        heading.append(title, offLabel);

        const sessionsHost = document.createElement('div');
        sessionsHost.className = 'day-sessions';
        (day.sessions || []).forEach((session) => appendSessionRow(sessionsHost, session));

        const add = document.createElement('button');
        add.type = 'button';
        add.className = 'button secondary';
        add.textContent = 'Add session';
        add.addEventListener('click', () => appendSessionRow(sessionsHost, null));

        const syncOff = () => {
            sessionsHost.hidden = off.checked;
            add.hidden = off.checked;
        };
        off.addEventListener('change', syncOff);
        syncOff();

        wrap.append(heading, sessionsHost, add);
        host.append(wrap);
    });
}

function renderAffectedBookings(items, doctorId) {
    const section = document.getElementById('affected-section');
    const table = document.getElementById('affected-table');
    const empty = document.getElementById('affected-message');
    const body = document.getElementById('affected-rows');
    body.replaceChildren();
    section.hidden = false;
    document.getElementById('affected-count').textContent = String(items.length);
    document.getElementById('affected-title').textContent = doctorId
        ? 'Bookings needing reschedule for this doctor'
        : 'Bookings needing reschedule';
    document.getElementById('affected-open').href = doctorId
        ? `/pages/appointments.html?needsReschedule=true&doctorId=${encodeURIComponent(doctorId)}`
        : '/pages/appointments.html?needsReschedule=true';

    if (items.length === 0) {
        table.hidden = true;
        empty.hidden = false;
        empty.textContent = 'No existing bookings need rescheduling.';
        setMessage('affected-message', '', '');
        return;
    }

    setMessage('affected-message', '', '');
    table.hidden = false;

    items.forEach((appointment) => {
        const row = document.createElement('tr');
        const when = document.createElement('td');
        when.textContent = `${formatDateInZone(appointment.startTime, schedulingState.timeZone)} · ` +
            `${formatTimeInZone(appointment.startTime, schedulingState.timeZone)} – ` +
            `${formatTimeInZone(appointment.endTime, schedulingState.timeZone)}`;
        const patient = document.createElement('td');
        patient.textContent = appointment.patientName || '—';
        const doctor = document.createElement('td');
        doctor.textContent = appointment.doctorName || '—';
        const status = document.createElement('td');
        const badge = document.createElement('span');
        badge.className = 'status-badge status-rescheduled';
        badge.textContent = 'Needs reschedule';
        status.append(badge);
        const actions = document.createElement('td');
        actions.className = 'actions';
        const searchTerm = appointment.patientUhid || appointment.patientPhone || appointment.patientName || '';
        const link = document.createElement('a');
        link.className = 'button secondary';
        link.textContent = 'Review in appointments';
        link.href =
            `/pages/appointments.html?needsReschedule=true&search=${encodeURIComponent(searchTerm)}`;
        actions.append(link);
        row.append(when, patient, doctor, status, actions);
        body.append(row);
    });
}

async function loadAffectedForDoctor(doctorId) {
    try {
        const result = await api.getAll(
            `/appointments?doctorId=${encodeURIComponent(doctorId)}&needsReschedule=true`);
        renderAffectedBookings(result.items || [], doctorId);
    } catch (error) {
        setMessage('affected-message', error.message, 'error');
    }
}

async function loadDoctorSchedule() {
    const doctorId = document.getElementById('schedule-doctor').value;
    if (!doctorId) {
        setMessage('schedule-message', 'Choose a doctor first.', 'error');
        return;
    }

    document.getElementById('leave-doctor').value = doctorId;
    setMessage('schedule-message', 'Loading schedule...', 'loading');
    try {
        const days = await api.get(`/doctors/${encodeURIComponent(doctorId)}/schedule`);
        renderScheduleDays(days);
        document.getElementById('schedule-form').hidden = false;
        setMessage('schedule-message', '', '');
    } catch (error) {
        setMessage('schedule-message', error.message, 'error');
    }
}

async function saveSchedule(event) {
    event.preventDefault();
    showFormError('schedule-error', '');
    const doctorId = document.getElementById('schedule-doctor').value;
    if (!doctorId) return;

    const payload = [];
    document.querySelectorAll('.schedule-day').forEach((wrap) => {
        const dayOfWeek = Number(wrap.dataset.day);
        const isOff = wrap.querySelector('.day-off').checked;
        const sessions = [];
        wrap.querySelectorAll('.day-sessions .prescription-row').forEach((row) => {
            sessions.push({
                start: row.querySelector('[data-key="start"]').value,
                end: row.querySelector('[data-key="end"]').value,
                slotMinutes: Number(row.querySelector('[data-key="slotMinutes"]').value),
                maxPatients: Number(row.querySelector('[data-key="maxPatients"]').value)
            });
        });
        payload.push({ dayOfWeek, isOff, sessions });
    });

    const button = document.getElementById('save-schedule');
    setBusy(button, true, 'Saving...');
    try {
        await api.put(`/doctors/${encodeURIComponent(doctorId)}/schedule`, payload);
        showToast('Schedule saved.');
        setMessage('schedule-message', 'Schedule saved. Review any affected bookings below.', 'success');
        await loadAffectedForDoctor(doctorId);
    } catch (error) {
        showFormError('schedule-error', error.message);
    } finally {
        setBusy(button, false);
    }
}

async function submitLeave(event) {
    event.preventDefault();
    showFormError('leave-error', '');
    const doctorId = document.getElementById('leave-doctor').value;
    const startDate = document.getElementById('leave-start').value;
    const endDate = document.getElementById('leave-end').value;
    const reason = document.getElementById('leave-reason').value.trim();

    if (!doctorId || !startDate || !endDate) {
        showFormError('leave-error', 'Choose a doctor and both leave dates.');
        return;
    }

    if (endDate < startDate) {
        showFormError('leave-error', 'End date must be on or after start date.');
        return;
    }

    const button = document.getElementById('save-leave');
    setBusy(button, true, 'Saving...');
    try {
        const result = await api.post(`/doctors/${encodeURIComponent(doctorId)}/leave`, {
            startDate,
            endDate,
            reason
        });
        const message = `Leave recorded: ${result.leaveDaysAdded} day(s) added; ` +
            `${result.appointmentsFlagged} booking(s) flagged for reschedule.`;
        setMessage('leave-message', message, 'success');
        showToast(message);
        document.getElementById('leave-reason').value = '';
        await loadAffectedForDoctor(doctorId);
    } catch (error) {
        showFormError('leave-error', error.message);
    } finally {
        setBusy(button, false);
    }
}

function resetHolidayForm() {
    schedulingState.editingHolidayId = null;
    const form = document.getElementById('holiday-form');
    form.reset();
    document.getElementById('holiday-applies-to').value = 'All';
    document.getElementById('holiday-recurring').checked = true;
    document.getElementById('holiday-form-title').textContent = 'Add holiday';
    document.getElementById('holiday-submit').textContent = 'Add holiday';
    document.getElementById('holiday-cancel').hidden = true;
    showFormError('holiday-error', '');
}

function editHoliday(holiday) {
    schedulingState.editingHolidayId = holiday.id;
    document.getElementById('holiday-date').value = holiday.date;
    document.getElementById('holiday-name').value = holiday.name;
    document.getElementById('holiday-applies-to').value = holiday.appliesTo || 'All';
    document.getElementById('holiday-recurring').checked = Boolean(holiday.recurringAnnual);
    document.getElementById('holiday-form-title').textContent = `Edit holiday · ${holiday.name}`;
    document.getElementById('holiday-submit').textContent = 'Save holiday';
    document.getElementById('holiday-cancel').hidden = false;
    showFormError('holiday-error', '');
    document.getElementById('holiday-form').scrollIntoView({ behavior: 'smooth', block: 'nearest' });
}

function renderHolidays(items) {
    const table = document.getElementById('holiday-table');
    const empty = document.getElementById('holiday-empty');
    const body = document.getElementById('holiday-rows');
    body.replaceChildren();

    if (items.length === 0) {
        table.hidden = true;
        empty.hidden = false;
        return;
    }

    empty.hidden = true;
    table.hidden = false;

    items.forEach((holiday) => {
        const row = document.createElement('tr');
        const cells = [
            holiday.date,
            holiday.name,
            holiday.appliesTo || 'All',
            holiday.recurringAnnual ? 'Yes' : 'No'
        ];
        cells.forEach((text) => {
            const cell = document.createElement('td');
            cell.textContent = text;
            row.append(cell);
        });

        const actions = document.createElement('td');
        actions.className = 'actions';
        const edit = document.createElement('button');
        edit.type = 'button';
        edit.className = 'link-button';
        edit.textContent = 'Edit';
        edit.addEventListener('click', () => editHoliday(holiday));

        const remove = document.createElement('button');
        remove.type = 'button';
        remove.className = 'link-button danger';
        remove.textContent = 'Delete';
        remove.addEventListener('click', async () => {
            const ok = await confirmDialog(`Delete holiday "${holiday.name}"?`, { danger: true });
            if (!ok) return;
            try {
                await api.delete(`/holidays/${encodeURIComponent(holiday.id)}`);
                showToast('Holiday deleted.');
                if (schedulingState.editingHolidayId === holiday.id) {
                    resetHolidayForm();
                }
                await loadHolidays();
            } catch (error) {
                setMessage('holiday-message', error.message, 'error');
            }
        });
        actions.append(edit, remove);
        row.append(actions);
        body.append(row);
    });
}

async function loadHolidays() {
    setMessage('holiday-message', 'Loading holidays...', 'loading');
    try {
        const result = await api.getAll('/holidays');
        renderHolidays(result.items || []);
        setMessage('holiday-message', '', '');
    } catch (error) {
        setMessage('holiday-message', error.message, 'error');
    }
}

async function submitHoliday(event) {
    event.preventDefault();
    showFormError('holiday-error', '');
    const date = document.getElementById('holiday-date').value;
    const name = document.getElementById('holiday-name').value.trim();
    const appliesTo = document.getElementById('holiday-applies-to').value.trim() || 'All';

    if (!date || !name) {
        showFormError('holiday-error', 'Date and name are required.');
        return;
    }

    const editingId = schedulingState.editingHolidayId;
    const button = document.getElementById('holiday-submit');
    setBusy(button, true, editingId ? 'Saving...' : 'Adding...');
    try {
        const payload = {
            date,
            name,
            appliesTo,
            recurringAnnual: document.getElementById('holiday-recurring').checked
        };
        if (editingId) {
            await api.put(`/holidays/${encodeURIComponent(editingId)}`, payload);
            showToast('Holiday updated.');
        } else {
            await api.post('/holidays', payload);
            showToast('Holiday added.');
        }
        resetHolidayForm();
        await loadHolidays();
    } catch (error) {
        showFormError('holiday-error', error.message);
    } finally {
        setBusy(button, false);
        document.getElementById('holiday-submit').textContent =
            schedulingState.editingHolidayId ? 'Save holiday' : 'Add holiday';
    }
}

async function initAdminSchedulingPage() {
    if (!(await requireAuth())) return;
    const user = getStoredUser();
    if (!user || user.role !== 'Admin') {
        setMessage('schedule-message', 'This page is for administrators only.', 'error');
        return;
    }

    try {
        const config = await api.get('/config/clinic');
        schedulingState.timeZone = config.timeZone || schedulingState.timeZone;
    } catch {
        // default clinic timezone
    }

    const doctors = await api.getAll('/doctors');
    const select = document.getElementById('schedule-doctor');
    const leaveSelect = document.getElementById('leave-doctor');
    (doctors.items || []).forEach((doctor) => {
        const option = document.createElement('option');
        option.value = doctor.id;
        option.textContent = `${doctor.fullName} · ${doctor.departmentName || doctor.departmentCode}`;
        select.append(option);
        leaveSelect.append(option.cloneNode(true));
    });

    document.getElementById('load-schedule').addEventListener('click', loadDoctorSchedule);
    select.addEventListener('change', loadDoctorSchedule);
    document.getElementById('schedule-form').addEventListener('submit', saveSchedule);
    document.getElementById('leave-form').addEventListener('submit', submitLeave);
    document.getElementById('holiday-form').addEventListener('submit', submitHoliday);
    document.getElementById('holiday-cancel').addEventListener('click', resetHolidayForm);
    await loadHolidays();
}

document.addEventListener('DOMContentLoaded', initAdminSchedulingPage);
