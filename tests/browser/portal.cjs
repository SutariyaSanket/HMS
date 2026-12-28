// Opt in only after starting the application with the isolated environment in
// tests/backend/visit.py. Uses a temporary playwright-core installation and Chrome.
// Creates synthetic records. Never attach to a user's profile or log form values.
const {chromium} = require('playwright-core');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const crypto = require('node:crypto');
const base = 'http://127.0.0.1:5198';
const {Mongo__Database, Mongo__ConnectionString, ASPNETCORE_URLS} = process.env;
if (Mongo__Database !== 'sanjivani_01_test' || Mongo__ConnectionString !== 'mongodb://127.0.0.1:27964' || ASPNETCORE_URLS !== base)
    throw Error('Start the isolated local demo and export the same test environment.');
const seeded = fs.readFileSync('src/Hms.Api/Services/DbSeeder.cs', 'utf8');
const demo = Object.fromEntries([...seeded.matchAll(/new\(Roles\.(\w+), "[^"]+", "([^"]+)", "[0-9]+", "([^"]+)"/g)]
    .map(([,role,email,password]) => [role, {email,password}]));
const tag = crypto.randomBytes(4).toString('hex');
const identity = kind => ({email: kind + tag + '@example.invalid', password: crypto.randomBytes(20).toString('hex')});
const phone = () => '9' + crypto.randomInt(100000000,999999999);
const homes = {Admin:'dashboard', Doctor:'doctor-queue', Receptionist:'reception', Patient:'patient-dashboard'};
const failures = new Set();
let browser, step;
function stage(name) { step=name; console.log(name); }
function check(condition, label) { if(!condition) throw Error(label); }
const urlOf = url => new URL(url).pathname;
const visit = (p, name) => p.goto(base+'/pages/'+name+'.html');
async function fields(p, values) {
    for(const [field, value] of Object.entries(values)) await p.fill('#'+field, String(value));
}
async function session(width = 1440, hasTouch = false) {
    const context = await browser.newContext({hasTouch,viewport:{width,height:920}, timezoneId:'Asia/Kolkata'});
    context.setDefaultTimeout(6500);
    context.on('page', page => {
        page.on('pageerror', e => failures.add(urlOf(page.url())+' '+e.name+' '+e.message.slice(0,90)));
        page.on('console', msg => {
            if(msg.type()==='error' && !msg.text().startsWith('Failed to load resource'))
                failures.add(urlOf(page.url())+' '+msg.text().slice(0,100));
        });
        page.on('response', res => {
            if(res.status()>=400) failures.add(res.status()+' '+urlOf(res.url()));
        });
        page.on('requestfailed', req => {
            if(req.failure()?.errorText !== 'net::ERR_ABORTED')
                failures.add(req.failure()?.errorText+' '+urlOf(req.url()));
        });
    });
    return context.newPage();
}
async function action(p,method,path,click) {
    const [response]=await Promise.all([p.waitForResponse(r=>r.request().method()===method &&
        urlOf(r.url()).endsWith(path)),click()]);
    check(response.ok(),method+' '+path+' '+response.status());
    if(response.status()!==204) return response.json();
}
async function login(p,role,cred=demo[role]) {
    await p.goto(base+'/');
    if (await p.locator('.nav-toggle').isVisible()) await p.click('.nav-toggle');
    await p.locator('.sign-in').click();
    await p.waitForURL('**/patient/login');
    assert.deepEqual((await p.locator('.login-tab').allTextContents()).map(t=>t.trim()),['Patient','Doctor','Reception','Admin']);
    const label=role==='Receptionist'?'Reception':role;
    if(role!=='Patient') await p.locator('.login-tab',{hasText:label}).click();
    await p.waitForURL('**/'+label.toLowerCase()+'/login');
    await fields(p,cred);
    await p.click('.role-login-form button[type=submit]');
    await p.waitForURL('**/pages/'+homes[role]+'.html');
    await p.locator('.sidebar-logout').waitFor({state:'attached'});
}
async function layout(p, widths=[360,390,768,1440]) {
    for(const width of widths) {
        await p.setViewportSize({width,height:width===390?844:940});
        await p.evaluate(()=>new Promise(done=>requestAnimationFrame(()=>requestAnimationFrame(done))));
        const size=await p.locator('html').evaluate(el=>el.scrollWidth);
        if(size>width+1) console.log(await p.locator('main *').evaluateAll(nodes=>nodes.filter(x=>x.getBoundingClientRect().right>innerWidth+1&&!x.closest('.table-container')).slice(0,5).map(x=>x.id||x.className||x.tagName)));
        if(size>width+1) failures.add(urlOf(p.url())+' overflow at '+width+'px: '+size);
    }
}
async function register(p,who,number,code) {
    await fields(p,{email:who.email,password:who.password,fullName:'Synthetic '+tag,phone:number,dateOfBirth:'1999-01-01'});
    await p.selectOption('#gender','Other');
    if(code) await p.fill('#registrationCode',code);
    await p.click('#register-form button[type=submit]');
    await p.waitForURL('**/pages/'+(code?'patient-dashboard':'book-appointment')+'.html');
}
async function metrics(a) {
    if(!a.url().endsWith('/dashboard.html')) await visit(a,'dashboard');
    await a.locator('#operations-tiles:not([hidden]), #operations-empty:not([hidden])').first().waitFor();
    return action(a,'GET','/dashboard/operations',()=>a.click('#load-operations'));
}
async function bilingualVisit(p, state) {
    const ref=await p.locator('#next-visit-reference').innerText();
    for (const lang of ['gu','en']) {
        const choice=p.locator('[data-lang="'+lang+'"]');
        await choice.focus();
        await choice.press('Enter');
        await p.waitForSelector('#visit-panel[lang="'+lang+'"]');
        assert.equal(await choice.getAttribute('aria-pressed'),'true');
        assert.equal(await p.locator('#next-visit-reference').innerText(),ref);
        const panel=p.getByRole('region',{name:lang==='gu'?/મુલાકાત/:/visit/i});
        await panel.locator('ol[aria-label] li[aria-current=step]').waitFor();
        if(state==='waiting') await p.locator('#visit-directions',{hasText:lang==='gu'?'રિસેપ્શન':'reception'}).waitFor();
        for(const width of [360,390,768,1440]) {
            await layout(p,[width]);
            check(await p.locator('#visit-panel').evaluate(el=>el.scrollWidth <= el.clientWidth+1),'visit overflow');
            if (process.env.HMS_SCREENSHOTS && state==='waiting' && [360,1440].includes(width)) {
                await p.screenshot({animations:'disabled',path:process.env.HMS_SCREENSHOTS+'/'+state+lang+width+'.png'});
            }
        }
    }
}
async function journey() {
    stage('Four main portal sign-ins and independent dashboards');
    const [a,d,r,p,lab]=await Promise.all(Array.from({length:5},()=>session()));
    await Promise.all([login(a,'Admin'), login(r,'Receptionist'), login(d,'Doctor'), login(p,'Patient')]);
    await Promise.all([a,d,r,p].map(page=>layout(page)));
    for(const page of [p,d]) {
        await page.click('.sidebar-logout');
        await page.waitForURL('**/patient/login');
    }
    stage('Admin creates doctor, lab account and capacity-one clinic sessions');
    const doctor=identity('doctor'), patient=identity('patient'), technician=identity('lab');
    await visit(a,'doctor-form');
    await a.waitForSelector('#department option:not([value=""])',{state:'attached'});
    const dept=await a.locator('#department option').evaluateAll(opts=>opts.find(o=>o.value && !/emergency/i.test(o.textContent)).value);
    await a.selectOption('#department',dept);
    await fields(a,{...doctor,'full-name':'Demo '+tag,'registration-no':tag,specialization:'Demo',qualification:'Demo',fee:500});
    await a.click('#doctor-submit');
    await a.waitForURL('**/doctor-detail.html?*');
    const created={id:new URL(a.url()).searchParams.get('id')};
    await visit(a,'users');
    await a.waitForSelector('#users-rows tr');
    await fields(a,{'user-name':'Lab '+tag,'user-email':technician.email,'user-password':technician.password});
    await a.selectOption('#user-role','LabTechnician');
    await action(a,'POST','/api/users',()=>a.click('#user-form button[type=submit]'));
    if(await a.locator('#user-error').isVisible()) failures.add('User form failed to reset after save');
    await visit(a,'admin-scheduling');
    await a.selectOption('#schedule-doctor',created.id);
    await a.waitForSelector('.schedule-day');
    const ist=new Date(Date.now()+330*60000);
    const nextDay=new Date(+ist+86400000).toISOString().slice(0,10);
    const time=n=>new Date(+ist+n*60000).toISOString().slice(11,16);
    check(time(90)>time(0),'Test requires 90 minutes left in the clinic day');
    for (const offset of [0,1,2]) {
        const day=a.locator('.schedule-day[data-day="'+(ist.getUTCDay()+offset)%7+'"]');
        await day.locator('.day-off').uncheck();
        await day.getByText('Add session').click();
        for(const [key,value] of Object.entries({start:time(60),end:time(90),maxPatients:offset===2?2:1,slotMinutes:15}))
            await day.locator('[data-key="'+key+'"]').fill(String(value));
    }
    await action(a,'PUT','/schedule',()=>a.click('#save-schedule'));
    await layout(a);
    const before=await metrics(a);
    const clinic=a.locator('#clinic-rows tr',{hasText:tag});
    await clinic.locator('button.clinic-count').click();
    assert.equal(await clinic.locator('button.clinic-count').innerText(),'1');
    assert.equal(await a.locator('#clinic-times a').count(),2);
    await layout(a);

    stage('Booking entry, registration return, slot selection and booking');
    await p.goto(base+'/');
    await p.locator('.book-link').first().click();
    await p.waitForURL('**/login.html?next=booking');
    assert.deepEqual(await p.locator('[data-portal]').evaluateAll(list=>list.map(i=>i.dataset.portal)),['patient','admin']);
    for(const tab of ['admin','patient']) {
        await p.click('[data-portal="'+tab+'"]');
        await p.waitForURL('**/login.html?portal='+tab+'&next=booking');
    }
    await p.click('.auth-footer a');
    await p.waitForURL('**/register.html?next=booking');
    await register(p,patient,phone());
    await p.selectOption('#department',dept);
    await p.selectOption('#doctor',created.id);
    await p.waitForSelector('.slot-button');
    await layout(p);
    await p.locator('.slot-button').first().click();
    stage('Refresh selection, end session from another tab and resume the verified account');
    const picked=await p.locator('.slot-button.selected').getAttribute('data-start-time');
    await p.click('#refresh-slots');
    await p.waitForSelector('.slot-button.selected');
    const other=await p.context().newPage();
    await visit(other,'patient-dashboard');
    await other.click('.sidebar-logout');
    await other.waitForURL('**/pages/login.html');
    await other.close();
    await p.waitForURL('**/login.html?next=booking');
    await fields(p,patient);
    await p.click('#login-form button[type=submit]');
    await p.waitForSelector('.slot-button.selected');
    assert.equal(await p.locator('.slot-button.selected').getAttribute('data-start-time'),picked);
    assert.equal(await p.inputValue('#doctor'),created.id);
    await p.fill('#reason','Test visit');
    stage('Interrupt one booking request, check error and retry');
    await p.route('**/api/appointments',route=>route.abort('failed'),{times:1});
    await p.click('#confirm-booking');
    await p.waitForSelector('#booking-error:not([hidden])');
    check(!await p.locator('#booking-message[data-tone=success]').isVisible(),'false booking success');
    check(failures.delete('net::ERR_FAILED /api/appointments'),'expected network interruption');
    const booking=await action(p,'POST','/api/appointments',()=>p.click('#confirm-booking'));
    assert.equal(booking.fee,500);
    assert.equal(booking.startTime,picked);
    await p.waitForSelector('#booking-message[data-tone=success]');
    await visit(p,'patient-dashboard');
    await p.waitForSelector('#upcoming-visits li');
    await p.locator('#next-visit-token',{hasText:String(booking.tokenNumber)}).waitFor();
    assert.equal(await p.locator('#next-visit-reference').innerText(),booking.id);
    await p.locator('#next-visit-status',{hasText:'Booked'}).waitFor();
    await p.context().setOffline(true);
    await p.waitForSelector('#visit-warning:not([hidden])');
    assert.equal(await p.locator('#next-visit-reference').innerText(),booking.id);
    await p.context().setOffline(false);
    await p.waitForSelector('#visit-warning',{state:'hidden'});
    const [slip]=await Promise.all([p.waitForEvent('popup'),p.locator('#next-visit-actions button',{hasText:/slip/i}).click()]);
    check((await slip.locator('pre').innerText()).includes(booking.id),'booking slip reference');
    await slip.close();
    await layout(p);

    stage('Reception finds reference, two independent check-in submissions, one queue entry');
    const retry=await r.context().newPage();
    for(const page of [r,retry]) {
        await visit(page,'reception');
        await page.waitForSelector('#today-table:not([hidden]),#today-empty:not([hidden])');
        await page.fill('#appointment-search',booking.id);
        await page.waitForResponse(res=>res.url().includes('search='+booking.id));
        await page.locator('#today-rows tr',{hasText:tag}).waitFor();
    }
    for(const page of [r,retry]) {
        const result=await action(page,'POST','/checkin',()=>page.locator('#today-rows tr',{hasText:tag}).getByText('Check in',{exact:true}).click());
        assert.equal(result.tokenNumber,booking.tokenNumber);
        assert.equal(result.status,'CheckedIn');
    }
    await retry.close();
    await a.click('#load-operations');
    await clinic.getByRole('link',{name:/checked in/}).click();
    await a.locator('#appointments-rows tr',{hasText:tag}).waitFor();
    assert.equal(await a.inputValue('#status-filter'),'CheckedIn');
    assert.equal(new URL(a.url()).searchParams.get('doctorId'),created.id);
    await visit(a,'dashboard');
    await p.click('#visit-refresh');
    await p.locator('#next-visit-status',{hasText:'Checked in'}).waitFor();
    await p.locator('#visit-content',{hasText:'People ahead · 0'}).waitFor();
    await p.getByText('Show directions',{exact:true}).click();
    await p.waitForSelector('#visit-directions:not([hidden])');
    await bilingualVisit(p,'waiting');
    await p.click('[data-lang=gu]');
    await p.reload();
    await p.getByRole('button',{name:'માર્ગદર્શન જુઓ'}).waitFor();
    await p.click('[data-lang=en]');
    await login(d,'Doctor',doctor);
    await d.waitForSelector('#queue-rows tr');
    assert.equal(await d.locator('#queue-rows tr').count(),1);
    await action(d,'POST','/call-next',()=>d.click('#call-next'));
    await d.locator('#consultation-summary',{hasText:'InConsultation'}).waitFor();
    await d.waitForSelector('#consultation-form:not([hidden])');
    stage('Assigned doctor saves a private draft and reopens it');
    await fields(d,{chiefComplaint:'Test complaint',findings:'Test findings',diagnosis:'Test diagnosis',advice:'Test advice',
        notes:'PRIVATE-MARKER',followUpDate:nextDay,investigations:'Order '+tag});
    await d.click('#add-medicine');
    for(const [name,value] of Object.entries({medicineName:'Synthetic item',dosage:'Demo only',frequency:'Demo only',durationDays:'1'}))
        await d.fill('[data-field="'+name+'"]',value);
    await layout(d);
    await action(d,'PUT','/consultation',()=>d.click('#save-consultation'));
    await d.reload();
    await d.locator('#consultation-meta',{hasText:'Version 1'}).waitFor();
    await d.locator('#resume-visits button').first().click();
    await d.locator('#consultation-history-body',{hasText:'Visit timeline'}).waitFor();
    check((await d.inputValue('#notes'))==='PRIVATE-MARKER','draft was not restored');
    stage('Visible page picks up consultation without a manual refresh');
    await p.locator('#next-visit-status',{hasText:'In consultation'}).waitFor({timeout:22000});
    await p.waitForSelector('#upcoming-visits li');
    check(!/PRIVATE-MARKER|Test diagnosis/.test(await p.locator('body').innerText()),'draft exposed');
    stage('Sign and release summary, prescription and laboratory result');
    await d.click('#sign-consultation');
    await action(d,'POST','/consultation/sign',()=>d.getByText('Sign and release',{exact:true}).click());
    await d.locator('#consultation-meta',{hasText:'Signed'}).waitFor();
    await d.waitForSelector('#queue-empty:not([hidden])');
    const [summary]=await Promise.all([d.waitForEvent('popup'),d.click('#print-summary')]);
    check(!(await summary.locator('pre').innerText()).includes('PRIVATE-MARKER'),'private notes printed');
    await summary.close();
    await visit(d,'appointments');
    await d.getByText('View / amend consultation').first().click();
    await d.locator('#consultation-meta',{hasText:'Signed'}).waitFor();
    await d.fill('#amendment-text','Demo correction');
    await action(d,'POST','/amendments',()=>d.click('#add-amendment'));
    await d.getByText('Demo correction',{exact:true}).waitFor();
    await p.reload();
    await p.locator('#summaries-list',{hasText:'Test diagnosis'}).waitFor();
    await p.locator('#summaries-list',{hasText:'Demo correction'}).waitFor();
    check(!(await p.locator('body').innerText()).includes('PRIVATE-MARKER'),'private note exposed');
    await p.waitForSelector('#unpaid-bills li');
    await p.locator('#visit-content',{hasText:'Reports pending 1'}).waitFor();
    await p.locator('#visit-content',{hasText:'Bill · Unpaid'}).waitFor();
    await bilingualVisit(p,'completed');
    await p.getByText('View summary',{exact:true}).click();
    check(p.url().endsWith('#summary-'+booking.id),'released summary target');
    await visit(p,'patient-history');
    await p.getByText(/Synthetic item/).first().waitFor();
    await layout(p);
    await p.getByText('Print prescription',{exact:true}).first().click();
    await p.locator('#print-items',{hasText:'Synthetic item'}).waitFor();
    await layout(p);
    await visit(p,'patient-dashboard');
    await visit(lab,'login');
    await fields(lab,technician);
    await lab.click('#login-form button[type=submit]');
    await lab.waitForURL('**/reports.html');
    await lab.locator('#lab-pending-rows tr',{hasText:tag}).getByText('Open patient reports').click();
    await lab.locator('#lab-rows tr',{hasText:tag}).getByText('Release result').click();
    await lab.fill('#release-result','Synthetic report');
    await action(lab,'PUT','/release',()=>lab.click('#confirm-release'));
    await layout(lab);
    await d.reload();
    await d.locator('#consultation-history-body',{hasText:'Result · Order '+tag}).waitFor();
    await d.locator('#consultation-history-body',{hasText:'Order · Order '+tag}).waitFor();
    await layout(d);

    stage('Reception settles, downloads, prints and reprints. Patient signs in again');
    await r.click('#load-today');
    await r.click('[data-bucket=completed]');
    const row=r.locator('#today-rows tr',{hasText:tag});
    await row.getByText('Collect payment').click();
    await r.selectOption('#reception-payment-method','Cash');
    const paid=await action(r,'PATCH','/pay',()=>r.click('#reception-confirm-pay'));
    assert.equal(paid.totalAmount,500);
    await layout(r);
    const [download]=await Promise.all([r.waitForEvent('download'),row.getByText('Download receipt').click()]);
    const receipt=fs.readFileSync(await download.path(),'utf8');
    check(receipt.includes('500.00') && receipt.includes('Balance INR 0.00'),'receipt balance');
    for(let i=0;i<2;i++) {
        const [popup]=await Promise.all([r.waitForEvent('popup'),row.getByText('Print receipt').click()]);
        check((await popup.locator('pre').textContent())===receipt,'reprint mismatch');
        await popup.close();
    }
    await p.click('.sidebar-logout');
    await p.waitForURL('**/pages/login.html');
    await login(p,'Patient',patient);
    await p.locator('#reports-list',{hasText:'Synthetic report'}).waitFor();
    await p.waitForSelector('#paid-receipts li');
    await p.locator('#visit-content',{hasText:'Reports released 1'}).waitFor();
    await p.locator('#visit-content',{hasText:'Bill · Paid'}).waitFor();
    await p.waitForSelector('#unpaid-empty:not([hidden])');
    await layout(p);
    stage('Patient books linked follow-up. Admin reconciles totals after fresh login');
    await p.locator('#summaries-list').getByText('Book follow-up').first().click();
    await p.waitForSelector('#booking-panel:not([hidden])');
    check(await p.isChecked('#follow-up-booking'),'missing follow-up link');
    assert.equal(await p.inputValue('#appointment-date'),nextDay);
    await p.locator('.slot-button').first().click();
    await p.fill('#reason','Test follow-up');
    const follow=await action(p,'POST','/api/appointments',()=>p.click('#confirm-booking'));
    assert.equal(follow.followUpOfId,booking.id);
    assert.equal(follow.fee,250);
    stage('Move the linked follow-up within its full session and update the patient profile');
    await visit(p,'appointments');
    await p.getByText('Reschedule',{exact:true}).first().click();
    await p.waitForSelector('#reschedule-slots .slot-button');
    assert.equal(await p.locator('#reschedule-slots .slot-button').count(),1);
    await p.click('#reschedule-slots .slot-button');
    const moved=await action(p,'PATCH','/reschedule',()=>p.click('#confirm-reschedule'));
    assert.equal(moved.followUpOfId,booking.id);
    assert.equal(moved.id,follow.id);
    assert.notEqual(moved.startTime,follow.startTime);
    await visit(p,'patient-dashboard');
    await p.waitForSelector('#visit-picker:not([hidden])');
    await p.selectOption('#visit-picker',follow.id);
    await p.locator('#next-visit-reference',{hasText:follow.id}).waitFor();
    await bilingualVisit(p,'future');
    await p.getByText('View appointment',{exact:true}).click();
    await p.waitForSelector('#appointments-rows [type=button]');
    await visit(p,'patient-detail');
    await p.getByRole('button',{name:'Update contact details',exact:true}).click();
    await p.fill('#profile-address','Synthetic address');
    await action(p,'PATCH','/patients/me',()=>p.click('#profile-save'));
    await p.reload();
    await p.locator('#detail-address',{hasText:'Synthetic address'}).waitFor();
    await a.click('.sidebar-logout');
    await a.waitForURL('**/patient/login');
    await login(a,'Admin');
    const after=await metrics(a);
    assert.equal(after.collected-before.collected,500);
    assert.equal(after.outstanding,before.outstanding);
    assert.equal(after.completed-before.completed,1);
    check(after.paidInvoiceIds.includes(paid.id),'payment not reflected');
    await a.locator('#operations-tiles a',{hasText:'Payments collected'}).click();
    await a.waitForSelector('#invoices-rows tr');
    assert.equal(await a.inputValue('#payment-date-filter'),after.date);
    await layout(a);
    stage('Register a new walk-in, issue code, link UHID, issue token and start the second visit');
    await visit(a,'admin-scheduling');
    await a.selectOption('#schedule-doctor',created.id);
    const current=a.locator('.schedule-day[data-day="'+ist.getUTCDay()+'"]');
    await current.locator('[data-key=maxPatients]').fill('2');
    await action(a,'PUT','/schedule',()=>a.click('#save-schedule'));
    await visit(r,'reception');
    await r.click('#register-details summary');
    const number=phone();
    await fields(r,{'reg-fullName':'Synthetic '+tag,'reg-dob':'1999-01-01','reg-phone':number});
    await r.selectOption('#reg-gender','Other');
    const profile=await action(r,'POST','/patients',()=>r.click('#walkin-registration button[type=submit]'));
    await r.click('#issue-registration-code');
    await r.getByRole('button',{name:/Identity verified/}).click();
    await r.waitForSelector('#registration-code-value');
    const code=await r.locator('#registration-code-value').innerText();
    const walk=await session();
    await visit(walk,'register');
    await register(walk,identity('walk'),number,code);
    await walk.locator('#profile-uhid',{hasText:profile.uhid}).waitFor();
    await r.selectOption('#walkin-doctor',created.id);
    await r.fill('#walkin-reason','Test walk-in');
    const second=await action(r,'POST','/walk-in',()=>r.click('#walkin-submit'));
    assert.equal(second.patientId,profile.id);
    assert.notEqual(second.tokenNumber,booking.tokenNumber);
    await r.locator('#slip-token',{hasText:String(second.tokenNumber)}).waitFor();
    await r.click('#close-slip');
    await visit(d,'doctor-queue');
    await action(d,'PATCH','/status',()=>d.getByText('Start consultation',{exact:true}).click());
    await d.waitForSelector('#consultation-form:not([hidden])');
    check(!(await d.inputValue('#notes')),'stale consultation');
    await walk.reload();
    await walk.locator('#next-visit-token',{hasText:String(second.tokenNumber)}).waitFor();
    stage('Two patients book in one session, opt in, cancel and accept an earlier slot');
    const day2=new Date(+ist+2*86400000).toISOString().slice(0,10);
    async function reserve(page,slot) {
        await page.goto(base+'/pages/book-appointment.html?doctorId='+created.id+'&date='+day2);
        await page.locator('.slot-button').nth(slot).click();
        await page.fill('#reason','Test visit');
        const item=await action(page,'POST','/api/appointments',()=>page.click('#confirm-booking'));
        await visit(page,'patient-dashboard');
        await page.waitForSelector('#visit-picker:not([hidden])');
        await page.selectOption('#visit-picker',item.id);
        return item;
    }
    const later=await reserve(p,1);
    const earlier=await reserve(walk,0);
    await action(p,'PUT','/earlier',()=>p.getByText('Notify me about earlier slots',{exact:true}).click());
    await p.getByText('Stop notifications',{exact:true}).waitFor();
    await walk.getByRole('button',{name:'Cancel appointment',exact:true}).click();
    await action(walk,'DELETE','/'+earlier.id,()=>walk.getByRole('button',{name:'Cancel appointment',exact:true}).last().click());
    await p.click('#visit-refresh');
    await p.locator('.earlier-choice.has-offer').waitFor();
    await bilingualVisit(p,'offer');
    const accepted=await action(p,'POST','/earlier/accept',()=>p.getByText('Accept earlier time',{exact:true}).click());
    assert.equal(accepted.startTime,earlier.startTime);
    assert.equal(accepted.id,later.id);
    await p.reload();
    await p.selectOption('#visit-picker',later.id);
    await p.getByText('Notify me about earlier slots',{exact:true}).waitFor();
    stage('Reception profile search and admin clinic review after leave');
    for(const query of [profile.uhid,number,profile.id,second.id]) {
        await r.fill('#appointment-search',query);
        await r.waitForResponse(res=>res.url().includes('/appointments?') && res.url().includes('search='+query));
        await r.locator('#patient-results',{hasText:profile.uhid}).waitFor();
        await r.locator('#today-rows tr',{hasText:profile.uhid}).waitFor();
    }
    await a.selectOption('#leave-doctor',created.id);
    await fields(a,{'leave-start':nextDay,'leave-end':nextDay,'leave-reason':'Demo'});
    await action(a,'POST','/leave',()=>a.click('#leave-form button[type=submit]'));
    await visit(a,'dashboard');
    await a.waitForSelector('#clinic-table:not([hidden]),#clinics-state[data-tone=empty]:not([hidden])');
    await a.fill('#operations-date',nextDay);
    await clinic.getByRole('link',{name:/needing review/}).click();
    await a.locator('#appointments-rows tr',{hasText:tag}).waitFor();
    check(await a.isChecked('#needs-reschedule-filter'),'missing review filter');
    await p.reload();
    await p.selectOption('#visit-picker',follow.id);
    await p.locator('#next-visit-status',{hasText:'Schedule changed'}).waitFor();
    await walk.reload();
    await walk.selectOption('#visit-picker',earlier.id);
    await walk.locator('#next-visit-status',{hasText:'Cancelled'}).waitFor();
    stage('PASS connected visit, verified walk-in, earlier time and clinic actions');
}
(async()=>{
    browser=await chromium.launch({channel:'chrome',headless:true});
    try {
        if(process.argv[2]==='layout') await banners();
        else if(process.argv[2]==='emergency') await emergency();
        else if(process.argv[2]==='carousel') await carousel();
        else if(process.argv[2]==='tour') await tour();
        else await journey();
    } catch(error) {
        console.error('FAIL at',step, error.name, error.message.split('\n')[0]);
        for(const c of browser.contexts()) for(const p of c.pages()) {
            const texts=await p.locator('.form-error:visible,[data-tone=error]:visible').allTextContents().catch(()=>[]);
            console.error(urlOf(p.url()),texts.map(t=>t.slice(0,85)));
        }
        process.exitCode=1;
    } finally {
        await browser.close();
        if(failures.size) {console.error([...failures]); process.exitCode=1;}
    }
})();

async function banners() {
    const pages = ['/patient/login','/doctor/login','/reception/login','/admin/login','/pages/login.html?next=booking'];
    const p = await session();
    const dashboard = await session();
    await login(dashboard,'Patient');
    for(const path of ['/',...pages,'/pages/patient-dashboard.html']) {
        const page = path.includes('dashboard') ? dashboard : p;
        await page.emulateMedia({reducedMotion:'reduce'});
        await page.goto(base+path);
        const hero=page.locator('[data-carousel]');
        await hero.locator('.dots [aria-current=true]').waitFor();
        check(await hero.locator('.playback').getAttribute('aria-label')==='Play slideshow','reduced motion');
        const dots=hero.locator('.dots button');
        assert.equal(await dots.count(),7);
        for(const width of [360,390,768,1440]) {
            await layout(page,[width]);
            const heights=[];
            for(let i=0;i<7;i++) {
                await dots.nth(i).click();
                await hero.locator('.hero-slide:not([inert]) img[src$="/'+(i+1)+'.png"]').waitFor();
                const geometry=await hero.evaluate(async el=>{
                    const img=el.querySelector('.hero-slide:not([inert]) img');
                    await img.decode();
                    const rect=img.getBoundingClientRect(), track=el.querySelector('.hero-track').getBoundingClientRect();
                    const style=getComputedStyle(img);
                    const controls=Array.from(el.querySelectorAll('button'),b=>b.getBoundingClientRect());
                    return {ok:img.naturalWidth>0 && rect.width>0 && rect.height>0 && style.objectFit==='contain'
                        && style.transform==='none' && rect.left>=track.left-1 && rect.right<=track.right+1 &&
                        rect.top>=track.top-1 && rect.bottom<=track.bottom+1 && rect.left>=-1 && rect.right<=innerWidth+1,
                        controlsClear:controls.every(b=>b.top>=rect.bottom-1 || b.right<=rect.left+1 || b.left>=rect.right-1),
                        height:track.height};
                });
                check(geometry.ok,path+' image '+(i+1)+' at '+width);
                check(geometry.controlsClear,'controls overlap '+path+' at '+width);
                heights.push(geometry.height);
            }
            check(Math.max(...heights)-Math.min(...heights)<1,'carousel layout shift');
        }
        stage('PASS 7 images at 360, 390, 768, 1440 on '+path);
    }
    await p.emulateMedia({reducedMotion:'no-preference'});
    await p.goto(base+'/patient/login');
    await p.mouse.move(0,0);
    await p.waitForSelector('.dots button:first-child[aria-current=true]');
    const start=Date.now();
    await p.click('.login-tab[href="/doctor/login"]');
    await p.waitForSelector('.dots button:nth-child(2)[aria-current=true]');
    check(Math.abs(Date.now()-start-3000)<1000,'three second interval');
    await p.click('.playback');
    await p.click('.login-tab[href="/reception/login"]');
    await p.waitForSelector('.playback.is-paused');
    await p.waitForSelector('.dots button:nth-child(2)[aria-current=true]');
    await p.locator('.dots button').nth(1).press('End');
    await p.waitForSelector('.dots button:last-child[aria-current=true]');
    await p.click('.arrows .next');
    await p.waitForSelector('.dots button:first-child[aria-current=true]');
    await p.click('.arrows .previous');
    await p.waitForSelector('.dots button:last-child[aria-current=true]');
    await p.click('.playback');
    await p.waitForSelector('.dots button:first-child[aria-current=true]');
    stage('PASS autoplay, pause across role changes, resume, keyboard and looping');
    stage('Mobile sign-in and patient carousel swipe');
    const mobile=await session(390,true);
    await mobile.emulateMedia({reducedMotion:'reduce'});
    await login(mobile,'Patient');
    await mobile.locator('.dots button:first-child[aria-current=true]').waitFor();
    await mobile.locator('.topbar-menu-btn').press('Enter');
    await mobile.locator('.sidebar-nav a:focus').waitFor();
    await mobile.keyboard.press('Escape');
    await mobile.locator('.topbar-menu-btn:focus').waitFor();
    const track=mobile.locator('.hero-track');
    await track.scrollIntoViewIfNeeded();
    const {x,y,width,height}=await track.boundingBox();
    const touches=await mobile.context().newCDPSession(mobile);
    for(const [type,offset] of [['touchStart',0.8],['touchMove',0.25],['touchEnd',0]]) {
        const touchPoints=offset ? [{x:x+width*offset,y:y+height/2}] : [];
        await touches.send('Input.dispatchTouchEvent',{type,touchPoints});
    }
    await mobile.waitForSelector('.dots button:nth-child(2)[aria-current=true]');
    stage('PASS patient dashboard touch swipe');
}

async function tour() {
    for(const role of Object.keys(homes)) {
        stage('Checking '+role+' navigation and responsive pages');
        const page=await session();
        await login(page,role);
        const links=await page.locator('.sidebar-nav a').evaluateAll(a=>a.map(x=>x.href));
        check(links.length>=4,'missing workspace navigation');
        for(const link of links) {
            await page.goto(link,{waitUntil:'networkidle'});
            check(urlOf(page.url())===urlOf(link),'incorrect destination '+urlOf(link));
            await layout(page);
            for(const error of await page.locator('[data-tone=error]:visible,.form-error:visible').allTextContents())
                if(error.trim()) failures.add(urlOf(link)+' error: '+error.slice(0,80));
        }
        await page.context().close();
    }
    stage('Reject four valid credentials submitted under a different role');
    const roles=Object.keys(homes);
    for (const [index,role] of roles.entries()) {
        const wrong=await session();
        const label=role==='Receptionist'?'reception':role.toLowerCase();
        await wrong.goto(base+'/'+label+'/login');
        await fields(wrong,demo[roles[(index+1)%roles.length]]);
        await wrong.click('.role-login-form button[type=submit]');
        await wrong.waitForSelector('#form-error:not(.is-hidden)');
        await wrong.goto(base+'/');
        check((await wrong.locator('.sign-in').getAttribute('href'))==='/patient/login','wrong role started a session');
        await wrong.context().close();
    }
    stage('Checking independent appointment login and booking destination');
    const book=await session();
    await book.goto(base+'/');
    await book.click('.book-link');
    await fields(book,demo.Patient);
    await book.click('.reveal-password');
    check(await book.locator('#password').getAttribute('type')==='text','reveal');
    await book.click('.reveal-password');
    check(await book.locator('#password').getAttribute('type')==='password','hide');
    await book.click('#login-form button[type=submit]');
    await book.waitForURL('**/book-appointment.html');
    await book.waitForSelector('#booking-panel:not([hidden])');
    stage('PASS dashboard destinations and booking login');
}

async function emergency() {
    stage('Checking patient-only emergency links with JavaScript disabled');
    const noJs=await browser.newContext({javaScriptEnabled:false, viewport:{width:360,height:800}});
    const page=await noJs.newPage();
    for (const path of ['/patient/login','/doctor/login','/reception/login','/admin/login','/pages/login.html?next=booking']) {
        await page.goto(base+path);
        const present=path==='/patient/login';
        assert.equal(await page.locator('a[href="tel:112"]').isVisible(),present);
        assert.equal(await page.getByText('Emergency help',{exact:true}).isVisible(),present);
        assert.equal(await page.locator('form a[href="tel:112"]').count(),0);
    }
    await noJs.close();
    stage('Checking callback, Gujarati, safe retry after response loss and live alert');
    const r=await session(390);
    await login(r,'Receptionist');
    await r.locator('#em-count',{hasText:'unacknowledged'}).waitFor();
    const pending=Number.parseInt(await r.innerText('#em-count'));
    const p=await session(390);
    const number=phone();
    await p.goto(base+'/pages/register.html?next=booking');
    await register(p,identity('urgent'),number);
    await visit(p,'patient-dashboard');
    await p.click('[data-lang=gu]');
    await p.getByRole('button',{name:'તાત્કાલિક મુલાકાત'}).press('Enter');
    assert.equal(await p.inputValue('#em-callback'),number);
    assert.equal(await p.inputValue('#em-name'),'Synthetic '+tag);
    await p.click('[data-lang=en]');
    const warning='For a medical emergency in India, call 112 now. Do not wait for an online reply. This form does not dispatch an ambulance.';
    await p.getByText(warning,{exact:true}).waitFor();
    await p.fill('#em-reason','Demo '+tag);
    await layout(p);
    const path='/api/emergency-requests';
    let saved;
    await p.route('**'+path,async route=>{
        if(route.request().method()!=='POST') return route.continue();
        const response=await route.fetch();
        check(response.ok(),'server failed before lost response');
        saved=await response.json();
        await route.abort('failed');
    });
    const send='#emergency-form button[type=submit]';
    await p.click(send);
    await p.locator('#em-result',{hasText:'could not be verified'}).waitFor();
    check(failures.delete('net::ERR_FAILED '+path),'expected one simulated network error');
    await p.locator('#emergency-panel a[href="tel:112"]').waitFor();
    await p.unroute('**'+path);
    const item=await action(p,'POST',path,()=>p.click(send));
    assert.equal(item.id,saved.id);
    await p.getByText(warning,{exact:true}).waitFor();
    await p.locator('#em-list',{hasText:'Submitted — awaiting reception review'}).waitFor();
    const card=(page,item)=>page.locator('#em-list article[data-id="'+item.id+'"]');
    const row=card(r,item);
    await row.waitFor({timeout:15000});
    assert.equal(Number.parseInt(await r.innerText('#em-count')),pending+1);
    check((await row.innerText()).includes(item.reference),'missing matching reference');
    await layout(r);
    stage('Checking acknowledgement, handoff, arrival, refresh and reconnection');
    const update=(row,id,label)=>action(r,'POST','/'+id,()=>row.getByText(label,{exact:true}).click());
    const ack=await update(row,item.id,'Acknowledge');
    check(!ack.arrival,'premature arrival');
    await p.reload();
    await card(p,item).getByText('Reception acknowledged').waitFor();
    await update(row,item.id,'Record contact');
    await update(row,item.id,'Record clinical handoff');
    await row.locator('select').selectOption({index:1});
    const confirmed=await update(row,item.id,'Confirm arrival');
    check(confirmed.arrival.tokenNumber>0,'no token');
    await p.reload();
    await card(p,item).getByText('Arrival confirmed').waitFor();
    assert.equal(await p.locator('#em-list article').count(),1);
    await layout(p);
    await r.context().setOffline(true);
    await r.locator('#em-updated[data-tone=error]').waitFor();
    await r.context().setOffline(false);
    await r.locator('#em-updated',{hasText:'Updated'}).waitFor();
    await r.reload();
    await card(r,item).getByText('Arrival confirmed').waitFor();
    stage('Checking walk-in handoff before registration, arrival, and phone lookup');
    await r.click('#em-new');
    await r.check('#em-handed');
    const walk=await action(r,'POST',path,()=>r.click(send));
    const walkRow=card(r,walk);
    await walkRow.getByText('Handed over to the clinical team').waitFor();
    await walkRow.getByText('Link patient').click();
    await r.click('#em-register');
    const walkNumber=phone();
    await fields(r,{'reg-fullName':'Synthetic '+tag,'reg-dob':'1999-01-01','reg-phone':walkNumber});
    await r.selectOption('#reg-gender','Other');
    const profile=await action(r,'POST','/patients',()=>r.click('#walkin-registration button[type=submit]'));
    await action(r,'POST','/'+walk.id,()=>r.click('#em-confirm'));
    await walkRow.locator('select').selectOption({index:1});
    const arrived=await update(walkRow,walk.id,'Confirm arrival');
    check(arrived.arrival.id!==confirmed.arrival.id,'incorrect walk-in arrival');
    await r.click('#em-new');
    await r.selectOption('#em-source','Phone');
    await r.fill('#em-search',profile.uhid);
    await r.click('#em-find');
    await r.locator('#em-matches button').first().click();
    assert.equal(await r.inputValue('#em-callback'),walkNumber);
    await layout(r);
    const call=await action(r,'POST',path,()=>r.click(send));
    check(call.source==='Phone' && call.uhid===profile.uhid,'phone request');
    await layout(r);
    stage('PASS patient and reception emergency workflows');
}

async function carousel() {
    stage('Controlled clock, three active slides and one timer per instance');
    const p=await session();
    // The fixture loads the real shared script in isolation. Count only its timers.
    await p.clock.install({time:new Date('2026-01-01T00:00:00Z')});
    await p.clock.pauseAt(new Date('2026-01-01T00:01:00Z'));
    const route=base+'/carousel-test';
    await p.route(route, r=>r.fulfill({contentType:'text/html',body:
        '<link rel="stylesheet" href="/css/style.css"><link rel="stylesheet" href="/css/hospital-carousel.css"><body class="hospital-home">' +
        '<script src="/js/hospital-carousel.js"></script></body>'}));
    await p.route('**/broken.png',r=>r.fulfill({contentType:'image/png',body:'corrupt'}));
    await p.goto(route);
    await p.evaluate(()=>{
        const schedule=window.setTimeout, cancel=window.clearTimeout;
        const timers=new Set();
        window.setTimeout=(fn,delay)=>{
            const id=schedule(()=>{timers.delete(id); fn();},delay);
            timers.add(id);
            return id;
        };
        window.clearTimeout=id=>{ timers.delete(id); cancel(id); };
        window.inspectCarousel=()=>({
            slide:[...document.querySelectorAll('.dots button')].findIndex(b=>b.getAttribute('aria-current'))+1,
            timers:timers.size, hidden:document.querySelector('.hero')?.hidden
        });
        window.fixture=(numbers)=>{
            const hero=document.createElement('section');
            hero.className='hero';
            hero.id='fixture';
            document.body.append(hero);
            const items=numbers.map(i=>({src:i?'img/hospital/'+i+'.png':'broken.png', alt:'Banner '+i}));
            setupCarousel(hero,items);
            setupCarousel(hero,items);
        };
        window.setHidden=hidden=>{
            Object.defineProperty(document,'hidden',{value:hidden,configurable:true});
            document.dispatchEvent(new Event('visibilitychange'));
        };
    });
    const mount=async numbers=>{
        await p.evaluate(ns=>fixture(ns),numbers);
        await p.waitForFunction(()=>inspectCarousel().slide || inspectCarousel().hidden);
        await p.evaluate(()=>Promise.all([...document.querySelectorAll('.hero-slide img[src]')]
            .map(img=>img.decode().catch(()=>{}))));
    };
    const remove=async()=>{
        await p.evaluate(()=>document.querySelector('.hero').remove());
        assert.equal(await p.evaluate(()=>inspectCarousel().timers),0);
    };
    const state=async(slide,timers=1,hidden=false)=>{
        assert.deepEqual(await p.evaluate(()=>inspectCarousel()),{slide,timers,hidden});
    };
    const tick=ms=>p.clock.runFor(ms);
    const click=selector=>p.evaluate(sel=>document.querySelector(sel).click(),selector);
    await mount([1,2,3]);
    await state(1);
    for(let i=0;i<33;i++) {
        await tick(2999);
        await state(i%3+1);
        await tick(1);
        await p.waitForFunction(n=>inspectCarousel().slide===n,i%3===2?1:i%3+2);
        await state((i+1)%3+1);
        if (!i) await p.evaluate(()=>document.querySelectorAll('.hero-slide img')[2].decode());
    }
    stage('PASS 1, 2, 3, 1 at 0, 3, 6, 9 seconds and 11 complete loops');
    await tick(2400);
    await click('.next');
    await tick(2999);
    await state(2);
    await tick(1);
    await state(3);
    await click('.dots button:first-child');
    await click('.previous');
    await state(3);
    await p.evaluate(()=>document.querySelector('.hero').dispatchEvent(new KeyboardEvent('keydown',{key:'Home'})));
    await state(1);
    await p.evaluate(()=>{
        const hero=document.querySelector('.hero');
        hero.dispatchEvent(new PointerEvent('pointerenter',{pointerType:'mouse'}));
        hero.querySelector('.next').focus();
        hero.dispatchEvent(new PointerEvent('pointerleave',{pointerType:'mouse'}));
    });
    await tick(6000);
    await state(1,0);
    await p.evaluate(()=>{setHidden(true); document.activeElement.blur();});
    await tick(6000);
    await state(1,0);
    await p.evaluate(()=>setHidden(false));
    await tick(3000);
    await state(2);
    await click('.playback');
    await p.evaluate(()=>{setHidden(true);setHidden(false);});
    await tick(9000);
    await state(2,0);
    await click('.playback');
    await tick(3000);
    await state(3);
    await remove();
    await p.emulateMedia({reducedMotion:'reduce'});
    await mount([1,2]);
    await tick(9000);
    await state(1,0);
    await click('.playback');
    await tick(3000);
    await state(2);
    await p.evaluate(()=>window.dispatchEvent(new PageTransitionEvent('pagehide')));
    await state(2,0);
    await remove();
    await p.emulateMedia({reducedMotion:'no-preference'});
    stage('PASS arrow, dot and keyboard navigation, fresh interval, hover, focus, tab, pause, reduced motion and cleanup');
    for(const numbers of [[],[0,0],[1],[0,1,0],[1,0,2]]) {
        await mount(numbers);
        const usable=numbers.filter(Boolean).length;
        if (numbers.includes(0)) await p.waitForFunction(n=>
            document.querySelectorAll('.dots button:disabled').length===n,numbers.length-usable);
        await tick(9000);
        if(!usable) await state(0,0,true);
        if(usable===1) {
            await state(numbers.indexOf(1)+1,0);
            check(await p.locator('.hero-controls').isHidden(),'single slide controls');
        }
        if(usable===2) {
            await state(3);
            await click('.previous');
            await state(1);
        }
        await remove();
    }
    stage('PASS empty, single, broken and mixed artwork');
    // Use the actual booking context and compare both sides of the old boundary.
    await p.goto(base+'/pages/login.html?next=booking');
    await p.waitForFunction(()=>document.querySelector('.dots button:first-child[aria-current]'));
    await p.evaluate(()=>document.querySelectorAll('.hero-slide img')[1].decode());
    await tick(4999);
    assert.equal(await p.locator('.dots button:first-child').getAttribute('aria-current'),'true');
    await tick(1);
    await p.waitForFunction(()=>document.querySelector('.dots button:nth-child(2)[aria-current]'));
    stage('PASS separate booking login retains 5000 ms');
}
