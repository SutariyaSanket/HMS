const bookingState = {
    timeZone: 'Asia/Kolkata',
    role: '',
    selectedPatientId: null,
    selectedPatientName: '',
    selectedSlot: null,
    patientRequestId: 0,
    slotRequestId: 0,
    ready: false,
    followUpOfId: null
};

// Keep only the scheduling choice for a short reauthentication in this tab.
// Never carry the reason, a staff patient selection or a credential across login.
const bookingResumeKey = 'hms.resumeBooking';
window.addEventListener('booking-session-expired', () => {
    const user = getStoredUser();
    if (user?.role !== 'Patient' || !bookingState.ready) return;
    const selection = {
        userId: user.id, expires: Date.now() + 600000,
        doctorId: document.getElementById('doctor').value,
        date: document.getElementById('appointment-date').value,
        start: bookingState.selectedSlot?.startTime,
        followUpId: document.getElementById('follow-up-booking').checked ? bookingState.followUpOfId : null
    };
    sessionStorage.setItem(bookingResumeKey, JSON.stringify(selection));
});

function bookingParams(user) {
    const params = new URLSearchParams(location.search);
    const pending = sessionStorage.getItem(bookingResumeKey);
    sessionStorage.removeItem(bookingResumeKey);
    if (pending && !location.search && user.role === 'Patient') {
        try {
            const saved = JSON.parse(pending);
            if (saved.userId === user.id && saved.expires > Date.now()) {
                for (const key of ['doctorId', 'date', 'start', 'followUpId']) {
                    if (saved[key]) params.set(key, saved[key]);
                }
            }
        } catch { /* Ignore a damaged temporary selection. */ }
    }
    return params;
}

function canBookRole(role) {
    return role === 'Patient' || role === 'Receptionist' || role === 'Admin';
}

async function loadBookingDepartments(selectedDepartmentId) {
    const select = document.getElementById('department');
    const placeholder = document.createElement('option');
    placeholder.value = '';
    placeholder.textContent = 'Choose department';
    select.replaceChildren(placeholder);

    const result = await api.getAll('/departments');

    result.items.filter(item => item.isActive !== false && item.code !== 'EMR').forEach((department) => {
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
    const result = await api.getAll(
        `/doctors?departmentId=${encodeURIComponent(departmentId)}`);

    if (document.getElementById('department').value !== departmentId) return;
    result.items.filter(item => item.isActive !== false).forEach((doctor) => {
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
        doctorId: document.getElementById('doctor').value,
        date: document.getElementById('appointment-date').value,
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

async function loadBookingSlots(requestedStart) {
    const requestId = ++bookingState.slotRequestId;
    const doctorId = document.getElementById('doctor').value;
    const date = document.getElementById('appointment-date').value;
    const list = document.getElementById('slots-list');

    const previous = bookingState.selectedSlot;
    const start = requestedStart || (previous?.doctorId === doctorId && previous.date === date
        ? previous.startTime : null);
    if (!start) clearSlotSelection();
    document.getElementById('confirm-booking').disabled = true;
    list.replaceChildren();

    if (!doctorId || !date) {
        setMessage('slots-message', 'Choose a doctor and date to view free slots.', 'empty');
        return;
    }

    setMessage('slots-message', 'Loading free slots…', 'loading');

    try {
        const schedule = await api.get(
            `/doctors/${encodeURIComponent(doctorId)}/slots?date=${encodeURIComponent(date)}`);
        const slots = schedule.filter(slot => slot.status === 'Available');

        if (requestId !== bookingState.slotRequestId || document.getElementById('doctor').value !== doctorId
            || document.getElementById('appointment-date').value !== date) {
            return;
        }

        clearSlotSelection();
        list.replaceChildren();
        if (start && !slots.some(slot => slot.startTime === start)) {
            showFormError('booking-error', 'That slot is no longer available. Choose another time or date.');
        }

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
            if (start === slot.startTime) selectBookingSlot(slot, button);
        });
        document.getElementById('confirm-booking').disabled = false;
    } catch (error) {
        if (requestId !== bookingState.slotRequestId) return;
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

    const button = document.getElementById('confirm-booking');
    if (button.disabled) return;
    setMessage('booking-message', '', '');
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

    if (bookingState.followUpOfId
        && document.getElementById('follow-up-booking').checked) {
        body.type = 'FollowUp';
        body.followUpOfId = bookingState.followUpOfId;
    }

    setBusy(button, true, 'Booking...');

    try {
        const created = await api.post('/appointments', body);

        document.getElementById('reason').value = '';
        bookingState.selectedSlot = null;
        setMessage(
            'booking-message',
            `Appointment booked for ${formatDateInZone(created.startTime, bookingState.timeZone)} ` +
            `at ${formatTimeInZone(created.startTime, bookingState.timeZone)}. Token ${created.tokenNumber} · Reference ${created.id}.`,
            'success');

        await loadBookingSlots();
    } catch (error) {
        showFormError('booking-error', error.message);

        if (error.status === 409) {
            clearSlotSelection();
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

    if (!form || !(await requireAuth())) {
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

        const params = bookingParams(user);
        const requestedDoctorId = params.get('doctorId');
        let departmentId = params.get('departmentId') || '';
        const followUpId = params.get('followUpId');
        const requestedPatientId = params.get('patientId');

        if (followUpId) {
            try {
                const prior = await api.get(`/appointments/${encodeURIComponent(followUpId)}`);
                bookingState.followUpOfId = followUpId;
                document.getElementById('follow-up-row').hidden = false;
                document.getElementById('follow-up-note').textContent =
                    `Follow-up to ${prior.doctorName || 'prior visit'} on ` +
                    `${formatDateInZone(prior.startTime, bookingState.timeZone)}` +
                    `${prior.reason ? ` · ${prior.reason}` : ''}`;
            } catch {
                setMessage('booking-message', 'Could not verify the previous visit. Reopen the follow-up from your appointments.', 'error');
                return;
            }
        }

        if (requestedPatientId && user.role !== 'Patient') {
            try {
                const patient = await api.get(`/patients/${encodeURIComponent(requestedPatientId)}`);
                bookingState.selectedPatientId = patient.id;
                bookingState.selectedPatientName = patient.fullName;
                document.getElementById('selected-patient').textContent =
                    `Selected patient: ${patient.fullName} (${patient.phone})`;
            } catch {
                bookingState.selectedPatientId = null;
            }
        }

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
        dateInput.min = dateValueInZone(new Date(), bookingState.timeZone);
        dateInput.value = params.get('date') || '';
        if (!dateInput.value || dateInput.value < dateInput.min) dateInput.value = dateInput.min;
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

        await loadBookingSlots(params.get('start'));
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
