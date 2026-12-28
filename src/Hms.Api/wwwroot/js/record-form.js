const recordFormState = {
    timeZone: 'Asia/Kolkata',
    appointment: null,
    loading: false,
    pendingPrescription: null
};

function appendMedicineRow() {
    const row = document.createElement('div');
    row.className = 'prescription-row';

    const medicine = document.createElement('input');
    medicine.type = 'text';
    medicine.dataset.field = 'medicineName';
    medicine.placeholder = 'Medicine name';
    medicine.setAttribute('aria-label', 'Medicine name');
    medicine.maxLength = 200;

    const dosage = document.createElement('input');
    dosage.type = 'text';
    dosage.dataset.field = 'dosage';
    dosage.placeholder = 'Dosage';
    dosage.setAttribute('aria-label', 'Dosage');
    dosage.maxLength = 100;

    const frequency = document.createElement('input');
    frequency.type = 'text';
    frequency.dataset.field = 'frequency';
    frequency.placeholder = 'Frequency';
    frequency.setAttribute('aria-label', 'Frequency');
    frequency.maxLength = 100;

    const duration = document.createElement('input');
    duration.type = 'number';
    duration.dataset.field = 'durationDays';
    duration.min = '1';
    duration.max = '365';
    duration.step = '1';
    duration.value = '1';
    duration.setAttribute('aria-label', 'Duration in days');

    const instructions = document.createElement('input');
    instructions.type = 'text';
    instructions.dataset.field = 'instructions';
    instructions.placeholder = 'Instructions';
    instructions.setAttribute('aria-label', 'Instructions');
    instructions.maxLength = 500;

    const remove = document.createElement('button');
    remove.type = 'button';
    remove.className = 'link-button danger';
    remove.textContent = 'Remove';
    remove.addEventListener('click', () => row.remove());

    row.append(medicine, dosage, frequency, duration, instructions, remove);
    document.getElementById('prescription-rows').append(row);
}

function collectPrescriptionItems() {
    const items = [];

    document.querySelectorAll('.prescription-row').forEach((row) => {
        const valueOf = (field) => row.querySelector(`[data-field="${field}"]`).value.trim();
        const medicineName = valueOf('medicineName');
        const dosage = valueOf('dosage');
        const frequency = valueOf('frequency');
        const instructions = valueOf('instructions');
        const durationValue = valueOf('durationDays');
        const hasText = Boolean(medicineName || dosage || frequency || instructions);
        const hasNonDefaultDuration = durationValue !== '' && durationValue !== '1';

        if (!hasText && !hasNonDefaultDuration) {
            return;
        }

        if (!medicineName) {
            throw new Error('Medicine name is required for each prescription row.');
        }

        const durationDays = Number(durationValue);

        if (!Number.isInteger(durationDays) || durationDays < 1 || durationDays > 365) {
            throw new Error('Duration days must be a whole number between 1 and 365.');
        }

        items.push({
            medicineName,
            dosage,
            frequency,
            durationDays,
            instructions
        });
    });

    return items;
}

function renderAppointmentSummary(appointment) {
    document.getElementById('summary-patient').textContent =
        appointment.patientName || 'Patient';
    const date = formatDateInZone(appointment.startTime, recordFormState.timeZone);
    const start = formatTimeInZone(appointment.startTime, recordFormState.timeZone);
    const end = formatTimeInZone(appointment.endTime, recordFormState.timeZone);
    document.getElementById('summary-details').textContent =
        `${date} · ${start} – ${end} · ${appointment.status} · Reason: ${appointment.reason || '—'}`;
}

function redirectToPatientHistory(patientId) {
    window.location.href =
        `/pages/patient-history.html?patientId=${encodeURIComponent(patientId)}&saved=1`;
}

function showPrescriptionFailure(message) {
    showFormError(
        'record-error',
        `Record saved, but the prescription could not be saved: ${message} ` +
        'Use Retry prescription to save only the prescription.');
    document.getElementById('retry-prescription').hidden = false;
}

async function submitRecordForm(event) {
    event.preventDefault();
    showFormError('record-error', '');

    const diagnosis = document.getElementById('diagnosis').value.trim();

    if (!diagnosis) {
        showFormError('record-error', 'Diagnosis is required.');
        return;
    }

    let items;

    try {
        items = collectPrescriptionItems();
    } catch (error) {
        showFormError('record-error', error.message);
        return;
    }

    const symptoms = document.getElementById('symptoms').value.trim();
    const notes = document.getElementById('notes').value.trim();
    const submit = document.getElementById('save-record');
    setBusy(submit, true, 'Saving...');

    let record;

    try {
        record = await api.post('/records', {
            appointmentId: recordFormState.appointment.id,
            diagnosis,
            symptoms,
            notes
        });
    } catch (error) {
        showFormError('record-error', error.message);
        setBusy(submit, false);
        return;
    }

    if (items.length === 0) {
        redirectToPatientHistory(record.patientId);
        return;
    }

    try {
        await api.post('/prescriptions', {
            medicalRecordId: record.id,
            items
        });

        redirectToPatientHistory(record.patientId);
    } catch (error) {
        recordFormState.pendingPrescription = {
            recordId: record.id,
            patientId: record.patientId,
            items
        };
        setBusy(submit, false);
        submit.disabled = true;
        submit.textContent = 'Record saved';
        showPrescriptionFailure(error.message);
    }
}

async function retryPrescription() {
    const pending = recordFormState.pendingPrescription;

    if (!pending) {
        return;
    }

    const retry = document.getElementById('retry-prescription');
    showFormError('record-error', '');
    setBusy(retry, true, 'Retrying...');

    try {
        await api.post('/prescriptions', {
            medicalRecordId: pending.recordId,
            items: pending.items
        });

        redirectToPatientHistory(pending.patientId);
    } catch (error) {
        showPrescriptionFailure(error.message);
    } finally {
        setBusy(retry, false);
    }
}

async function initRecordForm() {
    const form = document.getElementById('record-form');

    if (!form || !(await requireAuth())) {
        return;
    }

    if (getStoredUser()?.role !== 'Doctor') {
        setMessage('record-message', 'Only doctors can add medical records.', 'error');
        return;
    }

    const appointmentId = new URLSearchParams(window.location.search).get('appointmentId');

    if (!appointmentId) {
        setMessage('record-message', 'Appointment id is missing.', 'error');
        return;
    }

    document.getElementById('add-medicine').addEventListener('click', appendMedicineRow);
    document.getElementById('retry-prescription').addEventListener('click', retryPrescription);
    form.addEventListener('submit', submitRecordForm);

    recordFormState.loading = true;
    setMessage('record-message', 'Loading appointment…', 'loading');

    try {
        const [config, appointment] = await Promise.all([
            api.get('/config/clinic'),
            api.get(`/appointments/${encodeURIComponent(appointmentId)}`)
        ]);

        recordFormState.timeZone = config.timeZone || recordFormState.timeZone;
        recordFormState.appointment = appointment;
        renderAppointmentSummary(appointment);

        appendMedicineRow();
        form.hidden = false;
        document.getElementById('appointment-summary').hidden = false;
        setMessage('record-message', '', '');
    } catch (error) {
        setMessage('record-message', error.message, 'error');
    } finally {
        recordFormState.loading = false;
    }
}

document.addEventListener('DOMContentLoaded', initRecordForm);
