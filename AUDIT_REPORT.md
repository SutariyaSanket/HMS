# Audit Report

**Project:** Hospital Management System (India)  
**Repo:** `/Users/sutariyasanket/Project sem-6`  
**Date:** 2026-12-18  
**Stack kept:** ASP.NET Core `net11.0`, official `MongoDB.Driver`, plain HTML/CSS/JS. No stack change.

## Scope and method

Reviewed `PRD.md`, all `.csproj` files, `Program.cs`, controllers, services, models, DTOs, middleware, and `src/Hms.Api/wwwroot` before making changes. Baseline build and tests were run, then each phase was verified with `dotnet build` and `dotnet test`. Live API verification used a fresh MongoDB database and a scripted client flow.

Final verification:

- `dotnet build --no-restore`: **0 warnings, 0 errors**
- `dotnet test`: **189 passed, 0 failed**
- Live scripted flow on clean database: login, patient creation, slot lookup, booking, duplicate-slot 409, holiday/past rejection, check-in, nurse vitals, EMR walk-in, doctor call-next, medical record, completion, and payment all passed
- Second app start against same database: logged `Hospital seed already present; skipping.`; all collection counts unchanged

## Findings and fixes

### Security

| Finding | Status | Change made |
|---|---|---|
| Invoice write endpoints had only `[Authorize]`, not explicit roles | Fixed | Invoice reads allow Admin/Receptionist/Patient with ownership scope; writes allow Admin/Receptionist only. |
| Medical records/prescriptions needed doctor ownership and appointment-state validation | Fixed | Service verifies the appointment belongs to the calling doctor and allows clinical data only for completed appointments or today's appointments. |
| Role restrictions were inconsistent across endpoints | Fixed | Every controller action now has an explicit `[Authorize(Roles = ...)]`, except `POST /api/auth/login` and `POST /api/auth/register` which use `[AllowAnonymous]`. Patients, doctors, nurses, receptionists, and admins are scoped in services and controllers. |
| Role-bearing models could be mass-assigned from request bodies | Fixed | Request DTOs are separate from persistence models (`CreateUserRequest`, `RegisterRequest`, patient/doctor/appointment DTOs, etc.). |
| CORS allowed too much | Fixed | Policy is restricted to configured origins (`Cors:AllowedOrigins` / `Cors:AllowedOrigin`) with explicit headers and methods. |
| Login/register brute force had no rate limit | Fixed | Fixed-window limiter named `auth`, 10 requests per minute per client, returns RFC 7807 `429` with `RATE_LIMITED` code. Live flow observed `429` after repeated logins. |
| Secrets could be committed or left as placeholder values | Hardened | Development settings remain gitignored. `appsettings.Development.example.json` has placeholders and now includes `Seed:Password` and `Cors:AllowedOrigin`. Added `UserSecretsId` for `dotnet user-secrets`. Environment variables override config. Seed skips if `Seed:Password` is missing or still starts with `REPLACE`. JWT key must be at least 32 characters. |
| HTTPS redirect and browser security headers | Verified/configured | `UseHttpsRedirection()` enabled and security headers added (`X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`, CSP). Swagger is Development-only. |
| Exception details could leak to clients | Fixed | Global exception middleware and status-code middleware return RFC 7807 `ProblemDetails` / `ErrorResponse` without stack traces. Model-validation failures return field-level errors with `400`. |
| Passwords stored weakly | Verified | Passwords use BCrypt (`BCrypt.Net-Next`); tests cover hash/verify and duplicate email rejection. |
| Frontend XSS via `innerHTML` with API data | Verified clean | API data is rendered with `textContent` and DOM construction. Remaining `innerHTML` usages are static SVG icon constants in `dashboard.js`. |

### Data and logic

| Finding | Status | Change made |
|---|---|---|
| Double-booking race / no database uniqueness | Fixed | Partial unique MongoDB index on `(DoctorId, StartTime)` for active appointment statuses. Duplicate-key write errors map to `409 Conflict`. Service also rejects overlapping active appointments and same-doctor/same-day duplicates. |
| Booking allowed invalid dates, holidays, leave days, off days, outside sessions, or misaligned slots | Fixed | Validated in `SlotService` and `AppointmentService`: booking window 30 minutes to 30 days, aligned session slots, holidays, doctor leave, off days, and session start/end bounds. Rejections are `409`. |
| Slot endpoint hid status distinctions | Fixed | `GET /api/doctors/{id}/slots?date=YYYY-MM-DD` returns every slot with `Available`, `Booked`, `Past`, or `Blocked` plus a reason where relevant, including full-session blocking. Free-only behavior retained for existing callers. |
| Scheduling data was missing | Fixed | Added `DoctorSchedule` and `Holiday` models, repositories, indexes, admin schedule/leave endpoints, and holiday endpoints. |
| Appointment workflow and money fields were incomplete | Fixed | Added status flow, check-in, vitals, call-next, payment recording, reschedule, cancellation, 2-hour cancellation cutoff, 15-minute no-show rule, daily per-doctor token numbers, appointment types, follow-up fee rule, and refund on paid cancellation before the cutoff. |
| Hospital seed data did not match the required structure | Fixed | Deterministic seed adds 24 departments, 30 doctors, supporting staff users, 60 patients, 210 schedule rows, 4 recurring holidays, and date-relative appointments around first run. |
| Seed could duplicate on restart or be random | Fixed | Deterministic IDs and PRNG (`20260101`), fixed lists, `SeedState` marker, and insert-if-missing logic. Verified two startups do not change counts. |
| UTC/local timezone handling | Verified/fixed | Appointment times are stored as UTC `DateTime`; display and date grouping use `Asia/Kolkata` (`Clinic:TimeZone`). |
| ObjectIds serialized as objects | Verified | String IDs use `[BsonRepresentation(BsonType.ObjectId)]`; persistence models are mapped through response DTOs. |
| Missing indexes and list bounds | Fixed | Startup `IndexInitializer` creates unique and query indexes. All list endpoints enforce pagination; `pageSize` is capped at `50`. |
| Deleting referenced doctors/departments | Fixed | Department delete is blocked while doctors are assigned (`409`). Doctor deletion is replaced by deactivation/soft-disable so appointment and user history remains intact. |
| Blocking calls or per-request `MongoClient` | Verified | Repositories/services are async; `IMongoClient` is a singleton. |
| Validation and logging | Fixed | DTO annotations plus service validation; `ILogger` records login, booking, cancellation, clinical/payment actions, errors, and seed status. |

### Frontend

| Finding | Status | Change made |
|---|---|---|
| Pages lacked consistent shell, role navigation, loading/empty/error states | Fixed | Added shared `api.js` fetch wrapper, `nav.js` shell with sidebar/top bar, toast, confirm dialog, busy state, and consistent loading/empty/error rendering. |
| Missing role screens from Phase 5 | Fixed | Added Admin dashboard/reports/scheduling/users, Receptionist registration/search/booking/check-in/payment/token slip, Doctor queue/consultation/history, Nurse vitals, and retained existing pages with shared shell. |
| Date inputs did not disable past dates, Sundays, or holidays | Fixed | `enhanceClinicDateInput` loads clinic holidays and renders a keyboard-accessible date popup disabling past dates, Sundays, and holidays. |
| Mobile layout broken at 360px | Fixed | Added responsive shell/sidebar drawer/backdrop, stacking grids, table overflow handling, and 360px-focused styles. |
| Broken links/scripts or hardcoded ports | Verified | All local script/style targets resolve; API calls use relative URLs; JS syntax checked with `node --check`; non-auth pages include shared nav and stylesheet. |

### API and configuration

- Added `GET /health` alias and kept `/api/health`; both report MongoDB reachability.
- Added `GET /api/doctors/{id}/schedule`, `PUT /api/doctors/{id}/schedule`, `POST /api/doctors/{id}/leave`, and holiday CRUD under `/api/holidays`.
- Added appointment actions: walk-in, schedule, queue, check-in, vitals, call-next, payment, reschedule, and cancel/delete.
- Added clinic config endpoint used by frontend for timezone.
- Swagger remains available only in Development.

## Human decisions still needed

1. **Emergency roster:** The prompt lists two EMR doctors and describes rotating 3 shifts (`08:00–16:00`, `16:00–24:00`, `00:00–08:00`). Seed gives Dr. Imran Sheikh `08:00–16:00` and Dr. Deepa Krishnan `16:00–24:00`, both active every day including Sunday, with no bookable OPD availability. The `00:00–08:00` shift is not represented by a seeded doctor and should be covered by a named on-call roster if required. Confirm whether to add a third EMR doctor or a duty-roster collection.
2. **Department fees:** OPD fees were chosen per department from typical Ahmedabad private-hospital ranges; support/in-patient departments (`RAD`, `LAB`, `PHM`, `ICU`, `WRD`) are seeded at `0` because elective appointments are not booked there. Confirm commercial fee schedule before production use.
3. **Seed clock:** Seed data is anchored to the first successful seed date. Restarting on a later date intentionally does not move appointments; reset the database to re-seed relative to a new date. Confirm operational process for demos.
4. **Emergency fee:** EMR doctor consultation fee is seeded at `500`; confirm whether emergency registration should be free or separately priced.
5. **Pharmacist / Lab Technician UI:** Both users are seeded because the prompt lists them, but `PRD.md` defines no screens or role workflows for them, so no Pharmacist/Lab screens were invented. If needed, add explicit requirements before building.
6. **Legacy status transitions:** Existing tests and callers allow direct `Scheduled -> Completed/Cancelled/NoShow` transitions for backward compatibility. The new UI follows the full `Scheduled -> CheckedIn -> InConsultation -> Completed` flow. Decide whether legacy shortcuts should be removed in a future breaking change.
7. **Production identity/secrets:** Rotate JWT key, Admin password, and `Seed:Password`; disable or remove demo seeding in production; enable MongoDB authentication/TLS, backups, and centralized logging/audit retention.
