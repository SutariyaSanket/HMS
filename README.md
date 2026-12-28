# Hospital Management System

ASP.NET Core Web API + MongoDB backend with a plain HTML/CSS/JS frontend for **Sanjeevani Hospital, Ahmedabad** (fictional demo data).

Stack: `.NET 11` (`net11.0`), official `MongoDB.Driver`, BCrypt password hashing, JWT authentication, plain static frontend under `src/Hms.Api/wwwroot` (no React/Angular/SQL).

Related docs: [PRD.md](PRD.md), [AUDIT_REPORT.md](AUDIT_REPORT.md), [DECISIONS.md](DECISIONS.md).

## Prerequisites (macOS)

```bash
# Homebrew (if not installed): https://brew.sh
brew tap mongodb/brew
brew install mongodb-community
brew services start mongodb-community

# Verify MongoDB
mongosh --quiet --eval "db.runCommand({ ping: 1 })"
```

Install .NET SDK 11 and verify:

```bash
dotnet --version
```

## Project layout

```text
hms/
├── src/Hms.Api/          # ASP.NET Core Web API + wwwroot frontend
├── tests/Hms.Api.Tests/  # xUnit tests
├── docs/                 # historical progress/open questions
├── legacy/               # earlier prototype, excluded from build
├── AUDIT_REPORT.md
├── DECISIONS.md
└── README.md
```

## Configure secrets

Never commit real secrets. `src/Hms.Api/appsettings.Development.json` is gitignored. Either copy the example and replace placeholders:

```bash
cp src/Hms.Api/appsettings.Development.example.json src/Hms.Api/appsettings.Development.json
```

Or use ASP.NET Core User Secrets (recommended for local development):

```bash
dotnet user-secrets set "Mongo:ConnectionString" "mongodb://localhost:27017" --project src/Hms.Api
dotnet user-secrets set "Mongo:Database" "hms" --project src/Hms.Api
dotnet user-secrets set "Jwt:Key" "<random-secret-at-least-32-chars>" --project src/Hms.Api
dotnet user-secrets set "Jwt:Issuer" "hms-api" --project src/Hms.Api
dotnet user-secrets set "Jwt:Audience" "hms-client" --project src/Hms.Api
dotnet user-secrets set "Jwt:ExpiryMinutes" "120" --project src/Hms.Api
dotnet user-secrets set "Admin:Email" "admin@hms.local" --project src/Hms.Api
dotnet user-secrets set "Admin:Password" "<strong-admin-password>" --project src/Hms.Api
dotnet user-secrets set "Seed:Password" "<strong-demo-seed-password>" --project src/Hms.Api
dotnet user-secrets set "Clinic:TimeZone" "Asia/Kolkata" --project src/Hms.Api
dotnet user-secrets set "Cors:AllowedOrigin" "https://localhost:7133" --project src/Hms.Api
```

Any key can also be supplied as an environment variable with `__` as separator, for example:

```bash
Mongo__ConnectionString="mongodb://localhost:27017"
Mongo__Database="hms"
Jwt__Key="<random-secret-at-least-32-chars>"
Admin__Email="admin@hms.local"
Admin__Password="<strong-admin-password>"
Seed__Password="<strong-demo-seed-password>"
Cors__AllowedOrigin="https://localhost:7133"
```

`Jwt:Key` must be at least 32 characters. `Seed:Password` and `Admin:Password` must be set before first run; placeholder values starting with `REPLACE` are skipped for demo seeding.

## Run

```bash
dotnet restore
dotnet build
dotnet test
dotnet run --project src/Hms.Api --launch-profile https
```

Open **https://localhost:7133/** (accept the local HTTPS development certificate if prompted). Swagger UI is available only in Development at **https://localhost:7133/swagger**.

Health endpoints:

- `GET https://localhost:7133/health`
- `GET https://localhost:7133/api/health`

Both return `{"status":"ok","mongo":true}` when MongoDB is reachable.

## Homepage and login carousels

Visit `/` to see the homepage, including when signed in. Sign-in opens the user's workspace. Use the sidebar logo to return to the homepage and **My workspace** to go back. **Find a Doctor** and **Book Appointment** keep the selected destination through sign-in or patient registration.

The two login views share the existing form and authentication endpoint. The selected view controls the heading and artwork. The authenticated account determines permissions and the destination after sign-in. Patient registration is available in the Patient view.

| View | Path | Optional visibility setting |
|---|---|---|
| Hospital homepage | `/` | `ShowOnHomepage` |
| Patient Login (default) | `/pages/login.html?portal=patient` | `ShowOnPatientLogin` |
| Admin Login | `/pages/login.html?portal=admin` | `ShowOnAdminLogin` |

All seven images are public, including those displayed on login pages. Use only artwork approved for public display. Each setting defaults to `true`. Add `ShowOnAdminLogin: false` to a slide to exclude it from Admin Login, or `active: false` to disable it in every carousel.

1. Put the new artwork in `src/Hms.Api/wwwroot/img/hospital/`. A 2:1 landscape image fills the banner area. Keep important details clear of the lower-right arrows and bottom-centre controls.
2. In `src/Hms.Api/wwwroot/js/hospital-slides.js`, duplicate a slide object. Set `src` to the original image path starting with `img/hospital/`, write descriptive `alt` text and set a unique numeric `order`. The smallest number plays first.
3. Optionally set `webpSrc` to the optimized WebP copy, `mobileSrc` to a smaller image for screens up to 760 pixels wide and `href` to the destination when clicked. Omit any unused fields. If an optimized copy fails to load, the page retries the original file.
4. Reload each applicable page. To reorder slides, change their order numbers. To remove a slide, delete its object. The facility cards in `index.html` reuse the artwork for slides 2 through 7, so keep those files while the cards reference them.

The introductory picture in `index.html` is also the fallback when JavaScript is unavailable. Keep its image files in place or update the picture when replacing that artwork. The slideshow advances every five seconds. Hovering or focusing within it pauses playback. Use the arrows, dots, swipe gestures or the keyboard's left, right, Home and End keys to navigate. Reduced-motion mode starts paused and disables transitions.

## Seeding

On startup the app:

1. Ensures MongoDB indexes (`IndexInitializer`).
2. Seeds the admin from `Admin:Email` / `Admin:Password` if missing.
3. Seeds hospital demo data once (`HospitalSeeder`) using fixed lists and seed `20260101`.

Demo seed includes 24 departments, 30 doctors, supporting staff, 60 patients, doctor schedules and leave indexes, 4 recurring national holidays (26 Jan, 15 Aug, 2 Oct, 25 Dec), and seeded appointments relative to the first-run date (previous 14 days, today, next 14 days).

Seeding is idempotent: a `SeedState` marker (`hospital-seed-v1`) makes later starts log `Hospital seed already present; skipping.`. To re-seed a fresh demo database on a new date, drop the demo database and restart:

```bash
mongosh hms --eval "db.dropDatabase()"
```

This is destructive. Only run it on a demo database, never on real data.

## Demo logins

Emails and passwords come from configuration/seed settings, not from production code. Seed passwords apply only when users are first created. Replace the local development values below with strong passwords in your own config/secrets.

| Role | Email | Password source | Local dev example |
|---|---|---|---|
| Admin | `Admin:Email` (example `admin@hms.local`) | `Admin:Password` | `Admin@12345` (example only) |
| Receptionist | `bhavna.modi@sanjeevani.example` | `Seed:Password` | `Demo@12345` (example only) |
| Doctor | `rajesh.patel@sanjeevani.example` | `Seed:Password` | `Demo@12345` (example only) |
| Nurse | `geeta.yadav@sanjeevani.example` | `Seed:Password` | `Demo@12345` (example only) |

Other seeded accounts follow the same pattern: receptionist `salim.ansari@sanjeevani.example`; nurses `rekha.solanki@sanjeevani.example`, `mahesh.chavda@sanjeevani.example`, `sunita.parmar@sanjeevani.example`; doctors are `firstname.lastname@sanjeevani.example`; pharmacist `dinesh.vaghela@sanjeevani.example`; lab technician `hetal.panchal@sanjeevani.example`. All seeded non-admin users use `Seed:Password`.

Role landing pages after login:

- Admin: `/pages/dashboard.html`
- Receptionist: `/pages/reception.html`
- Doctor: `/pages/doctor-queue.html`
- Nurse: `/pages/nurse.html`
- Patient: `/pages/doctors.html`

## Tests and verification

```bash
dotnet build --no-restore
dotnet test --no-build
```

Current result: **0 warnings, 0 errors**, **189 tests passed**.

xUnit coverage includes slot generation/statuses, holiday/off-day/leave/session-capacity blocking, booking rejections (past/holiday/leave/off-day/full session/duplicate slot), unique-index duplicate-key `409`, appointment transitions and workflow, daily tokens, follow-up fee, check-in/no-show, call-next, vitals, payment role restriction, cancellation cutoff, EMR bypass, password hashing/verification, pagination bounds, and endpoint `[Authorize(Roles=...)]` checks.

Scripted live verification was run against a fresh MongoDB database: login (Admin, Receptionist, Doctor, Nurse) → wrong-role `403` → create patient → lookup by phone → list departments/doctors → get slots → book → duplicate-slot `409` → holiday/past `409` → check-in → nurse vitals → EMR walk-in → doctor call-next → create medical record → complete → record payment. A second startup against the same database left all collection counts unchanged.

## Known limitations / next steps

- **Emergency 00:00–08:00 roster:** Seed has two EMR doctors covering 08:00–16:00 and 16:00–24:00 every day including Sunday. The third rotating shift (`00:00–08:00`) is not represented by a seeded doctor. Add a third EMR doctor or a duty-roster model if needed.
- **Concurrent overlapping bookings at different start times:** Exact-start duplicates are enforced by the partial unique MongoDB index. Overlaps with different start times are rejected by service validation, but under extreme concurrent requests a per-doctor transaction/lock would be needed for full serialization.
- **Pharmacist / Lab Technician screens:** Seeded users exist, but `PRD.md` defines no screens or workflows for these roles, so none were invented.
- **Payments are records only:** No payment gateway, refund processing, or receipts beyond invoice/print pages. UPI/Card/Insurance are recorded modes.
- **No notifications:** No SMS, email, or WhatsApp reminders/confirmations.
- **Seed date anchor:** Seeded appointments stay on the original anchor date after restart; drop the demo database to re-seed relative to a new date.
- **Auth token model:** Short-lived JWT (configured expiry, default 120 minutes) with no refresh-token rotation or server-side revocation list.
- **Production hardening:** Replace demo credentials, disable/remove demo seed in production, enable MongoDB auth/TLS/backups, review CSP and deployment reverse-proxy HTTPS settings, and add centralized logging/audit retention.
- **Browser E2E:** Frontend is verified by syntax/source checks and live API flow; add Playwright/Cypress tests for full visual/accessibility automation before production.
