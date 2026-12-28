using Hms.Api.Dtos;
using Hms.Api.Middleware;
using Hms.Api.Models;
using MongoDB.Bson;

namespace Hms.Api.Services;

public class InvoiceService
{
    private static readonly HashSet<string> KnownPaymentMethods = new(StringComparer.Ordinal)
    {
        PaymentMethods.Cash,
        PaymentMethods.Card,
        PaymentMethods.Upi
    };

    private readonly IInvoiceRepository _invoices;
    private readonly IPatientRepository _patients;
    private readonly IAppointmentRepository _appointments;
    private readonly TimeProvider _timeProvider;
    private readonly SlotService? _slots;

    public InvoiceService(
        IInvoiceRepository invoices,
        IPatientRepository patients,
        IAppointmentRepository appointments,
        TimeProvider timeProvider, SlotService? slots = null)
    {
        _invoices = invoices;
        _patients = patients;
        _appointments = appointments;
        _timeProvider = timeProvider;
        _slots = slots;
    }

    public async Task<PagedResult<InvoiceDto>> ListAsync(
        CurrentUser current,
        int page,
        int pageSize, string? appointmentId = null, string? status = null, string? date = null,
        string? paidDate = null)
    {
        string? patientId;

        if (current.Role == Roles.Patient)
        {
            var own = await GetOwnPatientAsync(current);
            patientId = own.Id;
        }
        else if (current.Role == Roles.Admin || current.Role == Roles.Receptionist)
        {
            patientId = null;
        }
        else
        {
            throw ApiException.Forbidden("You do not have access to invoices.");
        }

        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, Paging.MaxPageSize);

        long total;
        List<Invoice> invoices;
        if (appointmentId != null || status != null || date != null || paidDate != null)
        {
            if (status is not (null or InvoiceStatuses.Unpaid or InvoiceStatuses.Paid or InvoiceStatuses.Cancelled))
                throw ApiException.Validation("Unknown invoice status.");
            if (appointmentId != null) EnsureValidId(appointmentId);
            DateTime? from = null, to = null, paidFrom = null, paidTo = null;
            if (paidDate != null) (paidFrom, paidTo) = _slots!.ParseDay(paidDate);
            if (date != null) (from, to) = _slots!.ParseDay(date);
            (invoices, total) = await _invoices.SearchAsync(patientId, appointmentId, status,
                from, to, paidFrom, paidTo, (page - 1) * pageSize, pageSize);
        }
        else
        {
            total = await _invoices.CountAsync(patientId);
            invoices = await _invoices.ListAsync(patientId, (page - 1) * pageSize, pageSize);
        }
        var items = new List<InvoiceDto>();

        foreach (var invoice in invoices)
        {
            items.Add(await ToDtoAsync(invoice));
        }

        return new PagedResult<InvoiceDto>
        {
            Items = items,
            Total = total,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<InvoiceDto> GetByIdAsync(CurrentUser current, string id)
    {
        EnsureValidId(id);

        var invoice = await _invoices.FindByIdAsync(id)
            ?? throw ApiException.NotFound("Invoice not found.");

        if (current.Role == Roles.Patient)
        {
            var own = await GetOwnPatientAsync(current);

            if (invoice.PatientId != own.Id)
            {
                throw ApiException.Forbidden("You can only access your own invoices.");
            }
        }
        else if (current.Role != Roles.Admin && current.Role != Roles.Receptionist)
        {
            throw ApiException.Forbidden("You do not have access to invoices.");
        }

        return await ToDtoAsync(invoice);
    }

    public async Task<InvoiceDto> CreateAsync(
        CurrentUser current,
        CreateInvoiceRequest request)
    {
        EnsureStaff(current);

        var patient = await GetPatientAsync(request.PatientId);
        var appointmentId = await ValidateAppointmentAsync(request.AppointmentId, patient.Id);
        var items = BuildItems(request.Items);
        var (subtotal, taxAmount, totalAmount) = ComputeTotals(items, request.TaxPercent);

        var invoice = new Invoice
        {
            PatientId = patient.Id,
            AppointmentId = appointmentId,
            Items = items,
            TaxPercent = request.TaxPercent,
            TaxAmount = taxAmount,
            TotalAmount = totalAmount,
            Status = InvoiceStatuses.Unpaid
        };

        await _invoices.InsertAsync(invoice);

        return await ToDtoAsync(invoice);
    }

    public async Task<InvoiceDto> UpdateAsync(
        CurrentUser current,
        string id,
        UpdateInvoiceRequest request)
    {
        EnsureStaff(current);
        EnsureValidId(id);

        var invoice = await _invoices.FindByIdAsync(id)
            ?? throw ApiException.NotFound("Invoice not found.");

        EnsureEditable(invoice, "Paid invoices cannot be edited.");

        var patient = await GetPatientAsync(request.PatientId);
        var appointmentId = await ValidateAppointmentAsync(request.AppointmentId, patient.Id);
        var items = BuildItems(request.Items);
        var (subtotal, taxAmount, totalAmount) = ComputeTotals(items, request.TaxPercent);

        if (invoice.AppointmentId != null && invoice.AppointmentId != appointmentId)
            throw ApiException.Conflict("A visit bill cannot be detached or reassigned.");
        invoice.PatientId = patient.Id;
        invoice.AppointmentId = appointmentId;
        invoice.Items = items;
        invoice.TaxPercent = request.TaxPercent;
        invoice.TaxAmount = taxAmount;
        invoice.TotalAmount = totalAmount;

        await _invoices.UpdateAsync(invoice);

        return await ToDtoAsync(invoice);
    }

    public async Task<InvoiceDto> PayAsync(
        CurrentUser current,
        string id,
        PayInvoiceRequest request)
    {
        EnsureStaff(current);
        EnsureValidId(id);

        var invoice = await _invoices.FindByIdAsync(id)
            ?? throw ApiException.NotFound("Invoice not found.");

        var paymentMethod = request.PaymentMethod?.Trim() ?? string.Empty;

        if (!KnownPaymentMethods.Contains(paymentMethod))
        {
            throw ApiException.Validation("Payment method must be Cash, Card, or UPI.");
        }

        var paid = await VisitBilling.SettleAsync(invoice, paymentMethod, _invoices, _timeProvider);
        return await ToDtoAsync(paid);
    }

    public async Task<InvoiceDto> CancelAsync(CurrentUser current, string id)
    {
        EnsureStaff(current);
        EnsureValidId(id);

        var invoice = await _invoices.FindByIdAsync(id)
            ?? throw ApiException.NotFound("Invoice not found.");

        if (invoice.Status != InvoiceStatuses.Unpaid)
        {
            throw ApiException.Conflict("Only unpaid invoices can be cancelled.");
        }

        invoice.Status = InvoiceStatuses.Cancelled;

        await _invoices.UpdateAsync(invoice);

        return await ToDtoAsync(invoice);
    }

    public async Task DeleteAsync(CurrentUser current, string id)
    {
        EnsureStaff(current);
        EnsureValidId(id);

        var invoice = await _invoices.FindByIdAsync(id)
            ?? throw ApiException.NotFound("Invoice not found.");

        if (invoice.Status != InvoiceStatuses.Unpaid)
        {
            throw ApiException.Conflict("Paid or cancelled invoices cannot be deleted.");
        }

        if (invoice.AppointmentId != null)
            throw ApiException.Conflict("Cancel linked bills to retain the billing history.");
        var deleted = await _invoices.DeleteAsync(id);

        if (!deleted)
        {
            throw ApiException.NotFound("Invoice not found.");
        }
    }

    public static (decimal Subtotal, decimal TaxAmount, decimal TotalAmount) ComputeTotals(
        IEnumerable<InvoiceItem> items,
        decimal taxPercent)
    {
        if (taxPercent < 0 || taxPercent > 100)
        {
            throw ApiException.Validation("Tax percent must be between 0 and 100.");
        }

        var subtotal = 0m;

        foreach (var item in items)
        {
            subtotal += item.Quantity * item.UnitPrice;
        }

        var roundedSubtotal = RoundMoney(subtotal);
        var taxAmount = RoundMoney(roundedSubtotal * taxPercent / 100m);
        var totalAmount = RoundMoney(roundedSubtotal + taxAmount);

        return (roundedSubtotal, taxAmount, totalAmount);
    }

    private static List<InvoiceItem> BuildItems(List<InvoiceItemRequest> requestedItems)
    {
        if (requestedItems is null || requestedItems.Count == 0 || requestedItems.Count > 500 || requestedItems.Any(x => x == null))
        {
            throw ApiException.Validation("Provide between 1 and 500 invoice items.");
        }

        return requestedItems.Select(item =>
        {
            var description = item.Description?.Trim();

            if (string.IsNullOrWhiteSpace(description))
            {
                throw ApiException.Validation("Item description is required.");
            }

            if (item.Quantity <= 0)
            {
                throw ApiException.Validation("Item quantity must be greater than 0.");
            }

            if (item.UnitPrice > 1000000000000m || item.Quantity > 1000000)
                throw ApiException.Validation("Invoice line amount is out of range.");
            if (item.UnitPrice < 0)
            {
                throw ApiException.Validation("Item unit price cannot be negative.");
            }

            return new InvoiceItem
            {
                Description = description,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice
            };
        }).ToList();
    }

    private async Task<string?> ValidateAppointmentAsync(string? appointmentId, string patientId)
    {
        if (string.IsNullOrWhiteSpace(appointmentId))
        {
            return null;
        }

        if (!ObjectId.TryParse(appointmentId, out _))
        {
            throw ApiException.NotFound("Appointment not found.");
        }

        var appointment = await _appointments.FindByIdAsync(appointmentId)
            ?? throw ApiException.NotFound("Appointment not found.");

        if (appointment.PatientId != patientId)
        {
            throw ApiException.Validation("Appointment does not belong to this patient.");
        }

        if (appointment.Status != AppointmentStatuses.Completed)
        {
            throw ApiException.Conflict("Invoices can only be created from completed appointments.");
        }

        return appointment.Id;
    }

    private async Task<Patient> GetPatientAsync(string patientId)
    {
        if (string.IsNullOrWhiteSpace(patientId) || !ObjectId.TryParse(patientId, out _))
        {
            throw ApiException.NotFound("Patient not found.");
        }

        return await _patients.FindByIdAsync(patientId)
            ?? throw ApiException.NotFound("Patient not found.");
    }

    private async Task<Patient> GetOwnPatientAsync(CurrentUser current)
    {
        if (string.IsNullOrWhiteSpace(current.UserId))
        {
            throw ApiException.Unauthorized("Authentication is required.");
        }

        return await _patients.FindByUserIdAsync(current.UserId)
            ?? throw ApiException.NotFound("Patient profile not found.");
    }

    private static void EnsureStaff(CurrentUser current)
    {
        if (current.Role != Roles.Admin && current.Role != Roles.Receptionist)
        {
            throw ApiException.Forbidden(
                "Only administrators and receptionists can manage invoices.");
        }
    }

    private static void EnsureEditable(Invoice invoice, string paidMessage)
    {
        if (invoice.Status == InvoiceStatuses.Paid)
        {
            throw ApiException.Conflict(paidMessage);
        }

        if (invoice.Status != InvoiceStatuses.Unpaid)
        {
            throw ApiException.Conflict("Only unpaid invoices can be modified.");
        }
    }

    private static void EnsureValidId(string id)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            throw ApiException.NotFound("Invoice not found.");
        }
    }

    private static decimal RoundMoney(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private async Task<InvoiceDto> ToDtoAsync(Invoice invoice)
    {
        var patient = await _patients.FindByIdAsync(invoice.PatientId);
        var subtotal = RoundMoney(invoice.Items.Sum(item => item.Quantity * item.UnitPrice));

        return new InvoiceDto
        {
            Id = invoice.Id,
            PatientId = invoice.PatientId,
            PatientName = patient?.FullName ?? string.Empty,
            AppointmentId = invoice.AppointmentId,
            Items = invoice.Items.Select(item => new InvoiceItemDto
            {
                Description = item.Description,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice,
                LineTotal = RoundMoney(item.Quantity * item.UnitPrice)
            }).ToList(),
            Subtotal = subtotal,
            TaxPercent = invoice.TaxPercent,
            TaxAmount = invoice.TaxAmount,
            TotalAmount = invoice.TotalAmount,
            Status = invoice.Status,
            PaymentMethod = invoice.PaymentMethod,
            PaidAt = invoice.PaidAt,
            CreatedAt = invoice.CreatedAt
        };
    }
}
