using Hms.Api.Dtos;
using Hms.Api.Models;
using Hms.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;

namespace Hms.Api.Controllers;

[ApiController]
[Authorize(Roles = Roles.Admin)]
[Route("api")]
public class OperationsController(IMongoDatabase db, SlotService slots, TimeProvider clock) : ControllerBase
{
    [HttpGet("dashboard/operations")]
    public async Task<object> Operations([FromQuery] string? date = null)
    {
        date ??= slots.GetClinicDate(clock.GetUtcNow().UtcDateTime).ToString("yyyy-MM-dd");
        var (from, to) = slots.ParseDay(date);
        var visits = await db.GetCollection<Appointment>(CollectionNames.Appointments)
            .Find(x => x.StartTime >= from && x.StartTime < to).Project(x => x.Status).ToListAsync();
        var invoices = await db.GetCollection<Invoice>(CollectionNames.Invoices)
            .Find(x => (x.Status == InvoiceStatuses.Paid && x.PaidAt >= from && x.PaidAt < to)
                || (x.Status == InvoiceStatuses.Unpaid && x.CreatedAt >= from && x.CreatedAt < to))
            .Project(x => new { x.Id, x.Status, x.TotalAmount }).ToListAsync();
        var paid = invoices.Where(x => x.Status == InvoiceStatuses.Paid).ToList();
        var unpaid = invoices.Where(x => x.Status == InvoiceStatuses.Unpaid).ToList();
        return new
        {
            date, bookings = visits.Count,
            waiting = visits.Count(x => x == AppointmentStatuses.CheckedIn),
            inConsultation = visits.Count(x => x == AppointmentStatuses.InConsultation),
            completed = visits.Count(x => x == AppointmentStatuses.Completed),
            cancellations = visits.Count(x => x == AppointmentStatuses.Cancelled),
            noShows = visits.Count(x => x == AppointmentStatuses.NoShow),
            collected = paid.Sum(x => x.TotalAmount), outstanding = unpaid.Sum(x => x.TotalAmount),
            paidInvoiceIds = paid.Select(x => x.Id), unpaidInvoiceIds = unpaid.Select(x => x.Id)
        };
    }

    [HttpGet("dashboard/clinics")]
    public async Task<object> Clinics([FromQuery] string? date = null)
    {
        date ??= slots.GetClinicDate(clock.GetUtcNow().UtcDateTime).ToString("yyyy-MM-dd");
        var (from, to) = slots.ParseDay(date);
        var day = slots.GetClinicDate(from);
        var visits = await db.GetCollection<Appointment>(CollectionNames.Appointments)
            .Find(x => x.StartTime >= from && x.StartTime < to)
            .Project(x => new { x.DoctorId, x.Status, x.NeedsReschedule }).ToListAsync();
        var departments = await db.GetCollection<Department>(CollectionNames.Departments)
            .Find(FilterDefinition<Department>.Empty).Project(x => new { x.Id, x.Name, x.IsActive }).ToListAsync();
        var doctors = await db.GetCollection<Doctor>(CollectionNames.Doctors)
            .Find(FilterDefinition<Doctor>.Empty).SortBy(x => x.FullName).ToListAsync();
        var clinics = new List<ClinicLoad>();
        foreach (var doctor in doctors)
        {
            var dept = departments.Find(x => x.Id == doctor.DepartmentId);
            var rows = visits.Where(x => x.DoctorId == doctor.Id).ToList();
            var waiting = rows.Count(x => x.Status == AppointmentStatuses.CheckedIn);
            var review = rows.Count(x => x.NeedsReschedule &&
                x.Status is AppointmentStatuses.Scheduled or AppointmentStatuses.CheckedIn or AppointmentStatuses.Rescheduled);
            var places = 0;
            DateTime[] times = [];
            if (doctor.IsActive && dept?.IsActive == true && doctor.DepartmentCode != "EMR" &&
                doctor.Availability.Any(x => x.DayOfWeek == (int)day.DayOfWeek))
            {
                var inventory = await slots.InventoryAsync(doctor, day);
                places = inventory.Places;
                times = inventory.Slots.Where(s => s.Status == "Available").Select(s => s.StartTime).ToArray();
            }
            if (waiting + review + places > 0)
                clinics.Add(new(doctor.Id, doctor.FullName, dept?.Name, waiting, review, places, times));
        }
        return new { date, clinics = clinics.OrderByDescending(c => c.Waiting)
            .ThenByDescending(c => c.Review).ThenByDescending(c => c.Openings) };
    }

    private record ClinicLoad(string DoctorId, string Doctor, string? Department,
        int Waiting, int Review, int Openings, DateTime[] Times);

    [HttpGet("audit")]
    public async Task<PagedResult<AuditEntry>> Audit([FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var audit = db.GetCollection<AuditEntry>("audit");
        page = Paging.NormalizePage(page);
        pageSize = Paging.NormalizePageSize(pageSize);
        return new PagedResult<AuditEntry>
        {
            Page = page, PageSize = pageSize,
            Total = await audit.CountDocumentsAsync(FilterDefinition<AuditEntry>.Empty),
            Items = await audit.Find(FilterDefinition<AuditEntry>.Empty)
                .SortByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id)
                .Skip((page - 1) * pageSize).Limit(pageSize).ToListAsync()
        };
    }
}
