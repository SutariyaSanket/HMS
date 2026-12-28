const nurseState = {
    timeZone: 'Asia/Kolkata',
    items: [],
    selected: null,
    loading: false
};

function selectNursePatient(appointment) {
    nurseState.selected = appointment;
    document.getElementById('vitals-card').hidden = false;
    document.getElementById('vitals-patient').textContent =
        `Token ${appointment.tokenNumber} · ${appointment.patientName || ''}`;
    document.getElementById('vitals-form').reset();
    const v = appointment.vitals;
    if (v) {
        document.getElementById('vitals-bp').value = v.bloodPressure || '';
        document.getElementById('vitals-pulse').value = v.pulse ?? '';
        document.getElementById('vitals-temp').value = v.temperatureC ?? '';
        document.getElementById('vitals-spo2').value = v.spo2 ?? '';
        document.getElementById('vitals-weight').value = v.weightKg ?? '';
    }
    showFormError('vitals-error', '');
    document.getElementById('vitals-card').scrollIntoView({ behavior: 'smooth', block: 'center' });
}

function badge(text, cls) {
    const span = document.createElement('span');
    span.className = `status-badge ${cls || ''}`;
    span.textContent = text || '—';
    return span;
}

function renderNurseTable() {
    const table = document.getElementById('nurse-table');
    const empty = document.getElementById('nurse-empty');
    const body = document.getElementById('nurse-rows');
    body.replaceChildren();

    if (nurseState.items.length === 0) {
        table.hidden = true;
        empty.hidden = false;
        document.getElementById('vitals-card').hidden = true;
        return;
    }

    empty.hidden = true;
    table.hidden = false;

    nurseState.items.forEach((appointment) => {
        const row = document.createElement('tr');

        const tokenCell = document.createElement('td');
        const token = document.createElement('span');
        token.className = 'queue-token';
        token.textContent = String(appointment.tokenNumber || '—');
        tokenCell.append(token);

        const timeCell = document.createElement('td');
        timeCell.textContent = formatTimeInZone(appointment.startTime, nurseState.timeZone);

        const patientCell = document.createElement('td');
        patientCell.textContent = appointment.patientName || '—';

        const doctorCell = document.createElement('td');
        doctorCell.textContent = appointment.doctorName || '—';

        const statusCell = document.createElement('td');
        statusCell.append(badge(appointment.status, `status-${(appointment.status || '').toLowerCase()}`));

        const v = appointment.vitals;
        const vitalsCell = document.createElement('td');
        vitalsCell.textContent = v
            ? `BP ${v.bloodPressure || '—'} · ${v.pulse ?? '—'} bpm · ${v.spo2 ?? '—'}%`
            : '—';

        const actionCell = document.createElement('td');
        actionCell.className = 'actions';

        if (!['Cancelled', 'NoShow'].includes(appointment.status)) {
            const record = document.createElement('button');
            record.type = 'button';
            record.className = 'button secondary';
            record.textContent = v ? 'Update vitals' : 'Record vitals';
            record.addEventListener('click', () => selectNursePatient(appointment));
            actionCell.append(record);
        }

        if (appointment.status === 'Scheduled') {
            const checkin = document.createElement('button');
            checkin.type = 'button';
            checkin.className = 'button';
            checkin.textContent = 'Check in';
            checkin.addEventListener('click', async () => {
                try {
                    await api.post(`/appointments/${encodeURIComponent(appointment.id)}/checkin`);
                    showToast(`${appointment.patientName} checked in.`);
                    await loadNurseQueue();
                } catch (error) {
                    setMessage('nurse-message', error.message, 'error');
                }
            });
            actionCell.append(checkin);
        }

        row.append(tokenCell, timeCell, patientCell, doctorCell, statusCell, vitalsCell, actionCell);
        body.append(row);
    });
}

async function loadNurseQueue() {
    if (nurseState.loading) return;
    nurseState.loading = true;
    setMessage('nurse-message', 'Loading patients...', 'loading');

    try {
        const today = dateValueInZone(new Date(), nurseState.timeZone);
        const [queue, todays] = await Promise.all([
            api.get('/appointments/queue'),
            api.getAll(`/appointments?date=${encodeURIComponent(today)}`)
        ]);

        const byId = new Map();
        (todays.items || []).forEach((item) => {
            if (!['Cancelled', 'NoShow'].includes(item.status)) {
                byId.set(item.id, item);
            }
        });
        (queue || []).forEach((item) => byId.set(item.id, item));

        const items = [...byId.values()].sort((a, b) =>
            new Date(a.startTime) - new Date(b.startTime) || (a.tokenNumber || 0) - (b.tokenNumber || 0));

        nurseState.items = items;
        if (nurseState.selected) {
            nurseState.selected = items.find((item) => item.id === nurseState.selected.id) || null;
            if (!nurseState.selected) {
                document.getElementById('vitals-card').hidden = true;
            }
        }
        renderNurseTable();
        setMessage('nurse-message', '', '');
    } catch (error) {
        setMessage('nurse-message', error.message, 'error');
    } finally {
        nurseState.loading = false;
    }
}

async function saveVitals(event) {
    event.preventDefault();
    showFormError('vitals-error', '');
    const appointment = nurseState.selected;

    if (!appointment) {
        showFormError('vitals-error', 'Select a patient first.');
        return;
    }

    const bp = document.getElementById('vitals-bp').value.trim();
    if (!bp) {
        showFormError('vitals-error', 'Blood pressure is required.');
        return;
    }

    const numberOrNull = (id) => {
        const value = document.getElementById(id).value;
        return value === '' ? null : Number(value);
    };

    const payload = {
        bloodPressure: bp,
        pulse: numberOrNull('vitals-pulse'),
        temperatureC: numberOrNull('vitals-temp'),
        spo2: numberOrNull('vitals-spo2'),
        weightKg: numberOrNull('vitals-weight')
    };

    const button = document.getElementById('save-vitals');
    setBusy(button, true, 'Saving...');

    try {
        await api.post(`/appointments/${encodeURIComponent(appointment.id)}/vitals`, payload);
        showToast('Vitals saved.');
        await loadNurseQueue();
    } catch (error) {
        showFormError('vitals-error', error.message);
    } finally {
        setBusy(button, false);
    }
}

async function initNursePage() {
    if (!(await requireAuth())) {
        return;
    }

    const user = getStoredUser();
    if (!user || !['Nurse', 'Admin'].includes(user.role)) {
        setMessage('nurse-message', 'This page is for nurses and administrators.', 'error');
        return;
    }

    try {
        const config = await api.get('/config/clinic');
        nurseState.timeZone = config.timeZone || nurseState.timeZone;
    } catch {
        // default
    }

    document.getElementById('refresh-nurse').addEventListener('click', loadNurseQueue);
    document.getElementById('vitals-form').addEventListener('submit', saveVitals);
    await loadNurseQueue();
}

document.addEventListener('DOMContentLoaded', initNursePage);
