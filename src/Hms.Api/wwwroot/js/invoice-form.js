const invoiceFormState = {
    timeZone: 'Asia/Kolkata',
    selectedPatientId: null,
    selectedPatientName: '',
    appointmentId: null,
    patientRequestId: 0,
    ready: false
};

function appendInvoiceItemRow(item) {
    const row = document.createElement('div');
    row.className = 'invoice-row';

    const description = document.createElement('input');
    description.type = 'text';
    description.dataset.field = 'description';
    description.placeholder = 'Description';
    description.setAttribute('aria-label', 'Item description');
    description.maxLength = 200;
    description.value = item?.description || '';

    const quantity = document.createElement('input');
    quantity.type = 'number';
    quantity.dataset.field = 'quantity';
    quantity.min = '1';
    quantity.step = '1';
    quantity.setAttribute('aria-label', 'Quantity');
    quantity.value = item?.quantity ?? '1';

    const unitPrice = document.createElement('input');
    unitPrice.type = 'number';
    unitPrice.dataset.field = 'unitPrice';
    unitPrice.min = '0';
    unitPrice.step = '0.01';
    unitPrice.placeholder = 'Unit price';
    unitPrice.setAttribute('aria-label', 'Unit price');
    unitPrice.value = item?.unitPrice ?? '';

    const remove = document.createElement('button');
    remove.type = 'button';
    remove.className = 'link-button danger';
    remove.textContent = 'Remove';
    remove.addEventListener('click', () => row.remove());

    row.append(description, quantity, unitPrice, remove);
    document.getElementById('invoice-items').append(row);
}

function collectInvoiceItems() {
    const rows = [...document.querySelectorAll('.invoice-row')];

    if (rows.length === 0) {
        throw new Error('Add at least one line item.');
    }

    return rows.map((row) => {
        const valueOf = (field) => row.querySelector(`[data-field="${field}"]`).value.trim();
        const description = valueOf('description');
        const quantityRaw = valueOf('quantity');
        const unitPriceRaw = valueOf('unitPrice');

        if (!description) {
            throw new Error('Item description is required.');
        }

        const quantity = Number(quantityRaw);

        if (!Number.isInteger(quantity) || quantity < 1) {
            throw new Error('Quantity must be a whole number greater than 0.');
        }

        const unitPrice = Number(unitPriceRaw);

        if (unitPriceRaw === '' || !Number.isFinite(unitPrice) || unitPrice < 0) {
            throw new Error('Unit price must be 0 or greater.');
        }

        return { description, quantity, unitPrice };
    });
}

function selectInvoicePatient(patient, row) {
    invoiceFormState.selectedPatientId = patient.id;
    invoiceFormState.selectedPatientName = patient.fullName;

    document.querySelectorAll('.patient-result').forEach((candidate) => {
        candidate.classList.toggle('selected', candidate === row);
    });
    document.getElementById('selected-patient').textContent =
        `Selected patient: ${patient.fullName} (${patient.phone})`;
    showFormError('invoice-error', '');
}

async function searchInvoicePatients(query) {
    const results = document.getElementById('patient-results');
    const requestId = ++invoiceFormState.patientRequestId;

    setMessage('patient-search-message', 'Searching patients…', 'loading');

    try {
        const params = new URLSearchParams({ page: '1', pageSize: '10' });

        if (query) {
            params.set('search', query);
        }

        const result = await api.get(`/patients?${params.toString()}`);

        if (requestId !== invoiceFormState.patientRequestId) {
            return;
        }

        results.replaceChildren();

        if (result.items.length === 0) {
            setMessage('patient-search-message', 'No patients found.', 'empty');
            return;
        }

        setMessage('patient-search-message', '', '');

        result.items.forEach((patient) => {
            const row = document.createElement('div');
            row.className = 'patient-result';
            row.classList.toggle('selected', patient.id === invoiceFormState.selectedPatientId);

            const info = document.createElement('div');
            const name = document.createElement('strong');
            name.textContent = patient.fullName;
            const meta = document.createElement('span');
            meta.className = 'muted';
            meta.textContent = ` · ${patient.phone}`;
            info.append(name, meta);

            const select = document.createElement('button');
            select.type = 'button';
            select.className = 'button secondary';
            select.textContent = 'Select';
            select.addEventListener('click', () => selectInvoicePatient(patient, row));

            row.append(info, select);
            results.append(row);
        });
    } catch (error) {
        if (requestId !== invoiceFormState.patientRequestId) {
            return;
        }

        setMessage('patient-search-message', error.message, 'error');
    }
}

async function submitInvoiceForm(event) {
    event.preventDefault();
    showFormError('invoice-error', '');

    if (!invoiceFormState.selectedPatientId) {
        showFormError('invoice-error', 'Select a patient.');
        return;
    }

    let items;

    try {
        items = collectInvoiceItems();
    } catch (error) {
        showFormError('invoice-error', error.message);
        return;
    }

    const taxRaw = document.getElementById('tax-percent').value.trim();
    const taxPercent = taxRaw === '' ? 0 : Number(taxRaw);

    if (!Number.isFinite(taxPercent) || taxPercent < 0 || taxPercent > 100) {
        showFormError('invoice-error', 'Tax percent must be between 0 and 100.');
        return;
    }

    const body = {
        patientId: invoiceFormState.selectedPatientId,
        appointmentId: invoiceFormState.appointmentId,
        items,
        taxPercent
    };

    const button = document.getElementById('save-invoice');
    setBusy(button, true, 'Creating...');

    try {
        const created = await api.post('/invoices', body);
        window.location.href = `/pages/invoice-print.html?id=${encodeURIComponent(created.id)}&created=1`;
    } catch (error) {
        showFormError('invoice-error', error.message);
    } finally {
        setBusy(button, false);
    }
}

async function prefillFromAppointment(appointmentId) {
    const [config, appointment] = await Promise.all([
        api.get('/config/clinic'),
        api.get(`/appointments/${encodeURIComponent(appointmentId)}`)
    ]);

    invoiceFormState.timeZone = config.timeZone || invoiceFormState.timeZone;

    if (appointment.status !== 'Completed') {
        throw new Error('Invoices can only be created from completed appointments.');
    }

    let consultationFee = 0;

    try {
        const doctor = await api.get(`/doctors/${encodeURIComponent(appointment.doctorId)}`);
        consultationFee = doctor.consultationFee;
    } catch {
        consultationFee = 0;
    }

    invoiceFormState.appointmentId = appointment.id;
    invoiceFormState.selectedPatientId = appointment.patientId;
    invoiceFormState.selectedPatientName = appointment.patientName;

    document.getElementById('appointment-patient').textContent =
        appointment.patientName || 'Patient';
    const date = formatDateInZone(appointment.startTime, invoiceFormState.timeZone);
    const start = formatTimeInZone(appointment.startTime, invoiceFormState.timeZone);
    const end = formatTimeInZone(appointment.endTime, invoiceFormState.timeZone);
    document.getElementById('appointment-details').textContent =
        `Dr. ${appointment.doctorName || 'Doctor'} · ${date} · ${start} – ${end} · Completed`;
    document.getElementById('appointment-summary').hidden = false;

    appendInvoiceItemRow({
        description: `Consultation - ${appointment.doctorName || 'Doctor'}`,
        quantity: 1,
        unitPrice: consultationFee
    });

    document.getElementById('invoice-form').hidden = false;
}

async function initInvoiceFormPage() {
    const form = document.getElementById('invoice-form');

    if (!form || !(await requireAuth())) {
        return;
    }

    const user = getStoredUser();

    if (!user || (user.role !== 'Admin' && user.role !== 'Receptionist')) {
        setMessage(
            'invoice-form-message',
            'Only receptionists and administrators can create invoices.',
            'error');
        return;
    }

    const params = new URLSearchParams(window.location.search);
    const appointmentId = params.get('appointmentId');

    try {
        if (appointmentId) {
            setMessage('invoice-form-message', 'Loading appointment…', 'loading');
            await prefillFromAppointment(appointmentId);
            setMessage('invoice-form-message', '', '');
        } else {
            document.getElementById('patient-picker').hidden = false;
            appendInvoiceItemRow();
            form.hidden = false;

            let debounceTimer = 0;
            document.getElementById('patient-search').addEventListener('input', (event) => {
                window.clearTimeout(debounceTimer);
                debounceTimer = window.setTimeout(() => {
                    searchInvoicePatients(event.target.value.trim());
                }, 300);
            });
            await searchInvoicePatients('');
        }
    } catch (error) {
        setMessage('invoice-form-message', error.message, 'error');
        return;
    }

    document.getElementById('add-item').addEventListener('click', () => appendInvoiceItemRow());
    form.addEventListener('submit', submitInvoiceForm);
    invoiceFormState.ready = true;
}

document.addEventListener('DOMContentLoaded', initInvoiceFormPage);
