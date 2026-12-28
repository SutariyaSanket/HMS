# Sanjivani HMS · Next features for Codex or OpenCode

Work inside the existing Sanjivani (સંજીવની) HMS repository. Implement these improvements directly in the current ASP.NET Core, C#, MongoDB, HTML, CSS and JavaScript application. Use SOLO mode by default. Implement and test one phase at a time, then continue. If using two tools, follow the earlier master prompt's BACKEND, FRONTEND and INTEGRATE ownership rules with a fresh run name. Never run two SOLO sessions on the same files.

## Before editing

Inspect repository instructions, Git status, uncommitted changes, current dashboards, styles, authentication, endpoints, MongoDB models and tests. Trace a synthetic patient's journey from booking and reception check-in to the doctor's signed summary and receipt. Record any failures. Fix required dependencies first. Reuse existing features and skip anything already working. Preserve the existing four main sign-in roles and the exact Book an Appointment login experience, including its return path and preselected slot. Leave the existing hospital logo, public homepage, banner assets, registration and unrelated modules intact.

Do not wipe data, rewrite the project, introduce a new framework, run a destructive migration, commit, push or deploy. Work only with synthetic patients in isolated local test data. Keep existing roles and verify access on the server for each record and action. Use no real payments, messages or patient records in tests.

## 1. Give patients one place to follow a visit

Create a responsive Today's visit component above the patient dashboard shortcuts and existing facilities carousel. Adapt the existing design. Use a clear doctor name, appointment time, room, a large token on a teal background, a simple progress indicator with words and a single main action. Keep other tools accessible. Use this behavior with real server data.

| Situation | What patients should see | Main action |
| --- | --- | --- |
| No active booking | Friendly empty state and next availability when known | Book appointment |
| Future booking | Date, time, doctor, department and reference | View appointment |
| Visit today, before check-in | Appointment details and reception location | Open booking slip |
| Checked in | Own token, room, people ahead if reliable, last update | Show directions |
| Called or consulting | Actual current status and destination | View visit details |
| Finished | Published documents, bill status and follow-up | View summary when released |

If multiple appointments exist, show the active visit first and let the patient switch to the others. Distinguish pending records, cancellations, delays and no-shows. A completed visit can still have an outstanding bill. Never expose a draft. Never hard-code a queue position, location, delay or payment state.

Reception check-in creates one token even on retry. A doctor starting or ending a consultation updates the queue. Use the authoritative service order, including permitted priority changes. Do not subtract token numbers or promise an exact wait. Never send other patients' details to the patient browser. If the count cannot be determined, show the patient's own status only. Reuse existing live updates if available. Otherwise refresh while the page is visible, with no overlapping requests. Stop on logout. Show a stale-data warning and a retry action on disconnection.

## 2. Make the interface usable in Gujarat

Add an English / ગુજરાતી switch to this visit panel and its directions first. Use a small shared translation dictionary following existing conventions. Preserve form state and the reference number. Save only the language preference. Translate interface labels, errors and navigation. Keep clinician-authored content unchanged. Use the hospital's stored room and floor details. If directions are missing, point to reception without inventing a route.

Use legible Gujarati text, visible focus, large tap targets, labels with icons and clear contrast. Use a simple mobile navigation bar for existing high-frequency tasks if the current navigation needs it. Keep frequent actions within thumb reach. Avoid extra pop-ups, duplicate menus and decorative animations. Verify keyboard, screen reader labels and reduced motion. Check that persistent controls never hide form fields or the facilities images.

## 3. Offer cancelled slots safely

Add an optional Notify me about earlier slots action on eligible future bookings. An eligible cancellation should create an in-app offer for the same doctor and appointment type, with a clear expiry and both times shown. Provide Accept earlier time and Keep current appointment. Preserve the original reservation until replacement succeeds. Enforce capacity and eligibility at acceptance on the server. Handle simultaneous acceptance, rejection, expiry, cancelled offers and repeated clicks safely. If the MongoDB setup cannot support a safe switch, keep this feature disabled and explain the prerequisite. Do not automatically change a patient's appointment.

## 4. Reduce repeated work for hospital staff

- Reception gets one search box for permitted patient ID, mobile number or booking reference. Show the next valid action per result. Avoid duplicate registrations.
- Doctors can resume their own unfinished consultation and see a chronological list of permitted visits, orders and released reports. Keep signing a deliberate action.
- Admin can see which clinics have long queues, unfilled slots or unresolved schedule changes. Link each count to a filtered operational list. Use configured thresholds or actual counts. No invented figures or unnecessary medical details.

## Verify and report

Test the shared visit in separate patient, reception, doctor and admin sessions. Refresh and sign in again to prove persistence. Include duplicate check-in, two patients competing for one earlier slot, a calendar change, cancelled appointments, offline recovery, missing directions, unreleased reports, unauthorized access and both login paths. Check at 360, 390, 768 and 1440 pixels in both languages where supported.

Run the actual project build and relevant tests. Fix regressions. Report modified files, evidence for every completed phase, untested items, exact Mac startup commands and a two-minute viva demonstration. Do not claim success for checks that could not run.
