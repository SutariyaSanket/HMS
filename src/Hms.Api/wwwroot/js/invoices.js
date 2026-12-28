const INVOICES_PAGE_SIZE = 20;

const invoiceListState = {
    page: 1,
    total: 0,
    role: '',
    canManage: false,
    paying: null,
    filters: {
        status: '',
        date: '',
        paidDate: '',
        appointmentId: ''
    }
};

function invoiceReceiptFilename(invoice) {
    return `receipt-${invoice.id}.txt`;
}

async function printInvoiceReceipt(invoice, button) {
    setBusy(button, true, 'Preparing...');
    try {
        await printProtectedText(
            `/invoices/${encodeURIComponent(invoice.id)}/receipt`,
            'Payment receipt');
    } catch (error) {
        setMessage('invoices-message', error.message, 'error');
    } finally {
        setBusy(button, false);
    }
}

async function downloadInvoiceReceipt(invoice, button) {
    setBusy(button, true, 'Preparing...');
    try {
        const text = await apiText(`/invoices/${encodeURIComponent(invoice.id)}/receipt`);
        downloadTextFile(invoiceReceiptFilename(invoice), text);
    } catch (error) {
        setMessage('invoices-message', error.message, 'error');
    } finally {
        setBusy(button, false);
    }
}

function renderInvoiceRows(items) {
    const body = document.getElementById('invoices-rows');
    body.replaceChildren();

    items.forEach((invoice) => {
        const row = document.createElement('tr');
        row.dataset.invoiceId = invoice.id;

        const patientCell = document.createElement('td');
        patientCell.textContent = invoice.patientName || '—';
        const dateCell = document.createElement('td');
        dateCell.textContent = formatDate(invoice.createdAt);
        const itemsCell = document.createElement('td');
        itemsCell.textContent = String((invoice.items || []).length);
        const totalCell = document.createElement('td');
        totalCell.textContent = formatAmount(invoice.totalAmount);
        const statusCell = document.createElement('td');
        const badge = document.createElement('span');
        badge.className = `status-badge status-${(invoice.status || '').toLowerCase()}`;
        badge.textContent = invoice.status || '—';
        statusCell.append(badge);

        const actionCell = document.createElement('td');
        actionCell.className = 'actions';

        const view = document.createElement('a');
        view.className = 'button secondary';
        view.textContent = 'View bill';
        view.href = `/pages/invoice-print.html?id=${encodeURIComponent(invoice.id)}`;
        actionCell.append(view);

        if (invoice.status === 'Paid') {
            const print = document.createElement('button');
            print.type = 'button';
            print.className = 'button secondary';
            print.textContent = 'Print receipt';
            print.addEventListener('click', () => printInvoiceReceipt(invoice, print));
            actionCell.append(print);

            const download = document.createElement('button');
            download.type = 'button';
            download.className = 'button secondary';
            download.textContent = 'Download receipt';
            download.addEventListener('click', () => downloadInvoiceReceipt(invoice, download));
            actionCell.append(download);
        }

        if (invoiceListState.canManage && invoice.status === 'Unpaid') {
            const pay = document.createElement('button');
            pay.type = 'button';
            pay.className = 'button';
            pay.textContent = 'Mark paid';
            pay.addEventListener('click', () => openPayPanel(invoice));
            actionCell.append(pay);
        }

        row.append(patientCell, dateCell, itemsCell, totalCell, statusCell, actionCell);
        body.append(row);
    });
}

function renderInvoicePager(total, page, pageSize) {
    const totalPages = Math.max(1, Math.ceil(total / pageSize));

    document.getElementById('invoices-summary').textContent =
        `Page ${page} of ${totalPages} · ${total} invoice${total === 1 ? '' : 's'}`;
    document.getElementById('invoices-prev').disabled = page <= 1;
    document.getElementById('invoices-next').disabled = page >= totalPages;
}

function syncInvoiceFiltersFromInputs() {
    invoiceListState.filters.status = document.getElementById('invoice-status-filter').value;
    invoiceListState.filters.paidDate = document.getElementById('payment-date-filter').value;
    invoiceListState.filters.date = document.getElementById('invoice-date-filter').value;
    invoiceListState.filters.appointmentId =
        document.getElementById('invoice-appointment-filter').value.trim();
    invoiceListState.page = 1;
}

async function loadInvoices(successMessage) {
    const table = document.getElementById('invoices-table');
    const pager = document.getElementById('invoices-pager');

    setMessage('invoices-message', 'Loading invoices…', 'loading');
    table.hidden = true;
    pager.hidden = true;

    try {
        const params = new URLSearchParams({
            page: String(invoiceListState.page),
            pageSize: String(INVOICES_PAGE_SIZE)
        });
        if (invoiceListState.filters.status) {
            params.set('status', invoiceListState.filters.status);
        }
        if (invoiceListState.filters.date) {
            params.set('date', invoiceListState.filters.date);
        }
        if (invoiceListState.filters.paidDate) params.set('paidDate', invoiceListState.filters.paidDate);
        if (invoiceListState.filters.appointmentId) {
            params.set('appointmentId', invoiceListState.filters.appointmentId);
        }

        const result = await api.get(`/invoices?${params.toString()}`);
        invoiceListState.total = result.total;

        if (result.items.length === 0) {
            setMessage(
                'invoices-message',
                successMessage || 'No invoices found.',
                successMessage ? 'success' : 'empty');
            return;
        }

        renderInvoiceRows(result.items);
        setMessage('invoices-message', successMessage || '', successMessage ? 'success' : '');
        table.hidden = false;
        renderInvoicePager(result.total, result.page, result.pageSize);
        pager.hidden = false;
    } catch (error) {
        setMessage('invoices-message', error.message, 'error');
    }
}

function openPayPanel(invoice) {
    invoiceListState.paying = invoice;
    document.getElementById('pay-summary').textContent =
        `${invoice.patientName || 'Patient'} · ${formatAmount(invoice.totalAmount)}`;
    document.getElementById('payment-method').value = 'Cash';
    showFormError('pay-error', '');
    document.getElementById('pay-panel').hidden = false;
    document.getElementById('pay-panel').scrollIntoView({ behavior: 'smooth', block: 'nearest' });
}

function closePayPanel() {
    invoiceListState.paying = null;
    document.getElementById('pay-panel').hidden = true;
    showFormError('pay-error', '');
}

async function confirmPay() {
    const invoice = invoiceListState.paying;

    if (!invoice) {
        return;
    }

    const button = document.getElementById('confirm-pay');
    const paymentMethod = document.getElementById('payment-method').value;
    showFormError('pay-error', '');
    setBusy(button, true, 'Saving...');

    try {
        const paid = await api.patch(
            `/invoices/${encodeURIComponent(invoice.id)}/pay`,
            { paymentMethod });
        closePayPanel();
        await loadInvoices(
            paid?.status === 'Paid'
                ? `Invoice paid by ${paid.paymentMethod || paymentMethod}. Receipt is ready.`
                : 'Invoice payment recorded.');
    } catch (error) {
        if (error.status === 409 || error.status === 404) {
            showFormError(
                'pay-error',
                `${error.message} The invoice list was refreshed; review the current status before retrying.`);
            await loadInvoices();
        } else {
            showFormError('pay-error', error.message);
        }
    } finally {
        setBusy(button, false);
    }
}

function initInvoiceFilterInputs() {
    document.getElementById('invoice-status-filter').addEventListener('change', () => {
        syncInvoiceFiltersFromInputs();
        loadInvoices();
    });
    document.getElementById('invoice-date-filter').addEventListener('change', () => {
        syncInvoiceFiltersFromInputs();
        loadInvoices();
    });
    document.getElementById('invoice-appointment-filter').addEventListener('change', () => {
        syncInvoiceFiltersFromInputs();
        loadInvoices();
    });
    document.getElementById('payment-date-filter').addEventListener('change', () => {
        syncInvoiceFiltersFromInputs();
        loadInvoices();
    });
    document.getElementById('invoice-filter-clear').addEventListener('click', () => {
        document.getElementById('invoice-status-filter').value = '';
        document.getElementById('invoice-date-filter').value = '';
        document.getElementById('payment-date-filter').value = '';
        document.getElementById('invoice-appointment-filter').value = '';
        syncInvoiceFiltersFromInputs();
        loadInvoices();
    });
}

async function initInvoicesPage() {
    const table = document.getElementById('invoices-table');

    if (!table || !(await requireAuth())) {
        return;
    }

    const user = getStoredUser();
    const allowedRoles = ['Admin', 'Receptionist', 'Patient'];

    if (!user || !allowedRoles.includes(user.role)) {
        setMessage('invoices-message', 'You do not have access to invoices.', 'error');
        return;
    }

    invoiceListState.role = user.role;
    invoiceListState.canManage = user.role === 'Admin' || user.role === 'Receptionist';
    document.getElementById('invoices-title').textContent =
        user.role === 'Patient' ? 'My invoices' : 'Invoices';
    document.getElementById('invoices-subtitle').textContent =
        'Unpaid bills and paid receipts. Bill date filters by the date the invoice was created.';

    if (invoiceListState.canManage) {
        document.getElementById('new-invoice-link').hidden = false;
    }

    const params = new URLSearchParams(window.location.search);
    invoiceListState.filters.status = params.get('status') || '';
    invoiceListState.filters.paidDate = params.get('paidDate') || '';
    document.getElementById('payment-date-filter').value = invoiceListState.filters.paidDate;
    invoiceListState.filters.date = params.get('date') || '';
    invoiceListState.filters.appointmentId = params.get('appointmentId') || '';
    document.getElementById('invoice-status-filter').value = invoiceListState.filters.status;
    document.getElementById('invoice-date-filter').value = invoiceListState.filters.date;
    document.getElementById('invoice-appointment-filter').value = invoiceListState.filters.appointmentId;

    initInvoiceFilterInputs();

    document.getElementById('invoices-prev').addEventListener('click', () => {
        if (invoiceListState.page > 1) {
            invoiceListState.page -= 1;
            loadInvoices();
        }
    });

    document.getElementById('invoices-next').addEventListener('click', () => {
        invoiceListState.page += 1;
        loadInvoices();
    });

    document.getElementById('confirm-pay').addEventListener('click', confirmPay);
    document.getElementById('cancel-pay').addEventListener('click', closePayPanel);

    await loadInvoices();
}

window.addEventListener('pageshow', (event) => {
    if (event.persisted && invoiceListState.role) {
        loadInvoices();
    }
});

document.addEventListener('DOMContentLoaded', initInvoicesPage);
