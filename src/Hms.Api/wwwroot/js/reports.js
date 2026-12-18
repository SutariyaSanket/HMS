const reportState = { timeZone: 'Asia/Kolkata' };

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
            [
                group.name,
                formatDate(group.date),
                String(group.total),
                String(group.completed),
                String(group.cancelled),
                String(group.noshow)
            ].forEach((text) => {
                tr.append(Object.assign(document.createElement('td'), { textContent: text }));
            });
            body.append(tr);
        });

        setMessage('report-message', '', '');
    } catch (error) {
        setMessage('report-message', error.message, 'error');
    }
}

async function initReportsPage() {
    if (!requireAuth()) return;
    const user = getStoredUser();
    if (!user || user.role !== 'Admin') {
        setMessage('report-message', 'This page is for administrators only.', 'error');
        return;
    }

    try {
        const config = await api.get('/config/clinic');
        reportState.timeZone = config.timeZone || reportState.timeZone;
    } catch {
        // default
    }

    const dateInput = document.getElementById('report-date');
    dateInput.value = dateValueInZone(new Date(), reportState.timeZone);
    document.getElementById('load-report').addEventListener('click', loadReport);
    dateInput.addEventListener('change', loadReport);
    await loadReport();
}

document.addEventListener('DOMContentLoaded', initReportsPage);
