const doctorQueueState = {
    timeZone: 'Asia/Kolkata',
    items: [],
    selected: null,
    consultation: null,
    loading: false,
    dirty: false,
    saving: false,
    loadVersion: 0
};

function nearestActiveAppointment(items) {
    return items.find((item) => item.status === 'InConsultation')
        || items.find((item) => item.status === 'CheckedIn')
        || items.find((item) => item.status === 'Scheduled')
        || null;
}

function setConsultationDirty(value) {
    doctorQueueState.dirty = value;
}

function confirmDiscardDraft() {
    if (doctorQueueState.saving) return Promise.resolve(false);
    if (!doctorQueueState.dirty) {
        return Promise.resolve(true);
    }
    return confirmDialog(
        'This consultation has unsaved changes. Discard them?',
        { danger: true, confirmLabel: 'Discard changes', cancelLabel: 'Keep editing' });
}

function appendMedicineRow(initial = {}) {
    const row = document.createElement('div');
    row.className = 'prescription-row';

    const fields = [
        { field: 'medicineName', placeholder: 'Medicine name', type: 'text', required: true, value: initial.medicineName || '' },
        { field: 'dosage', placeholder: 'Dosage (e.g. 1-0-1 after food)', type: 'text', value: initial.dosage || '' },
        { field: 'frequency', placeholder: 'Frequency', type: 'text', value: initial.frequency || '' },
        { field: 'durationDays', placeholder: 'Days', type: 'number', min: 1, max: 365, value: initial.durationDays ?? '' },
        { field: 'instructions', placeholder: 'Instructions', type: 'text', value: initial.instructions || '' }
    ];

    fields.forEach((def) => {
        const input = document.createElement('input');
        input.type = def.type;
        input.dataset.field = def.field;
        input.placeholder = def.placeholder;
        input.setAttribute('aria-label', def.placeholder);
        input.value = String(def.value);
        if (def.min) input.min = String(def.min);
        if (def.max) input.max = String(def.max);
        if (def.required) input.required = true;
        row.append(input);
    });

    const remove = document.createElement('button');
    remove.type = 'button';
    remove.className = 'link-button danger';
    remove.textContent = 'Remove';
    remove.addEventListener('click', () => {
        row.remove();
        setConsultationDirty(true);
    });
    row.append(remove);
    document.getElementById('prescription-rows').append(row);
}

function collectPrescriptionItems() {
    const items = [];
    document.querySelectorAll('#prescription-rows .prescription-row').forEach((row) => {
        const value = (field) => row.querySelector(`[data-field="${field}"]`).value.trim();
        const medicineName = value('medicineName');
        const dosage = value('dosage');
        const frequency = value('frequency');
        const instructions = value('instructions');
        const durationRaw = value('durationDays');

        if (!medicineName && !dosage && !frequency && !instructions) {
            return;
        }
        if (!medicineName) {
            throw new Error('Medicine name is required for each prescription row.');
        }
        const durationDays = Number(durationRaw);
        if (!Number.isInteger(durationDays) || durationDays < 1 || durationDays > 365) {
            throw new Error('Duration days must be between 1 and 365.');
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

function collectConsultationPayload() {
    const items = collectPrescriptionItems();
    const investigations = document.getElementById('investigations').value
        .split(/\r?\n|,/)
        .map((value) => value.trim())
        .filter(Boolean);
    const followUpDate = document.getElementById('followUpDate').value;
    return {
        version: Number(doctorQueueState.consultation?.version || 0),
        chiefComplaint: document.getElementById('chiefComplaint').value.trim(),
        findings: document.getElementById('findings').value.trim(),
        diagnosis: document.getElementById('diagnosis').value.trim(),
        notes: document.getElementById('notes').value.trim(),
        advice: document.getElementById('advice').value.trim(),
        followUpDate: followUpDate || null,
        items,
        investigations
    };
}

function setConsultationReadOnly(readOnly) {
    const form = document.getElementById('consultation-form');
    form.querySelectorAll('input, textarea, select, button').forEach((element) => {
        element.disabled = readOnly;
    });
    document.getElementById('save-consultation').hidden = readOnly;
    document.getElementById('sign-consultation').hidden = readOnly;
    document.getElementById('print-summary').hidden = !readOnly;
    document.getElementById('print-summary').disabled = false;
    document.getElementById('amendments-section').hidden = !readOnly;
}

function renderAmendments(amendments) {
    const list = document.getElementById('amendments-list');
    list.replaceChildren();
    const items = amendments || [];
    if (items.length === 0) {
        const li = document.createElement('li');
        li.className = 'muted';
        li.textContent = 'No amendments recorded.';
        list.append(li);
        return;
    }
    items.forEach((amendment) => {
        const li = document.createElement('li');
        const when = document.createElement('p');
        when.className = 'document-meta';
        when.textContent = `${formatDateInZone(amendment.createdAt, doctorQueueState.timeZone)} ` +
            `${formatTimeInZone(amendment.createdAt, doctorQueueState.timeZone)}`;
        const text = document.createElement('p');
        text.textContent = amendment.text || '';
        li.append(when, text);
        list.append(li);
    });
}

function populateConsultationForm(consultation, appointment, patient) {
    doctorQueueState.consultation = consultation;
    document.getElementById('chiefComplaint').value = consultation.chiefComplaint || '';
    document.getElementById('findings').value = consultation.findings || '';
    document.getElementById('diagnosis').value = consultation.diagnosis || '';
    document.getElementById('notes').value = consultation.notes || '';
    document.getElementById('advice').value = consultation.advice || '';
    document.getElementById('followUpDate').value = consultation.followUpDate
        ? String(consultation.followUpDate).slice(0, 10)
        : '';
    document.getElementById('investigations').value = (consultation.investigations || []).join('\n');

    const rows = document.getElementById('prescription-rows');
    rows.replaceChildren();
    (consultation.items || []).forEach((item) => appendMedicineRow(item));

    const signed = consultation.status === 'Signed';
    setConsultationReadOnly(signed);
    renderAmendments(consultation.amendments || []);

    const meta = [];
    meta.push(`Version ${consultation.version ?? 0}`);
    meta.push(consultation.status || 'Draft');
    if (signed && consultation.signedAt) {
        meta.push(`Signed ${formatDateInZone(consultation.signedAt, doctorQueueState.timeZone)} ` +
            `${formatTimeInZone(consultation.signedAt, doctorQueueState.timeZone)}`);
    } else {
        meta.push('Not signed yet');
    }
    if (appointment) {
        meta.push(`Ref ${String(appointment.id).slice(-8).toUpperCase()}`);
    }
    if (patient) {
        meta.push(`Allergies: ${patient.allergies || 'None known'}`);
        meta.push(`Blood group: ${patient.bloodGroup || '—'}`);
    }
    document.getElementById('consultation-meta').textContent = meta.join(' · ');

    if (!signed) {
        document.getElementById('amendments-section').hidden = true;
        setMessage('consultation-status', 'Draft — save before leaving or sign to release the summary.', '');
    } else {
        setMessage('consultation-status', 'Signed consultation. Patient summary is released.', 'success');
    }
    setConsultationDirty(false);
}

function appendHistoryBlock(container, title, lines, emptyText) {
    const section = document.createElement('section');
    section.className = 'history-prescription';
    const heading = document.createElement('h4');
    heading.textContent = title;
    section.append(heading);

    if (!lines || lines.length === 0) {
        const p = document.createElement('p');
        p.className = 'muted';
        p.textContent = emptyText;
        section.append(p);
    } else {
        const list = document.createElement('ul');
        list.className = 'medicine-list';
        lines.forEach((line) => {
            const li = document.createElement('li');
            li.textContent = line;
            list.append(li);
        });
        section.append(list);
    }
    container.append(section);
}

async function loadConsultationHistory(appointment, patient, version) {
    const section = document.getElementById('consultation-history');
    const body = document.getElementById('consultation-history-body');
    body.replaceChildren();
    section.hidden = false;

    const facts = document.createElement('p');
    facts.className = 'history-meta';
    facts.textContent = patient
        ? `${patient.fullName || ''} · UHID ${patient.uhid || '—'} · ${patient.gender || '—'} · ` +
          `${patient.phone || ''} · Allergies: ${patient.allergies || 'None known'}`
        : 'Patient details unavailable.';
    body.append(facts);

    const [recordsResult, prescriptionsResult, reportsResult, visitsResult] = await Promise.allSettled([
        api.getAll(`/patients/${encodeURIComponent(appointment.patientId)}/records`),
        api.getAll(`/patients/${encodeURIComponent(appointment.patientId)}/prescriptions`),
        api.get(`/patients/${encodeURIComponent(appointment.patientId)}/reports`),
        api.getAll('/appointments?patientId='+encodeURIComponent(appointment.patientId))
    ]);

    if (version !== doctorQueueState.loadVersion) return;
    const timeline = [];
    for (const visit of visitsResult.value?.items || []) {
        timeline.push([visit.startTime, 'Visit · '+visit.status]);
    }
    for (const report of reportsResult.value || []) {
        timeline.push([report.createdAt, 'Order · '+report.name+(report.releasedAt ? '' : ' · pending')]);
        if (report.releasedAt) timeline.push([report.releasedAt, 'Result · '+report.name+' · '+report.result]);
    }
    const zone = doctorQueueState.timeZone;
    const events = timeline.sort(([a],[b])=>Date.parse(b)-Date.parse(a))
        .map(([when,text])=>formatDateInZone(when,zone)+' '+formatTimeInZone(when,zone)+' · '+text);
    if (visitsResult.status === 'rejected' || reportsResult.status === 'rejected')
        events.push('Some visits or orders could not be loaded. Refresh to retry.');
    appendHistoryBlock(body,'Visit timeline · newest first',events,'No visits or orders.');
    const recordLines = recordsResult.status === 'fulfilled'
        ? (recordsResult.value.items || []).map((record) =>
            `${formatDateInZone(record.visitDate, doctorQueueState.timeZone)} · ` +
            `${record.doctorName || 'Doctor'} · ${record.diagnosis || '—'}` +
            `${record.symptoms ? ` · ${record.symptoms}` : ''}`)
        : [];
    appendHistoryBlock(body, 'Previous records', recordLines,
        recordsResult.status === 'rejected' ? 'Could not load previous records.' : 'No previous records.');

    const prescriptionLines = prescriptionsResult.status === 'fulfilled'
        ? (prescriptionsResult.value.items || []).flatMap((prescription) =>
            (prescription.items || []).map((item) =>
                `${item.medicineName || 'Medicine'} · ${item.dosage || '—'} · ` +
                `${item.frequency || '—'} · ${item.durationDays ?? '—'} days`))
        : [];
    appendHistoryBlock(body, 'Previous prescriptions', prescriptionLines,
        prescriptionsResult.status === 'rejected' ? 'Could not load previous prescriptions.' : 'No previous prescriptions.');

}

async function loadConsultation(appointment) {
    const version = ++doctorQueueState.loadVersion;
    const form = document.getElementById('consultation-form');
    form.reset();
    document.getElementById('amendment-text').value = '';
    showFormError('amendment-error', '');
    document.getElementById('prescription-rows').replaceChildren();
    document.getElementById('consultation-meta').textContent = '';
    setConsultationDirty(false);
    document.getElementById('consultation-form').hidden = true;
    document.getElementById('amendments-section').hidden = true;
    setConsultationReadOnly(false);
    showFormError('consultation-error', '');
    setMessage('consultation-status', 'Loading consultation…', 'loading');
    document.getElementById('consultation-history').hidden = true;
    doctorQueueState.consultation = null;

    try {
        const [consultation, patient] = await Promise.all([
            api.get(`/appointments/${encodeURIComponent(appointment.id)}/consultation`),
            api.get(`/patients/${encodeURIComponent(appointment.patientId)}`).catch(() => null)
        ]);
        if (version !== doctorQueueState.loadVersion) return;
        populateConsultationForm(consultation, appointment, patient);
        document.getElementById('consultation-form').hidden = false;
        loadConsultationHistory(appointment, patient, version).catch(() => {});
    } catch (error) {
        if (version !== doctorQueueState.loadVersion) return;
        setConsultationReadOnly(true);
        document.getElementById('amendments-section').hidden = true;
        document.getElementById('print-summary').hidden = true;
        showFormError('consultation-error', error.message || 'Could not load consultation.');
        setMessage('consultation-status', '', '');
        document.getElementById('consultation-form').hidden = false;
        document.getElementById('save-consultation').disabled = true;
        document.getElementById('sign-consultation').disabled = true;
    }
}

async function toggleConsultation(appointment, skipPrompt = false) {
    if (!appointment) {
        document.getElementById('consultation-card').hidden = true;
        doctorQueueState.selected = null;
        return;
    }

    if (!skipPrompt && doctorQueueState.selected?.id === appointment.id && doctorQueueState.consultation) {
        return;
    }

    if (!skipPrompt && !(await confirmDiscardDraft())) {
        return;
    }

    doctorQueueState.selected = appointment;
    document.getElementById('consultation-card').hidden = false;

    document.getElementById('consultation-summary').textContent =
        `Token ${appointment.tokenNumber} · ${appointment.patientName || 'Patient'} · ${appointment.status}`;
    const vitals = appointment.vitals;
    document.getElementById('vitals-summary').textContent = vitals
        ? `BP ${vitals.bloodPressure || '—'} · Pulse ${vitals.pulse ?? '—'} · Temp ${vitals.temperatureC ?? '—'} °C · ` +
          `SpO2 ${vitals.spo2 ?? '—'}% · Weight ${vitals.weightKg ?? '—'} kg`
        : 'No vitals recorded yet.';

    await loadConsultation(appointment);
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
        if (!doctorQueueState.selected) {
            document.getElementById('consultation-card').hidden = true;
        }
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

        if (['CheckedIn', 'InConsultation', 'Completed'].includes(appointment.status) && !appointment.needsReschedule) {
            const consult = document.createElement('button');
            consult.type = 'button';
            consult.className = 'button secondary';
            const waiting = appointment.status === 'CheckedIn';
            consult.textContent = waiting ? 'Start consultation' : 'Open consultation';
            consult.addEventListener('click', async () => {
                if (!waiting) return toggleConsultation(appointment);
                if (!await confirmDiscardDraft()) return;
                consult.disabled = true;
                try {
                    const started = await api.patch('/appointments/' + appointment.id + '/status',
                        { status: 'InConsultation' });
                    doctorQueueState.selected = started;
                    await loadQueue();
                    await toggleConsultation(started, true);
                } catch (error) {
                    setMessage('queue-message', error.message, 'error');
                    consult.disabled = false;
                }
            });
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
        const [items, unfinished] = await Promise.all([
            api.get('/appointments/queue'), api.getAll('/appointments?status=InConsultation')
        ]);
        const resume = document.getElementById('resume-visits');
        resume.replaceChildren();
        document.getElementById('unfinished-visits').hidden = !unfinished.items.length;
        unfinished.items.forEach(visit => {
            const open = document.createElement('button');
            open.type = 'button';
            open.className = 'button secondary';
            open.textContent = 'Resume · '+visit.patientName+' · '+formatDateInZone(visit.startTime,doctorQueueState.timeZone);
            open.addEventListener('click', async () => {
                await toggleConsultation(visit);
                document.getElementById('consultation-card').scrollIntoView({block:'start'});
            });
            resume.append(open);
        });
        doctorQueueState.items = items;

        if (doctorQueueState.selected) {
            const fresh = items.find((item) => item.id === doctorQueueState.selected.id)
                || doctorQueueState.selected;
            doctorQueueState.selected = fresh;
            document.getElementById('consultation-summary').textContent =
                `Token ${fresh.tokenNumber} · ${fresh.patientName || 'Patient'} · ${fresh.status}`;
        }

        renderQueue();
        setMessage('queue-message', successMessage || '', successMessage ? 'success' : '');

        if (!doctorQueueState.selected) {
            const next = nearestActiveAppointment(items);
            if (next?.status === 'InConsultation') {
                await toggleConsultation(next, true);
            }
        }
    } catch (error) {
        setMessage('queue-message', error.message, 'error');
    } finally {
        doctorQueueState.loading = false;
    }
}

async function callNextPatient() {
    if (!(await confirmDiscardDraft())) {
        return;
    }
    const button = document.getElementById('call-next');
    setBusy(button, true, 'Calling...');

    try {
        const appointment = await api.post('/appointments/call-next');
        showToast(`Now consulting token ${appointment.tokenNumber}: ${appointment.patientName}`);
        doctorQueueState.selected = appointment;
        doctorQueueState.dirty = false;
        await loadQueue();
        await toggleConsultation(appointment, true);
    } catch (error) {
        setMessage('queue-message', error.message, 'error');
    } finally {
        setBusy(button, false);
    }
}

async function saveDraft(event) {
    if (event) event.preventDefault();
    showFormError('consultation-error', '');
    const appointment = doctorQueueState.selected;

    if (!appointment) {
        showFormError('consultation-error', 'Select a patient first.');
        return null;
    }
    if (doctorQueueState.saving) {
        return null;
    }

    let payload;
    try {
        payload = collectConsultationPayload();
    } catch (error) {
        showFormError('consultation-error', error.message);
        return null;
    }

    doctorQueueState.saving = true;
    const button = document.getElementById('save-consultation');
    setBusy(button, true, 'Saving...');

    try {
        const saved = await api.put(
            `/appointments/${encodeURIComponent(appointment.id)}/consultation`,
            payload);
        doctorQueueState.consultation = saved;
        doctorQueueState.dirty = false;
        document.getElementById('consultation-meta').textContent = [
            `Version ${saved.version ?? payload.version}`,
            saved.status || 'Draft',
            `Ref ${String(appointment.id).slice(-8).toUpperCase()}`
        ].join(' · ');
        setMessage('consultation-status', 'Draft saved.', 'success');
        showToast('Consultation draft saved.');
        await loadQueue();
        return saved;
    } catch (error) {
        showFormError('consultation-error', error.message);
        if (error.status === 409) {
            await reloadConsultationAfterConflict(appointment);
        }
        return null;
    } finally {
        doctorQueueState.saving = false;
        setBusy(button, false);
    }
}

async function reloadConsultationAfterConflict(appointment) {
    const reload = await confirmDialog(
        'Another session changed this visit. Loading its saved version will replace your local edits.',
        { confirmLabel: 'Load latest version', cancelLabel: 'Keep my edits' });
    if (!reload || doctorQueueState.selected?.id !== appointment.id) return;
    try {
        const [consultation, patient] = await Promise.all([
            api.get(`/appointments/${encodeURIComponent(appointment.id)}/consultation`),
            api.get(`/patients/${encodeURIComponent(appointment.patientId)}`).catch(() => null)
        ]);
        populateConsultationForm(consultation, appointment, patient);
        showFormError(
            'consultation-error',
            'This consultation was changed in another session. The latest saved version is loaded; review and try again.');
    } catch {
        // Keep the original conflict message if reload also fails.
    }
}

async function signConsultation() {
    showFormError('consultation-error', '');
    const appointment = doctorQueueState.selected;
    if (!appointment) return;
    if (doctorQueueState.saving) return;

    const chiefComplaint = document.getElementById('chiefComplaint').value.trim();
    const diagnosis = document.getElementById('diagnosis').value.trim();
    if (!chiefComplaint || !diagnosis || !document.getElementById('advice').value.trim()) {
        showFormError('consultation-error', 'Chief complaint, diagnosis and advice are required before signing.');
        return;
    }

    let payload;
    try {
        payload = collectConsultationPayload();
    } catch (error) {
        showFormError('consultation-error', error.message);
        return;
    }

    if (!await confirmDialog('Sign and release the summary for '+appointment.patientName+
        '? This completes the visit. Any later correction requires an amendment.',
        {title:'Review before signing', confirmLabel:'Sign and release', cancelLabel:'Keep editing'})) return;
    doctorQueueState.saving = true;
    const button = document.getElementById('sign-consultation');
    setBusy(button, true, 'Signing...');

    try {
        const saved = await api.put(
            `/appointments/${encodeURIComponent(appointment.id)}/consultation`,
            payload);
        doctorQueueState.consultation = saved;
        doctorQueueState.dirty = false;

        await api.post(
            `/appointments/${encodeURIComponent(appointment.id)}/consultation/sign`,
            { version: saved.version });
        appointment.status = 'Completed';

        showToast('Consultation signed and completed.');
        await loadQueue('Consultation signed. Patient summary released and invoice created.');
        await loadConsultation(appointment);
    } catch (error) {
        showFormError('consultation-error', error.message);
        if (error.status === 409) {
            await reloadConsultationAfterConflict(appointment);
        }
    } finally {
        doctorQueueState.saving = false;
        setBusy(button, false);
        if (doctorQueueState.consultation?.status === 'Signed') {
            setConsultationReadOnly(true);
        }
    }
}

async function addAmendment() {
    showFormError('amendment-error', '');
    const appointment = doctorQueueState.selected;
    const consultation = doctorQueueState.consultation;
    if (!appointment || !consultation) return;
    const text = document.getElementById('amendment-text').value.trim();
    if (!text) {
        showFormError('amendment-error', 'Enter the amendment text.');
        return;
    }

    if (doctorQueueState.saving) return;
    doctorQueueState.saving = true;
    const button = document.getElementById('add-amendment');
    setBusy(button, true, 'Saving...');
    try {
        const updated = await api.post(
            `/appointments/${encodeURIComponent(appointment.id)}/consultation/amendments`,
            { version: consultation.version, text });
        doctorQueueState.consultation = updated;
        document.getElementById('amendment-text').value = '';
        setConsultationDirty(false);
        renderAmendments(updated.amendments || []);
        document.getElementById('consultation-meta').textContent = [
            `Version ${updated.version ?? consultation.version}`,
            updated.status || 'Signed',
            `Ref ${String(appointment.id).slice(-8).toUpperCase()}`
        ].join(' · ');
        showToast('Amendment recorded.');
    } catch (error) {
        showFormError('amendment-error', error.message);
        if (error.status === 409) {
            await reloadConsultationAfterConflict(appointment);
        }
    } finally {
        doctorQueueState.saving = false;
        setBusy(button, false);
    }
}

function formatSummaryText(summary, appointment, patient) {
    const lines = [
        'Sanjeevani Hospital',
        'Visit summary',
        '',
        `Patient: ${patient?.fullName || appointment.patientName || ''} ` +
            `(${patient?.uhid || appointment.patientUhid || ''})`,
        `Doctor: ${appointment.doctorName || 'Doctor'}`,
        `Signed: ${formatDateInZone(summary.signedAt, doctorQueueState.timeZone)} ` +
            `${formatTimeInZone(summary.signedAt, doctorQueueState.timeZone)}`,
        '',
        `Chief complaint: ${summary.chiefComplaint || '—'}`,
        `Findings: ${summary.findings || '—'}`,
        `Diagnosis: ${summary.diagnosis || '—'}`,
        `Advice / treatment plan: ${summary.advice || '—'}`,
        `Follow-up date: ${summary.followUpDate ? formatDateInZone(summary.followUpDate, doctorQueueState.timeZone) : '—'}`,
        '',
        'Medicines:'
    ];
    const items = summary.items || [];
    if (items.length === 0) {
        lines.push('- None');
    } else {
        items.forEach((item) => lines.push(
            `- ${item.medicineName || 'Medicine'} | ${item.dosage || '—'} | ` +
            `${item.frequency || '—'} | ${item.durationDays ?? '—'} days | ${item.instructions || '—'}`));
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
        amendments.forEach((amendment) => lines.push(
            `- ${formatDateInZone(amendment.createdAt, doctorQueueState.timeZone)}: ${amendment.text}`));
    }
    return lines.join('\n');
}

async function printPatientSummary() {
    const appointment = doctorQueueState.selected;
    if (!appointment) return;
    const button = document.getElementById('print-summary');
    setBusy(button, true, 'Preparing...');
    try {
        const [summary, patient] = await Promise.all([
            api.get(`/appointments/${encodeURIComponent(appointment.id)}/summary`),
            api.get(`/patients/${encodeURIComponent(appointment.patientId)}`).catch(() => null)
        ]);
        const text = formatSummaryText(summary, appointment, patient);
        if (!printTextDocument('Visit summary', text)) {
            showToast('Allow pop-ups to print this summary.', 'error');
        }
    } catch (error) {
        showToast(error.message, 'error');
    } finally {
        setBusy(button, false);
    }
}

async function initDoctorQueuePage() {
    if (!(await requireAuth())) {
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
    document.getElementById('refresh-queue').addEventListener('click', async () => {
        if (!(await confirmDiscardDraft())) return;
        if (doctorQueueState.selected) {
            await loadConsultation(doctorQueueState.selected);
        }
        await loadQueue();
    });
    document.getElementById('add-medicine').addEventListener('click', () => {
        appendMedicineRow();
        setConsultationDirty(true);
    });
    document.getElementById('consultation-form').addEventListener('submit', saveDraft);
    document.getElementById('consultation-form').addEventListener('input', (event) => {
        if (!event.target.closest('#amendments-section')) {
            setConsultationDirty(true);
        }
    });
    document.getElementById('sign-consultation').addEventListener('click', signConsultation);
    document.getElementById('amendment-text').addEventListener('input', event => {
        setConsultationDirty(Boolean(event.target.value.trim()));
    });
    document.getElementById('add-amendment').addEventListener('click', addAmendment);
    document.getElementById('print-summary').addEventListener('click', printPatientSummary);

    window.addEventListener('session-ended', () => setConsultationDirty(false));
    window.addEventListener('beforeunload', (event) => {
        if (doctorQueueState.dirty) {
            event.preventDefault();
            event.returnValue = '';
        }
    });

    await loadQueue();

    const requestedAppointmentId = new URLSearchParams(window.location.search).get('appointmentId');
    if (requestedAppointmentId) {
        try {
            const requested = await api.get(
                `/appointments/${encodeURIComponent(requestedAppointmentId)}`);
            if (requested.hasSignedSummary || requested.status === 'InConsultation') {
                await toggleConsultation(requested, true);
            }
        } catch (error) {
            setMessage('queue-message', error.message, 'error');
        }
    }
}

document.addEventListener('DOMContentLoaded', initDoctorQueuePage);
