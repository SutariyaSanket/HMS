using Hms.Api.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Hms.Api.Services;

public class MongoInvoiceRepository : IInvoiceRepository
{
    private readonly IMongoCollection<Invoice> _invoices;

    public MongoInvoiceRepository(IMongoDatabase database)
    {
        _invoices = database.GetCollection<Invoice>(CollectionNames.Invoices);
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

    public Task<long> CountAsync(string? patientId)
    {
        return _invoices.CountDocumentsAsync(BuildFilter(patientId));
    }

    public Task InsertAsync(Invoice invoice)
    {
        return _invoices.InsertOneAsync(invoice);
    }

    public Task UpdateAsync(Invoice invoice)
    {
        invoice.UpdatedAt = DateTime.UtcNow;

        return _invoices.ReplaceOneAsync(
            existing => existing.Id == invoice.Id,
            invoice);
    }

    public async Task<bool> DeleteAsync(string id)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            return false;
        }

        var result = await _invoices.DeleteOneAsync(invoice => invoice.Id == id);

        return result.DeletedCount > 0;
    }

    private static FilterDefinition<Invoice> BuildFilter(string? patientId)
    {
        return string.IsNullOrWhiteSpace(patientId)
            ? Builders<Invoice>.Filter.Empty
            : Builders<Invoice>.Filter.Eq(invoice => invoice.PatientId, patientId);
    }
}
