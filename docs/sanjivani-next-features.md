# Sanjivani HMS · Next features

SOLO implementation on 28 December 2026, based on `a8cb3cc`. The starting tree had only the untracked feature brief. Before editing, the .NET build and 200 tests passed. Chrome completed the existing synthetic registration, booking, repeated check-in, draft, signing, prescription, lab, receipt, follow-up and walk-in journey.

## What changed and how it was verified

| Phase | Implementation | Evidence from this run |
| --- | --- | --- |
| 1 · Patient visit | Replaced the existing next-visit card above shortcuts and facilities. The server uses the authenticated patient, stored room and floor, actual bill and publication state, and the same waiting order as Call next. The dashboard refreshes every 15 seconds while visible and stops on session end. | Chrome exercised duplicate check-in, missing-room directions, offline warning, recovery, an automatic consultation update, signed summary, unpaid and paid bill, pending and released investigation, follow-up and visit switching. A three-patient HTTP test checked counts of 0, 1 and 2, starting the third patient first, a no-show and absence of other patients’ identifiers. |
| 2 · English and ગુજરાતી | Localized the visit panel, directions, actions, errors and patient dashboard navigation. Only the new language preference is saved. The existing shortcuts become a two-column mobile grid. | Chrome checked both languages in waiting, completed, future and earlier-offer states at 360, 390, 768 and 1440 CSS pixels. Keyboard language selection, saved preference on reload, unchanged reference, directions, region names, current step, mobile menu focus, Escape and reduced motion passed. |
| 3 · Earlier appointments | Eligible future appointments can opt in. A matching cancellation publishes an in-app opportunity with the current and earlier times and an expiry. Acceptance rechecks ownership, timing, capacity, appointment type, availability, conflicts and revision. | Two patients competed for one time. One moved, the other retained the original reservation. Repeated acceptance returned the same booking. Tested rejection, expiry, another patient’s attempt, staff denial, invalidation by leave and an actual browser acceptance followed by reload. |
| 4 · Staff | Reception searches profiles and appointments together. Doctors resume unfinished visits, see a dated timeline and explicitly confirm signing. Admin sees checked-in counts, remaining places and bookings needing review per doctor and department. | Chrome searched by UHID, internal patient ID, phone and booking reference. Verified draft resume, the order and released result on the timeline, a capacity-one session offering two alternative start times, the checked-in list and the filtered review list after leave. Non-admin calls to the clinic endpoint returned 403. |

## Final results

- Restore and API build succeeded with **0 warnings and 0 errors**. xUnit passed **202 of 202** with 0 skipped. The added tests cover session capacity and release eligibility.
- `tests/backend/visit.py` passed 6 groups. `tests/backend/earlier.py` passed 4 groups. All requests used the actual local API and standalone test MongoDB. To test expiry without changing the system clock, the offer test aged timestamps on three of its own synthetic documents.
- All three Chrome runs passed using fresh browser contexts. Both login journeys, four correct role destinations, four mismatched sign-in attempts, 29 role navigation links, preselected time after reauthentication and mobile layouts passed. No unexpected console errors or failed requests were recorded. The deliberately interrupted booking produced a recoverable error.
- Seven images across six screens and four widths passed 168 checks. Rotation, pause, keyboard, touch emulation and reduced motion passed. The original PNG files matched the copies under the web root byte for byte.
- An API restart preserved receipt fingerprints and administrative totals. The checked ₹500 consultation had one bill, one medical record, one prescription and one released investigation. The patient had ₹0 outstanding. MongoDB health, JavaScript syntax and `git diff --check` passed.
- During implementation a 360-pixel booking overflow and a queue batch-size regression were found and corrected. Two test assumptions about an expired fixture and hidden dashboard state were corrected and rerun.

## Design choices and limits

Offers last **15 minutes** from cancellation. They do not reserve a time. Keeping the current appointment also ends notifications for that booking. The server records the release on the cancelled document and moves the original booking in one conditional MongoDB replacement. This uses the existing availability lease, revision check and unique active time index. The four optional appointment fields are `EarlierRequestedAt`, `ReleasedSlotAt`, `ReleasedSlotKey` and `AcceptedSlotKey`. No new collection, migration, application dependency or external notification service was needed.

The queue count includes a patient already consulting. It is omitted when the position cannot be established. There are no time estimates or invented locations. An empty panel links to live booking availability because no selected doctor is known. The clinic list sorts actual checked-in counts in descending order. Open places are capped by session capacity even when several start times are available.

Gujarati covers the visit experience and dashboard navigation. Clinician text and unrelated screens retain their original language. Browser testing used headless Chrome and emulated touch. Accessibility checks covered browser-exposed names, state and keyboard behavior. Physical devices, VoiceOver, Safari, physical printing and production load were not tested. Only local synthetic data was used.

## Modified files

Paths below the API root are relative to `src/Hms.Api/`.

| Area | Files |
| --- | --- |
| Patient visit and roles | `Program.cs`, `Controllers/PatientsController.cs`, `Services/PatientVisitService.cs`, `Services/AppointmentService.cs` |
| Earlier slots | `Models/Appointment.cs`, `Controllers/AppointmentsController.cs`, `Services/EarlierSlotService.cs` |
| Staff counts, order dates and search | `Controllers/OperationsController.cs`, `Services/SlotService.cs`, `Services/ConsultationService.cs`, `Services/MongoAppointmentRepository.cs`, `Services/MongoPatientRepository.cs` |
| Patient interface and navigation | `wwwroot/pages/patient-dashboard.html`, `wwwroot/js/patient-dashboard.js`, `wwwroot/js/visit-panel.js`, `wwwroot/js/nav.js`, `wwwroot/css/patient-dashboard.css`, `wwwroot/css/style.css` |
| Staff interfaces | `wwwroot/pages/reception.html`, `wwwroot/js/reception.js`, `wwwroot/pages/doctor-queue.html`, `wwwroot/js/doctor-queue.js`, `wwwroot/pages/dashboard.html`, `wwwroot/js/dashboard.js` |
| Tests from project root | `tests/Hms.Api.Tests/Services/SlotStatusTests.cs`, `tests/backend/visit.py`, `tests/backend/earlier.py`, `tests/browser/portal.cjs` |
| Report from project root | `docs/sanjivani-next-features.md` |

The homepage, branding, login forms, appointment login, booking return script, registration, authentication controllers, carousel scripts and images were left intact.

## MacBook startup

The verified isolated app is [http://127.0.0.1:5198/](http://127.0.0.1:5198/). The API and MongoDB were left running. Start only the services that have stopped. This run used the Mac's existing development settings, .NET SDK 11.0.101 and MongoDB 9.0.9. The temporary directory below is specific to this test run. If macOS clears it, an empty folder starts a new seeded demo.

**Terminal 1 — isolated MongoDB**

```sh
mkdir -p /tmp/sanjivani-01.NXgAux/mongo
/opt/homebrew/bin/mongod --bind_ip 127.0.0.1 --port 27964 --dbpath /tmp/sanjivani-01.NXgAux/mongo
```

**Terminal 2 — build, tests and API**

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

**Terminal 3 — open the site**

```sh
curl -fsS http://127.0.0.1:5198/api/health
open http://127.0.0.1:5198/
```

**Optional write tests**

In Terminal 3 repeat the project directory and four exports above. Confirm the running API points to this isolated database. These tests create synthetic records. They require open clinic days today and for the next two days, with at least 110 minutes left today. The waits allow the existing authentication limiter to reset. The verification run used isolated API restarts between test groups. The browser installation lives outside the project and uses installed Google Chrome.

```sh
python3 -B -u tests/backend/visit.py
sleep 61
python3 -B -u tests/backend/earlier.py
sleep 61
npm install --no-audit --no-fund --ignore-scripts --no-save --prefix /tmp/sanjivani-01.NXgAux/browser playwright-core@1.66.1
export NODE_PATH=/tmp/sanjivani-01.NXgAux/browser/node_modules
node tests/browser/portal.cjs
node tests/browser/portal.cjs tour
node tests/browser/portal.cjs layout
git diff --check
```

## Two-minute viva

Prepare separate local browser profiles for each role. Use a synthetic scheduled visit today, a future booking opted into earlier times and a second patient's earlier matching reservation more than two hours ahead.

1. **0–30 seconds** — Show the patient card. Switch to ગુજરાતી and back. Open the booking slip and point out the unchanged reference.
2. **30–60 seconds** — Search the reference at reception, check in and show the token, queue and directions on the patient screen. Show the doctor starting the visit and the patient's refreshed status.
3. **60–90 seconds** — Reopen a prepared draft, review the timeline and confirm signing. Show the released summary, separate report status and bill. Open the admin clinic counts.
4. **90–120 seconds** — Cancel the earlier matching reservation from the second account. Refresh the opted-in patient's panel. Compare the times, accept and reopen the booking to show its unchanged reference.
