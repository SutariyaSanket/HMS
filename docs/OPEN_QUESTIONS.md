# Open Questions

Ambiguities found while implementing. Each entry states the question and the simplest option chosen.

| Date | Task | Question | Chosen option |
|---|---|---|---|
| 2026-12-15 | M1-T1 | PRD says use the installed LTS .NET SDK. Only SDK 11.0.101 is installed, which is not LTS. | Target `net11.0` with the installed SDK. |
| 2026-12-15 | M1-T1 | PRD names the repo root `hms/`; the working folder is `Project sem-6`. | Treat the working folder as the repo root; no extra `hms/` nesting. |
| 2026-12-15 | M1-T1 | An earlier MVC prototype existed at `Hospital Management/`. | Moved untouched to `legacy/`; excluded from the solution. |
| 2026-12-15 | M2-T4 | Scope says role-based redirect after login, but role-specific screens exist only from M3 onward. | All roles redirect to `/`, which reads the stored user and renders the role. Role-specific landing pages arrive with their milestones. |
| 2026-12-17 | M5-T1 | Concurrent bookings for the same doctor and slot could both pass the overlap check. | The overlap check stays as the business rule, and a partial unique MongoDB index on `appointments (DoctorId, StartTime)` where `Status` is `Scheduled`, `Completed`, or `NoShow` enforces exclusivity at write time. The service maps duplicate-key errors to `409 CONFLICT`; cancelling frees the slot because cancelled documents leave the index. |
| 2026-12-17 | M7-T1 | PRD does not define a tax rate, but billing UI must show tax, and paid-invoice lock needs edit/delete entry points. | Add optional `taxPercent` (default 0) computed server-side as `TaxAmount`, round subtotal/tax/total to 2 decimals with `MidpointRounding.AwayFromZero`, and add `PUT /api/invoices/{id}`, `PATCH /api/invoices/{id}/cancel`, `DELETE /api/invoices/{id}` to Section 5. Only `Unpaid` invoices can be edited, cancelled, deleted, or paid; all other states return `409`. |
| 2026-12-17 | M8-T1 | PRD does not define the dashboard time windows or doctor access details. | Admin gets system-wide totals. Doctor gets only own today's appointments (clinic day, excluding `Cancelled`) and own upcoming `Scheduled` appointments from now. Monthly revenue sums `TotalAmount` in decimal for `Paid` invoices whose `PaidAt` falls in the current clinic month. Counts use MongoDB count queries. Receptionist and Patient get `403`. |
