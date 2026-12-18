const DAY_NAMES = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];
const schedulingState = { days: [] };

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

async function loadDoctorSchedule() {
    const doctorId = document.getElementById('schedule-doctor').value;
    if (!doctorId) {
        setMessage('schedule-message', 'Choose a doctor first.', 'error');
        return;
    }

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
        setMessage('schedule-message', 'Schedule saved.', 'success');
    } catch (error) {
        showFormError('schedule-error', error.message);
    } finally {
        setBusy(button, false);
    }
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
        row.append(Object.assign(document.createElement('td'), { textContent: formatDate(holiday.date) }));
        row.append(Object.assign(document.createElement('td'), { textContent: holiday.name }));
        row.append(Object.assign(document.createElement('td'), { textContent: holiday.appliesTo || 'All' }));
        row.append(Object.assign(document.createElement('td'), { textContent: holiday.recurringAnnual ? 'Yes' : 'No' }));

        const actions = document.createElement('td');
        actions.className = 'actions';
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
                await loadHolidays();
            } catch (error) {
                setMessage('holiday-message', error.message, 'error');
            }
        });
        actions.append(remove);
        row.append(actions);
        body.append(row);
    });
}

async function loadHolidays() {
    setMessage('holiday-message', 'Loading holidays...', 'loading');
    try {
        const result = await api.get('/holidays?page=1&pageSize=50');
        renderHolidays(result.items || []);
        setMessage('holiday-message', '', '');
    } catch (error) {
        setMessage('holiday-message', error.message, 'error');
    }
}

async function addHoliday(event) {
    event.preventDefault();
    showFormError('holiday-error', '');
    const date = document.getElementById('holiday-date').value;
    const name = document.getElementById('holiday-name').value.trim();

    if (!date || !name) {
        showFormError('holiday-error', 'Date and name are required.');
        return;
    }

    const button = event.currentTarget.querySelector('button[type="submit"]');
    setBusy(button, true, 'Adding...');
    try {
        await api.post('/holidays', {
            date,
            name,
            appliesTo: 'All',
            recurringAnnual: document.getElementById('holiday-recurring').checked
        });
        showToast('Holiday added.');
        event.currentTarget.reset();
        document.getElementById('holiday-recurring').checked = true;
        await loadHolidays();
    } catch (error) {
        showFormError('holiday-error', error.message);
    } finally {
        setBusy(button, false);
    }
}

async function initAdminSchedulingPage() {
    if (!requireAuth()) return;
    const user = getStoredUser();
    if (!user || user.role !== 'Admin') {
        setMessage('schedule-message', 'This page is for administrators only.', 'error');
        return;
    }

    const doctors = await api.get('/doctors?page=1&pageSize=50');
    const select = document.getElementById('schedule-doctor');
    (doctors.items || []).forEach((doctor) => {
        const option = document.createElement('option');
        option.value = doctor.id;
        option.textContent = `${doctor.fullName} · ${doctor.departmentName || doctor.departmentCode}`;
        select.append(option);
    });

    document.getElementById('load-schedule').addEventListener('click', loadDoctorSchedule);
    select.addEventListener('change', loadDoctorSchedule);
    document.getElementById('schedule-form').addEventListener('submit', saveSchedule);
    document.getElementById('holiday-form').addEventListener('submit', addHoliday);
    await loadHolidays();
}

document.addEventListener('DOMContentLoaded', initAdminSchedulingPage);
