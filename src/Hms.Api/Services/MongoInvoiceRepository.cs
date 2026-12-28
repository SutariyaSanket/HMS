using Hms.Api.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Hms.Api.Services;

public class MongoInvoiceRepository : IInvoiceRepository
{
    private readonly IMongoCollection<Invoice> _invoices;
    private readonly IMongoCollection<Appointment> _visits;

    public MongoInvoiceRepository(IMongoDatabase database)
    {
        _invoices = database.GetCollection<Invoice>(CollectionNames.Invoices);
        _visits = database.GetCollection<Appointment>(CollectionNames.Appointments);
    }

    public Task<Invoice?> FindByIdAsync(string id)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            return Task.FromResult<Invoice?>(null);
        }

        return _invoices.Find(invoice => invoice.Id == id).FirstOrDefaultAsync()!;
    }

    public Task<List<Invoice>> ListAsync(string? patientId, int skip, int limit)
    {
        return _invoices
            .Find(BuildFilter(patientId))
            .SortByDescending(invoice => invoice.CreatedAt)
            .ThenByDescending(invoice => invoice.Id)
            .Skip(skip)
            .Limit(limit)
            .ToListAsync();
    }

    public async Task<(List<Invoice> Items, long Total)> SearchAsync(string? patientId, string? appointmentId,
        string? status, DateTime? from, DateTime? to, DateTime? paidFrom, DateTime? paidTo, int skip, int limit)
    {
        var filter = BuildFilter(patientId);
        var f = Builders<Invoice>.Filter;
        if (appointmentId != null) filter &= f.Eq(x => x.AppointmentId, appointmentId);
        if (status != null) filter &= f.Eq(x => x.Status, status);
        if (from.HasValue) filter &= f.Gte(x => x.CreatedAt, from.Value) & f.Lt(x => x.CreatedAt, to!.Value);
        if (paidFrom.HasValue) filter &= f.Gte(x => x.PaidAt, paidFrom.Value) & f.Lt(x => x.PaidAt, paidTo!.Value);
        var items = await _invoices.Find(filter).SortByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id)
            .Skip(skip).Limit(limit).ToListAsync();
        return (items, await _invoices.CountDocumentsAsync(filter));
    }

    public Task<long> CountAsync(string? patientId)
    {
        return _invoices.CountDocumentsAsync(BuildFilter(patientId));
    }

    public Task InsertAsync(Invoice invoice)
    {
        return _invoices.InsertOneAsync(invoice);
    }

    public async Task UpdateAsync(Invoice invoice)
    {
        var revision = invoice.Revision;
        var filter = Builders<Invoice>.Filter;
        var expected = filter.Eq(x => x.Revision, revision);
        if (revision == 0) expected |= filter.Exists(x => x.Revision, false);
        invoice.UpdatedAt = DateTime.UtcNow;
        invoice.Revision++;
        var result = await _invoices.ReplaceOneAsync(filter.Eq(x => x.Id, invoice.Id) & expected, invoice);
        if (result.MatchedCount == 0)
            throw Middleware.ApiException.Conflict("The invoice changed. Refresh before retrying.");
    }

    public async Task SyncPaymentAsync(Invoice bill)
    {
        await _visits.UpdateOneAsync(x => x.Id == bill.AppointmentId && x.PatientId == bill.PatientId
                && x.PaymentStatus == PaymentStatuses.Pending,
            Builders<Appointment>.Update.Set(x => x.PaymentStatus, PaymentStatuses.Paid)
                .Set(x => x.PaymentMode, bill.PaymentMethod).Set(x => x.UpdatedAt, DateTime.UtcNow)
                .Inc(x => x.Revision, 1));
        await _invoices.UpdateOneAsync(x => x.Id == bill.Id && x.PaymentSyncPending,
            Builders<Invoice>.Update.Unset(x => x.PaymentSyncPending).Inc(x => x.Revision, 1));
    }

    public async Task<bool> DeleteAsync(string id)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            return false;
        }

        var result = await _invoices.DeleteOneAsync(invoice => invoice.Id == id && invoice.Status == InvoiceStatuses.Unpaid && invoice.AppointmentId == null);

        return result.DeletedCount > 0;
    }

    private static FilterDefinition<Invoice> BuildFilter(string? patientId)
    {
        return string.IsNullOrWhiteSpace(patientId)
            ? Builders<Invoice>.Filter.Empty
            : Builders<Invoice>.Filter.Eq(invoice => invoice.PatientId, patientId);
    }
}
