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
async function layout(p, widths=[390,768,1440]) {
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
    for (const offset of [0,1]) {
        const day=a.locator('.schedule-day[data-day="'+(ist.getUTCDay()+offset)%7+'"]');
        await day.locator('.day-off').uncheck();
        await day.getByText('Add session').click();
        for(const [key,value] of Object.entries({start:time(60),end:time(90),maxPatients:1,slotMinutes:15}))
            await day.locator('[data-key="'+key+'"]').fill(String(value));
    }
    await action(a,'PUT','/schedule',()=>a.click('#save-schedule'));
    await layout(a);
    const before=await metrics(a);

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
    check((await d.inputValue('#notes'))==='PRIVATE-MARKER','draft was not restored');
    await p.reload();
    await p.waitForSelector('#upcoming-visits li');
    check(!/PRIVATE-MARKER|Test diagnosis/.test(await p.locator('body').innerText()),'draft exposed');
    stage('Sign and release summary, prescription and laboratory result');
    await action(d,'POST','/consultation/sign',()=>d.click('#sign-consultation'));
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
    stage('PASS connected visit and verified walk-in');
}
(async()=>{
    browser=await chromium.launch({channel:'chrome',headless:true});
    try {
        if(process.argv[2]==='layout') await banners();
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
    for(const path of [...pages,'/pages/patient-dashboard.html']) {
        const page = path.includes('dashboard') ? dashboard : p;
        await page.emulateMedia({reducedMotion:'reduce'});
        await page.goto(base+path);
        const hero=page.locator('[data-carousel]');
        await hero.locator('.dots [aria-current=true]').waitFor();
        check(await hero.locator('.playback').getAttribute('aria-label')==='Play slideshow','reduced motion');
        const dots=hero.locator('.dots button');
        assert.equal(await dots.count(),7);
        for(const width of [390,768,1440]) {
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
                if(path.endsWith('/login')) check(geometry.controlsClear,'controls overlap '+path+' at '+width);
                heights.push(geometry.height);
            }
            check(Math.max(...heights)-Math.min(...heights)<1,'carousel layout shift');
        }
        stage('PASS 7 images at 390, 768, 1440 on '+path);
    }
    await p.emulateMedia({reducedMotion:'no-preference'});
    await p.goto(base+'/patient/login');
    await p.mouse.move(0,0);
    await p.waitForSelector('.dots button:first-child[aria-current=true]');
    const start=Date.now();
    await p.click('.login-tab[href="/doctor/login"]');
    await p.waitForSelector('.dots button:nth-child(2)[aria-current=true]');
    check(Math.abs(Date.now()-start-5000)<1300,'five second interval');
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
