const prescriptionPrintState = {
    timeZone: 'Asia/Kolkata'
};

function printCell(text) {
    const cell = document.createElement('td');
    cell.textContent = text || '—';

    return cell;
}

function renderPrescriptionItems(items) {
    const body = document.getElementById('print-items');
    body.replaceChildren();

    if (items.length === 0) {
        const row = document.createElement('tr');
        const cell = printCell('No medicines listed.');
        cell.colSpan = 5;
        row.append(cell);
        body.append(row);
        return;
    }

    items.forEach((item) => {
        const row = document.createElement('tr');
        row.append(
            printCell(item.medicineName),
            printCell(item.dosage),
            printCell(item.frequency),
            printCell(`${item.durationDays} day${item.durationDays === 1 ? '' : 's'}`),
            printCell(item.instructions));
        body.append(row);
    });
}

async function resolvePrintPatientId(patientId) {
    if (patientId) {
        return patientId;
    }

    if (getStoredUser()?.role === 'Patient') {
        const me = await api.get('/patients/me');
        return me.id;
    }

    return null;
}

async function initPrescriptionPrintPage() {
    const view = document.getElementById('prescription-view');

    if (!view || !requireAuth()) {
        return;
    }

    const role = getStoredUser()?.role;

    if (!['Patient', 'Doctor', 'Admin'].includes(role)) {
        setMessage('print-message', 'You do not have access to prescriptions.', 'error');
        return;
    }

    const params = new URLSearchParams(window.location.search);
    const prescriptionId = params.get('prescriptionId');

    setMessage('print-message', 'Loading prescription…', 'loading');

    try {
        const patientId = await resolvePrintPatientId(params.get('patientId'));

        if (!patientId || !prescriptionId) {
            throw new Error('Prescription not found.');
        }

        const [config, patient, recordsResult, prescriptionsResult] = await Promise.all([
            api.get('/config/clinic'),
            api.get(`/patients/${encodeURIComponent(patientId)}`),
            api.get(`/patients/${encodeURIComponent(patientId)}/records?page=1&pageSize=100`),
            api.get(`/patients/${encodeURIComponent(patientId)}/prescriptions?page=1&pageSize=100`)
        ]);

        prescriptionPrintState.timeZone = config.timeZone || prescriptionPrintState.timeZone;
        const prescription = prescriptionsResult.items.find(
            (item) => item.id === prescriptionId);

        if (!prescription) {
            throw new Error('Prescription not found.');
        }

        const record = recordsResult.items.find(
            (item) => item.id === prescription.medicalRecordId);

        document.getElementById('print-patient').textContent = patient.fullName || '—';
        document.getElementById('print-doctor').textContent = prescription.doctorName || '—';
        document.getElementById('print-date').textContent =
            formatDateInZone(record?.visitDate || prescription.createdAt, prescriptionPrintState.timeZone);
        document.getElementById('print-diagnosis').textContent = record?.diagnosis || '—';
        renderPrescriptionItems(prescription.items || []);

        document.getElementById('print-back').href =
            `/pages/patient-history.html?patientId=${encodeURIComponent(patientId)}`;

        view.hidden = false;
        setMessage('print-message', '', '');
    } catch (error) {
        setMessage('print-message', error.message, 'error');
    }
}

document.getElementById('print-button')?.addEventListener('click', () => window.print());
document.addEventListener('DOMContentLoaded', initPrescriptionPrintPage);
