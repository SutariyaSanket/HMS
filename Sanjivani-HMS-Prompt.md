# Sanjivani (સંજીવની) Hospital Management System

## Implementation prompt for Codex or OpenCode

Work inside my existing B.Sc. CA & IT Semester 6 project. Act as a senior ASP.NET Core, C#, MongoDB and vanilla HTML/CSS/JavaScript developer. Inspect the actual code, implement missing workflows, test them, fix regressions and report the results. Continue beyond the audit. Keep my working features, visual identity and architecture. Make only changes that serve a specific user task or fix a reproducible problem.

**Success means one connected visit.** An administrator publishes availability. A patient registers or signs in and books. Reception finds that same booking and checks the patient in. The assigned doctor opens the visit and completes a consultation. The patient sees the released records and receipt. The administrator sees correct operational totals. Each user can sign out, sign back in and see the correct persisted state.

## 1. Choose the assigned mode before editing

Use the mode in my message. When I paste this prompt with no mode, use **SOLO**.

| Mode | Responsibility |
| --- | --- |
| SOLO | Complete all phases yourself, including integration and verification. Skip the parallel handoff files. |
| BACKEND | Own C# application code, MongoDB persistence, authorization, API contracts, server tests and the .NET build. |
| FRONTEND | Own existing HTML, CSS, browser JavaScript and browser tests. Connect the four portals to actual APIs. |
| INTEGRATE | After both parallel sessions have stopped editing, review both sets of changes, resolve deferred work, test the combined application and deliver the final report. |

### When two tools run at the same time

Use BACKEND and FRONTEND only in the same local project folder with separate ownership. Never run two SOLO sessions. Both may inspect the entire project. The user will launch each session. Do not launch another coding agent yourself.

1. Before changing application files, BACKEND records the baseline and writes a short, local handoff in `.hms-handoff/<run>/contract.md` outside the web root. Use the run name supplied in my message. Include exact file ownership, existing routes, planned additions, HTTP methods, allowed roles, request and response fields, status values, errors and synthetic examples. Mark it READY when usable. Never include credentials or real records. Do not reuse a previous run's contract.
2. FRONTEND can simultaneously inspect screens, record the two login flows and identify gaps. Before editing, check the READY contract and verify the proposed paths. Use actual field names and endpoints. Put missing API requests and UI test notes in `.hms-handoff/<run>/frontend.md`. Only FRONTEND writes that file. Only BACKEND writes the contract and `backend.md` in the same folder. Recheck the other tool's notes before finishing.
3. Keep mixed files such as Razor views, shared configuration, package manifests, generated clients and any disputed paths for INTEGRATE unless the contract explicitly assigns one writer. Never overwrite a file changed unexpectedly. Reread the diff and defer conflicting edits. BACKEND alone starts the shared server and writes to the isolated test database during parallel work. FRONTEND uses read-only checks against that instance and postpones data-changing browser tests until integration.
4. If a handoff is unavailable, continue independent work that is safe within your assigned scope. Record specific blocked tasks in your reply. Never invent an endpoint, silently take over the other role or wait indefinitely. Finish your handoff with changed paths, tests, blockers and the word STOPPED, then stop editing.
5. INTEGRATE reads both handoffs and the actual diff when both tools have stopped. Reconcile field names, permissions, routes, status transitions and stale UI states. Finish any work that needed both sides. Run the full test plan. Keep coordination files out of source control.

## 2. Inspect first and protect existing work

- Read applicable project instructions. Check Git status, untracked files and existing user edits. Identify the active app, tests, static assets, frontend entry points, data model, auth scheme and startup configuration. Look for `src/Hms.Api` and `tests/Hms.Api.Tests` but verify the paths. Leave legacy projects untouched.
- Make a compact checklist for each role. Record the screen, user action, API, permission, stored record, next user and current result. Mark each item working, partial, broken or missing. Trace buttons with no handler, placeholder counts, failed requests and data that disappears after refresh. Capture baseline test failures separately.
- Keep working behavior. Do not delete features, records, collections, images, routes or tests. No wholesale rewrite, framework migration, unrelated formatting, dependency upgrades, hard-coded sample dashboards or duplicate authentication system. Never reset, clean, stash, force-checkout, commit, push, deploy or overwrite my work.
- Use synthetic data in a separate local test database. Check the database target and startup seeding before running anything that writes. Never use real patient records, trigger real messages, charge a card or expose secrets. Use compatible additive changes. For destructive migrations or new production services, document the decision and continue other work.
- Use the reference notes at the end for ideas. If web access is available, check the relevant official pages and briefly explain which workflow choices you adopted. Do not copy designs, logos, text, code or photos. Treat my repository as authoritative for existing features and names.

## 3. Preserve both login journeys

**Main navigation → Sign In** must offer Patient, Doctor, Reception and Admin in that order. Map the labels to existing server roles, including Receptionist if that is the stored value. Use the signed-in account's verified permissions for the destination. A tab cannot grant privileges. Only patients may self-register through the public form.

**Book an Appointment → existing login** must retain its exact role options, appearance, validation, form fields, return path, selected doctor, slot and booking behavior. Record what is actually there before editing. If the pages share code, scope changes to the main Sign In context. Do not hard-code an assumption about the appointment page. Test both entry points before and after.

Keep the current logo, form, navigation, registration, recovery, password controls, session behavior and local advertisement images. Preserve the existing carousel. On main login, keep the entire banner visible at its native proportions, with controls clear of embedded text. Protect the appointment page from shared style changes.

## 4. Build each role around its daily work

### Patient | What is my next step?

- After registration, follow the project's verification or sign-in flow. Create or securely link one patient profile and stable hospital ID. Handle a returning patient or possible duplicate through verification. Never merge records based only on a matching name, phone or email.
- On first login, request only missing required details. Show a clear **Book appointment** action for a new patient. For returning patients, show the next visit, doctor, department, local date and time, booking reference, status and allowed next actions.
- Support choosing a department, doctor and available slot, reviewing the booking, confirming once, printing the slip, rescheduling and cancelling within existing rules. Preserve a valid selection after sign-in. If a slot becomes unavailable, show current alternatives.
- Show only this patient's queue token, visit history, released summaries, signed prescriptions, published reports, bills, receipts and follow-up instructions. Provide authorized print or download where applicable. Separate unpaid bills from paid receipts. Let patients update permitted profile fields and sign out.
- Retain or complete the image-only **Explore Our Hospital Facilities** section below quick actions without hiding the next appointment. Reuse the existing local banner configuration and component. Keep full images, five-second rotation, pause/play, keyboard and touch controls, and reduced-motion support. No overlaid marketing text, duplicate banners or new stock images.

### Reception | Who needs attention now?

- Open today's appointments and walk-ins with search by booking reference, patient ID or permitted contact details. Show time, doctor, status and next action. Separate expected arrivals, waiting patients, active visits and completed visits.
- Search before creating a walk-in record. Verify identity, reuse the correct profile where appropriate, register a new patient when necessary, assign an available doctor and issue a booking slip. Handle confirmation, rescheduling, cancellation and no-shows.
- Check in exactly once, assign one queue token and place the visit in the assigned doctor's queue. Keep that same token on refresh or retry. Resolve conflicts with an updated list and a useful explanation.
- Where authorized, prepare an itemized bill from configured fees, record a permitted local payment, show the outstanding balance, print or reprint the same receipt, and arrange follow-up. Never let reception edit diagnoses, prescriptions or clinical results.

### Doctor | Which patient am I seeing?

- Open the signed-in doctor's schedule and waiting queue. Show the correct patient identity, time, token and visit status before starting. Limit chart access to authorized care relationships.
- Open one assigned visit and review relevant history, allergies, previous prescriptions and available reports. Support clinician-entered complaints, findings, diagnosis, notes, treatment plan, prescription details, investigation requests and follow-up date as appropriate.
- Save a draft, reopen it and prevent silent overwrites. Clearly distinguish internal notes from the patient-facing summary. Validate required fields before signing. Never auto-generate medical decisions, medicine choices or doses.
- Finalize once, record author and time, update the queue, publish only the permitted patient documents and send applicable charges to billing. Preserve signed history through attributable amendments. Pending investigations must remain pending until an authorized person releases an actual result.

### Admin | What needs action across the hospital?

- Show date-filtered counts for bookings, waiting patients, completed visits, cancellations, no-shows, payments collected and outstanding balances. Link totals to permitted filtered lists. Calculate them from stored records and explain the date basis.
- Manage authorized doctor and reception accounts, staff activation, departments, specialties, schedules, consultation fees, leave and slot capacity. Prevent overlapping availability and protect the last active admin. When a schedule changes, list affected bookings for review. Never silently discard them.
- Retain existing hospital settings, banner management, audit history and reports. Restrict sensitive exports. Admin access to operational data must not automatically grant clinical editing rights.

## 5. Connect the work across portals

Complete the smallest working path through all four roles first. Then finish exceptions and existing secondary modules. For every action, verify the saved record, who can see it next and what happens on retry. Use the project's existing status names and business rules. These are example transitions to map, not a demand to rename enums.

| Event | Who acts | Observable result |
| --- | --- | --- |
| Publish schedule | Admin | Available future slots appear for patients and reception. |
| Book or reschedule | Patient or reception | One reference appears in the patient portal, reception list and doctor's schedule. A failed change preserves the original booking. |
| Cancel or record no-show | Authorized user | History retains the reason and actor. Only eligible future capacity is reopened. A cancelled visit cannot be checked in. |
| Check in | Reception | One active visit and token reach the correct doctor's queue. |
| Start consultation | Assigned doctor | Status becomes in consultation. Reception can see progress without the clinical notes. |
| Finalize | Assigned doctor | The visit leaves the waiting list. Released documents reach the correct patient. Charges are created once. |
| Settle bill | Authorized billing user | A successful payment updates balance, receipt and admin totals once. A failed payment issues no receipt. |
| Follow up | Patient or reception | A new appointment links to the prior visit without overwriting history. |

Keep appointment, visit, report and payment statuses separate. A completed consultation can have an unpaid bill or pending test. Show consistent updates across sessions using the simplest existing refresh mechanism. Refetch on relevant navigation and after successful writes. Never show a success message before the server confirms persistence.

For existing laboratory, pharmacy, inpatient, bed, discharge or notification modules, finish broken handoffs that affect these users. Respect existing staff permissions. If no authorized result publisher exists, show an honest pending state and identify the missing workflow. Do not create extra staff roles, insurance systems, live integrations or unrelated modules just because a reference site has them.

## 6. Make it reliable and easy to use

- Enforce permissions on the server for each operation and individual record, including search, reports, exports and downloads. Use authenticated identity and permitted relationships. Ignore client-supplied ownership, totals and privilege claims. Follow the existing authentication and anti-forgery conventions. Clear sensitive UI state on logout and session expiry.
- Use MongoDB constraints or conditional updates suited to the actual schema to protect slot capacity, token assignment, finalization and payments under concurrent requests. Do not rely on a disabled button or a separate availability check. Make repeat submissions safe. Handle partial failures without losing an existing booking. Verify database support before using transactions.
- Validate allowed state changes, dates, amounts and identifiers on the server. Use precise monetary values and existing currency conventions. Use the hospital's configured time zone, defaulting to Asia/Kolkata for this Gujarat demo only when none is configured. Test the day boundary.
- Audit important changes with actor, timestamp, action, record reference and outcome. Keep clinical text, passwords and tokens out of logs. Protect downloads through authorized endpoints.
- Match the existing Sanjivani visual design. Keep one clear next action per screen, use readable status words alongside color, label fields, support keyboard navigation and visible focus, and preserve Gujarati branding. Provide meaningful loading, empty, error, retry and success states. Keep forms usable on small screens. Prevent double submissions and warn about unsaved notes.

## 7. Prove the result

Use existing test tools first. Add focused regression tests where behavior changes. Run the actual .NET restore, build and test commands for the active project and its test project. If the expected paths exist, start with these from the repository root using the isolated test configuration.

```bash
dotnet restore tests/Hms.Api.Tests/Hms.Api.Tests.csproj
dotnet build src/Hms.Api/Hms.Api.csproj
dotnet test tests/Hms.Api.Tests/Hms.Api.Tests.csproj
dotnet run --project src/Hms.Api/Hms.Api.csproj
```

Verify the configured launch address and MongoDB connection before using them. Do not terminate unrelated processes. If the usual port is occupied, use a free local port and report it.

### Acceptance tests

1. **One complete visit.** Use separate browser sessions for the four roles. Admin publishes a single-capacity slot. A new patient registers and books. Reception checks in the patient twice. Verify one queue entry. The doctor saves and reopens a draft, signs a summary and schedules follow-up. Confirm the patient sees the released summary and no draft. Reception settles the bill once and reprints the receipt. Check the patient balance and admin totals after refresh and fresh login.
2. **Exact accounting.** In isolated demo data, use one synthetic ₹500 consultation with no tax, discount or other charge. One payment followed by a retry must yield one ₹500 receipt, ₹0 outstanding and a ₹500 increase in collections. Adapt the fixture if the existing billing rules require a different amount.
3. **Exceptions.** Exercise two requests for the last free slot, failed rescheduling, cancellation, no-show, walk-in, staff leave, repeated finalization, failed payment, network failure and expired session. Verify no duplicate records, lost bookings or false success states.
4. **Access boundaries.** Use local automated authorization tests with two synthetic patients and two doctors. Verify patients cannot access one another's records, an unassigned doctor lacks access, reception cannot sign clinical notes, and a deactivated staff account cannot start a new session. Verify protected downloads and logout.
5. **Regression.** Check the four main login options and correct dashboard redirects. Compare the appointment login against its baseline, including the return to booking. Check banners, navigation, forms, browser console, failed requests and layout at 390, 768 and 1440 pixels. Verify persistence across reloads and an application restart.

If something cannot run, record the exact blocker and continue all independent checks. Never claim a browser flow passed based only on a build or mocked response.

## 8. Deliver a concise completion report

Give me a role-by-role table of what worked before, what you fixed and what remains. List changed files with reasons, database or configuration changes, actual test commands and pass/fail/skipped results. Include local Mac startup commands, the verified URL, how to create synthetic demo accounts safely, and a five-minute viva walkthrough of the connected visit. Do not print passwords. Distinguish verified features from untested or blocked ones. Do not claim clinical readiness or legal compliance.

## Reference notes for design decisions

- [NIC e-Hospital modules](https://ehospital.gov.in/ehospitalsso/ehosModuleList.jsp) — connect registration, outpatient consultations, investigations and billing in an Indian hospital setting.
- [Bahmni appointment scheduling](https://bahmni.atlassian.net/wiki/spaces/BAH/pages/117679771) — divide availability setup, check-in, scheduling and queues by responsibility.
- [OpenMRS patient management](https://o3-docs.openmrs.org/en-US/docs/configure-o3/configure-patient-management/) — consider scheduled appointments, walk-ins, active visits and check-in behavior.
- [Epic MyChart](https://www.mychart.org/l/en-us/explore/) — make upcoming visits, released documents, results and bills easy for patients to find.
- [KD Hospital](https://kdhospital.co.in/) — use public service navigation as inspiration only. Retain Sanjivani branding and local images.
- [Microsoft ASP.NET Core resource authorization](https://learn.microsoft.com/en-us/aspnet/core/security/authorization/resource-based), [OWASP authorization guidance](https://cheatsheetseries.owasp.org/cheatsheets/Authorization_Cheat_Sheet.html), [MongoDB atomic writes](https://www.mongodb.com/docs/manual/core/write-operations-atomicity/) and [W3C carousel guidance](https://www.w3.org/WAI/tutorials/carousels/) — verify implementation details against the project's actual versions and constraints.
