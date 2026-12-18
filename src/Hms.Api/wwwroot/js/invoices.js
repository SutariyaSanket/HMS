const INVOICES_PAGE_SIZE = 20;

const invoiceListState = {
    page: 1,
    total: 0,
    role: '',
    canManage: false,
    paying: null
};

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
        view.textContent = 'View / Print';
        view.href = `/pages/invoice-print.html?id=${encodeURIComponent(invoice.id)}`;
        actionCell.append(view);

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
        await api.patch(`/invoices/${encodeURIComponent(invoice.id)}/pay`, { paymentMethod });
        closePayPanel();
        await loadInvoices('Invoice marked as paid.');
    } catch (error) {
        showFormError('pay-error', error.message);
    } finally {
        setBusy(button, false);
    }
}

async function initInvoicesPage() {
    const table = document.getElementById('invoices-table');

    if (!table || !requireAuth()) {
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

    if (invoiceListState.canManage) {
        document.getElementById('new-invoice-link').hidden = false;
    }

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
