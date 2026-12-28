const reportState = {
    timeZone: 'Asia/Kolkata',
    role: '',
    selectedPatientId: '',
    selectedPatientLabel: '',
    reports: [],
    releasing: null,
    pending: [],
    pendingPage: 1,
    pendingPageSize: 20,
    pendingTotal: 0
};

async function fetchAllAppointmentsForDate(date) {
    const all = [];
    for (let page = 1; page <= 20; page++) {
        const result = await api.get(
            `/appointments?date=${encodeURIComponent(date)}&page=${page}&pageSize=50`);
        const items = result.items || [];
        all.push(...items);
        if (items.length < 50 || all.length >= result.total) {
            break;
        }
    }
    return all;
}

async function loadReport() {
    const date = document.getElementById('report-date').value;
    if (!date) {
        setMessage('report-message', 'Choose a date.', 'error');
        return;
    }

    setMessage('report-message', 'Loading report...', 'loading');
    const table = document.getElementById('report-table');

    try {
        const [departmentsResult, doctorsResult, appointments] = await Promise.all([
            api.get('/departments?page=1&pageSize=50'),
            api.get('/doctors?page=1&pageSize=50'),
            fetchAllAppointmentsForDate(date)
        ]);

        const doctorDept = new Map();
        (doctorsResult.items || []).forEach((doctor) => {
            doctorDept.set(doctor.id, doctor.departmentName || doctor.departmentCode || 'Unknown');
        });

        const groups = new Map();
        (departmentsResult.items || []).forEach((department) => {
            groups.set(department.name, {
                name: department.name,
                date,
                total: 0,
                completed: 0,
                cancelled: 0,
                noshow: 0
            });
        });

        appointments.forEach((appointment) => {
            const deptName = doctorDept.get(appointment.doctorId) || 'Unknown';
            if (!groups.has(deptName)) {
                groups.set(deptName, {
                    name: deptName, date, total: 0, completed: 0, cancelled: 0, noshow: 0
                });
            }
            const group = groups.get(deptName);
            group.total += 1;
            if (appointment.status === 'Completed') group.completed += 1;
            if (appointment.status === 'Cancelled') group.cancelled += 1;
            if (appointment.status === 'NoShow') group.noshow += 1;
        });

        const rows = [...groups.values()]
            .filter((group) => group.total > 0)
            .sort((a, b) => b.total - a.total || a.name.localeCompare(b.name));

        const body = document.getElementById('report-rows');
        body.replaceChildren();

        const totalCount = rows.reduce((sum, row) => sum + row.total, 0);
        document.getElementById('report-total').textContent = String(totalCount);
        document.getElementById('report-title').textContent =
            `Department summary · ${formatDate(date)}`;

        if (rows.length === 0) {
            table.hidden = true;
            document.getElementById('report-empty').hidden = false;
            document.getElementById('report-empty').textContent = 'No appointments on this date.';
            setMessage('report-message', '', '');
            return;
        }

        document.getElementById('report-empty').hidden = true;
        table.hidden = false;

        rows.forEach((group) => {
            const tr = document.createElement('tr');
            const dateText = new Intl.DateTimeFormat('en-GB', {
                day: '2-digit', month: '2-digit', year: 'numeric', timeZone: 'UTC'
            }).format(new Date(`${group.date}T00:00:00Z`));
            [
                group.name,
                dateText,
                String(group.total),
                String(group.completed),
                String(group.cancelled),
                String(group.noshow)
            ].forEach((text) => {
                const td = document.createElement('td');
                td.textContent = text;
                tr.append(td);
            });
            body.append(tr);
        });

        setMessage('report-message', '', '');
    } catch (error) {
        setMessage('report-message', error.message, 'error');
    }
}

async function initAdminReports() {
    document.getElementById('admin-reports').hidden = false;
    document.getElementById('reports-title').textContent = 'Reports';
    document.getElementById('reports-subtitle').textContent = 'Appointments per department per day.';

    try {
        const config = await api.get('/config/clinic');
        reportState.timeZone = config.timeZone || reportState.timeZone;
    } catch {
        // default timezone
    }

    const dateInput = document.getElementById('report-date');
    dateInput.value = dateValueInZone(new Date(), reportState.timeZone);
    document.getElementById('load-report').addEventListener('click', loadReport);
    dateInput.addEventListener('change', loadReport);
    await loadReport();
}

function labCell(text) {
    const td = document.createElement('td');
    td.textContent = text || '—';
    return td;
}

function pendingPatientLabel(order) {
    return order.uhid
        ? `UHID ${order.uhid} · ${order.patientId}`
        : `Patient ${order.patientId}`;
}

function renderPendingRows(items, result) {
    const table = document.getElementById('lab-pending-table');
    const body = document.getElementById('lab-pending-rows');
    const empty = document.getElementById('lab-pending-empty');
    const pager = document.getElementById('lab-pending-pager');
    body.replaceChildren();

    const total = Number(result.total ?? items.length);
    const page = Number(result.page || reportState.pendingPage);
    const pageSize = Number(result.pageSize || reportState.pendingPageSize);
    reportState.pendingPage = page;
    reportState.pendingTotal = total;
    reportState.pending = items;
    document.getElementById('lab-pending-count').textContent = String(total);

    const totalPages = Math.max(1, Math.ceil(total / pageSize));
    document.getElementById('lab-pending-page').textContent = `Page ${page} of ${totalPages}`;
    document.getElementById('lab-pending-prev').disabled = page <= 1;
    document.getElementById('lab-pending-next').disabled = page >= totalPages;

    if (items.length === 0) {
        table.hidden = true;
        empty.hidden = false;
        empty.textContent = total === 0
            ? 'No pending investigations.'
            : 'No pending investigations on this page.';
        pager.hidden = totalPages <= 1;
        return;
    }

    empty.hidden = true;
    table.hidden = false;
    pager.hidden = totalPages <= 1;

    items.forEach((order) => {
        const row = document.createElement('tr');

        const patientCell = document.createElement('td');
        const patientName = document.createElement('strong');
        patientName.textContent = order.uhid ? `UHID ${order.uhid}` : 'Patient record';
        const patientId = document.createElement('span');
        patientId.className = 'muted';
        patientId.textContent = ` · ${order.patientId}`;
        patientCell.append(patientName, patientId);

        const requested = order.createdAt
            ? `${formatDateInZone(order.createdAt, reportState.timeZone)} ${formatTimeInZone(order.createdAt, reportState.timeZone)}`
            : '—';

        const actionCell = document.createElement('td');
        actionCell.className = 'actions';
        const open = document.createElement('button');
        open.type = 'button';
        open.className = 'button secondary';
        open.textContent = 'Open patient reports';
        open.addEventListener('click', () => selectPendingOrder(order));
        actionCell.append(open);

        row.append(labCell(order.name), patientCell, labCell(requested), actionCell);
        body.append(row);
    });
}

async function loadPendingReports() {
    setMessage('lab-pending-message', 'Loading pending investigations...', 'loading');

    try {
        const result = await api.get(
            `/reports/pending?page=${reportState.pendingPage}&pageSize=${reportState.pendingPageSize}`);
        const items = result.items || [];
        const total = Number(result.total ?? items.length);

        if (items.length === 0 && reportState.pendingPage > 1 && total > 0) {
            reportState.pendingPage -= 1;
            return loadPendingReports();
        }

        renderPendingRows(items, result);
        setMessage('lab-pending-message', '', '');
    } catch (error) {
        document.getElementById('lab-pending-table').hidden = true;
        document.getElementById('lab-pending-pager').hidden = true;
        document.getElementById('lab-pending-empty').hidden = true;
        setMessage('lab-pending-message', error.message, 'error');
    }
}

function selectPendingOrder(order) {
    reportState.selectedPatientId = order.patientId;
    reportState.selectedPatientLabel = pendingPatientLabel(order);
    document.getElementById('lab-patient-id').value = order.patientId;
    document.getElementById('lab-selected-patient').textContent =
        `Selected patient: ${reportState.selectedPatientLabel}`;
    loadLabReports();
}

function openReleasePanel(report) {
    reportState.releasing = report;
    document.getElementById('release-title').textContent = `Release ${report.name}`;
    document.getElementById('release-summary').textContent =
        `Patient: ${reportState.selectedPatientLabel || reportState.selectedPatientId}`;
    document.getElementById('release-result').value = report.result || '';
    showFormError('release-error', '');
    document.getElementById('release-panel').hidden = false;
    document.getElementById('release-panel').scrollIntoView({ behavior: 'smooth', block: 'nearest' });
    document.getElementById('release-result').focus();
}

function closeReleasePanel() {
    reportState.releasing = null;
    document.getElementById('release-panel').hidden = true;
    document.getElementById('release-result').value = '';
    showFormError('release-error', '');
}

async function confirmRelease() {
    const report = reportState.releasing;
    if (!report) return;

    const result = document.getElementById('release-result').value.trim();
    if (!result) {
        showFormError('release-error', 'Enter the actual laboratory result before releasing.');
        return;
    }

    const button = document.getElementById('confirm-release');
    showFormError('release-error', '');
    setBusy(button, true, 'Releasing...');

    try {
        const updated = await api.put(
            `/reports/${encodeURIComponent(report.id)}/release`,
            { result });
        closeReleasePanel();
        showToast(`${updated.name} result released.`);
        await Promise.all([loadLabReports(), loadPendingReports()]);
        setMessage('lab-reports-message', `${updated.name} result released.`, 'success');
    } catch (error) {
        showFormError('release-error', error.message);
        if (error.status === 404 || error.status === 409) {
            await Promise.all([loadLabReports(), loadPendingReports()]);
        }
    } finally {
        setBusy(button, false);
    }
}

function renderLabReports(reports) {
    const table = document.getElementById('lab-table');
    const empty = document.getElementById('lab-empty');
    const body = document.getElementById('lab-rows');
    body.replaceChildren();
    reportState.reports = reports;
    document.getElementById('lab-reports-count').textContent = String(reports.length);
    document.getElementById('lab-reports-title').textContent = reportState.selectedPatientId
        ? `Patient reports · ${reportState.selectedPatientLabel}`
        : 'Patient reports';

    if (reports.length === 0) {
        table.hidden = true;
        empty.hidden = false;
        empty.textContent = 'No investigations for this patient.';
        return;
    }

    empty.hidden = true;
    table.hidden = false;

    reports.forEach((report) => {
        const row = document.createElement('tr');

        const nameCell = labCell(report.name);
        const statusCell = document.createElement('td');
        const badge = document.createElement('span');
        badge.className = `status-badge status-${report.status === 'Released' ? 'completed' : 'scheduled'}`;
        badge.textContent = report.status || 'Pending';
        statusCell.append(badge);
        const resultCell = labCell(report.result || '—');
        resultCell.className = 'report-result-cell';
        const releasedCell = labCell(report.releasedAt ? formatDate(report.releasedAt) : '—');
        const actionCell = document.createElement('td');
        actionCell.className = 'actions';

        if (report.status === 'Pending') {
            const release = document.createElement('button');
            release.type = 'button';
            release.className = 'button';
            release.textContent = 'Release result';
            release.addEventListener('click', () => openReleasePanel(report));
            actionCell.append(release);
        } else {
            actionCell.textContent = 'Released';
        }

        row.append(nameCell, statusCell, resultCell, releasedCell, actionCell);
        body.append(row);
    });
}

async function loadLabReports() {
    const patientId = document.getElementById('lab-patient-id').value.trim()
        || reportState.selectedPatientId;
    if (!patientId) {
        setMessage('lab-reports-message', 'Choose a pending investigation or enter a patient record ID.', 'error');
        return;
    }

    closeReleasePanel();
    if (patientId !== reportState.selectedPatientId) {
        reportState.selectedPatientLabel = `Patient ${patientId}`;
    }
    reportState.selectedPatientId = patientId;
    reportState.selectedPatientLabel = reportState.selectedPatientLabel || `Patient ${patientId}`;
    document.getElementById('lab-selected-patient').textContent =
        `Selected patient: ${reportState.selectedPatientLabel}`;
    setMessage('lab-reports-message', 'Loading reports…', 'loading');

    try {
        const reports = await api.get(`/patients/${encodeURIComponent(patientId)}/reports`);
        renderLabReports(reports || []);
        setMessage('lab-reports-message', '', '');
    } catch (error) {
        document.getElementById('lab-table').hidden = true;
        document.getElementById('lab-empty').hidden = true;
        setMessage('lab-reports-message', error.message, 'error');
    }
}

function initLabReports() {
    document.getElementById('lab-reports').hidden = false;
    document.getElementById('reports-title').textContent = 'Laboratory reports';
    document.getElementById('reports-subtitle').textContent =
        'Review pending investigations and publish actual results.';

    document.getElementById('lab-pending-refresh').addEventListener('click', loadPendingReports);
    document.getElementById('lab-pending-prev').addEventListener('click', () => {
        if (reportState.pendingPage > 1) {
            reportState.pendingPage -= 1;
            loadPendingReports();
        }
    });
    document.getElementById('lab-pending-next').addEventListener('click', () => {
        const totalPages = Math.max(
            1,
            Math.ceil(reportState.pendingTotal / reportState.pendingPageSize));
        if (reportState.pendingPage < totalPages) {
            reportState.pendingPage += 1;
            loadPendingReports();
        }
    });

    document.getElementById('lab-patient-form').addEventListener('submit', (event) => {
        event.preventDefault();
        const patientId = document.getElementById('lab-patient-id').value.trim();
        if (patientId) {
            if (patientId !== reportState.selectedPatientId) {
                reportState.selectedPatientLabel = `Patient ${patientId}`;
            }
            loadLabReports();
        } else {
            setMessage('lab-reports-message', 'Enter a patient record ID from the investigation order.', 'error');
        }
    });

    document.getElementById('confirm-release').addEventListener('click', confirmRelease);
    document.getElementById('cancel-release').addEventListener('click', closeReleasePanel);

    loadPendingReports();
}

async function initReportsPage() {
    if (!(await requireAuth())) return;
    const user = getStoredUser();

    if (user?.role === 'Admin') {
        await initAdminReports();
        return;
    }

    if (user?.role === 'LabTechnician') {
        initLabReports();
        return;
    }

    if (user?.role === 'Doctor') {
        setMessage('report-message', 'Open a patient from Patients or a completed visit to view reports.', 'error');
        return;
    }

    document.getElementById('reports-unavailable').hidden = false;
    document.getElementById('reports-unavailable-text').textContent =
        user?.role === 'Pharmacist'
            ? 'Pharmacist accounts can sign in, but no pharmacy or report workflow is authorized in this API. Contact an administrator.'
            : 'This account role has no report workflow in this application.';
}

document.addEventListener('DOMContentLoaded', initReportsPage);
