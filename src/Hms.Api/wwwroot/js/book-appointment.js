const bookingState = {
    timeZone: 'Asia/Kolkata',
    role: '',
    selectedPatientId: null,
    selectedPatientName: '',
    selectedSlot: null,
    patientRequestId: 0,
    ready: false
};

function canBookRole(role) {
    return role === 'Patient' || role === 'Receptionist' || role === 'Admin';
}

async function loadBookingDepartments(selectedDepartmentId) {
    const select = document.getElementById('department');
    const placeholder = document.createElement('option');
    placeholder.value = '';
    placeholder.textContent = 'Choose department';
    select.replaceChildren(placeholder);

    const result = await api.get('/departments?page=1&pageSize=100');

    result.items.forEach((department) => {
        const option = document.createElement('option');
        option.value = department.id;
        option.textContent = department.name;
        select.append(option);
    });

    if (selectedDepartmentId) {
        select.value = selectedDepartmentId;
    }
}

async function loadBookingDoctors(departmentId, selectedDoctorId) {
    const select = document.getElementById('doctor');
    const placeholder = document.createElement('option');
    placeholder.value = '';
    placeholder.textContent = 'Choose doctor';
    select.replaceChildren(placeholder);

    if (!departmentId) {
        select.disabled = true;
        return;
    }

    select.disabled = false;
    const result = await api.get(
        `/doctors?page=1&pageSize=100&departmentId=${encodeURIComponent(departmentId)}`);

    result.items.forEach((doctor) => {
        const option = document.createElement('option');
        option.value = doctor.id;
        option.textContent = `${doctor.fullName} · ${doctor.specialization}`;
        select.append(option);
    });

    if (selectedDoctorId && [...select.options].some((option) => option.value === selectedDoctorId)) {
        select.value = selectedDoctorId;
    }
}

function clearSlotSelection() {
    bookingState.selectedSlot = null;
    document.querySelectorAll('#slots-list .slot-button').forEach((button) => {
        button.classList.remove('selected');
        button.setAttribute('aria-pressed', 'false');
    });
}

function selectBookingSlot(slot, button) {
    bookingState.selectedSlot = {
        startTime: slot.startTime,
        endTime: slot.endTime
    };

    document.querySelectorAll('#slots-list .slot-button').forEach((candidate) => {
        const selected = candidate === button;
        candidate.classList.toggle('selected', selected);
        candidate.setAttribute('aria-pressed', selected ? 'true' : 'false');
    });
    showFormError('booking-error', '');
}

async function loadBookingSlots() {
    const doctorId = document.getElementById('doctor').value;
    const date = document.getElementById('appointment-date').value;
    const list = document.getElementById('slots-list');

    clearSlotSelection();
    list.replaceChildren();

    if (!doctorId || !date) {
        setMessage('slots-message', 'Choose a doctor and date to view free slots.', 'empty');
        return;
    }

    setMessage('slots-message', 'Loading free slots…', 'loading');

    try {
        const slots = await api.get(
            `/doctors/${encodeURIComponent(doctorId)}/slots?date=${encodeURIComponent(date)}`);

        if (document.getElementById('doctor').value !== doctorId
            || document.getElementById('appointment-date').value !== date) {
            return;
        }

        list.replaceChildren();

        if (slots.length === 0) {
            setMessage('slots-message', 'No free slots for this date.', 'empty');
            return;
        }

        setMessage('slots-message', '', '');

        slots.forEach((slot) => {
            const button = document.createElement('button');
            button.type = 'button';
            button.className = 'slot-button';
            button.dataset.startTime = slot.startTime;
            button.dataset.endTime = slot.endTime;
            button.setAttribute('aria-pressed', 'false');
            button.textContent =
                `${formatTimeInZone(slot.startTime, bookingState.timeZone)} – ` +
                `${formatTimeInZone(slot.endTime, bookingState.timeZone)}`;
            button.addEventListener('click', () => selectBookingSlot(slot, button));
            list.append(button);
        });
    } catch (error) {
        setMessage('slots-message', error.message, 'error');
    }
}

function selectPatient(patient, row) {
    bookingState.selectedPatientId = patient.id;
    bookingState.selectedPatientName = patient.fullName;

    document.querySelectorAll('.patient-result').forEach((candidate) => {
        candidate.classList.toggle('selected', candidate === row);
    });
    document.getElementById('selected-patient').textContent =
        `Selected patient: ${patient.fullName} (${patient.phone})`;
    showFormError('booking-error', '');
}

async function searchPatients(query) {
    const results = document.getElementById('patient-results');
    const requestId = ++bookingState.patientRequestId;

    setMessage('patient-search-message', 'Searching patients…', 'loading');

    try {
        const params = new URLSearchParams({ page: '1', pageSize: '10' });

        if (query) {
            params.set('search', query);
        }

        const result = await api.get(`/patients?${params.toString()}`);

        if (requestId !== bookingState.patientRequestId) {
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
            row.classList.toggle('selected', patient.id === bookingState.selectedPatientId);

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
            select.addEventListener('click', () => selectPatient(patient, row));

            row.append(info, select);
            results.append(row);
        });
    } catch (error) {
        if (requestId !== bookingState.patientRequestId) {
            return;
        }

        setMessage('patient-search-message', error.message, 'error');
    }
}

async function submitBooking(event) {
    event.preventDefault();
    showFormError('booking-error', '');

    const role = getStoredUser()?.role;
    const doctorId = document.getElementById('doctor').value;
    const reason = document.getElementById('reason').value.trim();

    if (role !== 'Patient' && !bookingState.selectedPatientId) {
        showFormError('booking-error', 'Select a patient before booking.');
        return;
    }

    if (!doctorId) {
        showFormError('booking-error', 'Choose a doctor.');
        return;
    }

    if (!bookingState.selectedSlot) {
        showFormError('booking-error', 'Choose an available slot.');
        return;
    }

    if (!reason) {
        showFormError('booking-error', 'Enter a reason for the visit.');
        return;
    }

    const body = {
        doctorId,
        startTime: bookingState.selectedSlot.startTime,
        reason
    };

    if (role !== 'Patient') {
        body.patientId = bookingState.selectedPatientId;
    }

    const button = document.getElementById('confirm-booking');
    setBusy(button, true, 'Booking...');

    try {
        const created = await api.post('/appointments', body);

        document.getElementById('reason').value = '';
        bookingState.selectedSlot = null;
        setMessage(
            'booking-message',
            `Appointment booked for ${formatDateInZone(created.startTime, bookingState.timeZone)} ` +
            `at ${formatTimeInZone(created.startTime, bookingState.timeZone)}.`,
            'success');

        await loadBookingSlots();
    } catch (error) {
        showFormError('booking-error', error.message);

        if (error.status === 409) {
            await loadBookingSlots();
        }
    } finally {
        setBusy(button, false);
    }
}

async function refreshSlotsForCurrentSelection() {
    const doctorId = document.getElementById('doctor')?.value;
    const date = document.getElementById('appointment-date')?.value;

    if (bookingState.ready && doctorId && date) {
        await loadBookingSlots();
    }
}

async function initBookingPage() {
    const form = document.getElementById('booking-form');

    if (!form || !requireAuth()) {
        return;
    }

    const user = getStoredUser();

    if (!canBookRole(user?.role)) {
        setMessage(
            'booking-message',
            'Only patients, receptionists, and administrators can book appointments.',
            'error');
        return;
    }

    bookingState.role = user.role;
    const appointmentsLink = document.querySelector('.page-header a.button.secondary');
    if (appointmentsLink && user.role !== 'Patient') {
        appointmentsLink.textContent = 'Appointments';
    }

    try {
        const config = await api.get('/config/clinic');
        bookingState.timeZone = config.timeZone || bookingState.timeZone;

        if (user.role === 'Patient') {
            const note = document.getElementById('self-booking-note');
            note.textContent = `Booking for ${user.fullName}`;
            note.hidden = false;
        } else {
            document.getElementById('patient-picker').hidden = false;

            let debounceTimer = 0;
            document.getElementById('patient-search').addEventListener('input', (event) => {
                window.clearTimeout(debounceTimer);
                debounceTimer = window.setTimeout(() => {
                    searchPatients(event.target.value.trim());
                }, 300);
            });
        }

        const params = new URLSearchParams(window.location.search);
        const requestedDoctorId = params.get('doctorId');
        let departmentId = params.get('departmentId') || '';

        if (!departmentId && requestedDoctorId) {
            try {
                const doctor = await api.get(`/doctors/${encodeURIComponent(requestedDoctorId)}`);
                departmentId = doctor.departmentId;
            } catch {
                departmentId = '';
            }
        }

        await loadBookingDepartments(departmentId);

        if (departmentId) {
            document.getElementById('department').value = departmentId;
            await loadBookingDoctors(departmentId, requestedDoctorId);
        }

        const dateInput = document.getElementById('appointment-date');
        dateInput.value = dateValueInZone(new Date(), bookingState.timeZone);
        document.getElementById('booking-panel').hidden = false;

        document.getElementById('department').addEventListener('change', async (event) => {
            clearSlotSelection();
            try {
                await loadBookingDoctors(event.target.value, null);
                await loadBookingSlots();
            } catch (error) {
                setMessage('booking-message', error.message, 'error');
            }
        });

        document.getElementById('doctor').addEventListener('change', () => {
            loadBookingSlots();
        });

        dateInput.addEventListener('change', () => {
            loadBookingSlots();
        });

        document.getElementById('refresh-slots').addEventListener('click', () => {
            loadBookingSlots();
        });

        form.addEventListener('submit', submitBooking);
        bookingState.ready = true;

        if (user.role !== 'Patient') {
            await searchPatients('');
        }

        await loadBookingSlots();
    } catch (error) {
        setMessage('booking-message', error.message, 'error');
    }
}

window.addEventListener('pageshow', (event) => {
    if (event.persisted) {
        refreshSlotsForCurrentSelection();
    }
});

document.addEventListener('visibilitychange', () => {
    if (!document.hidden) {
        refreshSlotsForCurrentSelection();
    }
});

document.addEventListener('DOMContentLoaded', initBookingPage);
