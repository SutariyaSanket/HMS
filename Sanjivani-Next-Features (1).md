# Sanjivani HMS · Next features for Codex or OpenCode

**Current update** — Implement sections A and B below in my existing HMS. Read the shared safeguards first. When I request only this update, run the focused tests, report the result and stop there. Sections 1–4 remain available for the full project plan. The three-second banner interval below supersedes earlier timing instructions.

Work inside the existing Sanjivani (સંજીવની) HMS repository. Implement these improvements directly in the current ASP.NET Core, C#, MongoDB, HTML, CSS and JavaScript application. Use SOLO mode by default. Implement and test one phase at a time, then continue. If using two tools, follow the earlier master prompt's BACKEND, FRONTEND and INTEGRATE ownership rules with a fresh run name. Never run two SOLO sessions on the same files.

## Before editing

Inspect repository instructions, Git status, uncommitted changes, current dashboards, styles, authentication, endpoints, MongoDB models and tests. Trace a synthetic patient's journey from booking and reception check-in to the doctor's signed summary and receipt. Record any failures. Fix required dependencies first. Reuse existing features and skip anything already working. Preserve the existing four main sign-in roles and the exact Book an Appointment login experience, including its return path and preselected slot. Preserve the hospital logo, homepage layout, banner assets, registration and unrelated modules.

Do not wipe data, rewrite the project, introduce a new framework, run a destructive migration, commit, push or deploy. Work only with synthetic patients in isolated local test data. Keep existing roles and verify access on the server for each record and action. Use no real payments, messages or patient records in tests.

## A. Emergency appointments for patients and reception

### Patient sign-in and dashboard

- On the Patient tab of the main Sign In page, add an always-visible **Emergency help** link and **Call 112** action for India. Use a user-initiated `tel:112` link and show the digits on desktops. Keep the phone option available without authentication, JavaScript, form submission or payment. Never initiate a call automatically. Scope the change so the separate Book an Appointment login page stays unchanged.
- After patient sign-in, put **Emergency Appointment** beside the regular booking action, above the rotating banners. Use a clearly labelled red button with an icon, keyboard focus and a large touch target. Never place emergency actions inside a rotating slide.
- Before the form and after submission, display **“For a medical emergency in India, call 112 now. Do not wait for an online reply. This form does not dispatch an ambulance.”** In a college demonstration, clearly label requests as simulated. The call action is separate from the demo form. Never imply the service is monitored unless that is verified.
- For patients requesting urgent hospital review, prefill the signed-in patient's name and callback number. Let them confirm the callback number and add an optional short reason. No regular slot, doctor selection or advance payment is required to send a request. Use the current language switch where available. Support the Gujarati label **તાત્કાલિક મુલાકાત**.
- After a successful server write, show the unique request reference, submission time and **Submitted — awaiting reception review**. Acknowledgement and a confirmed appointment are separate events. Show a confirmed time only when an appointment actually exists. On timeout or failure, say whether submission could be verified, keep emergency contact visible and allow a safe retry.

### Reception dashboard

- Add a prominent **Emergency Appointments** section with a count of unacknowledged requests, elapsed time, refresh status and a **New emergency appointment** action for walk-ins or phone requests. Staff can find an existing patient, or use the hospital's existing walk-in process without forcing a patient portal login. Never delay immediate clinical handoff to complete registration.
- Show new requests without a full page reload through the existing notification channel or bounded polling. Retain them across refresh and reconnection. Let authorized reception staff acknowledge, contact the patient, record handoff to the hospital's clinical team and, when appropriate, create or link an actual urgent appointment or arrival. Show the same reference and permitted status changes in the patient's portal.
- Preserve ordinary appointments. Only authorized clinical staff determine clinical priority. Do not automatically move a self-reported request to the front of a clinical queue, assign medical severity, promise a response time or infer treatment from free text.
- Persist requests and their history through the existing ASP.NET Core services and MongoDB. Scope access to the signed-in patient or authorized staff. Keep personal details out of public notifications, URLs and logs. Store actor and timestamp for each change. Handle double-clicks, network retries and two receptionists acting simultaneously without creating duplicate appointments, arrivals or tokens. Allow a genuinely new request.

Indian emergency contact reference — [Ministry of Home Affairs, Emergency Response Support System](https://www.mha.gov.in/emergency-response-support-system-erss/).

## B. Automatic advertisement banners every 3 seconds

- Update the existing shared hospital advertisement carousel on the homepage, main Sign In roles, patient dashboard and any existing reception carousel. Do not add a carousel where none exists. Retain the old behavior on the separate appointment login route through its existing context or a scoped option.
- Set one shared autoplay interval of **3000 ms** between slide starts. Show the first usable image immediately. Continue indefinitely in display order with `nextIndex = (currentIndex + 1) % activeSlides.length` when at least two valid slides exist. Smoothly crossfade from the last to the first with no blank frame, reverse jump or extra delay. Never replace unrelated timers globally.
- Keep at most one timer per carousel instance. Clear it before restarting or removing the component, including role switches and navigation. Keep arrows, dots, swipe and keyboard controls. Manual navigation should allow a fresh three seconds before the next automatic advance when playback is active.
- Preserve hover, keyboard focus, hidden-tab and explicit pause behavior. Resume after temporary pauses only when all reasons to pause have cleared. Respect reduced motion and manual pause until the user chooses Play. With no usable images, hide the carousel. With one, show it without autoplay. Skip failed images without an endless retry loop.
- Reuse the original local advertisements, keep text and logos fully visible, and preserve aspect ratios. Keep controls clear of the artwork.

## Focused tests for A and B

1. With synthetic data, submit a patient request, verify its reception alert, acknowledge it and link a visit. Check the patient's status after refresh. Repeat for a walk-in. Test duplicate submissions, concurrent staff actions, network failure, authorization and a second patient's privacy. Inspect the emergency link without dialing it.
2. With a controlled clock and three active images, assert slides 1, 2, 3, 1 at 0, 3, 6 and 9 seconds. Verify repeated wraparound over ten cycles, one timer after reinitialization, manual controls, intentional pauses, hidden tabs, reduced motion and zero, one or broken images.
3. Compare the separate Book an Appointment login with its baseline. Verify regular booking, four main login roles and mobile layouts. Run the active .NET build, relevant tests and browser checks. Report changed files, results and any checks that could not run.

---

## Existing roadmap for a full implementation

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
