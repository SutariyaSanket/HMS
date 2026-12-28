const patientDashboardState = {
    timeZone: 'Asia/Kolkata',
    patient: null,
    appointments: [],
    invoices: []
};

function pdElement(tag, className, text) {
    const element = document.createElement(tag);
    if (className) element.className = className;
    if (text !== undefined) element.textContent = text;
    return element;
}

function pdIsUpcoming(appointment) {
    if (!['Scheduled', 'Rescheduled', 'CheckedIn', 'InConsultation'].includes(appointment.status)) {
        return false;
    }
    const start = new Date(appointment.startTime).getTime();
    return Number.isFinite(start) && start >= Date.now() - 12 * 60 * 60 * 1000;
}

function pdBadge(text, status) {
    const badge = pdElement('span', `status-badge status-${(status || '').toLowerCase()}`, text);
    return badge;
}

function renderPatientProfile(patient) {
    document.getElementById('patient-identity').textContent =
        `${patient.fullName || ''} · UHID ${patient.uhid || '—'}`;
    document.getElementById('profile-uhid').textContent = patient.uhid || '—';
    document.getElementById('profile-phone').textContent = patient.phone || '—';
    document.getElementById('profile-address').textContent = patient.address || '—';
    document.getElementById('profile-blood-group').textContent = patient.bloodGroup || '—';
    document.getElementById('profile-allergies').textContent = patient.allergies || 'None known';
    document.getElementById('profile-emergency').textContent = patient.emergencyContact
        ? `${patient.emergencyContact.name} · ${patient.emergencyContact.phone}`
        : '—';
}

function renderUpcomingVisits(items) {
    const list = document.getElementById('upcoming-visits');
    list.replaceChildren();

    if (items.length === 0) {
        setMessage('visits-message', 'No upcoming appointments. Use Book appointment to schedule a visit.', 'empty');
        list.hidden = true;
        return;
    }

    setMessage('visits-message', '', '');
    list.hidden = false;

    items.forEach((appointment) => {
        const item = pdElement('li', 'visit-item');
        const main = pdElement('div', 'visit-item-main');
        main.append(pdElement('strong', '', appointment.doctorName || 'Doctor'));

        const meta = pdElement('div', 'visit-item-meta');
        meta.append(
            pdElement('span', '', formatDateInZone(appointment.startTime, patientDashboardState.timeZone)),
            pdElement('span', '', formatTimeInZone(appointment.startTime, patientDashboardState.timeZone)),
            badgeForAppointment(appointment)
        );
        main.append(meta);

        const details = pdElement('div', 'visit-item-meta');
        details.append(
            pdElement('span', '', `Reference ${appointment.id} · Token ${appointment.tokenNumber || 'Pending'}`),
            pdElement('span', '', `Payment ${appointment.paymentStatus || 'Pending'}`)
        );
        main.append(details);

        const actions = pdElement('div', 'document-actions');
        const manage = pdElement('a', 'button secondary', 'Manage');
        manage.href = '/pages/appointments.html';
        actions.append(manage);
        item.append(main, actions);
        list.append(item);
    });
}

function badgeForAppointment(appointment) {
    return pdBadge(
        appointment.needsReschedule ? `${appointment.status} · Reschedule needed` : appointment.status,
        appointment.needsReschedule ? 'Rescheduled' : appointment.status);
}

function summaryDoctorName(summary, appointment) {
    return summary.doctorName || summary.doctor || appointment?.doctorName || 'Doctor';
}

function buildSummaryText(summary, appointment) {
    const patient = patientDashboardState.patient;
    const lines = [
        'Sanjeevani Hospital',
        'Visit summary',
        '',
        `Patient: ${patient?.fullName || ''} (${patient?.uhid || ''})`,
        `Doctor: ${summaryDoctorName(summary, appointment)}`,
        `Signed: ${formatDateInZone(summary.signedAt, patientDashboardState.timeZone)} ` +
            `${formatTimeInZone(summary.signedAt, patientDashboardState.timeZone)}`,
        '',
        `Chief complaint: ${summary.chiefComplaint || '—'}`,
        `Findings: ${summary.findings || '—'}`,
        `Diagnosis: ${summary.diagnosis || '—'}`,
        `Advice / treatment plan: ${summary.advice || '—'}`,
        `Follow-up date: ${summary.followUpDate ? formatDateInZone(summary.followUpDate, patientDashboardState.timeZone) : '—'}`,
        '',
        'Medicines:'
    ];

    const items = summary.items || [];
    if (items.length === 0) {
        lines.push('- None');
    } else {
        items.forEach((item) => {
            lines.push(
                `- ${item.medicineName || 'Medicine'} | ${item.dosage || '—'} | ` +
                `${item.frequency || '—'} | ${item.durationDays ?? '—'} days | ` +
                `${item.instructions || '—'}`);
        });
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
                `- ${formatDateInZone(amendment.createdAt, patientDashboardState.timeZone)}: ` +
                `${amendment.text}`);
        });
    }

    return lines.join('\n');
}

function renderReleasedSummaries(summaries, appointmentsById) {
    const host = document.getElementById('summaries-list');
    host.replaceChildren();

    if (summaries.length === 0) {
        setMessage('documents-message', 'No released visit summaries yet. Signed consultations appear here.', 'empty');
        host.hidden = true;
        return;
    }

    setMessage('documents-message', '', '');
    host.hidden = false;

    summaries
        .sort((a, b) => new Date(b.signedAt || 0) - new Date(a.signedAt || 0))
        .forEach(({ summary, appointment }) => {
            const item = pdElement('li');
            item.id = 'summary-' + appointment.id;
            item.tabIndex = -1;
            const doctor = summaryDoctorName(summary, appointment);
            item.append(pdElement('h3', '', `${summary.diagnosis || 'Visit summary'} · ${doctor}`));
            item.append(pdElement(
                'p',
                'document-meta',
                `Signed ${formatDateInZone(summary.signedAt, patientDashboardState.timeZone)} ` +
                `${formatTimeInZone(summary.signedAt, patientDashboardState.timeZone)}`));

            if (summary.chiefComplaint) {
                item.append(pdElement('p', '', `Complaint: ${summary.chiefComplaint}`));
            }
            if (summary.findings) {
                item.append(pdElement('p', '', `Findings: ${summary.findings}`));
            }
            if (summary.advice) {
                item.append(pdElement('p', '', `Advice: ${summary.advice}`));
            }
            if (summary.followUpDate) {
                item.append(pdElement(
                    'p',
                    'summary-followup',
                    `Follow-up: ${formatDateInZone(summary.followUpDate, patientDashboardState.timeZone)}`));
            }

            const medicines = summary.items || [];
            if (medicines.length > 0) {
                const list = pdElement('ul', 'medicine-list');
                medicines.forEach((medicine) => {
                    const parts = [
                        medicine.medicineName || 'Medicine',
                        medicine.dosage,
                        medicine.frequency,
                        medicine.durationDays ? `${medicine.durationDays} days` : '',
                        medicine.instructions
                    ].filter(Boolean);
                    list.append(pdElement('li', '', parts.join(' · ')));
                });
                item.append(pdElement('p', 'document-meta', 'Medicines'), list);
            }

            const investigations = summary.investigations || [];
            if (investigations.length > 0) {
                item.append(pdElement('p', 'document-meta', 'Investigations requested'));
                const list = pdElement('ul', 'medicine-list');
                investigations.forEach((name) => list.append(pdElement('li', '', name)));
                item.append(list);
            }

            const amendments = summary.amendments || [];
            if (amendments.length > 0) {
                item.append(pdElement('p', 'document-meta', 'Amendments'));
                const list = pdElement('ul', 'medicine-list');
                amendments.forEach((amendment) => {
                    list.append(pdElement(
                        'li',
                        '',
                        `${formatDateInZone(amendment.createdAt, patientDashboardState.timeZone)}: ${amendment.text}`));
                });
                item.append(list);
            }

            const actions = pdElement('div', 'document-actions');
            const print = pdElement('button', 'button secondary', 'Print summary');
            print.type = 'button';
            print.addEventListener('click', () => {
                if (!printTextDocument('Visit summary', buildSummaryText(summary, appointment))) {
                    showToast('Allow pop-ups to print this summary.', 'error');
                }
            });
            if (summary.followUpDate) {
                const follow = pdElement('a', 'button', 'Book follow-up');
                const query = new URLSearchParams({
                    followUpId: appointment.id, doctorId: appointment.doctorId,
                    date: dateValueInZone(new Date(summary.followUpDate), patientDashboardState.timeZone)
                });
                follow.href = '/pages/book-appointment.html?' + query;
                actions.append(follow);
            }
            actions.append(print);
            item.append(actions);
            host.append(item);
        });
}

function renderPatientReports(reports) {
    const list = document.getElementById('reports-list');
    list.replaceChildren();
    const published = reports.filter((report) => report.status === 'Released' && report.result);

    if (published.length === 0) {
        setMessage('reports-message', 'No published reports yet. Reports appear after the lab releases results.', 'empty');
        list.hidden = true;
        return;
    }

    setMessage('reports-message', '', '');
    list.hidden = false;

    published.forEach((report) => {
        const item = pdElement('li');
        item.append(pdElement('h3', '', report.name || 'Report'));
        item.append(pdElement(
            'p',
            'document-meta',
            `Released ${formatDateInZone(report.releasedAt, patientDashboardState.timeZone)}`));
        item.append(pdElement('pre', 'report-result', report.result));
        const actions = pdElement('div', 'document-actions');
        const print = pdElement('button', 'button secondary', 'Print report');
        print.type = 'button';
        print.addEventListener('click', () => {
            const text = [
                'Sanjeevani Hospital',
                'Laboratory report',
                '',
                `Patient: ${patientDashboardState.patient?.fullName || ''} (${patientDashboardState.patient?.uhid || ''})`,
                `Investigation: ${report.name || ''}`,
                `Released: ${formatDateInZone(report.releasedAt, patientDashboardState.timeZone)}`,
                '',
                report.result || ''
            ].join('\n');
            if (!printTextDocument('Laboratory report', text)) {
                showToast('Allow pop-ups to print this report.', 'error');
            }
        });
        actions.append(print);
        item.append(actions);
        list.append(item);
    });
}

function renderPatientBills(invoices) {
    const unpaidList = document.getElementById('unpaid-bills');
    const paidList = document.getElementById('paid-receipts');
    const unpaid = invoices.filter((invoice) => invoice.status === 'Unpaid');
    const paid = invoices.filter((invoice) => invoice.status === 'Paid');
    unpaidList.replaceChildren();
    paidList.replaceChildren();

    setMessage('bills-message', '', '');

    if (unpaid.length === 0) {
        document.getElementById('unpaid-empty').hidden = false;
        unpaidList.hidden = true;
    } else {
        document.getElementById('unpaid-empty').hidden = true;
        unpaidList.hidden = false;
        unpaid.forEach((invoice) => {
            const item = pdElement('li');
            item.append(pdElement('h3', '', `${formatAmount(invoice.totalAmount)} · Unpaid`));
            item.append(pdElement(
                'p',
                'document-meta',
                `Bill ${String(invoice.id).slice(-8).toUpperCase()} · ` +
                `${formatDateInZone(invoice.createdAt, patientDashboardState.timeZone)} · Pay at reception`));
            const actions = pdElement('div', 'document-actions');
            const view = pdElement('a', 'button secondary', 'View bill');
            view.href = `/pages/invoice-print.html?id=${encodeURIComponent(invoice.id)}`;
            actions.append(view);
            item.append(actions);
            unpaidList.append(item);
        });
    }

    if (paid.length === 0) {
        document.getElementById('paid-empty').hidden = false;
        paidList.hidden = true;
    } else {
        document.getElementById('paid-empty').hidden = true;
        paidList.hidden = false;
        paid.forEach((invoice) => {
            const item = pdElement('li');
            item.append(pdElement('h3', '', `${formatAmount(invoice.totalAmount)} · Paid`));
            item.append(pdElement(
                'p',
                'document-meta',
                `Receipt ${String(invoice.id).slice(-8).toUpperCase()} · ` +
                `${invoice.paymentMethod || 'Payment'} · ` +
                `${formatDateInZone(invoice.paidAt || invoice.createdAt, patientDashboardState.timeZone)}`));
            const actions = pdElement('div', 'document-actions');
            const receipt = pdElement('button', 'button', 'Print receipt');
            receipt.type = 'button';
            receipt.addEventListener('click', async () => {
                setBusy(receipt, true, 'Preparing...');
                try {
                    await printProtectedText(
                        `/invoices/${encodeURIComponent(invoice.id)}/receipt`,
                        'Payment receipt');
                } catch (error) {
                    showToast(error.message, 'error');
                } finally {
                    setBusy(receipt, false);
                }
            });
            const view = pdElement('a', 'button secondary', 'View bill');
            view.href = `/pages/invoice-print.html?id=${encodeURIComponent(invoice.id)}`;
            actions.append(receipt, view);
            item.append(actions);
            paidList.append(item);
        });
    }
}

async function loadPatientDashboard() {
    setMessage('dashboard-message', 'Loading your dashboard…', 'loading');

    try {
        const config = await api.get('/config/clinic').catch(() => null);
        if (config?.timeZone) patientDashboardState.timeZone = config.timeZone;

        const patient = await api.get('/patients/me');
        patientDashboardState.patient = patient;
        startEmergencyPanel(patient);

        const [appointmentsResult, invoicesResult] = await Promise.allSettled([
            api.getAll('/appointments'),
            api.getAll('/invoices')
        ]);

        const appointments = appointmentsResult.status === 'fulfilled' ? appointmentsResult.value.items : [];
        const invoices = invoicesResult.status === 'fulfilled' ? invoicesResult.value.items : [];
        patientDashboardState.appointments = appointments;
        patientDashboardState.invoices = invoices;

        renderPatientProfile(patient);
        const upcoming = appointments.filter(pdIsUpcoming).sort(
            (a, b) => new Date(a.startTime) - new Date(b.startTime));
        renderUpcomingVisits(upcoming);

        renderPatientBills(invoices);

        const appointmentById = new Map(appointments.map((item) => [item.id, item]));
        const completed = appointments
            .filter((item) => item.hasSignedSummary)
            .sort((a, b) => new Date(b.startTime) - new Date(a.startTime))
            .slice(0, 12);

        setMessage('documents-message', 'Loading released summaries…', 'loading');
        const summaryResults = await Promise.allSettled(
            completed.map((appointment) =>
                api.get(`/appointments/${encodeURIComponent(appointment.id)}/summary`)
                    .then((summary) => ({ summary, appointment }))));

        const summaries = [];
        let summaryFailure = false;
        summaryResults.forEach((result) => {
            if (result.status === 'fulfilled' && result.value?.summary?.signedAt) {
                summaries.push(result.value);
            } else if (result.status === 'rejected'
                && (result.reason?.status === 0 || (result.reason?.status || 0) >= 500)) {
                summaryFailure = true;
            }
        });

        renderReleasedSummaries(summaries, appointmentById);
        if (summaryFailure && summaries.length === 0) {
            setMessage('documents-message', 'Could not load released summaries right now. Try again.', 'error');
        }

        setMessage('reports-message', 'Loading reports…', 'loading');
        try {
            const reports = await api.get(`/patients/${encodeURIComponent(patient.id)}/reports`);
            renderPatientReports(Array.isArray(reports) ? reports : []);
        } catch (error) {
            if (error.status === 403 || error.status === 404) {
                setMessage('reports-message', 'No published reports yet.', 'empty');
            } else {
                setMessage('reports-message', error.message || 'Could not load reports.', 'error');
            }
            document.getElementById('reports-list').hidden = true;
        }

        if (appointmentsResult.status === 'rejected') {
            setMessage('visits-message', appointmentsResult.reason?.message || 'Could not load appointments.', 'error');
        }
        if (invoicesResult.status === 'rejected') {
            setMessage('bills-message', invoicesResult.reason?.message || 'Could not load bills.', 'error');
        }

        setMessage('dashboard-message', '', '');
        document.getElementById('patient-overview').hidden = false;
    } catch (error) {
        setMessage('dashboard-message', error.message || 'Could not load your dashboard.', 'error');
    }
}

async function initPatientDashboard() {
    if (!(await requireAuth())) {
        return;
    }

    const user = getStoredUser();
    if (!user || user.role !== 'Patient') {
        setMessage('dashboard-message', 'This page is for patients.', 'error');
        return;
    }

    const hero = document.getElementById('patient-banners');
    if (hero && typeof initHospitalCarousel === 'function' && hero.dataset.initialized !== 'true') {
        initHospitalCarousel(hero);
    }

    await startVisitPanel();
}

document.addEventListener('DOMContentLoaded', initPatientDashboard);
