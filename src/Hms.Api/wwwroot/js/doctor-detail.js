let selectedDoctorId = null;
let clinicTimeZone = 'Asia/Kolkata';

function dayName(day) {
    return ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'][day] || '—';
}

function renderDoctorDetail(doctor) {
    const values = {
        'doctor-name': doctor.fullName,
        'doctor-registration': doctor.registrationNo,
        'doctor-gender': doctor.gender,
        'doctor-specialization': doctor.specialization,
        'doctor-department': doctor.departmentName,
        'doctor-qualification': doctor.qualification,
        'doctor-experience': doctor.experienceYears ? `${doctor.experienceYears} years` : '',
        'doctor-phone': doctor.phone,
        'doctor-room': doctor.room,
        'doctor-status': doctor.isActive === false ? 'Inactive' : 'Active',
        'doctor-email': doctor.email,
        'doctor-fee': Number(doctor.consultationFee).toFixed(2)
    };
    Object.entries(values).forEach(([id, value]) => { document.getElementById(id).textContent = value || '—'; });
    const ranges = doctor.availability.map((entry) =>
        `${dayName(entry.dayOfWeek)} ${entry.startTime}–${entry.endTime}`);
    document.getElementById('doctor-availability').textContent = ranges.length ? ranges.join(' · ') : 'No availability set.';
    const edit = document.getElementById('edit-doctor');
    if (getStoredUser()?.role === 'Admin') {
        edit.href = `/pages/doctor-form.html?id=${encodeURIComponent(doctor.id)}`;
        edit.hidden = false;
    }
    const book = document.getElementById('book-doctor');
    if (doctor.isActive !== false && doctor.departmentCode !== 'EMR' && ['Admin', 'Receptionist', 'Patient'].includes(getStoredUser()?.role)) {
        book.href = `/pages/book-appointment.html?doctorId=${encodeURIComponent(doctor.id)}` +
            `&departmentId=${encodeURIComponent(doctor.departmentId)}`;
        book.hidden = false;
    }
}

async function loadFreeSlots() {
    const date = document.getElementById('slot-date').value;
    const list = document.getElementById('free-slots');
    list.replaceChildren();
    if (!date) { setMessage('slots-message', 'Choose a date to view free slots.', 'empty'); return; }
    setMessage('slots-message', 'Loading free slots…', 'loading');
    try {
        const schedule = await api.get(`/doctors/${encodeURIComponent(selectedDoctorId)}/slots?date=${encodeURIComponent(date)}`);
        if (date !== document.getElementById('slot-date').value) return;
        const slots = schedule.filter(slot => slot.status === 'Available');
        const book = document.getElementById('book-doctor');
        if (slots.length === 0) { setMessage('slots-message', 'No free slots for this date.', 'empty'); return; }
        slots.forEach((slot) => {
            const item = document.createElement('li');
            item.textContent = `${formatTimeInZone(slot.startTime, clinicTimeZone)} – ${formatTimeInZone(slot.endTime, clinicTimeZone)}`;
            if (!book.hidden) {
                const link = document.createElement('a');
                link.href = book.href + '&' + new URLSearchParams({ date, start: slot.startTime });
                link.textContent = item.textContent;
                item.replaceChildren(link);
            }
            list.append(item);
        });
        setMessage('slots-message', '', '');
    } catch (error) {
        setMessage('slots-message', error.message, 'error');
    }
}

async function initDoctorDetail() {
    const section = document.getElementById('doctor-detail');
    if (!section || !(await requireAuth())) return;
    selectedDoctorId = new URLSearchParams(window.location.search).get('id');
    if (!selectedDoctorId) { setMessage('doctor-detail-message', 'Doctor not found.', 'error'); return; }
    setMessage('doctor-detail-message', 'Loading doctor…', 'loading');
    try {
        const [doctor, config] = await Promise.all([
            api.get(`/doctors/${encodeURIComponent(selectedDoctorId)}`),
            api.get('/config/clinic')
        ]);
        clinicTimeZone = config.timeZone || clinicTimeZone;
        renderDoctorDetail(doctor);
        setMessage('doctor-detail-message', '', '');
        section.hidden = false;
        const date = document.getElementById('slot-date');
        const todayParts = new Intl.DateTimeFormat('en-GB', {
            timeZone: clinicTimeZone, year: 'numeric', month: '2-digit', day: '2-digit'
        }).formatToParts(new Date()).reduce((parts, part) => {
            if (part.type !== 'literal') parts[part.type] = part.value;
            return parts;
        }, {});
        const today = `${todayParts.year}-${todayParts.month}-${todayParts.day}`;
        date.value = today;
        date.addEventListener('change', loadFreeSlots);
        await loadFreeSlots();
    } catch (error) {
        setMessage('doctor-detail-message', error.message, 'error');
    }
}

document.addEventListener('DOMContentLoaded', initDoctorDetail);
