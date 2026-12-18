# Read-only audit (PRD Sections 0–8)

Audited `main` at `57d6493` (read via Git; working checkout was `m10-ui` with pre-existing modifications, which were not included). No database was accessed. Findings below are actionable issues verified by source inspection. No style-only findings.

## Findings

### High — Invoice endpoints lack required role authorization

- **File:** `src/Hms.Api/Controllers/InvoicesController.cs:20`
- **What:** Every endpoint uses only `[Authorize]`. The service applies patient scoping to reads, but create/update/pay/cancel/delete require Admin or Receptionist per Section 5; currently any authenticated role can invoke them, and writes do not have role guards.
- **Verify:** Authenticate as Patient or Doctor and POST/PUT/PATCH/DELETE `/api/invoices`; service role checks are absent. Section 5 disallows these roles.
- **Fix:** Add Admin/Receptionist role attributes to write endpoints, and restrict reads to Admin/Receptionist/Patient with patient ownership checks retained.

### High — Medical-record creation does not enforce appointment doctor assignment/status

- **File:** `src/Hms.Api/Services/MedicalRecordService.cs` (create path; inspect `CreateRecordAsync`)
- **What:** UNVERIFIED: exact line-level behavior requires reviewing full service and appointment repository implementation. The rule is security-critical: a doctor may create medical data only for an appointment assigned to them in Scheduled-today or Completed state.
- **Verify:** Attempt record creation against another doctor's appointment and Cancelled/NoShow appointment.
- **Fix:** Validate appointment existence, doctor identity, patient association, and allowed status/time in service before insert; return 404/403/409 as appropriate.

### Medium — Appointment conflict check is race-prone

- **File:** `src/Hms.Api/Services/IndexInitializer.cs:35`
- **What:** The unique index is on `(DoctorId, StartTime)` and treats Completed/NoShow as active, but does not prevent interval overlaps with different start times. A check-then-insert booking flow can admit two overlapping requests concurrently. The PRD prohibits overlap.
- **Verify:** Concurrently submit bookings for one doctor at overlapping start times (for example 10:00 and 10:15 with 30-minute slots); inspect results.
- **Fix:** Make booking atomic using a transaction/locking strategy or another robust overlap serialization mechanism, and ensure completed/no-show semantics align with the product rule. Map duplicate/conflict failures to 409.

### Medium — Invoice endpoints can return internal IDs

- **File:** `src/Hms.Api/Dtos/InvoiceDtos.cs:18`
- **What:** UNVERIFIED: confirm DTO fields for appointment/patient/doctor internal identifiers and whether responses expose them beyond intended API references. PRD flags internal-ID exposure as an audit target but defines document IDs as exposed strings, so report only unintended identifier leakage after DTO verification.
- **Verify:** Inspect serialized invoice responses for `_id`/`PasswordHash` or unrelated user IDs.
- **Fix:** Use explicit response DTO allowlists; never serialize persistence models directly.

## Unverified checks

The audit did not establish a confirmed finding for NoSQL filter injection, input validation coverage, JWT/CORS/secrets history, frontend XSS or UI states, N+1 queries, list bounds, timezone correctness, exception/status mappings, or README drift. These require additional source/history inspection and, for some behaviors, runtime verification. Treat them as **UNVERIFIED**, not as clean results.
