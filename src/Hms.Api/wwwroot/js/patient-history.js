const historyState = {
    timeZone: 'Asia/Kolkata',
    role: '',
    patientId: null,
    patient: null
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
    list.replaceChildren();

    if (records.length === 0 && prescriptions.length === 0) {
        list.hidden = true;
        return false;
    }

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

    return true;
}

function summaryDoctorName(summary, appointment) {
    return appointment?.doctorName || summary.doctorName || summary.doctor || 'Doctor';
}

function buildSummaryText(summary, appointment) {
    const patient = historyState.patient;
    const lines = [
        'Sanjeevani Hospital',
        'Visit summary',
        '',
        `Patient: ${patient?.fullName || ''} (${patient?.uhid || ''})`,
        `Doctor: ${summaryDoctorName(summary, appointment)}`,
        `Signed: ${formatDateInZone(summary.signedAt, historyState.timeZone)} ` +
            `${formatTimeInZone(summary.signedAt, historyState.timeZone)}`,
        '',
        `Chief complaint: ${summary.chiefComplaint || '—'}`,
        `Findings: ${summary.findings || '—'}`,
        `Diagnosis: ${summary.diagnosis || '—'}`,
        `Advice / treatment plan: ${summary.advice || '—'}`,
        `Follow-up date: ${summary.followUpDate ? formatDateInZone(summary.followUpDate, historyState.timeZone) : '—'}`,
        '',
        'Medicines:'
    ];

    const items = summary.items || [];
    if (items.length === 0) {
        lines.push('- None');
    } else {
        items.forEach((item) => lines.push(`- ${formatMedicineItem(item)}`));
    }

    lines.push('', 'Investigations:');
    const investigations = summary.investigations || [];
    if (investigations.length === 0) {
        lines.push('- None');
    } else {
        investigations.forEach((name) => lines.push(`- ${name}`));
    }

    const amendments = summary.amendments || [];
    if (amendments.length > 0) {
        lines.push('', 'Amendments:');
        amendments.forEach((amendment) => {
            lines.push(
                `- ${formatDateInZone(amendment.createdAt, historyState.timeZone)}: ${amendment.text}`);
        });
    }

    return lines.join('\n');
}

function renderSignedSummaries(summaries) {
    const section = document.getElementById('summaries-section');
    const host = document.getElementById('summaries-list');
    host.replaceChildren();

    if (summaries.length === 0) {
        section.hidden = true;
        return;
    }

    setMessage('summaries-message', '', '');
    section.hidden = false;

    summaries.forEach(({ summary, appointment }) => {
        const entry = historyElement('article', 'card history-entry');
        entry.append(historyElement(
            'h2',
            '',
            `${summary.diagnosis || 'Visit summary'} · ${summaryDoctorName(summary, appointment)}`));
        entry.append(historyElement(
            'p',
            'history-meta',
            `Signed ${formatDateInZone(summary.signedAt, historyState.timeZone)} ` +
            `${formatTimeInZone(summary.signedAt, historyState.timeZone)}`));

        appendHistoryField(entry, 'Chief complaint', summary.chiefComplaint);
        appendHistoryField(entry, 'Findings', summary.findings);
        appendHistoryField(entry, 'Advice / treatment plan', summary.advice);
        if (summary.followUpDate) {
            appendHistoryField(
                entry,
                'Follow-up date',
                formatDateInZone(summary.followUpDate, historyState.timeZone));
        }

        const items = summary.items || [];
        if (items.length > 0) {
            entry.append(historyElement('h3', '', 'Medicines'));
            const list = historyElement('ul', 'medicine-list');
            items.forEach((item) => list.append(historyElement('li', '', formatMedicineItem(item))));
            entry.append(list);
        }

        const investigations = summary.investigations || [];
        if (investigations.length > 0) {
            entry.append(historyElement('h3', '', 'Investigations requested'));
            const list = historyElement('ul', 'medicine-list');
            investigations.forEach((name) => list.append(historyElement('li', '', name)));
            entry.append(list);
        }

        const amendments = summary.amendments || [];
        if (amendments.length > 0) {
            entry.append(historyElement('h3', '', 'Amendments'));
            const list = historyElement('ul', 'medicine-list');
            amendments.forEach((amendment) => {
                list.append(historyElement(
                    'li',
                    '',
                    `${formatDateInZone(amendment.createdAt, historyState.timeZone)} · ${amendment.text}`));
            });
            entry.append(list);
        }

        const print = historyElement('button', 'button secondary no-print', 'Print summary');
        print.type = 'button';
        print.addEventListener('click', () => {
            if (!printTextDocument('Visit summary', buildSummaryText(summary, appointment))) {
                showToast('Allow pop-ups to print this summary.', 'error');
            }
        });
        entry.append(print);
        host.append(entry);
    });
}

function renderReports(reports) {
    const section = document.getElementById('reports-section');
    const host = document.getElementById('reports-list');
    host.replaceChildren();

    const visible = historyState.role === 'Patient'
        ? reports.filter((report) => report.status === 'Released' && report.result)
        : reports;

    if (visible.length === 0) {
        section.hidden = true;
        return;
    }

    setMessage('reports-message', '', '');
    section.hidden = false;

    visible.forEach((report) => {
        const entry = historyElement('article', 'card history-entry');
        entry.append(historyElement('h2', '', report.name || 'Report'));
        const meta = report.status === 'Released'
            ? `Released ${formatDateInZone(report.releasedAt, historyState.timeZone)}`
            : 'Pending release';
        entry.append(historyElement('p', 'history-meta', meta));

        if (report.status === 'Released' && report.result) {
            entry.append(historyElement('pre', 'report-result', report.result));
            if (historyState.role === 'Patient') {
                const print = historyElement('button', 'button secondary no-print', 'Print report');
                print.type = 'button';
                print.addEventListener('click', () => {
                    const text = [
                        'Sanjeevani Hospital',
                        'Laboratory report',
                        '',
                        `Patient: ${historyState.patient?.fullName || ''} (${historyState.patient?.uhid || ''})`,
                        `Investigation: ${report.name || ''}`,
                        `Released: ${formatDateInZone(report.releasedAt, historyState.timeZone)}`,
                        '',
                        report.result
                    ].join('\n');
                    if (!printTextDocument('Laboratory report', text)) {
                        showToast('Allow pop-ups to print this report.', 'error');
                    }
                });
                entry.append(print);
            }
        } else {
            entry.append(historyElement('p', 'muted', 'Result not released yet.'));
        }

        host.append(entry);
    });
}

async function resolveHistoryPatient() {
    const role = getStoredUser()?.role;

    if (role === 'Patient') {
        const me = await api.get('/patients/me');
        return me;
    }

    const patientId = new URLSearchParams(window.location.search).get('patientId');

    if (!patientId) {
        throw new Error('Choose a patient to view their history.');
    }

    return api.get(`/patients/${encodeURIComponent(patientId)}`);
}

async function loadSignedSummaries(patientId, role) {
    if (!['Patient', 'Doctor'].includes(role)) {
        return { summaries: [], failed: false };
    }

    const appointments = await api.getAll(
        `/appointments?patientId=${encodeURIComponent(patientId)}`);
    const completed = (appointments.items || [])
        .filter((item) => item.hasSignedSummary)
        .sort((a, b) => new Date(b.startTime) - new Date(a.startTime))
        .slice(0, 30);

    const results = await Promise.allSettled(completed.map((appointment) =>
        api.get(`/appointments/${encodeURIComponent(appointment.id)}/summary`)
            .then((summary) => ({ summary, appointment }))));

    let failed = false;
    const summaries = [];
    results.forEach((result) => {
        if (result.status === 'fulfilled' && result.value?.summary?.signedAt) {
            summaries.push(result.value);
        } else if (result.status === 'rejected'
            && (result.reason?.status === 0 || (result.reason?.status || 0) >= 500)) {
            failed = true;
        }
    });

    return { summaries, failed };
}

async function loadReports(patientId, role) {
    if (!['Patient', 'Doctor'].includes(role)) {
        return { reports: [], failed: false, skipped: true };
    }

    try {
        const reports = await api.get(`/patients/${encodeURIComponent(patientId)}/reports`);
        return { reports: Array.isArray(reports) ? reports : [], failed: false };
    } catch (error) {
        if (error.status === 403 || error.status === 404) {
            return { reports: [], failed: false };
        }
        return { reports: [], failed: true, message: error.message };
    }
}

async function loadHistory() {
    const saved = new URLSearchParams(window.location.search).get('saved') === '1';
    setMessage('history-message', 'Loading medical history…', 'loading');
    document.getElementById('history-list').hidden = true;
    document.getElementById('history-empty').hidden = true;
    document.getElementById('summaries-section').hidden = true;
    document.getElementById('reports-section').hidden = true;

    try {
        const patient = await resolveHistoryPatient();
        historyState.patientId = patient.id;
        historyState.patient = patient;
        document.getElementById('history-title').textContent =
            historyState.role === 'Patient' ? 'My medical history' : 'Patient medical history';
        document.getElementById('history-patient').textContent =
            `${patient.fullName || ''}${patient.uhid ? ` · UHID ${patient.uhid}` : ''}`;

        const [config, recordsResult, prescriptionsResult, summariesResult, reportsResult] =
            await Promise.all([
                api.get('/config/clinic').catch(() => null),
                api.getAll(`/patients/${encodeURIComponent(patient.id)}/records`),
                api.getAll(`/patients/${encodeURIComponent(patient.id)}/prescriptions`),
                loadSignedSummaries(patient.id, historyState.role),
                loadReports(patient.id, historyState.role)
            ]);

        historyState.timeZone = config?.timeZone || historyState.timeZone;

        const hasTimeline = renderHistoryTimeline(
            recordsResult.items || [],
            prescriptionsResult.items || []);

        renderSignedSummaries(summariesResult.summaries || []);
        if (summariesResult.failed) {
            setMessage('summaries-message', 'Some released summaries could not be loaded.', 'error');
            document.getElementById('summaries-section').hidden = false;
        }

        if (reportsResult.failed) {
            setMessage('reports-message', reportsResult.message || 'Could not load reports.', 'error');
            document.getElementById('reports-section').hidden = false;
        } else {
            renderReports(reportsResult.reports || []);
        }

        const visibleReports = historyState.role === 'Patient'
            ? (reportsResult.reports || []).filter((report) => report.status === 'Released' && report.result)
            : (reportsResult.reports || []);

        if (!hasTimeline && (summariesResult.summaries || []).length === 0 && visibleReports.length === 0) {
            document.getElementById('history-empty').hidden = false;
        }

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

    if (!list || !(await requireAuth())) {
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
