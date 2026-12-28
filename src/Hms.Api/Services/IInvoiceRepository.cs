using Hms.Api.Models;

namespace Hms.Api.Services;

public interface IInvoiceRepository
{
    Task<Invoice?> FindByIdAsync(string id);

    Task<List<Invoice>> ListAsync(string? patientId, int skip, int limit);

    Task<(List<Invoice> Items, long Total)> SearchAsync(string? patientId, string? appointmentId,
        string? status, DateTime? from, DateTime? to, DateTime? paidFrom, DateTime? paidTo, int skip, int limit);

    Task<long> CountAsync(string? patientId);

    Task InsertAsync(Invoice invoice);

    Task SyncPaymentAsync(Invoice invoice);

    Task UpdateAsync(Invoice invoice);

    Task<bool> DeleteAsync(string id);
}
