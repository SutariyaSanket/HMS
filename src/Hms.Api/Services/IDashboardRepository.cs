using Hms.Api.Models;

namespace Hms.Api.Services;

public interface IDashboardRepository
{
    Task<long> CountPatientsAsync();

    Task<long> CountDoctorsAsync();

    Task<long> CountAppointmentsAsync(
        string? doctorId,
        DateTime? fromUtc,
        DateTime? toUtc,
        IReadOnlyCollection<string>? statuses);

    Task<Dictionary<string, long>> CountAppointmentsByStatusAsync(string? doctorId);

    Task<List<Invoice>> ListPaidInvoicesAsync(DateTime fromUtc, DateTime toUtc);
}
