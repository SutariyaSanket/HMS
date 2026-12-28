const DONUT_RADIUS = 76;
const DONUT_CIRCUMFERENCE = 2 * Math.PI * DONUT_RADIUS;

const TILE_ICONS = {
    patients: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2"/><circle cx="9" cy="7" r="4"/><path d="M23 21v-2a4 4 0 0 0-3-3.87"/><path d="M16 3.13a4 4 0 0 1 0 7.75"/></svg>',
    doctors: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4.8 2.3A.3.3 0 1 0 5 2H4a2 2 0 0 0-2 2v5a6 6 0 0 0 6 6v0a6 6 0 0 0 6-6V4a2 2 0 0 0-2-2h-1a.2.2 0 1 0 .3.3"/><path d="M8 15v1a6 6 0 0 0 6 6v0a6 6 0 0 0 6-6v-4"/><circle cx="20" cy="10" r="2"/></svg>',
    appointments: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="3" y="4" width="18" height="18" rx="2"/><line x1="16" y1="2" x2="16" y2="6"/><line x1="8" y1="2" x2="8" y2="6"/><line x1="3" y1="10" x2="21" y2="10"/></svg>',
    revenue: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M6 3h12"/><path d="M6 8h12"/><path d="m6 13 8.5 8"/><path d="M6 13h3a4 4 0 0 0 0-8"/></svg>',
    today: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="10"/><polyline points="12 6 12 12 16 14"/></svg>',
    completed: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M22 11.08V12a10 10 0 1 1-5.93-9.14"/><polyline points="22 4 12 14.01 9 11.01"/></svg>',
    upcoming: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="3" y="4" width="18" height="18" rx="2"/><line x1="16" y1="2" x2="16" y2="6"/><line x1="8" y1="2" x2="8" y2="6"/><path d="M8 14h8"/><path d="M8 18h5"/></svg>'
};

function formatFullClinicDate(timeZone) {
    try {
        return new Intl.DateTimeFormat('en-GB', {
            timeZone,
            weekday: 'long',
            day: 'numeric',
            month: 'long',
            year: 'numeric'
        }).format(new Date());
    } catch {
        return new Date().toLocaleDateString();
    }
}

function renderHeaderDate(timeZone) {
    const dateEl = document.getElementById('current-date');
    dateEl.innerHTML =
        '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">' +
        '<rect x="3" y="4" width="18" height="18" rx="2"/>' +
        '<line x1="16" y1="2" x2="16" y2="6"/><line x1="8" y1="2" x2="8" y2="6"/><line x1="3" y1="10" x2="21" y2="10"/>' +
        '</svg>';
    const textSpan = document.createElement('span');
    textSpan.textContent = formatFullClinicDate(timeZone);
    dateEl.append(textSpan);

    const tzEl = document.getElementById('clinic-timezone');
    if (tzEl) {
        tzEl.textContent = timeZone;
    }
}

function createStatTile(iconKey, label, value) {
    const tile = document.createElement('div');
    tile.className = 'stat-tile';

    const icon = document.createElement('div');
    icon.className = `stat-tile-icon ${iconKey}`;
    icon.innerHTML = TILE_ICONS[iconKey] || TILE_ICONS.appointments;

    const content = document.createElement('div');
    content.className = 'stat-tile-content';

    const labelEl = document.createElement('p');
    labelEl.className = 'stat-tile-label';
    labelEl.textContent = label;

    const valueEl = document.createElement('p');
    valueEl.className = 'stat-tile-value';
    valueEl.textContent = value;

    content.append(labelEl, valueEl);
    tile.append(icon, content);
    return tile;
}

function renderOverview(role, summary, completedToday) {
    const loading = document.getElementById('overview-loading');
    const errorEl = document.getElementById('overview-error');
    const emptyEl = document.getElementById('overview-empty');
    const contentEl = document.getElementById('overview-content');
    const tilesEl = document.getElementById('stat-tiles');

    loading.hidden = true;
    errorEl.hidden = true;

    const totalToday = Number(summary.todayAppointments) || 0;
    const completed = typeof completedToday === 'number' ? completedToday : 0;
    const pct = totalToday > 0 ? Math.min(100, Math.round((completed / totalToday) * 100)) : 0;

    const progressBar = document.getElementById('progress-bar');
    const progressFill = document.getElementById('progress-fill');
    const progressText = document.getElementById('progress-text');

    progressFill.style.width = `${pct}%`;
    progressBar.setAttribute('aria-valuenow', String(pct));
    progressText.textContent = typeof completedToday === 'number'
        ? `${completed} / ${totalToday} (${pct}%)`
        : `0 / ${totalToday}`;

    tilesEl.replaceChildren();

    let hasData = false;

    if (role === 'Admin') {
        const statusValues = Object.values(summary.appointmentsByStatus || {});
        hasData = summary.totalPatients > 0
            || summary.totalDoctors > 0
            || totalToday > 0
            || Number(summary.monthlyRevenue) > 0
            || statusValues.some((count) => count > 0);

        tilesEl.append(
            createStatTile('patients', 'Total Patients', String(summary.totalPatients)),
            createStatTile('doctors', 'Total Doctors', String(summary.totalDoctors)),
            createStatTile('appointments', "Today's Appointments", String(totalToday)),
            createStatTile('revenue', 'Month Revenue', formatAmount(summary.monthlyRevenue))
        );
    } else {
        const upcoming = Number(summary.upcomingAppointments) || 0;
        hasData = totalToday > 0 || upcoming > 0 || completed > 0;

        const completedDisplay = typeof completedToday === 'number' ? String(completedToday) : '—';
        tilesEl.append(
            createStatTile('today', "Today's Appointments", String(totalToday)),
            createStatTile('completed', 'Completed Today', completedDisplay),
            createStatTile('upcoming', 'Upcoming', String(upcoming))
        );
    }

    if (!hasData) {
        document.getElementById('overview-empty-text').textContent = role === 'Admin'
            ? 'No hospital data recorded yet.'
            : 'No appointments today or upcoming.';
        emptyEl.hidden = false;
        contentEl.hidden = true;
    } else {
        emptyEl.hidden = true;
        contentEl.hidden = false;
    }
}

function createOperationTile(label, value, href, detail) {
    const tile = document.createElement('a');
    tile.className = 'stat-tile metric-link';
    tile.href = href;

    const labelEl = document.createElement('p');
    labelEl.className = 'stat-tile-label';
    labelEl.textContent = label;

    const valueEl = document.createElement('p');
    valueEl.className = 'stat-tile-value';
    valueEl.textContent = value;

    tile.append(labelEl, valueEl);

    if (detail) {
        const detailEl = document.createElement('p');
        detailEl.className = 'metric-detail muted';
        detailEl.textContent = detail;
        tile.append(detailEl);
    }

    return tile;
}

function renderOperations(operations) {
    document.getElementById('operations-loading').hidden = true;
    document.getElementById('operations-error').hidden = true;

    const tiles = document.getElementById('operations-tiles');
    const empty = document.getElementById('operations-empty');
    const date = operations.date || document.getElementById('operations-date').value;
    const encodedDate = encodeURIComponent(date);
    const count = (key) => String(Number(operations[key]) || 0);

    const values = [
        count('bookings'), count('waiting'), count('inConsultation'),
        count('completed'), count('cancellations'), count('noShows'),
        Number(operations.collected) || 0, Number(operations.outstanding) || 0
    ];

    document.getElementById('operations-basis').textContent =
        `Visits are counted for ${date}. Collections use the payment date and outstanding balances use the bill date.`;

    if (values.every((value) => Number(value) === 0)) {
        tiles.hidden = true;
        empty.hidden = false;
        return;
    }

    empty.hidden = true;
    tiles.replaceChildren();
    tiles.append(
        createOperationTile('Bookings', count('bookings'),
            `/pages/appointments.html?date=${encodedDate}`),
        createOperationTile('Waiting patients', count('waiting'),
            `/pages/appointments.html?date=${encodedDate}&status=CheckedIn`),
        createOperationTile('In consultation', count('inConsultation'),
            `/pages/appointments.html?date=${encodedDate}&status=InConsultation`),
        createOperationTile('Completed visits', count('completed'),
            `/pages/appointments.html?date=${encodedDate}&status=Completed`),
        createOperationTile('Cancellations', count('cancellations'),
            `/pages/appointments.html?date=${encodedDate}&status=Cancelled`),
        createOperationTile('No-shows', count('noShows'),
            `/pages/appointments.html?date=${encodedDate}&status=NoShow`),
        createOperationTile('Payments collected', formatAmount(operations.collected),
            `/pages/invoices.html?status=Paid&paidDate=${encodedDate}`, 'Paid on this date'),
        createOperationTile('Outstanding balances', formatAmount(operations.outstanding),
            `/pages/invoices.html?status=Unpaid&date=${encodedDate}`, 'Billed on this date')
    );
    tiles.hidden = false;
}

let operationsVersion = 0;
async function loadClinics(query, version) {
    const body = document.getElementById('clinic-rows');
    const detail = document.getElementById('clinic-times');
    const table = document.getElementById('clinic-table');
    table.hidden = detail.hidden = true;
    body.replaceChildren();
    setMessage('clinics-state','Checking queues and appointment capacity…','loading');
    try {
        const { date, clinics } = await api.get('/dashboard/clinics'+query);
        if (version !== operationsVersion) return;
        for (const clinic of clinics) {
            const row = body.insertRow();
            const label = [clinic.doctor,clinic.department].filter(Boolean).join(' · ');
            row.insertCell().textContent = label;
            const countCell = (count, description, filter) => {
                const cell = row.insertCell();
                if (!count) {
                    cell.textContent = '0';
                    return;
                }
                const link = document.createElement(filter ? 'a' : 'button');
                link.textContent = String(count);
                link.className = 'clinic-count';
                link.setAttribute('aria-label', count+' '+description+' · '+label);
                if (filter) {
                    link.href = '/pages/appointments.html?' + new URLSearchParams({date,doctorId:clinic.doctorId,...filter});
                } else {
                    link.type = 'button';
                    link.setAttribute('aria-controls','clinic-times');
                    link.addEventListener('click', () => {
                        const title = document.createElement('h4');
                        title.textContent = label+' · '+date;
                        const note = document.createElement('p');
                        note.textContent = 'Open places · '+count+'. Available starting times may share session capacity.';
                        const times = document.createElement('div');
                        times.className = 'actions-row';
                        for (const start of clinic.times) {
                            const time = document.createElement('a');
                            time.className = 'button secondary';
                            time.href = '/pages/book-appointment.html?'+new URLSearchParams({doctorId:clinic.doctorId,date,start});
                            time.textContent = formatTimeInZone(start,operationsZone);
                            times.append(time);
                        }
                        detail.replaceChildren(title,note,times);
                        detail.hidden = false;
                        detail.focus();
                    });
                }
                cell.append(link);
            };
            countCell(clinic.waiting,'checked in',{status:'CheckedIn'});
            countCell(clinic.openings,'open places');
            countCell(clinic.review,'needing review',{needsReschedule:'true'});
        }
        table.hidden = !clinics.length;
        setMessage('clinics-state', clinics.length ? '' : 'No waiting patients, open places or schedule changes for this day.', 'empty');
    } catch (error) {
        if (version === operationsVersion) setMessage('clinics-state','Could not load clinics. Select Show day to retry.', 'error');
    }
}

let operationsZone = 'Asia/Kolkata';
async function loadOperations() {
    const version = ++operationsVersion;
    const date = document.getElementById('operations-date').value;
    document.getElementById('operations-loading').hidden = false;
    document.getElementById('operations-error').hidden = true;
    document.getElementById('operations-empty').hidden = true;
    document.getElementById('operations-tiles').hidden = true;

    try {
        const query = date ? `?date=${encodeURIComponent(date)}` : '';
        loadClinics(query, version);
        const operations = await api.get(`/dashboard/operations${query}`);
        if (version === operationsVersion) renderOperations(operations);
    } catch (error) {
        if (version !== operationsVersion) return;
        document.getElementById('operations-loading').hidden = true;
        const errorEl = document.getElementById('operations-error');
        errorEl.textContent = error.message;
        errorEl.hidden = false;
    }
}

function renderOverviewError(message) {
    document.getElementById('overview-loading').hidden = true;
    document.getElementById('overview-empty').hidden = true;
    document.getElementById('overview-content').hidden = true;
    const errorEl = document.getElementById('overview-error');
    errorEl.textContent = message;
    errorEl.hidden = false;
}

function renderDonut(statusCounts) {
    document.getElementById('donut-loading').hidden = true;
    document.getElementById('donut-error').hidden = true;

    const emptyEl = document.getElementById('donut-empty');
    const bodyEl = document.getElementById('donut-body');
    const legendEl = document.getElementById('donut-legend');

    const segments = [
        { key: 'Completed', id: 'donut-completed', cls: 'completed' },
        { key: 'Scheduled', id: 'donut-scheduled', cls: 'scheduled' },
        { key: 'NoShow', id: 'donut-noshow', cls: 'noshow' },
        { key: 'Cancelled', id: 'donut-cancelled', cls: 'cancelled' }
    ];

    const counts = segments.map((seg) => ({
        ...seg,
        count: Number((statusCounts || {})[seg.key]) || 0
    }));

    const total = counts.reduce((sum, seg) => sum + seg.count, 0);
    document.getElementById('donut-total').textContent = String(total);

    if (total === 0) {
        bodyEl.hidden = true;
        emptyEl.hidden = false;
        return;
    }

    emptyEl.hidden = true;
    bodyEl.hidden = false;

    let offset = 0;
    counts.forEach((seg) => {
        const circle = document.getElementById(seg.id);
        const arcLength = (seg.count / total) * DONUT_CIRCUMFERENCE;
        circle.setAttribute('stroke-dasharray', `${arcLength.toFixed(2)} ${DONUT_CIRCUMFERENCE.toFixed(2)}`);
        circle.setAttribute('stroke-dashoffset', (-offset).toFixed(2));
        offset += arcLength;
    });

    legendEl.replaceChildren();
    counts.forEach((seg) => {
        const item = document.createElement('div');
        item.className = 'donut-legend-item';
        item.setAttribute('role', 'listitem');

        const left = document.createElement('span');
        left.className = 'donut-legend-left';

        const dot = document.createElement('span');
        dot.className = `donut-legend-color ${seg.cls}`;
        dot.setAttribute('aria-hidden', 'true');

        const label = document.createElement('span');
        label.className = 'donut-legend-label';
        label.textContent = seg.key;

        left.append(dot, label);

        const value = document.createElement('span');
        value.className = 'donut-legend-value';
        value.textContent = String(seg.count);

        item.append(left, value);
        legendEl.append(item);
    });
}

function renderDonutError(message) {
    document.getElementById('donut-loading').hidden = true;
    document.getElementById('donut-empty').hidden = true;
    document.getElementById('donut-body').hidden = true;
    const errorEl = document.getElementById('donut-error');
    errorEl.textContent = message;
    errorEl.hidden = false;
}

function getInitials(fullName) {
    const cleaned = (fullName || '')
        .replace(/^dr\.?\s+/i, '')
        .trim();

    if (!cleaned) {
        return 'DR';
    }

    const parts = cleaned.split(/\s+/).filter(Boolean);
    if (parts.length === 1) {
        return parts[0].slice(0, 2).toUpperCase();
    }

    return `${parts[0][0]}${parts[parts.length - 1][0]}`.toUpperCase();
}

function renderDoctorsList(result) {
    document.getElementById('doctors-loading').hidden = true;
    document.getElementById('doctors-error').hidden = true;

    const emptyEl = document.getElementById('doctors-empty');
    const listEl = document.getElementById('doctors-list');
    const countEl = document.getElementById('doctors-count');

    const items = result?.items || [];
    const total = Number(result?.total ?? items.length);
    countEl.textContent = String(total);

    if (items.length === 0) {
        listEl.hidden = true;
        emptyEl.hidden = false;
        return;
    }

    emptyEl.hidden = true;
    listEl.replaceChildren();

    items.forEach((doctor) => {
        const row = document.createElement('div');
        row.className = 'doctor-row';
        row.setAttribute('role', 'listitem');

        const avatar = document.createElement('div');
        avatar.className = 'doctor-avatar';
        avatar.setAttribute('aria-hidden', 'true');
        avatar.textContent = getInitials(doctor.fullName);

        const info = document.createElement('div');
        info.className = 'doctor-info';

        const name = document.createElement('p');
        name.className = 'doctor-name';
        name.textContent = doctor.fullName || 'Doctor';

        const dept = document.createElement('p');
        dept.className = 'doctor-dept';
        dept.textContent = doctor.departmentName || doctor.specialization || '—';

        info.append(name, dept);
        row.append(avatar, info);
        listEl.append(row);
    });

    listEl.hidden = false;
}

function renderDoctorsError(message) {
    document.getElementById('doctors-loading').hidden = true;
    document.getElementById('doctors-empty').hidden = true;
    document.getElementById('doctors-list').hidden = true;
    const errorEl = document.getElementById('doctors-error');
    errorEl.textContent = message;
    errorEl.hidden = false;
}

function renderAppointmentsList(result, timeZone) {
    document.getElementById('appointments-loading').hidden = true;
    document.getElementById('appointments-error').hidden = true;

    const emptyEl = document.getElementById('appointments-empty');
    const listEl = document.getElementById('appointments-list');
    const countEl = document.getElementById('appointments-count');

    const items = result?.items || [];
    const total = Number(result?.total ?? items.length);
    countEl.textContent = String(total);

    if (items.length === 0) {
        listEl.hidden = true;
        emptyEl.hidden = false;
        return;
    }

    emptyEl.hidden = true;
    listEl.replaceChildren();

    items.forEach((appointment) => {
        const row = document.createElement('div');
        row.className = 'appointment-row';
        row.setAttribute('role', 'listitem');

        const timeEl = document.createElement('span');
        timeEl.className = 'appointment-time';
        timeEl.textContent = formatTimeInZone(appointment.startTime, timeZone);

        const details = document.createElement('div');
        details.className = 'appointment-details';

        const patientEl = document.createElement('p');
        patientEl.className = 'appointment-patient';
        patientEl.textContent = appointment.patientName || 'Patient';

        const reasonEl = document.createElement('p');
        reasonEl.className = 'appointment-reason';
        reasonEl.textContent = appointment.reason || 'Consultation';

        details.append(patientEl, reasonEl);

        const chip = document.createElement('span');
        chip.className = `status-chip ${(appointment.status || '').toLowerCase()}`;
        chip.textContent = appointment.status || '—';

        row.append(timeEl, details, chip);
        listEl.append(row);
    });

    listEl.hidden = false;
}

function renderAppointmentsError(message) {
    document.getElementById('appointments-loading').hidden = true;
    document.getElementById('appointments-empty').hidden = true;
    document.getElementById('appointments-list').hidden = true;
    const errorEl = document.getElementById('appointments-error');
    errorEl.textContent = message;
    errorEl.hidden = false;
}

async function initDashboardPage() {
    if (!(await requireAuth())) {
        return;
    }

    const user = getStoredUser();

    if (!user || (user.role !== 'Admin' && user.role !== 'Doctor')) {
        setMessage('dashboard-message', 'You do not have access to the dashboard.', 'error');
        return;
    }

    const grid = document.getElementById('dashboard-grid');
    const subtitle = document.getElementById('dashboard-subtitle');
    const isAdmin = user.role === 'Admin';

    subtitle.textContent = isAdmin
        ? 'Manage patients, doctors, and clinic appointments from one place.'
        : 'Review your schedule and today\'s appointments at a glance.';

    grid.classList.toggle('is-doctor', !isAdmin);
    document.getElementById('donut-card').hidden = !isAdmin;
    document.getElementById('doctors-card').hidden = !isAdmin;
    grid.hidden = false;

    let timeZone = 'Asia/Kolkata';
    try {
        const config = await api.get('/config/clinic');
        if (config?.timeZone) {
            timeZone = config.timeZone;
        }
    } catch {
        // Fall back to default clinic timezone if config lookup fails
    }

    operationsZone = timeZone;
    renderHeaderDate(timeZone);
    const todayIso = dateValueInZone(new Date(), timeZone);

    const operationsCard = document.getElementById('operations-card');
    if (isAdmin) {
        operationsCard.hidden = false;
        const operationsDate = document.getElementById('operations-date');
        operationsDate.value = todayIso;
        document.getElementById('load-operations').addEventListener('click', loadOperations);
        operationsDate.addEventListener('change', loadOperations);
        loadOperations();
    }

    const summaryPromise = api.get('/dashboard/summary');
    const appointmentsPromise = api.getAll(
        `/appointments?date=${encodeURIComponent(todayIso)}`);
    const doctorsPromise = isAdmin
        ? api.get('/doctors?page=1&pageSize=8')
        : Promise.resolve(null);

    const [summaryResult, appointmentsResult, doctorsResult] = await Promise.allSettled([
        summaryPromise,
        appointmentsPromise,
        doctorsPromise
    ]);

    let completedToday = null;
    if (appointmentsResult.status === 'fulfilled') {
        const todayItems = appointmentsResult.value?.items || [];
        completedToday = todayItems.filter((item) => item.status === 'Completed').length;
        renderAppointmentsList(appointmentsResult.value, timeZone);
    } else {
        renderAppointmentsError(appointmentsResult.reason?.message || 'Failed to load appointments.');
    }

    if (summaryResult.status === 'fulfilled') {
        const summary = summaryResult.value;
        renderOverview(user.role, summary, completedToday);
        if (isAdmin) {
            renderDonut(summary.appointmentsByStatus);
        }
    } else {
        const message = summaryResult.reason?.message || 'Failed to load dashboard summary.';
        renderOverviewError(message);
        if (isAdmin) {
            renderDonutError(message);
        }
    }

    if (isAdmin) {
        if (doctorsResult.status === 'fulfilled') {
            renderDoctorsList(doctorsResult.value);
        } else {
            renderDoctorsError(doctorsResult.reason?.message || 'Failed to load doctors.');
        }
    }
}

document.addEventListener('DOMContentLoaded', initDashboardPage);
