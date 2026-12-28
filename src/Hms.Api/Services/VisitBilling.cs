using Hms.Api.Middleware;
using Hms.Api.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Hms.Api.Services;

// One bill per visit, including visits prepaid through the appointment endpoint.
// Use the fee snapshot captured at booking even if the doctor changes rates.
public sealed class VisitBilling(IMongoDatabase database, IInvoiceRepository invoices, TimeProvider clock)
{
    public async Task<Invoice> EnsureAsync(Appointment visit)
    {
        var bills = database.GetCollection<Invoice>(CollectionNames.Invoices);
        var bill = new Invoice
        {
            Id = visit.Id, PatientId = visit.PatientId, AppointmentId = visit.Id,
            Items = [new InvoiceItem { Description = "Consultation", UnitPrice = visit.Fee }],
            TotalAmount = visit.Fee, CreatedAt = visit.CompletedAt ?? clock.GetUtcNow().UtcDateTime
        };
        if (visit.PaymentStatus == PaymentStatuses.Paid)
        {
            bill.Status = InvoiceStatuses.Paid;
            bill.PaymentMethod = visit.PaymentMode;
            bill.PaidAt = visit.UpdatedAt;
        }
        return await bills.FindOneAndUpdateAsync(x => x.AppointmentId == visit.Id && x.PatientId == visit.PatientId,
            new BsonDocument("$setOnInsert", bill.ToBsonDocument()),
            new FindOneAndUpdateOptions<Invoice> { IsUpsert = true, ReturnDocument = ReturnDocument.After });
    }

    public async Task PrepayAsync(Appointment visit, string method) =>
        await SettleAsync(await EnsureAsync(visit), method, invoices, clock);

    public static async Task<Invoice> SettleAsync(Invoice bill, string method, IInvoiceRepository invoices, TimeProvider clock)
    {
        if (bill.Status == InvoiceStatuses.Unpaid)
        {
            bill.Status = InvoiceStatuses.Paid;
            bill.PaymentMethod = method;
            bill.PaymentSyncPending = bill.AppointmentId != null;
            bill.PaidAt = DateTime.UnixEpoch.AddMilliseconds(clock.GetUtcNow().ToUnixTimeMilliseconds());
            try { await invoices.UpdateAsync(bill); }
            catch (ApiException e) when (e.StatusCode == 409)
            {
                bill = await invoices.FindByIdAsync(bill.Id)
                    ?? throw ApiException.Conflict("The bill is no longer available.");
            }
        }
        if (bill.Status != InvoiceStatuses.Paid || bill.PaymentMethod != method)
            throw ApiException.Conflict("Payment was not applied. Refresh the invoice.");
        if (bill.PaymentSyncPending) await invoices.SyncPaymentAsync(bill);
        return bill;
    }

    // The existing cancellation rule marks a prepaid visit Refunded. Keep
    // the original amount and payment reference but exclude it from collections.
    public async Task RefundAsync(Appointment visit)
    {
        await database.GetCollection<Invoice>(CollectionNames.Invoices).UpdateOneAsync(
            x => x.AppointmentId == visit.Id && x.PatientId == visit.PatientId && x.Status == InvoiceStatuses.Paid,
            Builders<Invoice>.Update.Set(x => x.Status, InvoiceStatuses.Cancelled)
                .Set(x => x.UpdatedAt, clock.GetUtcNow().UtcDateTime).Inc(x => x.Revision, 1));
        await database.GetCollection<Appointment>(CollectionNames.Appointments).UpdateOneAsync(
            x => x.Id == visit.Id && x.RefundPending,
            Builders<Appointment>.Update.Unset(x => x.RefundPending).Inc(x => x.Revision, 1));
    }

    public async Task RecoverAsync()
    {
        var payments = await database.GetCollection<Invoice>(CollectionNames.Invoices)
            .Find(x => x.PaymentSyncPending && x.Status == InvoiceStatuses.Paid).ToListAsync();
        foreach (var bill in payments) await invoices.SyncPaymentAsync(bill);
        var refunds = await database.GetCollection<Appointment>(CollectionNames.Appointments)
            .Find(x => x.RefundPending).ToListAsync();
        foreach (var visit in refunds) await RefundAsync(visit);
    }
}
