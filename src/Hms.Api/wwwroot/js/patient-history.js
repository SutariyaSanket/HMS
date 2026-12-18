const historyState = {
    timeZone: 'Asia/Kolkata',
    role: '',
    patientId: null
};

function historyElement(tag, className, text) {
    const element = document.createElement(tag);

    if (className) {
        element.className = className;
    }

    if (text !== undefined) {
        element.textContent = text;
    }

    return element;
}

function appendHistoryField(container, label, value) {
    if (!value) {
        return;
    }

    const paragraph = historyElement('p', 'history-field');
    const labelElement = historyElement('strong', '', `${label}: `);
    paragraph.append(labelElement, document.createTextNode(value));
    container.append(paragraph);
}

function formatMedicineItem(item) {
    const parts = [
        item.medicineName || '—',
        item.dosage || '—',
        item.frequency || '—',
        `${item.durationDays} day${item.durationDays === 1 ? '' : 's'}`
    ];

    if (item.instructions) {
        parts.push(item.instructions);
    }

    return parts.join(' · ');
}

function renderPrescriptionBlock(prescription, includeDate) {
    const section = historyElement('section', 'history-prescription');
    const headingText = includeDate
        ? `Prescription · ${formatDateInZone(prescription.createdAt, historyState.timeZone)}`
        : 'Prescription';
    section.append(historyElement('h3', '', headingText));

    const list = historyElement('ul', 'medicine-list');
    const items = prescription.items || [];

    if (items.length === 0) {
        list.append(historyElement('li', 'muted', 'No medicines listed.'));
    } else {
        items.forEach((item) => {
            list.append(historyElement('li', '', formatMedicineItem(item)));
        });
    }

    section.append(list);

    const print = historyElement('a', 'button secondary no-print', 'Print prescription');
    print.href = `/pages/prescription-print.html?patientId=${encodeURIComponent(historyState.patientId)}` +
        `&prescriptionId=${encodeURIComponent(prescription.id)}`;
    section.append(print);

    return section;
}

function renderHistoryTimeline(records, prescriptions) {
    const list = document.getElementById('history-list');
    const empty = document.getElementById('history-empty');
    list.replaceChildren();

    if (records.length === 0 && prescriptions.length === 0) {
        list.hidden = true;
        empty.hidden = false;
        return;
    }

    empty.hidden = true;
    list.hidden = false;

    const prescriptionsByRecord = new Map();
    const recordIds = new Set(records.map((record) => record.id));

    prescriptions.forEach((prescription) => {
        if (!prescriptionsByRecord.has(prescription.medicalRecordId)) {
            prescriptionsByRecord.set(prescription.medicalRecordId, []);
        }

        prescriptionsByRecord.get(prescription.medicalRecordId).push(prescription);
    });

    records.forEach((record) => {
        const entry = historyElement('article', 'card history-entry');
        entry.append(historyElement('h2', '', record.diagnosis || '—'));

        const visitDate = formatDateInZone(record.visitDate, historyState.timeZone);
        const visitTime = formatTimeInZone(record.visitDate, historyState.timeZone);
        const metaParts = [`${visitDate} · ${visitTime}`];

        if (record.doctorName) {
            metaParts.push(record.doctorName);
        }

        entry.append(historyElement('p', 'history-meta', metaParts.join(' · ')));
        appendHistoryField(entry, 'Symptoms', record.symptoms);
        appendHistoryField(entry, 'Notes', record.notes);

        const linked = prescriptionsByRecord.get(record.id) || [];
        linked.forEach((prescription) => {
            entry.append(renderPrescriptionBlock(prescription, false));
        });

        list.append(entry);
    });

    prescriptions
        .filter((prescription) => !recordIds.has(prescription.medicalRecordId))
        .forEach((prescription) => {
            const entry = historyElement('article', 'card history-entry');
            entry.append(renderPrescriptionBlock(prescription, true));
            list.append(entry);
        });
}

async function resolveHistoryPatient() {
    const role = getStoredUser()?.role;

    if (role === 'Patient') {
        const me = await api.get('/patients/me');
        return { id: me.id, fullName: me.fullName };
    }

    const patientId = new URLSearchParams(window.location.search).get('patientId');

    if (!patientId) {
        throw new Error('Choose a patient to view their history.');
    }

    const patient = await api.get(`/patients/${encodeURIComponent(patientId)}`);
    return { id: patient.id, fullName: patient.fullName };
}

async function loadHistory() {
    const saved = new URLSearchParams(window.location.search).get('saved') === '1';
    setMessage('history-message', 'Loading medical history…', 'loading');
    document.getElementById('history-list').hidden = true;
    document.getElementById('history-empty').hidden = true;

    try {
        const patient = await resolveHistoryPatient();
        historyState.patientId = patient.id;
        document.getElementById('history-title').textContent =
            historyState.role === 'Patient' ? 'My medical history' : 'Patient medical history';
        document.getElementById('history-patient').textContent = patient.fullName || '';

        const [config, recordsResult, prescriptionsResult] = await Promise.all([
            api.get('/config/clinic'),
            api.get(`/patients/${encodeURIComponent(patient.id)}/records?page=1&pageSize=100`),
            api.get(`/patients/${encodeURIComponent(patient.id)}/prescriptions?page=1&pageSize=100`)
        ]);

        historyState.timeZone = config.timeZone || historyState.timeZone;
        renderHistoryTimeline(recordsResult.items, prescriptionsResult.items);
        setMessage(
            'history-message',
            saved ? 'Medical record saved.' : '',
            saved ? 'success' : '');
    } catch (error) {
        setMessage('history-message', error.message, 'error');
    }
}

async function initPatientHistoryPage() {
    const list = document.getElementById('history-list');

    if (!list || !requireAuth()) {
        return;
    }

    const role = getStoredUser()?.role;
    const allowed = ['Patient', 'Doctor', 'Admin'];

    if (!allowed.includes(role)) {
        setMessage('history-message', 'You do not have access to medical history.', 'error');
        return;
    }

    historyState.role = role;
    await loadHistory();
}

window.addEventListener('pageshow', (event) => {
    if (event.persisted && historyState.role) {
        loadHistory();
    }
});

document.addEventListener('DOMContentLoaded', initPatientHistoryPage);
