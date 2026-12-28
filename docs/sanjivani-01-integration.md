# Sanjivani HMS integration · sanjivani-01

Verified on 28 December 2026 in the local development environment. Both parallel handoffs were marked STOPPED. The starting tree already contained the four main tabs, separate booking login, branding and carousel assets. The changes below keep those entry points. The working site is [the isolated local application](http://127.0.0.1:5198/).

## Connected workflow

| Role and screen | Before | What changed and where the work goes | Limits |
| --- | --- | --- | --- |
| Patient · registration, booking and dashboard | Booking JWT worked. The main cookie session, verified profile linking and released documents were incomplete. | Public registration creates a patient or links one verified walk-in UHID. Available times, full reference, queue token, authorized slip, contact update, summary, prescription, released lab result, balances, receipt and linked follow-up use the signed-in patient. A booking enters reception's list. | A valid scheduling choice can resume in the same tab for 10 minutes for the same verified account. The reason and credentials are excluded. |
| Reception · arrivals and billing | Registration and appointment screens existed. Competing registration handlers, repeated arrivals and separate payment paths could give inconsistent results. | Staff search the reference, UHID or contact, check in once or create a walk-in, then use the visit invoice and stable receipt. The same token reaches the assigned doctor. A 15-minute code requires staff identity verification. | Payment is a local ledger entry. A person still verifies a walk-in's identity. |
| Doctor · queue, schedule and history | Direct records and a schedule existed. Drafts, signing and publication were disconnected. | Start or call the assigned visit, save a versioned draft, reopen, sign and append an amendment. Signing stores the visit, issues the permitted summary and prescription, creates pending orders and passes one bill to reception. Prior visits remain accessible from appointments. | Internal notes stay private. Lab staff must release a result. Pre-existing completed visits without signed summaries retain the legacy record path. |
| Admin · users, scheduling and operations | Staff, department and schedule tools existed. Capacity changes and payment totals needed reconciliation. | Doctor creation includes a login and profile. Staff activation, fees, hours, leave, affected bookings, audit and totals use stored records. Visits use the clinic visit date, collections use payment date and outstanding amounts use bill creation date. Each tile opens its matching filter. | Administrative access does not grant signing or result publication. No external settlement or clinical validation is implied. |

### Integration fixes

- The dashboard redirect had been blocked by the site's script policy. The shared external portal script now follows the role-specific workspace link. Optional session checks return 204 for visitors. Cookie writes use antiforgery tokens. Sign-out confirms revocation and clears other open workspaces. The main sign-in uses the existing Patient, Doctor, Reception and Admin routes. Reception maps to `Receptionist`.
- The separate appointment login retains Patient and Admin, the same fields, validation and `next=booking`. An availability refresh used to clear a valid selection. It now checks the doctor, date and current availability. A capacity-one session was also hiding a move within the same session. The scoped `GET /api/appointments/{id}/reschedule-slots?date=YYYY-MM-DD` gives credit only to the authorized visit. The original time stays occupied until a successful move.
- Reception's registration form no longer fires public account registration. Long doctor options fit the reception grid. Selectors and histories that had stopped at the first API page now follow pagination. Failed invoice lookups no longer offer a duplicate invoice.
- A signed form was disabling its print button. Printing now uses the authorized content and works under the script policy. Draft conflicts give the doctor a choice before replacing edits. Old requests cannot populate another patient's editor. The appointment DTO indicates whether a signed summary exists.
- The paid-invoice filter previously used the creation date. The new `paidDate` filter uses the payment timestamp. This aligns the detail view with collections.

## Actual verification

| Check | Result |
| --- | --- |
| Baseline, reported by BACKEND | 194 .NET tests passed. No baseline build failure. |
| Final restore, build and xUnit | Restore succeeded. Build had 0 warnings and 0 errors. **200 passed, 0 failed, 0 skipped** including Kolkata midnight, capacity, registration, last admin and payment retry tests. |
| Real HTTP against standalone MongoDB | All 6 workflow groups passed. Two patients competed for the last place. Exactly one booking succeeded. Verified failed move rollback, concurrent check-in, stale draft rejection, repeated signing, amendments, result release, failed and repeated payment, lost-response retries, cancellation, refund, leave, walk-in, no-show, deactivation, logout and audit. |
| Authorization | Other patient and unassigned doctor denied. Reception could not sign or publish results. Protected slips, charts, reports and receipts checked. Four mismatched main sign-ins were rejected. An additional temporary API on port 5199 with `Jwt__ExpiryMinutes=-2` rejected its expired JWT with 401 and was stopped. |
| Chrome connected visit | Passed with independent browser contexts. Admin created a doctor and lab login, published capacity one, patient registered through booking, resumed after cross-tab logout, and retried a deliberately aborted request. Two reception tabs checked in the same visit. Doctor saved, reopened, signed, printed and amended. Lab released the report. Reception paid, downloaded and reprinted. Patient and admin signed in again. The patient booked and moved a linked ₹250 follow-up and edited contact details. A separate walk-in linked the original UHID and reached a new consultation with empty notes. |
| Accounting and restart | One ₹500 consultation with no extras gave one paid invoice, one unchanged receipt across retries, ₹0 patient outstanding and a ₹500 collections increase. MongoDB confirmed a single linked record, prescription, released investigation and invoice. A fresh app process returned identical receipt fingerprints and totals. Pending payment, refund and publication counts were zero. No stale workflow lock remained. |
| Chrome navigation and layout | 29 sidebar destinations across the four roles, the booking return, password visibility and mobile menu passed. Checks at 390, 768 and 1440 CSS pixels found no page overflow on the checked screens. No unexpected HTTP, browser console or page errors in the final runs. The injected booking network failure was expected and produced no false success. |
| Banners and baseline | 7 images × 6 screens × 3 widths = **126** checks passed. Decoding, contain sizing, bounds and stable track height passed. Main controls cleared the image. Checked five-second rotation, pause across tabs, resume, looping, keyboard, reduced motion and an emulated touch swipe. Verified original PNG bytes, booking HTML, `login.js` and `hospital-carousel.js` against local copies. The only `auth.js` difference was the optional registration code for registration. |
| Static checks | `git diff --check` and `node --check` on all 31 application JS files and the browser suite passed. Health returned `{"status":"ok","mongo":true}`. |

### Scope and limitations

These results cover a synthetic local demo. Browser testing used headless Chrome with fresh contexts and emulated widths and touch. The in-app browser adapter failed during setup, so the standalone suite ran against the real local app. Safari, physical devices and a physical printer were not tested. Print checks covered browser output and document contents. No external messaging, payment processor, real patient database, deployment or production load test was used. The existing pharmacist role has no connected authorized dispensing workflow in this project. No new pharmacy permission was added. There is no claim of clinical readiness or compliance.

## MacBook startup

Use the existing development configuration and .NET 11 SDK. This run used SDK 11.0.101, standalone MongoDB 9.0.9 and Node 26.15.0. The API and test MongoDB were left running. Reuse them if already active. The launch profile normally specifies port 5048. The commands below deliberately select the isolated listener and database. Never run the write suites against a shared or real database.

In Terminal 1, if this run's MongoDB has stopped, start it on loopback. This temporary folder lasts only as long as macOS retains it. An empty folder starts a fresh demo.

```sh
mkdir -p /tmp/sanjivani-01.NXgAux/mongo
/opt/homebrew/bin/mongod --bind_ip 127.0.0.1 --port 27964 --dbpath /tmp/sanjivani-01.NXgAux/mongo
```

In Terminal 2, run the following from the project root if the API has stopped. The last command stays in the foreground.

```sh
cd "/Users/sutariyasanket/Project sem-6"
export Mongo__ConnectionString='mongodb://127.0.0.1:27964'
export Mongo__Database='sanjivani_01_test'
export ASPNETCORE_URLS='http://127.0.0.1:5198'
export ASPNETCORE_ENVIRONMENT=Development
dotnet restore tests/Hms.Api.Tests/Hms.Api.Tests.csproj
dotnet build src/Hms.Api/Hms.Api.csproj
dotnet test tests/Hms.Api.Tests/Hms.Api.Tests.csproj
dotnet run --project src/Hms.Api/Hms.Api.csproj --no-build --no-launch-profile
```

In Terminal 3, check the running instance and open it.

```sh
curl -fsS http://127.0.0.1:5198/api/health
open http://127.0.0.1:5198/
```

### Repeating the optional integration suites

Use Terminal 3. Repeat the `cd` and four `export` lines from Terminal 2. Confirm the running API is using that exact isolated database. These tests create new synthetic records and leave them in place. Run with at least 110 minutes remaining in an open clinic day and an open following day. Allow the existing 10-per-minute authentication limit to reset between the HTTP and browser write suites. The verified run restarted the test API between suites. Chrome must be installed. The disposable Playwright installation does not change app dependencies.

```sh
python3 -B -u tests/backend/visit.py
sleep 61
npm install --no-audit --no-fund --ignore-scripts --no-save --prefix /tmp/sanjivani-01.NXgAux/browser playwright-core@1.66.1
export NODE_PATH=/tmp/sanjivani-01.NXgAux/browser/node_modules
node tests/browser/portal.cjs
node tests/browser/portal.cjs tour
node tests/browser/portal.cjs layout
git diff --check
for js in src/Hms.Api/wwwroot/js/*.js tests/browser/*.cjs; do node --check "$js" || break; done
```

### Demo accounts and five-minute viva

Development startup uses the project's existing seeders. Use the local demo accounts defined in `src/Hms.Api/Services/DbSeeder.cs` privately. Use distinct browser profiles for simultaneous roles since ordinary tabs share login state. Admin can add a doctor under Doctors and a receptionist or lab technician under Users. Choose unique synthetic addresses ending in `@example.invalid`, privately generated passwords and invented contact details. Register the patient through the public form. Lab staff use the existing general login at `/pages/login.html`. Never paste credentials or registration codes into screenshots, logs or URLs.

1. **Minute 1 — Admin.** Create a demo doctor with a ₹500 fee. Publish a capacity-one session starting about an hour ahead today and another tomorrow. Note collections.
2. **Minute 2 — Patient.** Register from Book an Appointment, choose a time and show the reference, token and slip.
3. **Minute 3 — Reception.** Search the reference and check in. Show the single queue entry and the same token in the doctor's session.
4. **Minute 4 — Doctor.** Save a synthetic draft, reopen and sign with a demo prescription, lab order and tomorrow's follow-up. Show the patient-facing summary without private notes. Show the order pending or release a synthetic result from the lab account.
5. **Minute 5 — Reception, patient and admin.** Record one local cash payment, reprint its receipt and show the zero patient balance. Book the linked follow-up. Refresh admin collections and show the ₹500 increase.

## Storage and configuration

The isolated database adds `audit`, `investigations`, `revokedSessions` and `schedulingLocks`. Existing documents gain optional consultation and follow-up fields, revision and session versions, token keys, registration proof digests, per-session slot lengths and recovery flags. Unique indexes protect the doctor/time, daily token, linked account, visit record, invoice and investigation. Revocations have a TTL index. Standalone MongoDB uses conditional updates, leases and replayable writes. Review historical duplicates before applying unique indexes to any separate existing database. No destructive migration, dependency upgrade or committed settings change was required.

## Design references

The registration, outpatient, investigation and billing sequence follows [NIC e-Hospital](https://ehospital.gov.in/ehospitalsso/ehosModuleList.jsp). The separation of schedules, check-in and active visits draws on [Bahmni](https://bahmni.atlassian.net/wiki/spaces/BAH/pages/117679771) and [OpenMRS](https://o3-docs.openmrs.org/en-US/docs/configure-o3/configure-patient-management/). [MyChart](https://www.mychart.org/l/en-us/explore/) informed grouping upcoming visits and released results. [KD Hospital](https://kdhospital.co.in/) was considered for service navigation only. Server checks follow [ASP.NET resource authorization](https://learn.microsoft.com/en-us/aspnet/core/security/authorization/resource-based) and [OWASP authorization guidance](https://cheatsheetseries.owasp.org/cheatsheets/Authorization_Cheat_Sheet.html). Concurrency and carousel verification used [MongoDB atomicity guidance](https://www.mongodb.com/docs/manual/core/write-operations-atomicity/) and [W3C carousel guidance](https://www.w3.org/WAI/tutorials/carousels/).

## Modified files by directory

This list covers the combined run relative to the pre-run working tree. It excludes the earlier user edits, unchanged image assets and ignored coordination notes. The integration report itself is `docs/sanjivani-01-integration.md`.

| Directory | Files | Purpose |
| --- | --- | --- |
| `src/Hms.Api` | `Program.cs` | Registration of services, authorization, middleware and recovery |
| `src/Hms.Api/Controllers` | `AppointmentsController.cs`, `AuthController.cs`, `ConsultationsController.cs`, `InvoicesController.cs`, `OperationsController.cs`, `PatientsController.cs`, `PortalController.cs` | Session verification, booking and rescheduling, scoped consultation, billing and administrative routes |
| `src/Hms.Api/Dtos` | `AppointmentDtos.cs`, `ConsultationRequests.cs`, `CreatePatientRequest.cs`, `RegisterRequest.cs` | Visit state, consultation requests, patient registration and linking fields |
| `src/Hms.Api/Middleware` | `AuditFilter.cs`, `ExceptionHandlingMiddleware.cs`, `PortalAccessMiddleware.cs`, `WorkflowWriteFilter.cs` | CSRF, account validity, workflow coordination, audit and error handling |
| `src/Hms.Api/Models` | `Appointment.cs`, `AuditEntry.cs`, `Consultation.cs`, `Doctor.cs`, `Invoice.cs`, `Patient.cs`, `User.cs` | Additive clinical, audit, scheduling, identity and invoice data |
| `src/Hms.Api/Services` | `AppointmentService.cs`, `AuthService.cs`, `ConsultationService.cs`, `DepartmentService.cs`, `DoctorService.cs`, `IAppointmentRepository.cs`, `IInvoiceRepository.cs`, `IPatientRepository.cs`, `IUserRepository.cs`, `IndexInitializer.cs`, `InvoiceService.cs`, `JwtTokenService.cs`, `MedicalRecordService.cs`, `MongoAppointmentRepository.cs`, `MongoDepartmentRepository.cs`, `MongoDoctorRepository.cs`, `MongoInvoiceRepository.cs`, `MongoPatientRepository.cs`, `MongoUserRepository.cs`, `PatientLinkService.cs`, `PatientService.cs`, `SchedulingService.cs`, `SessionService.cs`, `SlotService.cs`, `UserService.cs`, `VisitBilling.cs` | Account and patient identity, booking rules, clinical publication, billing, query scopes, indexes and persistence |
| `src/Hms.Api/Views/Portal` | `Dashboard.cshtml` | CSP-compatible workspace handoff |
| `src/Hms.Api/wwwroot/css` | `patient-dashboard.css`, `style.css` | Responsive reception forms and readable patient references |
| `src/Hms.Api/wwwroot/js` | `admin-scheduling.js`, `api.js`, `appointments.js`, `audit.js`, `auth.js`, `book-appointment.js`, `dashboard.js`, `departments.js`, `doctor-detail.js`, `doctor-form.js`, `doctor-queue.js`, `doctor-schedule.js`, `doctors.js`, `invoice-form.js`, `invoice-print.js`, `invoices.js`, `nav.js`, `nurse.js`, `patient-dashboard.js`, `patient-history.js`, `patients.js`, `portal.js`, `prescription-print.js`, `reception.js`, `record-form.js`, `reports.js`, `users.js` | Role navigation, authentication, form state, API integration, date filters, printing and worklists |
| `src/Hms.Api/wwwroot/pages` | `admin-scheduling.html`, `appointments.html`, `audit.html`, `book-appointment.html`, `dashboard.html`, `departments.html`, `doctor-detail.html`, `doctor-form.html`, `doctor-queue.html`, `invoice-print.html`, `invoices.html`, `patient-dashboard.html`, `patient-detail.html`, `patient-form.html`, `patient-history.html`, `reception.html`, `register.html`, `reports.html`, `users.html` | Role screens, forms, accessible controls and visit details |
| `tests/Hms.Api.Tests/Services` | `AuthServiceTests.cs`, `InvoiceServiceTests.cs`, `PatientServiceTests.cs`, `SlotStatusTests.cs`, `UserServiceTests.cs` | Service regressions, appointment availability, midnight and payment retries |
| `tests/backend` | `visit.py` | Isolated real HTTP workflow, concurrency and authorization suite |
| `tests/browser` | `portal.cjs` | Isolated Chrome workflow, layout, carousel and navigation suite |
