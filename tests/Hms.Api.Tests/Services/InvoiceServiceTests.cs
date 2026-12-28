using System.ComponentModel.DataAnnotations;
using Hms.Api.Dtos;
using Hms.Api.Middleware;
using Hms.Api.Models;
using Hms.Api.Services;
using Moq;

namespace Hms.Api.Tests.Services;

public class InvoiceServiceTests
{
    private const string InvoiceId = "64b7f9c2a1b2c3d4e5f60601";
    private const string PatientId = "64b7f9c2a1b2c3d4e5f60101";
    private const string OtherPatientId = "64b7f9c2a1b2c3d4e5f60102";
    private const string PatientUserId = "64b7f9c2a1b2c3d4e5f60301";
    private const string OtherPatientUserId = "64b7f9c2a1b2c3d4e5f60303";
    private const string AppointmentId = "64b7f9c2a1b2c3d4e5f60401";

    private readonly Mock<IInvoiceRepository> _invoices = new();
    private readonly Mock<IPatientRepository> _patients = new();
    private readonly Mock<IAppointmentRepository> _appointments = new();

    public InvoiceServiceTests()
    {
        _invoices
            .Setup(repository => repository.ListAsync(
                It.IsAny<string?>(),
                It.IsAny<int>(),
                It.IsAny<int>()))
            .ReturnsAsync(new List<Invoice>());
        _invoices
            .Setup(repository => repository.CountAsync(It.IsAny<string?>()))
            .ReturnsAsync(0);
        _invoices
            .Setup(repository => repository.InsertAsync(It.IsAny<Invoice>()))
            .Returns(Task.CompletedTask);
        _invoices
            .Setup(repository => repository.UpdateAsync(It.IsAny<Invoice>()))
            .Returns(Task.CompletedTask);
        _invoices
            .Setup(repository => repository.DeleteAsync(It.IsAny<string>()))
            .ReturnsAsync(true);

        _patients
            .Setup(repository => repository.FindByIdAsync(PatientId))
            .ReturnsAsync(Patient());
        _patients
            .Setup(repository => repository.FindByIdAsync(OtherPatientId))
            .ReturnsAsync(Patient(OtherPatientId, OtherPatientUserId, "Rohan Verma"));
        _patients
            .Setup(repository => repository.FindByUserIdAsync(PatientUserId))
            .ReturnsAsync(Patient());
        _patients
            .Setup(repository => repository.FindByUserIdAsync(OtherPatientUserId))
            .ReturnsAsync(Patient(OtherPatientId, OtherPatientUserId, "Rohan Verma"));

        _appointments
            .Setup(repository => repository.FindByIdAsync(It.IsAny<string>()))
            .ReturnsAsync((Appointment?)null);
    }

    private InvoiceService CreateService()
    {
        return new InvoiceService(
            _invoices.Object,
            _patients.Object,
            _appointments.Object,
            new FixedTimeProvider(new DateTimeOffset(2030, 1, 7, 9, 30, 0, TimeSpan.Zero)));
    }

    private static Patient Patient(
        string id = PatientId,
        string userId = PatientUserId,
        string fullName = "Priya Nair") => new()
    {
        Id = id,
        UserId = userId,
        FullName = fullName,
        DateOfBirth = new DateTime(1995, 4, 12, 0, 0, 0, DateTimeKind.Utc),
        Gender = "Female",
        Phone = "9876543210"
    };

    private static Invoice ExistingInvoice(
        string status = InvoiceStatuses.Unpaid,
        string patientId = PatientId,
        decimal totalAmount = 100m) => new()
    {
        Id = InvoiceId,
        PatientId = patientId,
        Items = new List<InvoiceItem>
        {
            new() { Description = "Consultation", Quantity = 1, UnitPrice = totalAmount }
        },
        TaxPercent = 0m,
        TaxAmount = 0m,
        TotalAmount = totalAmount,
        Status = status
    };

    private static CreateInvoiceRequest ValidRequest(
        decimal taxPercent = 0m,
        decimal unitPrice = 100m,
        int quantity = 1) => new()
    {
        PatientId = PatientId,
        Items = new List<InvoiceItemRequest>
        {
            new() { Description = "Consultation", Quantity = quantity, UnitPrice = unitPrice }
        },
        TaxPercent = taxPercent
    };

    private static CurrentUser PatientUser(string userId = PatientUserId) => new(userId, Roles.Patient);

    private static CurrentUser Staff(string role = Roles.Receptionist) => new("staff-user-1", role);

    [Fact]
    public void ComputeTotals_RoundsToTwoDecimalPlaces_UsingDecimal()
    {
        var items = new[]
        {
            new InvoiceItem { Description = "Consultation", Quantity = 3, UnitPrice = 0.335m },
            new InvoiceItem { Description = "Bandage", Quantity = 1, UnitPrice = 0.10m }
        };

        var (subtotal, taxAmount, totalAmount) = InvoiceService.ComputeTotals(items, 8.25m);

        Assert.Equal(1.11m, subtotal);
        Assert.Equal(0.09m, taxAmount);
        Assert.Equal(1.20m, totalAmount);
    }

    [Fact]
    public void ComputeTotals_UsesDecimalPrecision()
    {
        var items = new[]
        {
            new InvoiceItem { Description = "A", Quantity = 1, UnitPrice = 0.1m },
            new InvoiceItem { Description = "B", Quantity = 1, UnitPrice = 0.2m }
        };

        var (subtotal, _, totalAmount) = InvoiceService.ComputeTotals(items, 0m);

        Assert.Equal(0.3m, subtotal);
        Assert.Equal(0.3m, totalAmount);
    }

    [Fact]
    public async Task CreateAsync_ComputesTotalsServerSide_FromLineItems()
    {
        Invoice? inserted = null;
        _invoices
            .Setup(repository => repository.InsertAsync(It.IsAny<Invoice>()))
            .Callback<Invoice>(invoice => inserted = invoice)
            .Returns(Task.CompletedTask);
        var request = new CreateInvoiceRequest
        {
            PatientId = PatientId,
            Items = new List<InvoiceItemRequest>
            {
                new() { Description = "Consultation", Quantity = 2, UnitPrice = 250.50m },
                new() { Description = "Lab test", Quantity = 1, UnitPrice = 99.995m }
            },
            TaxPercent = 5m
        };

        var result = await CreateService().CreateAsync(Staff(), request);

        Assert.NotNull(inserted);
        Assert.Equal(631.05m, inserted!.TotalAmount);
        Assert.Equal(601m, result.Subtotal);
        Assert.Equal(30.05m, result.TaxAmount);
        Assert.Equal(631.05m, result.TotalAmount);
        Assert.Equal(501m, result.Items[0].LineTotal);
        Assert.Equal(99.995m, inserted.Items[1].UnitPrice);
    }

    [Fact]
    public async Task CreateAsync_RejectsQuantityZeroAndNegativeUnitPrice()
    {
        var zeroQuantity = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreateAsync(
                Staff(),
                ValidRequest(quantity: 0, unitPrice: 10m)));

        Assert.Equal(400, zeroQuantity.StatusCode);

        var negativePrice = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreateAsync(
                Staff(),
                ValidRequest(quantity: 1, unitPrice: -1m)));

        Assert.Equal(400, negativePrice.StatusCode);
        _invoices.Verify(
            repository => repository.InsertAsync(It.IsAny<Invoice>()),
            Times.Never);
    }

    [Fact]
    public void InvoiceItemRequest_DtoValidation_RequiresPositiveQuantityAndNonNegativePrice()
    {
        var zeroQuantity = new InvoiceItemRequest
        {
            Description = "Item",
            Quantity = 0,
            UnitPrice = 0m
        };
        var negativePrice = new InvoiceItemRequest
        {
            Description = "Item",
            Quantity = 1,
            UnitPrice = -0.01m
        };
        var valid = new InvoiceItemRequest
        {
            Description = "Item",
            Quantity = 1,
            UnitPrice = 0m
        };

        Assert.NotEmpty(Validate(zeroQuantity));
        Assert.NotEmpty(Validate(negativePrice));
        Assert.Empty(Validate(valid));
    }

    [Fact]
    public async Task PayAsync_IdenticalRetryReturnsSameReceiptWithoutSecondWrite()
    {
        var invoice = ExistingInvoice(totalAmount: 500m);
        _invoices.Setup(repository => repository.FindByIdAsync(InvoiceId)).ReturnsAsync(invoice);
        var service = CreateService();
        var request = new PayInvoiceRequest { PaymentMethod = PaymentMethods.Cash };
        var first = await service.PayAsync(Staff(), InvoiceId, request);
        var second = await service.PayAsync(Staff(), InvoiceId, request);
        Assert.Equal(500m, second.TotalAmount);
        Assert.Equal(first.Id, second.Id);
        Assert.Equal(first.PaidAt, second.PaidAt);
        _invoices.Verify(repository => repository.UpdateAsync(It.IsAny<Invoice>()), Times.Once);
    }

    [Fact]
    public async Task PayAsync_SecondPaymentReturnsConflict()
    {
        var invoice = ExistingInvoice();
        _invoices
            .Setup(repository => repository.FindByIdAsync(InvoiceId))
            .ReturnsAsync(invoice);
        var service = CreateService();

        var paid = await service.PayAsync(
            Staff(),
            InvoiceId,
            new PayInvoiceRequest { PaymentMethod = PaymentMethods.Cash });

        Assert.Equal(InvoiceStatuses.Paid, paid.Status);
        Assert.Equal(PaymentMethods.Cash, paid.PaymentMethod);
        Assert.NotNull(paid.PaidAt);

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => service.PayAsync(
                Staff(),
                InvoiceId,
                new PayInvoiceRequest { PaymentMethod = PaymentMethods.Card }));

        Assert.Equal(409, exception.StatusCode);
        Assert.Equal("CONFLICT", exception.Code);
    }

    [Fact]
    public async Task UpdateAsync_PaidInvoiceReturnsConflict()
    {
        _invoices
            .Setup(repository => repository.FindByIdAsync(InvoiceId))
            .ReturnsAsync(ExistingInvoice(InvoiceStatuses.Paid));

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().UpdateAsync(
                Staff(),
                InvoiceId,
                new UpdateInvoiceRequest
                {
                    PatientId = PatientId,
                    Items = ValidRequest().Items,
                    TaxPercent = 0m
                }));

        Assert.Equal(409, exception.StatusCode);
        Assert.Equal("CONFLICT", exception.Code);
        _invoices.Verify(
            repository => repository.UpdateAsync(It.IsAny<Invoice>()),
            Times.Never);
    }

    [Fact]
    public async Task DeleteAsync_PaidInvoiceReturnsConflict()
    {
        _invoices
            .Setup(repository => repository.FindByIdAsync(InvoiceId))
            .ReturnsAsync(ExistingInvoice(InvoiceStatuses.Paid));

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().DeleteAsync(Staff(), InvoiceId));

        Assert.Equal(409, exception.StatusCode);
        _invoices.Verify(
            repository => repository.DeleteAsync(It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public async Task GetByIdAsync_PatientCannotReadAnotherPatientsInvoice()
    {
        _invoices
            .Setup(repository => repository.FindByIdAsync(InvoiceId))
            .ReturnsAsync(ExistingInvoice(patientId: OtherPatientId));

        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().GetByIdAsync(PatientUser(), InvoiceId));

        Assert.Equal(403, exception.StatusCode);
        Assert.Equal("FORBIDDEN", exception.Code);
    }

    [Fact]
    public async Task ListAsync_PatientOnlyListsOwnInvoices()
    {
        await CreateService().ListAsync(PatientUser(), page: 1, pageSize: 20);

        _invoices.Verify(
            repository => repository.ListAsync(PatientId, 0, 20),
            Times.Once);
        _invoices.Verify(
            repository => repository.CountAsync(PatientId),
            Times.Once);
    }

    [Fact]
    public async Task CreateAsync_OnlyAllowsAdminAndReceptionist()
    {
        var doctor = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreateAsync(new CurrentUser("doc-user", Roles.Doctor), ValidRequest()));

        Assert.Equal(403, doctor.StatusCode);

        var patient = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreateAsync(PatientUser(), ValidRequest()));

        Assert.Equal(403, patient.StatusCode);
    }

    [Fact]
    public async Task CreateAsync_CompletedAppointmentIsAccepted_UnpaidIsNot()
    {
        var appointment = new Appointment
        {
            Id = AppointmentId,
            PatientId = PatientId,
            DoctorId = "64b7f9c2a1b2c3d4e5f60201",
            StartTime = new DateTime(2030, 1, 7, 3, 30, 0, DateTimeKind.Utc),
            EndTime = new DateTime(2030, 1, 7, 4, 0, 0, DateTimeKind.Utc),
            Status = AppointmentStatuses.Scheduled
        };
        _appointments
            .Setup(repository => repository.FindByIdAsync(AppointmentId))
            .ReturnsAsync(appointment);
        var request = ValidRequest();
        request.AppointmentId = AppointmentId;

        var conflict = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().CreateAsync(Staff(), request));

        Assert.Equal(409, conflict.StatusCode);

        appointment.Status = AppointmentStatuses.Completed;
        var created = await CreateService().CreateAsync(Staff(), request);

        Assert.Equal(AppointmentId, created.AppointmentId);
    }

    private static List<ValidationResult> Validate(object model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);

        return results;
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _now;

        public FixedTimeProvider(DateTimeOffset now)
        {
            _now = now;
        }

        public override DateTimeOffset GetUtcNow() => _now;
    }
}
