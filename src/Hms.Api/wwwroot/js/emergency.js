// Both dashboards use the same request lifecycle. Only reception can record an arrival.
function startEmergencyPanel(profile) {
    const byId = id => document.getElementById(id);
    const panel = byId('emergency-panel');
    if (panel.dataset.started) return;
    panel.dataset.started = 'true';
    const staff = !profile;
    const path = '/emergency-requests';
    const form = byId('emergency-form');
    const callback = byId('em-callback');
    const list = byId('em-list');
    const result = byId('em-result');
    const updated = byId('em-updated');
    const submit = form.querySelector('[type=submit]');
    const gu = () => !staff && visitLanguage === 'gu';
    const labels = {
        title: ['Emergency Appointment', 'તાત્કાલિક મુલાકાત'],
        close: ['Close', 'બંધ કરો'],
        warning: ['For a medical emergency in India, call 112 now. Do not wait for an online reply. This form does not dispatch an ambulance.',
            'ભારતમાં તબીબી કટોકટી માટે હમણાં જ 112 પર કૉલ કરો. ઑનલાઇન જવાબની રાહ ન જુઓ. આ ફોર્મથી એમ્બ્યુલન્સ મોકલાતી નથી.'],
        demo: ['College demo only. Requests are simulated and are not monitored.', 'ફક્ત કૉલેજ ડેમો. આ નમૂનાની વિનંતીઓ પર દેખરેખ રાખવામાં આવતી નથી.'],
        call: ['Call 112', '112 પર કૉલ કરો'], name: ['Patient name', 'દર્દીનું નામ'],
        callback: ['Confirm callback number', 'ફોન નંબરની ખાતરી કરો'],
        reason: ['Short reason (optional)', 'ટૂંકું કારણ (વૈકલ્પિક)'],
        submit: ['Send simulated request', 'નમૂનાની વિનંતી મોકલો'],
        newRequest: ['New request', 'નવી વિનંતી'], refresh: ['Refresh requests', 'વિનંતીઓ તાજી કરો'],
        updated: ['Updated', 'અપડેટ કર્યું'], stale: ['Refresh failed. Information may be out of date.', 'માહિતી તાજી થઈ નથી. જૂની માહિતી હોઈ શકે છે.'],
        Submitted: ['Submitted — awaiting reception review', 'મોકલ્યું — રિસેપ્શનની સમીક્ષાની રાહ છે'],
        Acknowledged: ['Reception acknowledged', 'રિસેપ્શને નોંધ લીધી'],
        Contacted: ['Reception recorded contact', 'રિસેપ્શને સંપર્ક નોંધ્યો'],
        HandedOff: ['Handed over to the clinical team', 'તબીબી ટીમને સોંપ્યું'],
        Arrived: ['Arrival confirmed', 'હાજરીની પુષ્ટિ થઈ'],
        saved: ['Request saved', 'વિનંતી નોંધાઈ'],
        token: ['Token', 'ટોકન'], retry: ['Retry safely', 'સુરક્ષિત રીતે ફરી પ્રયાસ કરો'],
        failed: ['Submission could not be verified. Retry safely to check the same request.', 'વિનંતીની પુષ્ટિ થઈ નથી. એ જ વિનંતી માટે ફરી પ્રયાસ કરો.'],
        invalid: ['Request not sent. Confirm a 10-digit callback number.', 'વિનંતી મોકલાઈ નથી. ૧૦ અંકના ફોન નંબરની ખાતરી કરો.']
    };
    const t = key => labels[key][gu() ? 1 : 0];
    const time = value => new Date(value).toLocaleString(gu() ? 'gu-IN' : 'en-IN', {
        timeZone: 'Asia/Kolkata', dateStyle: 'medium', timeStyle: 'short'
    });
    const node = (tag, text, className = '') => {
        const el = document.createElement(tag);
        el.textContent = text;
        el.className = className;
        return el;
    };
    function button(text, click) {
        const el = node('button', text, 'button secondary');
        el.type = 'button';
        el.addEventListener('click', click);
        return el;
    }
    function request(suffix = '', body) {
        return apiRequest(path + suffix, {
            method: body ? 'POST' : 'GET', body, signal: AbortSignal.timeout(12000)
        });
    }

    let rows = [], checked, timer, retry, selected, attachTo, savedReference;
    let reading = false, writing = false, stopped = false, dismissed = false, stale = false;
    function notice(message = '', error = false) {
        result.textContent = message;
        result.dataset.tone = error ? 'error' : 'success';
    }
    function showForm(open) {
        form.hidden = !open;
        byId('em-new').hidden = open;
        if (staff) {
            byId('em-lookup').hidden = !open && !attachTo;
            byId('em-attach').hidden = !attachTo;
        }
    }
    function startForm() {
        savedReference = null;
        notice();
        if (staff) {
            attachTo = null;
            choose(null);
            byId('em-source').value = 'WalkIn';
            sourceChanged();
        } else {
            const current = patientDashboardState.patient;
            byId('em-name').value = current.fullName;
            callback.value = current.phone || '';
        }
        showForm(true);
        (staff ? byId('em-source') : callback).focus();
    }
    function displayPatientPanel(show) {
        panel.hidden = !show;
        byId('emergency-open').setAttribute('aria-expanded', String(show));
    }
    function localize() {
        panel.lang = visitLanguage;
        document.querySelectorAll('[data-em]').forEach(el => el.textContent = t(el.dataset.em));
        if (savedReference) notice(t('saved') + ' · ' + savedReference);
        if (retry) {
            submit.textContent = t('retry');
            notice(t('failed'), true);
        }
        render(true);
    }
    function updateClock() {
        updated.textContent = stale ? t('stale') : checked ? t('updated') + ' ' + time(checked) : '…';
        updated.dataset.tone = stale ? 'error' : '';
        for (const elapsed of list.querySelectorAll('[data-since]')) {
            const minutes = Math.max(0, Math.floor((Date.now() - Date.parse(elapsed.dataset.since)) / 60000));
            elapsed.textContent = minutes ? ' · ' + minutes + ' min ago' : ' · Just now';
        }
    }
    function card(item) {
        const row = document.createElement('article');
        row.dataset.id = item.id;
        if (!item.acknowledged) row.dataset.pending = '';
        row.append(node('strong', t(item.status)));
        const meta = node('p', item.reference + ' · ' + time(item.submittedAt), 'em-meta');
        if (staff) {
            const elapsed = node('span', '');
            elapsed.dataset.since = item.submittedAt;
            meta.append(elapsed);
        }
        row.append(meta);
        if (item.arrival) {
            const a = item.arrival;
            row.append(node('p', time(a.startTime) + ' · ' + t('token') + ' ' + a.tokenNumber +
                ' · ' + (staff ? a.status : visitText(a.status))));
        }
        if (staff) staffControls(row, item);
        return row;
    }
    function render(force = false) {
        if (staff) {
            const count = rows.filter(row => !row.acknowledged).length;
            byId('em-count').textContent = count + ' unacknowledged';
        } else if (rows.length && !dismissed) displayPatientPanel(true);
        // Retain keyboard focus and doctor selections across background refreshes.
        const old = new Map([...list.children].map(row => [row.dataset.id, row]));
        rows.forEach((item, index) => {
            let row = old.get(item.id);
            old.delete(item.id);
            const version = JSON.stringify(item);
            if (force || row?.version !== version) {
                row?.remove();
                row = card(item);
                row.version = version;
            }
            if (list.children[index] !== row) list.insertBefore(row, list.children[index] || null);
        });
        old.forEach(row => row.remove());
        updateClock();
    }
    function schedule() {
        clearTimeout(timer);
        if (!stopped && !document.hidden && navigator.onLine)
            timer = setTimeout(refresh, staff ? 10000 : 15000);
    }
    async function refresh() {
        if (reading || writing || stopped || document.hidden) return;
        reading = true;
        const previous = rows;
        try {
            const data = await request();
            if (stopped || writing || previous !== rows) return;
            rows = data;
            checked = new Date();
            stale = false;
            render();
        } catch {
            stale = true;
            updateClock();
        } finally {
            reading = false;
            schedule();
        }
    }
    function accept(item) {
        rows = [item, ...rows.filter(row => row.id !== item.id)];
        render();
        list.scrollTop = 0;
    }
    function freeze(locked) {
        for (const element of form.elements) element.disabled = locked && element !== submit;
        if (staff) byId('em-lookup').inert = locked;
    }
    form.addEventListener('submit', async event => {
        event.preventDefault();
        if (writing) return;
        const body = retry || {
            requestKey: crypto.randomUUID(), callback: callback.value.trim(), reason: byId('em-reason').value.trim(),
            source: staff ? byId('em-source').value : 'Portal',
            patientId: selected?.id, handedOff: staff && byId('em-handed').checked
        };
        writing = true;
        submit.disabled = true;
        freeze(true);
        notice();
        try {
            const item = await request('', body);
            retry = null;
            freeze(false);
            form.reset();
            if (staff) choose(null);
            showForm(false);
            accept(item);
            savedReference = item.reference;
            notice(t('saved') + ' · ' + savedReference);
        } catch (error) {
            if (error.status >= 400 && error.status < 500) {
                retry = null;
                freeze(false);
                notice(staff ? 'Request not saved. ' + error.message : t('invalid'), true);
            } else {
                retry = body;
                notice(t('failed'), true);
            }
        } finally {
            submit.textContent = retry ? t('retry') : staff ? 'Record request' : t('submit');
            writing = submit.disabled = false;
            schedule();
        }
    });

    async function change(item, action, extra = {}) {
        if (writing) return;
        writing = list.inert = true;
        notice();
        try {
            const next = await request('/' + item.id, {action, ...extra});
            if (action === 'Attach') cancelStaffForm();
            accept(next);
            notice(next.reference + ' · ' + t(next.status));
            if (action === 'Arrived') loadTodayAppointments();
        } catch (error) {
            notice(error.status >= 400 && error.status < 500 ? error.message :
                'Update could not be verified. Refresh and retry the same action.', true);
        } finally {
            writing = list.inert = false;
            refresh();
        }
    }
    function staffControls(row, item) {
        const source = {Portal: 'Patient portal', Phone: 'Phone', WalkIn: 'Walk-in'}[item.source];
        const name = item.patientName ? item.patientName + ' · ' + item.uhid : 'Patient not linked';
        row.append(node('p', source + ' · ' + name));
        if (item.reason) row.append(node('p', item.reason));
        const controls = node('div', '', 'em-actions');
        if (!item.acknowledged) controls.append(button('Acknowledge', () => change(item, 'Acknowledged')));
        if (item.callback) {
            const link = node('a', 'Call ' + item.callback);
            link.href = 'tel:' + item.callback;
            controls.append(link);
            if (!item.contacted) controls.append(button('Record contact', () => change(item, 'Contacted')));
        }
        if (!item.handedOff) controls.append(button('Record clinical handoff', () => change(item, 'HandedOff')));
        if (!item.patientName) {
            controls.append(button('Link patient', () => {
                if (retry || writing || !form.hidden) return notice('Finish the open request first.', true);
                attachTo = item;
                choose(null);
                showForm(false);
                byId('em-new').hidden = true;
                byId('em-search').focus();
            }));
        } else if (!item.arrival) {
            const doctors = document.createElement('select');
            doctors.setAttribute('aria-label', 'Emergency doctor for confirmed arrival');
            doctors.add(new Option('Choose emergency doctor', ''));
            receptionState.doctors.filter(doc => doc.departmentCode === 'EMR')
                .forEach(doc => doctors.add(new Option(doc.fullName, doc.id)));
            const arrive = button('Confirm arrival', () => change(item, 'Arrived', {doctorId: doctors.value}));
            arrive.disabled = true;
            doctors.onchange = () => arrive.disabled = !doctors.value;
            const group = node('div', '', 'em-arrive');
            group.append(doctors, arrive);
            controls.append(group);
        }
        row.append(controls);
    }
    function choose(patient) {
        selected = patient;
        byId('em-search').value = '';
        byId('em-matches').replaceChildren();
        byId('em-selection').textContent = patient ? patient.fullName + ' · ' + patient.uhid : 'No patient selected';
        byId('em-clear').hidden = !patient;
        byId('em-confirm').disabled = !patient;
        if (attachTo) byId('em-confirm').textContent = 'Link to ' + attachTo.reference;
        callback.value = patient?.phone || '';
    }
    function sourceChanged() {
        callback.required = byId('em-source').value === 'Phone';
        byId('em-phone-label').textContent = callback.required ? 'Callback number' : 'Callback number (optional)';
    }
    function cancelStaffForm() {
        receptionState.emergencyRegistration = null;
        attachTo = null;
        form.reset();
        choose(null);
        showForm(false);
    }
    function setupDesk() {
        panel.hidden = false;
        byId('em-source').onchange = sourceChanged;
        byId('em-cancel').onclick = byId('em-back').onclick = cancelStaffForm;
        byId('em-confirm').onclick = () => change(attachTo, 'Attach', {patientId: selected.id});
        byId('em-clear').onclick = () => choose(null);
        const search = byId('em-search');
        const matches = byId('em-matches');
        search.oninput = () => {
            matches.replaceChildren();
            if (selected) {
                const query = search.value;
                choose(null);
                search.value = query;
            }
        };
        search.onkeydown = event => { if (event.key === 'Enter') byId('em-find').click(); };
        byId('em-find').onclick = async () => {
            const query = search.value.trim();
            if (query.length < 2) {
                matches.textContent = 'Enter at least two characters.';
                return;
            }
            try {
                const people = await request('/lookup', {search: query});
                if (search.value.trim() !== query) return;
                matches.textContent = people.length ? '' : 'No matches. Register a walk-in or continue without registration.';
                for (const person of people) {
                    const pick = button(person.fullName + ' · ' + person.uhid + ' · ' + person.phone, () => choose(person));
                    matches.append(pick);
                }
            } catch { matches.textContent = 'Could not search. Please retry.'; }
        };
        byId('register-details').addEventListener('toggle', event => {
            if (!event.target.open) receptionState.emergencyRegistration = null;
        });
        byId('em-register').onclick = () => {
            receptionState.emergencyRegistration = patient => {
                choose(patient);
                panel.scrollIntoView();
                (attachTo ? byId('em-confirm') : callback).focus();
            };
            byId('register-details').open = true;
            byId('reg-fullName').focus();
        };
        document.addEventListener('desk-doctors', () => render(true));
    }
    if (staff) setupDesk();
    else {
        byId('emergency-open').onclick = () => {
            dismissed = false;
            displayPatientPanel(true);
            if (form.hidden) startForm();
            byId('emergency-title').focus({preventScroll: true});
            panel.scrollIntoView({block: 'start'});
        };
        byId('emergency-close').onclick = () => {
            dismissed = true;
            displayPatientPanel(false);
            byId('emergency-open').focus();
        };
        document.addEventListener('visit-language', localize);
        localize();
    }
    byId('em-new').onclick = startForm;
    byId('em-refresh').onclick = refresh;
    document.addEventListener('visibilitychange', () => document.hidden ? clearTimeout(timer) : refresh());
    window.addEventListener('offline', () => { stale = true; clearTimeout(timer); updateClock(); });
    window.addEventListener('online', refresh);
    function stop() { stopped = true; clearTimeout(timer); }
    window.addEventListener('session-ended', stop);
    window.addEventListener('pagehide', stop);
    refresh();
}
