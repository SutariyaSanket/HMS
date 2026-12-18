# Hospital Management System (HMS) — Agent-Driven PRD

> **This file is the source of truth for coding agents.** Read it fully before writing any code. Work on **one task at a time**, in the order given in [Section 9](#9-milestones-and-tasks). Do not invent features, endpoints, or fields that are not described here. If something is ambiguous, write the question in `docs/OPEN_QUESTIONS.md` and pick the simplest option that satisfies the acceptance criteria.

---

## 0. How agents must use this document

1. Read Sections 1–8 once at the start of every session. They are the rules.
2. Open [Section 9](#9-milestones-and-tasks), find the **first task whose status is `[ ]`** and whose dependencies are all `[x]`.
3. Implement only that task. Stay inside its **Scope** and **Files**.
4. Verify every **Acceptance criterion**. Run the commands in [Section 6](#6-commands).
5. When done: tick the box (`[x]`), add one line to `docs/PROGRESS.md` (task ID, what changed, how it was verified), and commit using the convention in [Section 7](#7-git-and-workflow-rules).
6. Stop and report. Do not start the next task unless asked.

### Hard rules (never break)

- Never commit secrets (connection strings, JWT keys). Use `appsettings.Development.json` (gitignored) or environment variables.
- Never store plaintext passwords. Hash with BCrypt.
- Never trust the client for authorization. Every protected endpoint must check role on the server.
- Never change the API contract in [Section 5](#5-api-contract) or the data model in [Section 4](#4-data-model-mongodb) without updating this file in the same commit.
- Never add a new dependency without listing it in [Section 2](#2-tech-stack-and-constraints) first.
- Never delete or rewrite existing tests to make them pass.
- Keep changes small: one task = one focused commit (or a few).

---

## 1. Product overview

**Goal:** A web application that digitizes core hospital operations: patient registration, doctor management, appointment booking, medical records and prescriptions, billing, and an admin dashboard.

**Context:** 3rd-year academic project, moderate difficulty. Priority is a **working, demo-able, well-structured system**, not production-grade scale.

**Users (roles):**

| Role | Description |
|---|---|
| `Admin` | Manages users, doctors, departments; sees dashboard and reports |
| `Doctor` | Views own appointments and patients; writes records and prescriptions |
| `Receptionist` | Registers patients, books/reschedules appointments, creates invoices |
| `Patient` | Registers/logs in, books own appointments, views own records, prescriptions, invoices |

**Success criteria for the demo:**

- A patient can register, log in, and book an appointment with a doctor in a free slot.
- A doctor can see today's appointments, open a patient, add a medical record and a prescription.
- A receptionist can register a walk-in patient, book an appointment, and generate/mark an invoice as paid.
- An admin can manage doctors/departments and see summary stats.
- Role restrictions are enforced (a patient cannot see another patient's data).

---

## 2. Tech stack and constraints

| Layer | Choice |
|---|---|
| Backend | ASP.NET Core Web API (use the installed LTS .NET SDK; check with `dotnet --version`) |
| Database | MongoDB (local instance or Atlas free tier) via the official `MongoDB.Driver` |
| Frontend | Plain HTML, CSS, JavaScript (no framework), served from `wwwroot/`; talks to the API with `fetch` |
| Auth | JWT bearer tokens; passwords hashed with `BCrypt.Net-Next` |
| Tests | xUnit for backend unit tests; manual test checklist for UI |
| Dev machine | macOS |

**Allowed NuGet packages (only these):**
`MongoDB.Driver`, `BCrypt.Net-Next`, `Microsoft.AspNetCore.Authentication.JwtBearer`, `Swashbuckle.AspNetCore` (Swagger), `xunit` + `Microsoft.NET.Test.Sdk` + `Moq` (tests only), plus `Microsoft.Bcl.Cryptography` (pinned transitive security fix for the JWT stack, GHSA-jhxf-6qff-p2jg).

**Constraints:**

- No PHP, no SQL database, no frontend framework, no ORM.
- Frontend must work in current Chrome/Safari with no build step.
- All dates stored in UTC; displayed in local time on the frontend.
- Keep it simple: no microservices, no message queues, no caching layer.

---

## 3. Repository structure

Create exactly this layout. Put new files in the matching folder.

```
hms/
├── PRD.md                      # this file
├── README.md                   # how to run the project
├── docs/
│   ├── PROGRESS.md             # one line per completed task
│   └── OPEN_QUESTIONS.md       # ambiguities found by agents
├── src/
│   └── Hms.Api/
│       ├── Program.cs
│       ├── appsettings.json    # no secrets here
│       ├── Config/             # settings classes (MongoSettings, JwtSettings)
│       ├── Models/             # MongoDB document classes
│       ├── Dtos/               # request/response objects
│       ├── Services/           # business logic + DB access, one per module
│       ├── Controllers/        # thin HTTP layer, one per module
│       ├── Middleware/         # error handling
│       └── wwwroot/
│           ├── index.html
│           ├── css/
│           ├── js/
│           │   ├── api.js      # fetch wrapper, attaches JWT, handles 401
│           │   ├── auth.js
│           │   └── <module>.js
│           └── pages/          # one HTML page per screen
└── tests/
    └── Hms.Api.Tests/
```

**Layering rule:** `Controller → Service → MongoDB`. Controllers never touch the database directly. Services never reference HTTP types. DTOs are used at the API boundary; `Models` are only used inside services.

---

## 4. Data model (MongoDB)

Database name: `hms`. All documents have `Id` (`ObjectId`, exposed as string), `CreatedAt`, `UpdatedAt` (UTC). Use **references by id** between collections (store the other document's id as a string); do not embed across collections except where noted.

### `users`
| Field | Type | Notes |
|---|---|---|
| Email | string | unique, lowercase |
| PasswordHash | string | BCrypt |
| FullName | string | |
| Role | string | `Admin` \| `Doctor` \| `Receptionist` \| `Patient` |
| IsActive | bool | default true |

### `patients`
| Field | Type | Notes |
|---|---|---|
| UserId | string? | links to `users` if the patient has a login; null for walk-ins |
| FullName | string | required |
| DateOfBirth | date | required |
| Gender | string | `Male` \| `Female` \| `Other` |
| Phone | string | required |
| Address | string | |
| BloodGroup | string? | |
| EmergencyContact | object? | `{ Name, Phone }` (embedded) |

### `departments`
| Field | Type | Notes |
|---|---|---|
| Name | string | unique |
| Description | string | |

### `doctors`
| Field | Type | Notes |
|---|---|---|
| UserId | string | links to `users` (Role = Doctor) |
| DepartmentId | string | links to `departments` |
| Specialization | string | |
| Qualification | string | |
| ConsultationFee | decimal | |
| Availability | array | embedded: `{ DayOfWeek (0-6), StartTime "HH:mm", EndTime "HH:mm" }` |
| SlotMinutes | int | default 30 |

### `appointments`
| Field | Type | Notes |
|---|---|---|
| PatientId | string | |
| DoctorId | string | |
| StartTime | datetime (UTC) | |
| EndTime | datetime (UTC) | StartTime + doctor's SlotMinutes |
| Status | string | `Scheduled` \| `Completed` \| `Cancelled` \| `NoShow` |
| Reason | string | |
| CancelledReason | string? | |

**Rule:** A doctor cannot have two non-cancelled appointments that overlap in time.

### `medicalRecords`
| Field | Type | Notes |
|---|---|---|
| PatientId | string | |
| DoctorId | string | |
| AppointmentId | string? | |
| Diagnosis | string | required |
| Symptoms | string | |
| Notes | string | |
| VisitDate | datetime (UTC) | |

### `prescriptions`
| Field | Type | Notes |
|---|---|---|
| PatientId | string | |
| DoctorId | string | |
| MedicalRecordId | string | |
| Items | array | embedded: `{ MedicineName, Dosage, Frequency, DurationDays, Instructions }` |

### `invoices`
| Field | Type | Notes |
|---|---|---|
| PatientId | string | |
| AppointmentId | string? | |
| Items | array | embedded: `{ Description, Quantity, UnitPrice }` |
| TaxPercent | decimal | optional input, default 0 |
| TaxAmount | decimal | computed server-side from Items and TaxPercent |
| TotalAmount | decimal | computed server-side from Items and TaxAmount |
| Status | string | `Unpaid` \| `Paid` \| `Cancelled` |
| PaymentMethod | string? | `Cash` \| `Card` \| `UPI` |
| PaidAt | datetime? | |

**Indexes to create at startup:** `users.Email` (unique), `departments.Name` (unique), `appointments (DoctorId, StartTime)`, `appointments (PatientId, StartTime)`, `medicalRecords.PatientId`, `invoices.PatientId`.

---

## 5. API contract

Base path: `/api`. JSON in and out (camelCase). Auth header: `Authorization: Bearer <jwt>`.

**Standard error shape** (all non-2xx responses):
```json
{ "error": "Human readable message", "code": "VALIDATION_ERROR" }
```
Codes: `VALIDATION_ERROR` (400), `UNAUTHORIZED` (401), `FORBIDDEN` (403), `NOT_FOUND` (404), `CONFLICT` (409), `SERVER_ERROR` (500).

**List endpoints** accept `?page=1&pageSize=20&search=` and return `{ "items": [...], "total": 0, "page": 1, "pageSize": 20 }`.

### Auth
| Method | Path | Access | Purpose |
|---|---|---|---|
| POST | `/api/auth/register` | Public | Patient self-registration (creates `users` + `patients`); role is always `Patient` |
| POST | `/api/auth/login` | Public | Returns `{ token, user: { id, fullName, email, role } }` |
| GET | `/api/auth/me` | Any logged in | Current user |

### Users (Admin)
| Method | Path | Access | Purpose |
|---|---|---|---|
| GET | `/api/users` | Admin | List users |
| POST | `/api/users` | Admin | Create Doctor/Receptionist/Admin account |
| PATCH | `/api/users/{id}/active` | Admin | Activate/deactivate |

### Departments
| Method | Path | Access |
|---|---|---|
| GET | `/api/departments` | Any logged in |
| POST / PUT / DELETE | `/api/departments[/{id}]` | Admin |

### Doctors
| Method | Path | Access |
|---|---|---|
| GET | `/api/doctors` (filter `?departmentId=`) | Any logged in |
| GET | `/api/doctors/{id}` | Any logged in |
| GET | `/api/doctors/{id}/slots?date=YYYY-MM-DD` | Any logged in — returns free slots for that date |
| POST / PUT | `/api/doctors[/{id}]` | Admin |

### Config
| Method | Path | Access |
|---|---|---|
| GET | `/api/config/clinic` | Any logged in — returns `{ timeZone }` for the clinic |

### Patients
| Method | Path | Access |
|---|---|---|
| GET | `/api/patients` | Admin, Receptionist, Doctor |
| GET | `/api/patients/{id}` | Admin, Receptionist, Doctor; Patient only for own record |
| GET | `/api/patients/me` | Patient — own record |
| POST | `/api/patients` | Admin, Receptionist (walk-in registration) |
| PUT | `/api/patients/{id}` | Admin, Receptionist; Patient only for own record |
| DELETE | `/api/patients/{id}` | Admin |

### Appointments
| Method | Path | Access |
|---|---|---|
| GET | `/api/appointments` (filters: `doctorId`, `patientId`, `date`, `status`) | Role-scoped: Patient sees own, Doctor sees own, staff see all |
| GET | `/api/appointments/schedule` | Doctor — own today and upcoming non-cancelled appointments |
| GET | `/api/appointments/{id}` | Role-scoped: Patient own, Doctor own, staff all |
| POST | `/api/appointments` | Patient (for self), Receptionist, Admin |
| PATCH | `/api/appointments/{id}/status` | Doctor (own), Receptionist, Admin |
| PATCH | `/api/appointments/{id}/reschedule` | Receptionist, Admin, Patient (own) |
| DELETE | `/api/appointments/{id}` | Cancels (sets status `Cancelled`); same access as reschedule |

Booking must return `409 CONFLICT` if the slot overlaps, is outside the doctor's availability, or is in the past.

### Medical records and prescriptions
| Method | Path | Access |
|---|---|---|
| GET | `/api/patients/{id}/records` | Doctor, Admin; Patient for own |
| POST | `/api/records` | Doctor |
| GET | `/api/patients/{id}/prescriptions` | Doctor, Admin; Patient for own |
| POST | `/api/prescriptions` | Doctor |

Medical records and prescriptions can be created only by the doctor assigned to the appointment and only for an appointment that is `Completed` or `Scheduled` today in clinic time (`Cancelled` and `NoShow` return `409 CONFLICT`). A prescription must reference an existing medical record created by the same doctor. Doctors can read medical data only for patients they have an appointment with; receptionists receive `403` for all medical data endpoints.

### Invoices
| Method | Path | Access |
|---|---|---|
| GET | `/api/invoices` | Admin, Receptionist; Patient sees own |
| GET | `/api/invoices/{id}` | same scoping |
| POST | `/api/invoices` | Receptionist, Admin — items `{ description, quantity, unitPrice }`, optional `taxPercent`; totals computed server-side and rounded to 2 decimals |
| PUT | `/api/invoices/{id}` | Receptionist, Admin — `Unpaid` only; `Paid` or `Cancelled` returns `409` |
| PATCH | `/api/invoices/{id}/pay` | Receptionist, Admin — body `{ paymentMethod }`; `Unpaid` to `Paid` only, otherwise `409` |
| PATCH | `/api/invoices/{id}/cancel` | Receptionist, Admin — `Unpaid` to `Cancelled` only, otherwise `409` |
| DELETE | `/api/invoices/{id}` | Receptionist, Admin — `Unpaid` only; `Paid` or `Cancelled` returns `409` |

### Dashboard
| Method | Path | Access |
|---|---|---|
| GET | `/api/dashboard/summary` | Admin (system-wide totals, today's appointments, monthly revenue, appointments by status); Doctor (own today's appointments and upcoming count only); Receptionist and Patient `403` |

---

## 6. Commands

Run from the repo root (`hms/`). Agents must run these before declaring a task done.

```bash
dotnet restore
dotnet build                          # must pass with 0 errors
dotnet test                           # must pass
dotnet run --project src/Hms.Api      # starts the app; Swagger at /swagger
```

MongoDB local (Homebrew) if used: `brew services start mongodb-community`.

Configuration keys (set via `appsettings.Development.json` or env vars):
```
Mongo:ConnectionString
Mongo:Database            (default "hms")
Jwt:Key                   (min 32 chars)
Jwt:Issuer
Jwt:Audience
Jwt:ExpiryMinutes         (default 120)
Admin:Email               (seed admin, created only if no user with this email)
Admin:Password
Clinic:TimeZone           (IANA id, default "Asia/Kolkata")
```

---

## 7. Git and workflow rules

- Branch per milestone: `m1-foundation`, `m2-auth`, etc. Merge to `main` when the milestone is complete.
- Commit message format: `<TASK-ID>: <short imperative summary>` (example: `M2-T3: add JWT login endpoint`).
- Do not commit `bin/`, `obj/`, `appsettings.Development.json`, `.DS_Store`.
- Do not reformat unrelated files.

## 8. Code conventions

- C#: nullable reference types on; async methods end with `Async`; one class per file; PascalCase for public members.
- Validate input in DTOs with data annotations (`[Required]`, `[EmailAddress]`, `[StringLength]`, `[Range]`). Invalid input returns `400 VALIDATION_ERROR`.
- Use dependency injection; register services as scoped, the Mongo client as singleton.
- Global exception middleware converts exceptions to the standard error shape. Never leak stack traces.
- Frontend: no inline `onclick`; attach handlers in JS. Escape any user text inserted into the DOM (use `textContent`, not `innerHTML`, for user data).
- Frontend pages must show loading, empty, and error states for every list and form.
- Every service method with business rules (slot conflicts, invoice totals, role scoping) gets a unit test.

---

## 9. Milestones and tasks

Legend: `[ ]` todo · `[x]` done. A task is done only when **all** acceptance criteria pass.

### M1 — Foundation

- [x] **M1-T1: Solution skeleton**
  - Scope: create the solution, `Hms.Api` Web API project, `Hms.Api.Tests` xUnit project, folder structure from Section 3, `.gitignore`, `README.md`, `docs/` files.
  - Acceptance: `dotnet build` and `dotnet test` pass; folders match Section 3; `/swagger` loads.
- [x] **M1-T2: Configuration and MongoDB connection** (deps: M1-T1)
  - Scope: `MongoSettings`, `JwtSettings`, singleton `IMongoClient`/`IMongoDatabase`, `GET /api/health` returning `{ status: "ok", mongo: true|false }` (pings the DB).
  - Acceptance: health returns `mongo: true` with a running MongoDB; no secrets in tracked files.
- [x] **M1-T3: Error handling middleware and base models** (deps: M1-T2)
  - Scope: global exception middleware with the standard error shape; `BaseDocument` (Id, CreatedAt, UpdatedAt); all models from Section 4; index creation at startup.
  - Acceptance: indexes exist in MongoDB after first run; thrown exceptions return the standard error JSON.

### M2 — Authentication and roles

- [x] **M2-T1: Password hashing and user service** (deps: M1-T3)
  - Scope: `UserService` (create, find by email, verify password) using BCrypt.
  - Acceptance: unit tests cover hash/verify and duplicate email rejection (`409`).
- [x] **M2-T2: Register, login, me endpoints with JWT** (deps: M2-T1)
  - Scope: endpoints from Section 5 Auth; JWT includes `sub`, `email`, `role`; register creates the linked `patients` document.
  - Acceptance: register → login → `/api/auth/me` works in Swagger; wrong password returns `401`; inactive user cannot log in.
- [x] **M2-T3: Authorization policies and seed admin** (deps: M2-T2)
  - Scope: role-based `[Authorize(Roles=...)]` usage; on first startup, seed one Admin if none exists (credentials from config, never hard-coded).
  - Acceptance: calling an Admin endpoint as Patient returns `403`; without token returns `401`.
- [x] **M2-T4: Login/register pages and API wrapper** (deps: M2-T2)
  - Scope: `api.js` (attaches token from `localStorage`, redirects to login on `401`), `login.html`, `register.html`, role-based redirect after login, logout.
  - Acceptance: full login/logout flow works in the browser; invalid credentials show an error message.

### M3 — Patients

- [x] **M3-T1: Patient service and controller** (deps: M2-T3)
  - Scope: CRUD with pagination and search (name/phone); role scoping from Section 5.
  - Acceptance: Patient role can read/update only own record (`403` otherwise); tests cover scoping.
- [x] **M3-T2: Patient pages** (deps: M3-T1, M2-T4)
  - Scope: patient list with search and pagination, create/edit form, detail page. Shared navbar that shows links based on role.
  - Acceptance: receptionist can register a walk-in patient from the UI; validation errors are displayed.

### M4 — Departments and doctors

- [x] **M4-T1: Departments and doctors API** (deps: M2-T3)
  - Scope: departments CRUD; doctors CRUD (creating a doctor also creates the linked `users` account with Role `Doctor`); slot generation endpoint.
  - Acceptance: `/doctors/{id}/slots?date=` returns correct free slots based on `Availability`, `SlotMinutes`, and existing appointments; unit tests cover slot generation.
- [x] **M4-T2: Departments and doctors pages** (deps: M4-T1, M2-T4)
  - Scope: admin pages to manage departments and doctors (including availability editor); public-to-logged-in doctor directory with department filter.
  - Acceptance: admin can add a doctor with weekly availability from the UI.

### M5 — Appointments

- [x] **M5-T1: Appointment service with conflict rules** (deps: M3-T1, M4-T1)
  - Scope: book, list (role-scoped), reschedule, cancel, change status. Enforce: no overlap per doctor, within availability, not in the past, valid status transitions (`Scheduled → Completed|Cancelled|NoShow` only).
  - Acceptance: unit tests for each rule; overlapping booking returns `409`.
- [x] **M5-T2: Booking UI** (deps: M5-T1)
  - Scope: patient flow (choose department → doctor → date → slot → reason → confirm), "My appointments" page with cancel/reschedule; receptionist booking on behalf of a patient.
  - Acceptance: a booked slot disappears from the available slots; cancelling frees it.
- [x] **M5-T3: Doctor's daily schedule** (deps: M5-T1)
  - Scope: doctor page listing today's and upcoming appointments with a "mark completed" action.
  - Acceptance: doctor sees only their own appointments.

### M6 — Medical records and prescriptions

- [x] **M6-T1: Records and prescriptions API** (deps: M5-T1)
  - Scope: endpoints from Section 5; a prescription must reference an existing record by the same doctor.
  - Acceptance: only doctors can create; patients can read only their own; tests cover scoping.
- [x] **M6-T2: Records UI** (deps: M6-T1, M5-T3)
  - Scope: doctor can open a patient from an appointment, add a record and prescription (dynamic medicine rows); patient history timeline page; printable prescription view (`window.print` with print CSS).
  - Acceptance: a doctor completes an appointment and adds a record + prescription end to end.

### M7 — Billing

- [x] **M7-T1: Invoice service and API** (deps: M5-T1)
  - Scope: create invoice (total computed server-side), pay (sets `Paid`, `PaidAt`, `PaymentMethod`), cancel; cannot modify a paid invoice.
  - Acceptance: tests for total computation and the paid-invoice rule.
- [x] **M7-T2: Billing UI** (deps: M7-T1)
  - Scope: receptionist creates invoice (optionally prefilled from an appointment's doctor fee), marks paid; patient views own invoices; printable invoice.
  - Acceptance: full flow works in the browser.

### M8 — Dashboard

- [x] **M8-T1: Dashboard summary endpoint and page** (deps: M7-T1, M5-T1)
  - Scope: `/api/dashboard/summary` via MongoDB count queries; admin dashboard with stat cards and a simple appointments-by-status chart (plain CSS bars or a small `<canvas>`, no extra libraries). Admin gets system-wide totals; doctors get only their own today and upcoming counts.
  - Acceptance: numbers match the data in the database.

### M9 — Polish and delivery

- [ ] **M9-T1: Seed demo data** — script or startup flag (`--seed`) that creates departments, ~5 doctors, ~20 patients, appointments, records, invoices. Acceptance: fresh DB + seed produces a demo-ready system.
- [ ] **M9-T2: UX and hardening pass** — consistent styling, responsive layout, loading/empty/error states everywhere, rate-limit login attempts (built-in ASP.NET rate limiter), CORS limited to the app origin.
- [ ] **M9-T3: Documentation** — `README.md` (setup on macOS, config, run, seed, default admin), API summary, screenshots folder, short user guide per role.
- [ ] **M9-T4: Final QA** — run the full manual checklist below and fix defects.

### M10 — UI Redesign

- [x] **M10-T1: UI redesign (visual only)** — Scope: CSS design tokens in `style.css` (page bg `#e8e8e8`, cards `#f7f7f5`, radius 20–24px, soft shadow, 20–24px padding; primary sage/olive `#7d9b5c`, dark accent deep forest `#1b361e`, chart accents soft yellow `#e6c84a` and lilac `#d3a6dc`, system-ui font stack, WCAG AA contrast, visible keyboard focus); shared navbar (`js/nav.js` + CSS) with green rounded square logo + white cross, dark-green user pill (`textContent`), centre white pill with role links (active = filled green pill), right round icon buttons (logout, mobile menu `<=700px` with no horizontal scroll); dashboard (`pages/dashboard.html`, `js/dashboard.js`) for Admin and Doctor using `GET /api/dashboard/summary`, `GET /api/config/clinic`, `GET /api/doctors` (Admin), and `GET /api/appointments` (today): page title "Today's Overview", muted subtitle, clinic-timezone current date; "Overview" card with horizontal progress bar and stat tiles with icons; "Doctors" card (Admin, initials avatar, no status badge); "Appointments" card (time, patient, reason, count badge); "Appointments by status" inline SVG donut chart with total in centre and legend; omit fake data; loading, empty, and error states per card; CSS grid 2–3 columns desktop, 1 column mobile; `textContent` for user text; no inline `onclick`. Acceptance: `dotnet build`, `dotnet test`, `node --check`, responsive screenshots/verification if browser available.
- [ ] **M10-T2: Apply M10-T1 design to remaining pages** — Scope: visual-only update across `login`, `register`, `index`, `patients`, `patient-form`, `patient-detail`, `doctors`, `doctor-form`, `doctor-detail`, `departments`, `book-appointment`, `appointments`, `doctor-schedule`, `record-form`, `patient-history`, `invoices`, `invoice-form`, `prescription-print`, `invoice-print`. Use existing tokens (cards instead of bare tables, rounded inputs/buttons, status chips, consistent page title + subtitle, rounded scrollable table containers, clean black-on-white print CSS hiding navbar/backgrounds/shadows, consistent loading/empty/error states). No new dependencies, no external fonts. Acceptance: `dotnet build`, `dotnet test`, `node --check`, browser check if available.

---

## 10. Manual QA checklist (run in M9-T4)

- [ ] Patient registers, logs in, books, reschedules, cancels an appointment.
- [ ] Two users cannot book the same doctor slot.
- [ ] Patient A cannot open Patient B's record by changing the URL or the API id.
- [ ] Doctor adds a record and prescription; the patient sees them.
- [ ] Receptionist registers a walk-in, books, invoices, and marks paid; a paid invoice cannot be edited.
- [ ] Admin creates a doctor with availability; the doctor can log in and sees their schedule.
- [ ] Deactivated user cannot log in.
- [ ] Expired or invalid token redirects to login.
- [ ] No console errors in the browser on any page.
- [ ] Fresh clone + README steps gets the app running.

## 11. Definition of done (every task)

1. Acceptance criteria verified.
2. `dotnet build` has 0 errors and `dotnet test` passes.
3. No secrets, no debug leftovers, no unused code.
4. Section 4 / Section 5 updated if the model or API changed.
5. Task ticked in Section 9 and one line added to `docs/PROGRESS.md`.
6. Committed with the `<TASK-ID>: summary` format.

## 12. Out of scope (do not build)

Online payment gateways, SMS/email notifications, file or image uploads (X-rays, reports), multi-hospital/branch support, inventory and pharmacy stock, insurance claims, real-time chat, mobile apps, and any AI features. These may be added later only if this document is updated first.
