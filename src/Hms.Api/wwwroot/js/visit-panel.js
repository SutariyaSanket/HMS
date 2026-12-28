// The server supplies visit facts. Only the presentation and explicit selection live here.
const visitLabels = {
    watch: 'Notify me about earlier slots', stop: 'Stop notifications', watching: 'Watching for an earlier time',
    offer: 'Earlier time available', expires: 'Expires', accept: 'Accept earlier time', keepTime: 'Keep current appointment',
    current: 'Current time', earlier: 'Earlier time', keepNote: 'Keeping your time also stops these notifications.',
    saved: 'Preference saved.', moved: 'Appointment moved to the earlier time.',
    unavailableOffer: 'This offer is no longer available. Check your appointment time.',
    retryOffer: 'Could not confirm the change. Refresh before trying again.',
    find: 'Find a doctor', appointments: 'My appointments', history: 'Medical history', bills: 'My bills',
    services: 'Patient services', dashboard: 'Patient dashboard', greeting: 'Welcome', patient: 'Patient',
    today: 'Today’s visit', next: 'Next visit', switchVisit: 'Switch visit', token: 'Your token',
    Scheduled: 'Booked', Rescheduled: 'Moved', CheckedIn: 'Checked in', InConsultation: 'In consultation',
    Completed: 'Completed', Cancelled: 'Cancelled', NoShow: 'Missed visit', review: 'Schedule changed',
    empty: 'No upcoming visit', welcome: 'Choose a doctor and an available time when you’re ready.',
    book: 'Book appointment', view: 'View appointment', slip: 'Open booking slip', manage: 'Manage appointment',
    directions: 'Show directions', details: 'View visit details', summary: 'View summary', room: 'Room',
    floor: 'Floor', desk: 'Check in at reception', ask: 'Ask reception for directions.',
    ahead: 'People ahead', ref: 'Booking reference', changed: 'Please choose a new time or ask reception for help.',
    late: 'The appointment time has passed. Check with reception for an update.',
    pending: 'Summary pending', issued: 'Prescription released', released: 'Summary released',
    pendingTests: 'Reports pending', readyTests: 'Reports released', follow: 'Follow-up',
    Paid: 'Paid', Unpaid: 'Unpaid', bill: 'Bill', awaiting: 'Pending', updated: 'Updated',
    refresh: 'Refresh', retry: 'Retry', stale: 'Could not refresh. Visit information may be out of date.',
    slipError: 'The slip could not open. Check your connection and allow print windows.',
    cancel: 'Cancel appointment', keep: 'Keep appointment', confirm: 'Cancel this appointment?',
    cancelError: 'Cancellation could not be confirmed. Refresh and check the appointment.',
    visit: 'Visit', progress: 'Visit progress', unavailable: 'Details unavailable'
};
const visitState = {
    data: null, selection: null, busy: false, saving: false, stopped: false,
    timer: 0, stale: false, retryRequested: false
};
const guVisitLabels = {
    watch: 'વહેલો સમય મળે તો જાણ કરો', stop: 'સૂચનાઓ બંધ કરો', watching: 'વહેલો સમય મળશે ત્યારે જાણ કરીશું',
    offer: 'વહેલો સમય ઉપલબ્ધ છે', expires: 'સ્વીકારવાની સમયમર્યાદા', accept: 'વહેલો સમય સ્વીકારો', keepTime: 'હાલનો સમય રાખો',
    current: 'હાલનો સમય', earlier: 'વહેલો સમય', keepNote: 'હાલનો સમય રાખવાથી આ સૂચનાઓ બંધ થશે.',
    saved: 'પસંદગી સાચવી છે.', moved: 'મુલાકાતનો સમય વહેલો કર્યો છે.',
    unavailableOffer: 'આ સમય હવે ઉપલબ્ધ નથી. તમારી મુલાકાતનો સમય તપાસો.',
    retryOffer: 'ફેરફારની પુષ્ટિ મળી નથી. ફરી પ્રયાસ કરતાં પહેલાં તાજી માહિતી મેળવો.',
    find: 'ડૉક્ટર શોધો', appointments: 'મારી મુલાકાતો', history: 'તબીબી ઇતિહાસ', bills: 'મારાં બિલ',
    services: 'દર્દી સેવાઓ', dashboard: 'દર્દી ડૅશબોર્ડ', greeting: 'સ્વાગત છે', patient: 'દર્દી',
    today: 'આજની મુલાકાત', next: 'આગામી મુલાકાત', switchVisit: 'મુલાકાત પસંદ કરો', token: 'તમારો ટોકન',
    Scheduled: 'બુક થઈ', Rescheduled: 'સમય બદલાયો', CheckedIn: 'હાજરી નોંધાઈ', InConsultation: 'તપાસ ચાલુ છે',
    Completed: 'પૂર્ણ થઈ', Cancelled: 'રદ થઈ', NoShow: 'ગેરહાજર', review: 'સમયપત્રક બદલાયું',
    empty: 'કોઈ આગામી મુલાકાત નથી', welcome: 'તમારી અનુકૂળતા મુજબ ડૉક્ટર અને ઉપલબ્ધ સમય પસંદ કરો.',
    book: 'મુલાકાત બુક કરો', view: 'મુલાકાત જુઓ', slip: 'બુકિંગ સ્લિપ ખોલો', manage: 'મુલાકાતમાં ફેરફાર કરો',
    directions: 'માર્ગદર્શન જુઓ', details: 'મુલાકાતની વિગતો જુઓ', summary: 'સારાંશ જુઓ', room: 'રૂમ',
    floor: 'માળ', desk: 'રિસેપ્શન પર હાજરી નોંધાવો', ask: 'માર્ગદર્શન માટે રિસેપ્શન પર પૂછો.',
    ahead: 'તમારી આગળના દર્દીઓ', ref: 'બુકિંગ સંદર્ભ', changed: 'નવો સમય પસંદ કરો અથવા રિસેપ્શનની મદદ લો.',
    late: 'મુલાકાતનો સમય પસાર થઈ ગયો છે. હાલની સ્થિતિ માટે રિસેપ્શન પર પૂછો.',
    pending: 'સારાંશ બાકી છે', issued: 'પ્રિસ્ક્રિપ્શન ઉપલબ્ધ છે', released: 'સારાંશ ઉપલબ્ધ છે',
    pendingTests: 'બાકી રિપોર્ટ', readyTests: 'ઉપલબ્ધ રિપોર્ટ', follow: 'ફરી મુલાકાત',
    Paid: 'ચૂકવ્યું', Unpaid: 'ચૂકવવાનું બાકી', bill: 'બિલ', awaiting: 'બાકી', updated: 'છેલ્લું અપડેટ',
    refresh: 'તાજી માહિતી મેળવો', retry: 'ફરી પ્રયત્ન કરો', stale: 'તાજી માહિતી મળી નથી. અહીં જૂની માહિતી હોઈ શકે છે.',
    slipError: 'સ્લિપ ખૂલી નથી. ઇન્ટરનેટ જોડાણ તપાસો અને પ્રિન્ટ વિન્ડોને મંજૂરી આપો.',
    cancel: 'મુલાકાત રદ કરો', keep: 'મુલાકાત રાખો', confirm: 'શું આ મુલાકાત રદ કરવી છે?',
    cancelError: 'રદ થયાની પુષ્ટિ મળી નથી. તાજી માહિતી મેળવી મુલાકાત તપાસો.',
    visit: 'મુલાકાત', progress: 'મુલાકાતની પ્રગતિ', unavailable: 'વિગતો ઉપલબ્ધ નથી'
};
let visitLanguage = localStorage.getItem('hms.visitLanguage') === 'gu' ? 'gu' : 'en';
const visitText = key => (visitLanguage === 'gu' ? guVisitLabels[key] : visitLabels[key]) || key;

function localizeVisit() {
    const lang = visitLanguage;
    document.dispatchEvent(new Event('visit-language'));
    const panel = document.getElementById('visit-panel');
    panel.lang = lang;
    panel.querySelectorAll('[data-lang]').forEach(button => {
        button.setAttribute('aria-pressed', String(button.dataset.lang === lang));
    });
    document.querySelectorAll('[data-visit-label]').forEach(label => {
        label.lang = lang;
        label.textContent = visitText(label.dataset.visitLabel);
    });
    const shortcuts = document.querySelector('.patient-shortcuts');
    shortcuts.setAttribute('aria-label',visitText('services'));
    shortcuts.lang = lang;
    const title = document.querySelector('.topbar-title');
    if (title) {
        title.lang = lang;
        title.textContent = visitText('dashboard');
    }
    const translations = {
        'Dashboard': 'ડૅશબોર્ડ', 'Doctors': 'ડૉક્ટરો', 'Book Appointment': guVisitLabels.book,
        'My Appointments': guVisitLabels.appointments, 'My History': guVisitLabels.history,
        'My Invoices': guVisitLabels.bills, 'My Profile': 'મારી પ્રોફાઇલ', 'Sign out': 'સાઇન આઉટ'
    };
    document.querySelectorAll('.sidebar-nav a, .sidebar-logout').forEach(node => {
        node.dataset.originalLabel ||= node.textContent;
        const label = node.dataset.originalLabel;
        node.textContent = lang === 'gu' ? translations[label] || label : label;
        node.lang = lang;
    });
    document.querySelector('.topbar-menu-btn')?.setAttribute('aria-label', lang === 'gu' ? 'મેનુ ખોલો અથવા બંધ કરો' : 'Toggle navigation menu');
    const greeting = document.getElementById('patient-greeting');
    greeting.lang = lang;
    greeting.textContent = visitText('greeting')+', '+(getStoredUser()?.fullName || visitText('patient'));
    const directionsOpen = document.getElementById('visit-directions')?.hidden === false;
    renderVisit();
    if (directionsOpen) {
        document.getElementById('visit-directions').hidden = false;
        document.querySelector('[aria-controls="visit-directions"]').setAttribute('aria-expanded','true');
    }
    if (visitState.data) updateVisitTime();
}

function updateVisitTime() {
    document.getElementById('visit-updated').textContent = visitText('updated')+' '+visitDate(visitState.data.asOf,true);
}

function visitDate(value, time = false) {
    return new Intl.DateTimeFormat(visitLanguage+'-IN', {
        timeZone: patientDashboardState.timeZone,
        ...(time ? {hour: 'numeric', minute: '2-digit'} : {day: 'numeric', month: 'short', year: 'numeric'})
    }).format(new Date(value));
}

function visitPriority(v) {
    if (v.status === 'InConsultation') return 0;
    if (v.status === 'CheckedIn') return 1;
    if (v.offer) return 2.5;
    if (['Scheduled','Rescheduled'].includes(v.status)) return v.today ? 2 : 4;
    if (v.today && v.status === 'Completed') return 3;
    return 5;
}

function visitButton(key, handler, primary = false) {
    const button = pdElement('button', primary ? 'button visit-main' : 'link-button', visitText(key));
    button.type = 'button';
    button.addEventListener('click', handler);
    return button;
}

function visitLink(key, href, primary = false) {
    const link = pdElement('a', primary ? 'button visit-main' : 'link-button', visitText(key));
    link.href = href;
    return link;
}

function renderVisit() {
    const byId = id => document.getElementById(id);
    const t = visitText;
    const data = visitState.data;
    const host = byId('visit-content');
    const picker = byId('visit-picker');
    const ordered = [...(data?.items || [])].sort((a,b) => visitPriority(a) - visitPriority(b));
    const v = ordered.find(item => item.id === visitState.selection) || ordered[0];
    byId('next-visit-heading').textContent = !v || v.today ? t('today') : (visitPriority(v) === 5 ? t('visit') : t('next'));
    picker.hidden = ordered.length < 2;
    picker.setAttribute('aria-label', t('switchVisit'));
    picker.replaceChildren(...ordered.map(item => new Option(
        [item.offer ? t('offer') : t(item.status),visitDate(item.startTime),visitDate(item.startTime,true),item.doctor].join(' · '),item.id)));
    if (v) picker.value = v.id;
    byId('visit-refresh').textContent = t('refresh');
    byId('visit-retry').textContent = t('retry');
    byId('visit-warning').querySelector('span').textContent = t('stale');
    host.replaceChildren();
    if (!data) return;
    if (!v) {
        host.append(pdElement('h3','',t('empty')),pdElement('p','',t('welcome')),
            visitLink('book','/pages/book-appointment.html',true));
        return;
    }

    const status = v.status;
    const scheduled = ['Scheduled','Rescheduled'].includes(status);
    const ended = ['Cancelled','NoShow'].includes(status);
    const review = v.needsReschedule && !ended && status !== 'Completed';
    const info = pdElement('div','visit-info');
    const token = pdElement('div','visit-token');
    const number = pdElement('strong','',v.tokenNumber || '—');
    number.id = 'next-visit-token';
    token.append(pdElement('span','',t('token')),number);
    const main = pdElement('div','visit-facts');
    const badge = pdElement('span','visit-status',t(review ? 'review' : status));
    badge.id = 'next-visit-status';
    const location = [v.department, v.floor && t('floor')+' '+v.floor, v.room && t('room')+' '+v.room]
        .filter(Boolean).join(' · ');
    main.append(badge, pdElement('h3','',v.doctor || t('unavailable')),
        pdElement('p','visit-when',visitDate(v.startTime)+' · '+visitDate(v.startTime,true)+' – '+visitDate(v.endTime,true)),
        pdElement('p','',location || t('ask')));
    const reference = pdElement('p','visit-reference',t('ref')+' ');
    const id = pdElement('bdi','',v.id);
    id.id = 'next-visit-reference';
    reference.append(id);
    main.append(reference);
    if (!ended) info.append(token);
    info.append(main);
    host.append(info);
    if (!ended && !review) {
        const steps = ['Scheduled','CheckedIn','InConsultation','Completed'];
        const current = Math.max(0,steps.indexOf(status));
        const progress = pdElement('ol','visit-progress');
        progress.setAttribute('aria-label',t('progress'));
        steps.forEach((key,i) => {
            const item = pdElement('li', i <= current ? 'reached' : '', t(key));
            if (i === current) item.setAttribute('aria-current','step');
            progress.append(item);
        });
        host.append(progress);
    }
    const note = text => host.append(pdElement('p','visit-note',text));
    if (review) note(t('changed'));
    else if (scheduled && v.today) note(v.pastTime ? t('late') : t('desk'));
    else if (v.peopleAhead != null) note(t('ahead')+' · '+v.peopleAhead);
    if (status === 'Completed') {
        const results = [t(v.signed ? 'released' : 'pending'), v.prescription && t('issued'),
            v.pendingReports && t('pendingTests')+' '+v.pendingReports,
            v.releasedReports && t('readyTests')+' '+v.releasedReports,
            t('bill')+' · '+t(v.bill || 'awaiting'), v.followUp && t('follow')+' '+visitDate(v.followUp)];
        note(results.filter(Boolean).join('  •  '));
    }

    const actions = pdElement('div','visit-actions');
    actions.id = 'next-visit-actions';
    const target = '/pages/appointments.html?search='+encodeURIComponent(v.id);
    const slip = async event => {
        const button = event.currentTarget;
        button.disabled = true;
        try { await printProtectedText('/appointments/'+v.id+'/slip',t('slip')); }
        catch { showToast(t('slipError'),'error'); }
        finally { button.disabled = false; }
    };
    if (ended) actions.append(visitLink('book','/pages/book-appointment.html',true));
    else if (review) actions.append(visitLink('manage',target,true));
    else if (scheduled && v.today) actions.append(visitButton('slip',slip,!v.offer));
    else if (status === 'CheckedIn') {
        const directions = pdElement('p','visit-note',[location, (!v.room || !v.floor) && t('ask')].filter(Boolean).join(' · '));
        directions.id = 'visit-directions';
        directions.hidden = true;
        const button = visitButton('directions',() => {
            directions.hidden = !directions.hidden;
            button.setAttribute('aria-expanded',String(!directions.hidden));
        },true);
        button.setAttribute('aria-controls',directions.id);
        button.setAttribute('aria-expanded','false');
        actions.append(button);
        host.append(directions);
    } else if (v.signed) {
        const summaryId = 'summary-'+v.id;
        actions.append(visitLink('summary',byId(summaryId) ? '#'+summaryId : '/pages/patient-history.html',true));
    } else actions.append(visitLink(scheduled ? 'view' : 'details',target,!v.offer));
    if (scheduled && v.today && !review) actions.append(visitLink('manage',target));
    if (!ended && (!scheduled || !v.today || review)) actions.append(visitButton('slip',slip));
    if (scheduled && Date.parse(v.startTime)-Date.parse(data.asOf) >= 7200000) actions.append(visitButton('cancel',async event => {
        const button = event.currentTarget;
        if (!await confirmDialog(t('confirm')+' '+v.doctor+' · '+visitDate(v.startTime)+' '+visitDate(v.startTime,true),
            {title:t('cancel'),danger:true,confirmLabel:t('cancel'),cancelLabel:t('keep')})) return;
        button.disabled = true;
        try {
            await api.delete('/appointments/'+v.id+'?reason=Patient%20cancelled');
            visitState.selection = null;
        } catch { showToast(t('cancelError'),'error'); }
        finally { button.disabled = false; await refreshVisit(); }
    }));
    host.append(actions);
    if (v.earlierEligible) renderEarlierChoice(host,v);
    byId('visit-live').textContent = [v.doctor,badge.textContent, v.peopleAhead != null ? t('ahead')+' '+v.peopleAhead : ''].join(' ');
}

function renderEarlierChoice(host, visit) {
    const t = visitText;
    const card = pdElement('div','earlier-choice');
    const offer = visit.offer;
    const stamp = value => visitDate(value)+' · '+visitDate(value,true);
    const act = async (choice) => {
        if (visitState.saving) return;
        visitState.saving = true;
        card.querySelectorAll('button').forEach(button => button.disabled = true);
        const path = '/appointments/'+visit.id+'/earlier';
        try {
            if (choice === 'accept') await api.post(path+'/accept',{key:offer.key});
            else await api.put(path,{enabled:choice === 'watch'});
            visitState.selection = visit.id;
            showToast(t(choice === 'accept' ? 'moved' : 'saved'));
        } catch (error) {
            showToast(t(error.status === 409 ? 'unavailableOffer' : 'retryOffer'),'error');
        } finally {
            visitState.saving = false;
            card.querySelectorAll('button').forEach(button => button.disabled = false);
            await refreshVisit();
        }
    };
    if (offer) {
        card.classList.add('has-offer');
        const title = pdElement('strong','',t('offer'));
        title.setAttribute('role','status');
        card.append(title,pdElement('p','',t('current')+' · '+stamp(visit.startTime)),
            pdElement('p','',t('earlier')+' · '+stamp(offer.startTime)),
            pdElement('p','',t('expires')+' · '+stamp(offer.expiresAt)));
        const buttons = pdElement('div','visit-actions');
        buttons.append(visitButton('accept',()=>act('accept'),true),
            visitButton('keepTime',()=>act('stop')));
        card.append(buttons,pdElement('small','',t('keepNote')));
    } else if (visit.watching) {
        card.append(pdElement('span','',t('watching')),visitButton('stop',()=>act('stop')));
    } else card.append(visitButton('watch',()=>act('watch')));
    host.append(card);
}

async function refreshVisit(event) {
    if (visitState.stopped || document.hidden) return;
    if (visitState.saving || visitState.busy) {
        visitState.retryRequested = true;
        return;
    }
    visitState.retryRequested = false;
    clearTimeout(visitState.timer);
    visitState.busy = true;
    try {
        const data = await api.get('/patients/me/visits');
        if (visitState.stopped) return;
        const changed = JSON.stringify(data.items) !== JSON.stringify(visitState.data?.items);
        if (changed || visitState.stale || event?.type === 'click') await loadPatientDashboard();
        if (visitState.stopped) return;
        visitState.data = data;
        visitState.stale = false;
        if (changed) renderVisit();
        updateVisitTime();
    } catch {
        if (visitState.stopped) return;
        if (!visitState.data) {
            await loadPatientDashboard();
            renderVisit();
            document.getElementById('patient-overview').hidden = false;
        }
        visitState.stale = true;
    } finally {
        visitState.busy = false;
        document.getElementById('visit-warning').hidden = !visitState.stale;
        if (!visitState.stopped && !document.hidden) {
            visitState.timer = setTimeout(refreshVisit,visitState.retryRequested ? 0 : 15000);
        }
    }
}

function startVisitPanel() {
    localizeVisit();
    document.querySelectorAll('[data-lang]').forEach(button => {
        button.addEventListener('click',() => {
            visitLanguage = button.dataset.lang;
            localStorage.setItem('hms.visitLanguage',visitLanguage);
            localizeVisit();
        });
    });
    document.getElementById('visit-picker').addEventListener('change',event => {
        visitState.selection = event.target.value;
        renderVisit();
    });
    for (const id of ['visit-refresh','visit-retry']) document.getElementById(id).addEventListener('click',refreshVisit);
    document.addEventListener('visibilitychange',() => {
        clearTimeout(visitState.timer);
        if (!document.hidden) refreshVisit();
    });
    window.addEventListener('offline',() => {
        visitState.stale = true;
        document.getElementById('visit-warning').hidden = false;
    });
    window.addEventListener('online',refreshVisit);
    const stop = () => { visitState.stopped = true; clearTimeout(visitState.timer); };
    window.addEventListener('session-ended',stop);
    window.addEventListener('pagehide',stop);
    return refreshVisit();
}
