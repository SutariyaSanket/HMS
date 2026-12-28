function printCell(text) {
    const cell = document.createElement('td');
    cell.textContent = text;

    return cell;
}

function renderInvoiceItems(items) {
    const body = document.getElementById('print-items');
    body.replaceChildren();

    if (!items || items.length === 0) {
        const row = document.createElement('tr');
        const cell = printCell('No items listed.');
        cell.colSpan = 4;
        row.append(cell);
        body.append(row);
        return;
    }

    items.forEach((item) => {
        const row = document.createElement('tr');
        row.append(
            printCell(item.description || '—'),
            printCell(String(item.quantity)),
            printCell(formatAmount(item.unitPrice)),
            printCell(formatAmount(item.lineTotal)));
        body.append(row);
    });
}

function renderInvoice(invoice) {
    document.getElementById('print-invoice-id').textContent = invoice.id || '—';
    document.getElementById('print-patient').textContent = invoice.patientName || '—';
    document.getElementById('print-appointment').textContent = invoice.appointmentId || '—';
    document.getElementById('print-status').textContent = invoice.status || '—';
    document.getElementById('print-date').textContent = formatDate(invoice.createdAt);
    document.getElementById('print-payment-method').textContent = invoice.paymentMethod || '—';
    document.getElementById('print-paid-at').textContent = invoice.paidAt
        ? formatDate(invoice.paidAt)
        : '—';

    renderInvoiceItems(invoice.items);

    document.getElementById('print-subtotal').textContent = formatAmount(invoice.subtotal);
    document.getElementById('print-tax').textContent = formatAmount(invoice.taxAmount);
    document.getElementById('print-total').textContent = formatAmount(invoice.totalAmount);
}

function setReceiptActions(invoice) {
    const paid = invoice.status === 'Paid';
    document.getElementById('print-receipt').hidden = !paid;
    document.getElementById('download-receipt').hidden = !paid;
}

async function printReceipt(invoice) {
    const button = document.getElementById('print-receipt');
    showFormError('print-error', '');
    setBusy(button, true, 'Preparing...');
    try {
        await printProtectedText(
            `/invoices/${encodeURIComponent(invoice.id)}/receipt`,
            'Payment receipt');
    } catch (error) {
        showFormError('print-error', error.message);
    } finally {
        setBusy(button, false);
    }
}

async function downloadReceipt(invoice) {
    const button = document.getElementById('download-receipt');
    showFormError('print-error', '');
    setBusy(button, true, 'Preparing...');
    try {
        const text = await apiText(`/invoices/${encodeURIComponent(invoice.id)}/receipt`);
        downloadTextFile(`receipt-${invoice.id}.txt`, text);
    } catch (error) {
        showFormError('print-error', error.message);
    } finally {
        setBusy(button, false);
    }
}

async function initInvoicePrintPage() {
    const view = document.getElementById('invoice-view');

    if (!view || !(await requireAuth())) {
        return;
    }

    const role = getStoredUser()?.role;

    if (!['Admin', 'Receptionist', 'Patient'].includes(role)) {
        setMessage('print-message', 'You do not have access to invoices.', 'error');
        return;
    }

    const params = new URLSearchParams(window.location.search);
    const invoiceId = params.get('id');

    if (!invoiceId) {
        setMessage('print-message', 'Invoice not found.', 'error');
        return;
    }

    document.getElementById('print-button').addEventListener('click', () => window.print());
    setMessage('print-message', 'Loading invoice…', 'loading');

    try {
        const invoice = await api.get(`/invoices/${encodeURIComponent(invoiceId)}`);

        renderInvoice(invoice);
        setReceiptActions(invoice);
        view.hidden = false;

        document.getElementById('print-receipt').addEventListener('click', () => printReceipt(invoice));
        document.getElementById('download-receipt').addEventListener('click', () => downloadReceipt(invoice));

        if (invoice.status === 'Paid') {
            setMessage('print-message', 'Receipt is available to print or download.', 'success');
        } else if (params.get('created') === '1') {
            setMessage('print-message', 'Invoice created.', 'success');
        } else {
            setMessage('print-message', '', '');
        }
    } catch (error) {
        setMessage('print-message', error.message, 'error');
    }
}

document.addEventListener('DOMContentLoaded', initInvoicePrintPage);
