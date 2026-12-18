# Decisions

Ambiguities resolved while implementing the master prompt and `PRD.md`. English code/comments/docs kept normal.

## Architecture and compatibility

- **Keep existing stack and structure.** `src/Hms.Api` remains ASP.NET Core `net11.0` with `MongoDB.Driver`; `legacy/` stays excluded from the build and was not edited.
- **Preserve existing APIs and tests.** Existing DTO shapes and endpoints were extended rather than replaced. New repository dependencies on services are optional constructor parameters so existing unit tests and callers remain valid.
- **Pagination cap.** `Paging.MaxPageSize = 50` is enforced on all list endpoints. Old tests that asserted a 100-item clamp were updated to expect 50.
- **Legacy appointment transitions.** `AllowedTransitions` keeps `Scheduled -> Completed/Cancelled/NoShow` and same-status reschedule behavior for backward compatibility with existing tests and admin callers. The primary clinical flow remains `Scheduled -> CheckedIn -> InConsultation -> Completed`; other transitions return `409`.
- **Unique appointment index.** Partial unique index is on `(DoctorId, StartTime)` for active statuses. Exact-start duplicates and overlaps from different start times are both rejected by the service; the index protects against concurrent exact-start bookings. Duplicate-key errors map to `409`.
- **Doctor deletion.** Doctors are deactivated instead of hard-deleted so appointments, records, and invoices retain history. Departments with assigned doctors cannot be deleted.

## Scheduling and appointments

- **Slot statuses.** `SlotService.GetSlotsAsync` returns all generated slots with `Available`, `Booked`, `Past`, or `Blocked`; `GetFreeSlotsAsync` remains free-only for existing callers.
- **Blocked days.** Holidays, doctor leave, doctor off days, and Sunday OPD closures block slots. Emergency (`EMR`) bypasses holiday/leave/off-day blocking because emergency is walk-in only.
- **Session capacity.** `ScheduleSession.MaxPatients` limits active appointments in a session. When capacity is reached, remaining future slots for that session return `Blocked` with reason `Session capacity reached.` and booking attempts return `409`.
- **No-show rule.** Overdue `Scheduled` appointments are marked `NoShow` when the queue/schedule is read after the 15-minute grace period; late check-in also marks `NoShow` and returns `409`.
- **Cancellation cutoff.** Cancellations are blocked within 2 hours of slot start (`409`). A paid appointment cancelled before the cutoff is marked `Refunded`.
- **Follow-up fee.** Follow-up appointments are charged 50% of the doctor's consultation fee. The prompt defines the `FollowUp` type but not a discount, so this is the simplest real-world rule.
- **Walk-ins.** Receptionist/Admin may create walk-ins. EMR walk-ins bypass timing and bookable-slot checks, get type `Emergency`, status `CheckedIn`, and the next daily token. Non-EMR walk-ins use type `WalkIn`, still enforce timing/overlap rules, and require check-in.
- **Tokens.** `TokenNumber` is assigned as `max(existing token for doctor + clinic day) + 1`, starting at 1.
- **Payment.** Payment is recorded per appointment (`Fee`, `PaymentMode`, `PaymentStatus`). Payment recording is restricted to Admin/Receptionist.
- **Booking window.** Earliest booking is 30 minutes from now; latest is 30 days ahead. Past and misaligned slots are rejected.
- **Holiday recurrence.** Seeded national holidays (26 Jan, 15 Aug, 2 Oct, 25 Dec) use `RecurringAnnual = true`; admin-added holidays can be one-off or recurring via the holiday model/API.

## Seed data

- **Hospital name:** "Shree Sanjeevani Multispeciality Hospital, Ahmedabad".
- **Determinism.** Fixed staff/doctor/department/schedule lists plus seed `20260101` for generated patients and clinical content. IDs are deterministic SHA-1 hashes of stable keys. A `SeedState` marker (`hospital-seed-v1`) skips all seeding on later starts.
- **Anchor date.** Appointment dates are relative to the clinic date on first successful seed (`TimeProvider` now in `Clinic:TimeZone`), so previous 14 days, today, and next 14 days are realistic at first run.
- **Secrets.** Seeding requires `Seed:Password` from configuration and skips if missing or still a `REPLACE...` placeholder. Admin is seeded from `Admin:Email` and `Admin:Password`. Demo passwords are not committed; README explains configuration.
- **Department fees.** Seed includes consultation fees for departments (for example GEN 300, PED 400, CAR/NEU 800, EMR 500). `RAD`, `LAB`, `PHM`, `ICU`, and `WRD` use `0` because elective appointments are not booked there.
- **EMR schedule.** Two seeded EMR doctors cover 08:00–16:00 (Dr. Imran Sheikh) and 16:00–24:00 (Dr. Deepa Krishnan) every day including Sunday. They have no bookable OPD availability because EMR is walk-in only. The 00:00–08:00 shift is treated as an on-call duty-roster matter, not a third seeded doctor, because the prompt lists exactly 30 doctors and only two EMR doctors.
- **Weekly offs.** OPD doctors are off Sunday, and each has an explicit staggered weekly off day in the seed to keep at least one doctor available per department Monday–Saturday. EMR ignores Sunday/off-day closure.
- **Seeded appointments.** Previous 14 days, today, and next 14 days are populated with mixed realistic statuses and department-appropriate clinical content, respecting Sundays, holidays, doctor off days, and session capacity. Each patient has at most 3 seeded appointments.
- **Idempotence check.** Verified on a fresh database that a second app start does not add or duplicate documents.

## Frontend

- **Shared shell.** `nav.js` wraps page content in `.app-shell` with `.app-sidebar` and `.app-topbar`. Role-specific links and landing pages: Admin → `/pages/dashboard.html`, Receptionist → `/pages/reception.html`, Doctor → `/pages/doctor-queue.html`, Nurse → `/pages/nurse.html`, Patient → `/pages/doctors.html`.
- **Index redirect.** `index.html` loads `nav.js` then `auth.js`; `auth.js` reports the stored role and redirects to the role landing page.
- **Shared helpers.** `nav.js` provides `setMessage`, `setBusy`, `showToast`, `confirmDialog`, `loadClinicHolidays`, `enhanceClinicDateInput`, and date/amount formatting helpers.
- **Date picker.** Custom keyboard-accessible popup disables past dates, Sundays, and clinic holidays loaded from `/api/holidays`; native date input is preserved as the form value source.
- **Pharmacist / Lab Technician screens.** Seeded users exist for these roles, but `PRD.md` defines no screens or role workflows for them, so no screens were invented. Known limitation recorded in README.
- **No inline handlers / API-data `innerHTML`.** Event handlers are attached in JS; API data is rendered with `textContent` and DOM nodes. `innerHTML` is only used for static SVG icon constants.

## Security and operations

- Auth endpoints are rate-limited (10 requests/minute fixed window) and return `429` RFC 7807 responses.
- All non-auth controller actions declare explicit `[Authorize(Roles = ...)]`; tests check representative admin/receptionist/doctor restrictions.
- CORS accepts configured origins; defaults exist only for local development if no origin is configured.
- Development Swagger is enabled only when `ASPNETCORE_ENVIRONMENT=Development`.
- Global middleware returns RFC 7807 `ProblemDetails` without stack traces.
