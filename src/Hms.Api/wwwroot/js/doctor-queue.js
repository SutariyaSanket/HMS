const doctorQueueState = {
    timeZone: 'Asia/Kolkata',
    items: [],
    selected: null,
    savedRecordId: null,
    loading: false
};

function nearestActiveAppointment(items) {
    return items.find((item) => item.status === 'InConsultation')
        || items.find((item) => item.status === 'CheckedIn')
        || items.find((item) => item.status === 'Scheduled')
        || null;
}

function toggleConsultation(appointment) {
    doctorQueueState.selected = appointment;
    doctorQueueState.savedRecordId = null;
    document.getElementById('consultation-card').hidden = !appointment;

    if (!appointment) {
        return;
    }

    document.getElementById('consultation-summary').textContent =
        `Token ${appointment.tokenNumber} · ${appointment.patientName || 'Patient'} · ${appointment.status}`;
    const vitals = appointment.vitals;
    document.getElementById('vitals-summary').textContent = vitals
        ? `BP ${vitals.bloodPressure || '—'} · Pulse ${vitals.pulse ?? '—'} · Temp ${vitals.temperatureC ?? '—'} °C · SpO2 ${vitals.spo2 ?? '—'}% · Weight ${vitals.weightKg ?? '—'} kg`
        : 'No vitals recorded yet.';
    document.getElementById('consultation-form').reset();
    document.getElementById('prescription-rows').replaceChildren();
    document.getElementById('consultation-form').hidden = false;
    showFormError('consultation-error', '');
    setMessage('consultation-status', '', '');
    document.getElementById('complete-appointment').hidden = appointment.status !== 'InConsultation';
    document.getElementById('consultation-card').scrollIntoView({ behavior: 'smooth', block: 'start' });
}

function badge(text, cls) {
    const span = document.createElement('span');
    span.className = `status-badge ${cls || ''}`;
    span.textContent = text || '—';
    return span;
}

function renderQueue() {
    const table = document.getElementById('queue-table');
    const empty = document.getElementById('queue-empty');
    const body = document.getElementById('queue-rows');
    body.replaceChildren();

    if (doctorQueueState.items.length === 0) {
        table.hidden = true;
        empty.hidden = false;
        document.getElementById('consultation-card').hidden = true;
        return;
    }

    empty.hidden = true;
    table.hidden = false;

    doctorQueueState.items.forEach((appointment) => {
        const row = document.createElement('tr');

        const tokenCell = document.createElement('td');
        const token = document.createElement('span');
        token.className = 'queue-token';
        token.textContent = String(appointment.tokenNumber || '—');
        tokenCell.append(token);

        const timeCell = document.createElement('td');
        timeCell.textContent = formatTimeInZone(appointment.startTime, doctorQueueState.timeZone);

        const patientCell = document.createElement('td');
        patientCell.textContent = appointment.patientName || '—';
        if (appointment.patientUhid) {
            patientCell.append(document.createElement('br'));
            const uhid = document.createElement('span');
            uhid.className = 'muted';
            uhid.textContent = `${appointment.patientUhid} · ${appointment.patientPhone || ''}`;
            patientCell.append(uhid);
        }

        const reasonCell = document.createElement('td');
        reasonCell.textContent = appointment.reason || '—';

        const vitalsCell = document.createElement('td');
        const v = appointment.vitals;
        vitalsCell.textContent = v
            ? `BP ${v.bloodPressure || '—'} · SpO2 ${v.spo2 ?? '—'}%`
            : '—';

        const statusCell = document.createElement('td');
        statusCell.append(badge(
            appointment.needsReschedule ? `${appointment.status} · Needs reschedule` : appointment.status,
            `status-${(appointment.status || '').toLowerCase()}`));

        const actionCell = document.createElement('td');
        actionCell.className = 'actions';

        if (['Scheduled', 'CheckedIn', 'InConsultation', 'Completed'].includes(appointment.status)) {
            const consult = document.createElement('button');
            consult.type = 'button';
            consult.className = 'button secondary';
            consult.textContent = appointment.status === 'Completed' ? 'Add note' : 'Consult';
            consult.addEventListener('click', () => toggleConsultation(appointment));
            actionCell.append(consult);
        }

        const history = document.createElement('a');
        history.className = 'link-button';
        history.textContent = 'History';
        history.href = `/pages/patient-history.html?patientId=${encodeURIComponent(appointment.patientId)}`;
        actionCell.append(history);

        row.append(tokenCell, timeCell, patientCell, reasonCell, vitalsCell, statusCell, actionCell);
        body.append(row);
    });
}

async function loadQueue(successMessage) {
    if (doctorQueueState.loading) {
        return;
    }

    doctorQueueState.loading = true;
    setMessage('queue-message', 'Loading queue...', 'loading');

    try {
        const items = await api.get('/appointments/queue');
        doctorQueueState.items = items;

        if (doctorQueueState.selected) {
            const fresh = items.find((item) => item.id === doctorQueueState.selected.id);
            doctorQueueState.selected = fresh || null;
        }

        renderQueue();
        setMessage('queue-message', successMessage || '', successMessage ? 'success' : '');

        if (!doctorQueueState.selected) {
            const next = nearestActiveAppointment(items);
            if (next && ['InConsultation', 'CheckedIn'].includes(next.status)) {
                toggleConsultation(next);
            }
        }
    } catch (error) {
        setMessage('queue-message', error.message, 'error');
    } finally {
        doctorQueueState.loading = false;
    }
}

async function callNextPatient() {
    const button = document.getElementById('call-next');
    setBusy(button, true, 'Calling...');

    try {
        const appointment = await api.post('/appointments/call-next');
        showToast(`Now consulting token ${appointment.tokenNumber}: ${appointment.patientName}`);
        doctorQueueState.selected = appointment;
        await loadQueue();
        toggleConsultation(appointment);
    } catch (error) {
        setMessage('queue-message', error.message, 'error');
    } finally {
        setBusy(button, false);
    }
}

function appendMedicineRow() {
    const row = document.createElement('div');
    row.className = 'prescription-row';

    const fields = [
        { field: 'medicineName', placeholder: 'Medicine name', type: 'text', required: true },
        { field: 'dosage', placeholder: 'Dosage (e.g. 1-0-1 after food)', type: 'text' },
        { field: 'frequency', placeholder: 'Frequency', type: 'text' },
        { field: 'durationDays', placeholder: 'Days', type: 'number', min: 1, max: 365, value: '5' },
        { field: 'instructions', placeholder: 'Instructions', type: 'text' }
    ];

    fields.forEach((def) => {
        const input = document.createElement('input');
        input.type = def.type;
        input.dataset.field = def.field;
        input.placeholder = def.placeholder;
        input.setAttribute('aria-label', def.placeholder);
        if (def.min) input.min = String(def.min);
        if (def.max) input.max = String(def.max);
        if (def.value) input.value = def.value;
        if (def.required) input.required = true;
        row.append(input);
    });

    const remove = document.createElement('button');
    remove.type = 'button';
    remove.className = 'link-button danger';
    remove.textContent = 'Remove';
    remove.addEventListener('click', () => row.remove());
    row.append(remove);
    document.getElementById('prescription-rows').append(row);
}

function collectPrescriptionItems() {
    const items = [];
    document.querySelectorAll('#prescription-rows .prescription-row').forEach((row) => {
        const value = (field) => row.querySelector(`[data-field="${field}"]`).value.trim();
        const medicineName = value('medicineName');
        if (!medicineName) {
            return;
        }
        const durationDays = Number(value('durationDays') || '1');
        if (!Number.isInteger(durationDays) || durationDays < 1 || durationDays > 365) {
            throw new Error('Duration days must be between 1 and 365.');
        }
        items.push({
            medicineName,
            dosage: value('dosage'),
            frequency: value('frequency'),
            durationDays,
            instructions: value('instructions')
        });
    });
    return items;
}

async function saveConsultation(event) {
    event.preventDefault();
    showFormError('consultation-error', '');
    const appointment = doctorQueueState.selected;

    if (!appointment) {
        showFormError('consultation-error', 'Select a patient first.');
        return;
    }

    const chiefComplaint = document.getElementById('chiefComplaint').value.trim();
    const diagnosis = document.getElementById('diagnosis').value.trim();
    const advice = document.getElementById('advice').value.trim();
    const followUpDate = document.getElementById('followUpDate').value;

    if (!chiefComplaint || !diagnosis) {
        showFormError('consultation-error', 'Chief complaint and diagnosis are required.');
        return;
    }

    let items;
    try {
        items = collectPrescriptionItems();
    } catch (error) {
        showFormError('consultation-error', error.message);
        return;
    }

    const button = document.getElementById('save-consultation');
    setBusy(button, true, 'Saving...');

    try {
        const record = await api.post('/records', {
            appointmentId: appointment.id,
            chiefComplaint,
            diagnosis,
            advice,
            followUpDate: followUpDate || null,
            symptoms: chiefComplaint,
            notes: advice || null
        });
        doctorQueueState.savedRecordId = record.id;

        if (items.length > 0) {
            await api.post('/prescriptions', {
                medicalRecordId: record.id,
                items
            });
        }

        setMessage('consultation-status', 'Consultation saved.', 'success');
        showToast('Consultation saved.');
        document.getElementById('complete-appointment').hidden = appointment.status !== 'InConsultation';
        await loadQueue();
    } catch (error) {
        showFormError('consultation-error', error.message);
    } finally {
        setBusy(button, false);
    }
}

async function markComplete() {
    const appointment = doctorQueueState.selected;
    if (!appointment) return;

    const button = document.getElementById('complete-appointment');
    setBusy(button, true, 'Completing...');

    try {
        await api.patch(
            `/appointments/${encodeURIComponent(appointment.id)}/status`,
            { status: 'Completed' });
        showToast('Appointment completed.');
        doctorQueueState.selected = null;
        document.getElementById('consultation-card').hidden = true;
        await loadQueue('Appointment completed.');
    } catch (error) {
        showFormError('consultation-error', error.message);
    } finally {
        setBusy(button, false);
    }
}

async function initDoctorQueuePage() {
    if (!requireAuth()) {
        return;
    }

    const user = getStoredUser();
    if (!user || user.role !== 'Doctor') {
        setMessage('queue-message', 'This page is for doctors only.', 'error');
        return;
    }

    try {
        const config = await api.get('/config/clinic');
        doctorQueueState.timeZone = config.timeZone || doctorQueueState.timeZone;
    } catch {
        // default
    }

    document.getElementById('call-next').addEventListener('click', callNextPatient);
    document.getElementById('refresh-queue').addEventListener('click', () => loadQueue());
    document.getElementById('add-medicine').addEventListener('click', appendMedicineRow);
    document.getElementById('consultation-form').addEventListener('submit', saveConsultation);
    document.getElementById('complete-appointment').addEventListener('click', markComplete);

    await loadQueue();
}

document.addEventListener('DOMContentLoaded', initDoctorQueuePage);
