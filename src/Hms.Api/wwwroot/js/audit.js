const AUDIT_PAGE_SIZE = 20;
const auditState = { page: 1, role: '' };

function renderAuditRows(items) {
    const body = document.getElementById('audit-rows');
    body.replaceChildren();

    items.forEach((entry) => {
        const row = document.createElement('tr');
        const values = [
            entry.createdAt
                ? `${formatDateInZone(entry.createdAt, 'UTC')} ${formatTimeInZone(entry.createdAt, 'UTC')} UTC`
                : '—',
            entry.actorId || '—',
            entry.action || '—',
            entry.reference || '—',
            entry.outcome || '—'
        ];
        values.forEach((value) => {
            const cell = document.createElement('td');
            cell.textContent = value;
            row.append(cell);
        });
        body.append(row);
    });
}

function renderAuditPager(total, page, pageSize) {
    const totalPages = Math.max(1, Math.ceil(total / pageSize));
    document.getElementById('audit-summary').textContent =
        `Page ${page} of ${totalPages} · ${total} entries`;
    document.getElementById('audit-prev').disabled = page <= 1;
    document.getElementById('audit-next').disabled = page >= totalPages;
}

async function loadAudit() {
    const table = document.getElementById('audit-table');
    const pager = document.getElementById('audit-pager');
    setMessage('audit-message', 'Loading audit log…', 'loading');
    table.hidden = true;
    pager.hidden = true;

    try {
        const result = await api.get(
            `/audit?page=${auditState.page}&pageSize=${AUDIT_PAGE_SIZE}`);
        const items = result.items || [];

        if (items.length === 0) {
            setMessage('audit-message', 'No audit entries recorded.', 'empty');
            return;
        }

        renderAuditRows(items);
        setMessage('audit-message', '', '');
        table.hidden = false;
        renderAuditPager(result.total, result.page, result.pageSize);
        pager.hidden = false;
    } catch (error) {
        setMessage('audit-message', error.message, 'error');
    }
}

async function initAuditPage() {
    if (!(await requireAuth())) return;
    const user = getStoredUser();

    if (!user || user.role !== 'Admin') {
        setMessage('audit-message', 'This page is for administrators only.', 'error');
        return;
    }

    auditState.role = user.role;
    document.getElementById('refresh-audit').addEventListener('click', loadAudit);
    document.getElementById('audit-prev').addEventListener('click', () => {
        if (auditState.page > 1) {
            auditState.page -= 1;
            loadAudit();
        }
    });
    document.getElementById('audit-next').addEventListener('click', () => {
        auditState.page += 1;
        loadAudit();
    });
    await loadAudit();
}

document.addEventListener('DOMContentLoaded', initAuditPage);
