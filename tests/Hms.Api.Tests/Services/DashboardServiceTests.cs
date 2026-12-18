using Hms.Api.Config;
using Hms.Api.Middleware;
using Hms.Api.Models;
using Hms.Api.Services;
using Microsoft.Extensions.Options;
using Moq;

namespace Hms.Api.Tests.Services;

public class DashboardServiceTests
{
    private const string DoctorId = "64b7f9c2a1b2c3d4e5f60201";
    private const string DoctorUserId = "64b7f9c2a1b2c3d4e5f60302";

    private readonly Mock<IDashboardRepository> _dashboard = new();
    private readonly Mock<IDoctorRepository> _doctors = new();
    private readonly Mock<IAppointmentRepository> _appointments = new();

    public DashboardServiceTests()
    {
        _dashboard
            .Setup(repository => repository.CountPatientsAsync())
            .ReturnsAsync(12);
        _dashboard
            .Setup(repository => repository.CountDoctorsAsync())
            .ReturnsAsync(4);
        _dashboard
            .Setup(repository => repository.CountAppointmentsAsync(
                It.IsAny<string?>(),
                It.IsAny<DateTime?>(),
                It.IsAny<DateTime?>(),
                It.IsAny<IReadOnlyCollection<string>?>()))
            .ReturnsAsync(0);
        _dashboard
            .Setup(repository => repository.CountAppointmentsByStatusAsync(It.IsAny<string?>()))
            .ReturnsAsync(new Dictionary<string, long>
            {
                [AppointmentStatuses.Scheduled] = 0,
                [AppointmentStatuses.Completed] = 0,
                [AppointmentStatuses.Cancelled] = 0,
                [AppointmentStatuses.NoShow] = 0
            });
        _dashboard
            .Setup(repository => repository.ListPaidInvoicesAsync(
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>()))
            .ReturnsAsync(new List<Invoice>());

        _doctors
            .Setup(repository => repository.FindByUserIdAsync(DoctorUserId))
            .ReturnsAsync(new Doctor
            {
                Id = DoctorId,
                UserId = DoctorUserId,
                DepartmentId = "64b7f9c2a1b2c3d4e5f60200",
                Specialization = "Cardiology",
                Qualification = "MD",
                ConsultationFee = 500,
                SlotMinutes = 30
            });
    }

    private DashboardService CreateService(
        DateTimeOffset? now = null,
        string timeZone = "Asia/Kolkata")
    {
        var timeProvider = new FixedTimeProvider(
            now ?? new DateTimeOffset(2030, 1, 7, 9, 0, 0, TimeSpan.Zero));
        var slotService = new SlotService(
            _appointments.Object,
            Options.Create(new ClinicSettings { TimeZone = timeZone }),
            timeProvider);

        return new DashboardService(
            _dashboard.Object,
            _doctors.Object,
            slotService,
            timeProvider);
    }

    private static CurrentUser Admin() => new("admin-user", Roles.Admin);

    private static CurrentUser DoctorUser() => new(DoctorUserId, Roles.Doctor);

    [Fact]
    public async Task GetSummaryAsync_Admin_ReturnsSystemSummary_WithPaidRevenueOnly()
    {
        var now = new DateTimeOffset(2030, 1, 7, 9, 0, 0, TimeSpan.Zero);
        var (todayFrom, todayTo) = (new DateTime(2030, 1, 6, 18, 30, 0, DateTimeKind.Utc),
            new DateTime(2030, 1, 7, 18, 30, 0, DateTimeKind.Utc));
        var (monthFrom, monthTo) = (new DateTime(2029, 12, 31, 18, 30, 0, DateTimeKind.Utc),
            new DateTime(2030, 1, 31, 18, 30, 0, DateTimeKind.Utc));
        _dashboard
            .Setup(repository => repository.CountAppointmentsAsync(
                null,
                todayFrom,
                todayTo,
                It.IsAny<IReadOnlyCollection<string>?>()))
            .ReturnsAsync(7);
        _dashboard
            .Setup(repository => repository.CountAppointmentsByStatusAsync(null))
            .ReturnsAsync(new Dictionary<string, long>
            {
                [AppointmentStatuses.Scheduled] = 3,
                [AppointmentStatuses.Completed] = 5,
                [AppointmentStatuses.Cancelled] = 1,
                [AppointmentStatuses.NoShow] = 2
            });
        _dashboard
            .Setup(repository => repository.ListPaidInvoicesAsync(monthFrom, monthTo))
            .ReturnsAsync(new List<Invoice>
            {
                new() { Status = InvoiceStatuses.Paid, TotalAmount = 100.50m },
                new() { Status = InvoiceStatuses.Unpaid, TotalAmount = 200.00m },
                new() { Status = InvoiceStatuses.Cancelled, TotalAmount = 50.00m },
                new() { Status = InvoiceStatuses.Paid, TotalAmount = 0.20m }
            });

        var result = await CreateService(now).GetSummaryAsync(Admin());

        Assert.Equal("system", result.Scope);
        Assert.Equal(12, result.TotalPatients);
        Assert.Equal(4, result.TotalDoctors);
        Assert.Equal(7, result.TodayAppointments);
        Assert.Equal(100.70m, result.MonthlyRevenue);
        Assert.Equal(3, result.AppointmentsByStatus[AppointmentStatuses.Scheduled]);
        Assert.Equal(5, result.AppointmentsByStatus[AppointmentStatuses.Completed]);
        Assert.Equal(1, result.AppointmentsByStatus[AppointmentStatuses.Cancelled]);
        Assert.Equal(2, result.AppointmentsByStatus[AppointmentStatuses.NoShow]);
        _dashboard.Verify(repository => repository.CountPatientsAsync(), Times.Once);
        _dashboard.Verify(repository => repository.CountDoctorsAsync(), Times.Once);
    }

    [Fact]
    public void SumPaidRevenue_UsesDecimalAndIgnoresNonPaidInvoices()
    {
        var invoices = new[]
        {
            new Invoice { Status = InvoiceStatuses.Paid, TotalAmount = 0.1m },
            new Invoice { Status = InvoiceStatuses.Unpaid, TotalAmount = 999.99m },
            new Invoice { Status = InvoiceStatuses.Paid, TotalAmount = 0.2m }
        };

        var revenue = DashboardService.SumPaidRevenue(invoices);

        Assert.Equal(0.3m, revenue);
    }

    [Fact]
    public async Task GetSummaryAsync_UsesClinicTimezoneForTodayAndMonth()
    {
        var now = new DateTimeOffset(2030, 1, 7, 20, 0, 0, TimeSpan.Zero);
        var todayFrom = new DateTime(2030, 1, 7, 18, 30, 0, DateTimeKind.Utc);
        var todayTo = new DateTime(2030, 1, 8, 18, 30, 0, DateTimeKind.Utc);

        await CreateService(now).GetSummaryAsync(Admin());

        _dashboard.Verify(
            repository => repository.CountAppointmentsAsync(
                null,
                todayFrom,
                todayTo,
                It.Is<IReadOnlyCollection<string>?>(statuses =>
                    statuses != null
                    && statuses.Contains(AppointmentStatuses.Scheduled)
                    && statuses.Contains(AppointmentStatuses.Completed)
                    && statuses.Contains(AppointmentStatuses.NoShow)
                    && !statuses.Contains(AppointmentStatuses.Cancelled))),
            Times.Once);
    }

    [Fact]
    public async Task GetSummaryAsync_Doctor_ReturnsOnlyOwnTodayAndUpcomingCounts()
    {
        _dashboard
            .Setup(repository => repository.CountAppointmentsAsync(
                DoctorId,
                It.IsAny<DateTime?>(),
                It.Is<DateTime?>(to => to != null),
                It.Is<IReadOnlyCollection<string>?>(statuses =>
                    statuses != null
                    && statuses.Contains(AppointmentStatuses.Scheduled)
                    && statuses.Contains(AppointmentStatuses.Completed)
                    && statuses.Contains(AppointmentStatuses.NoShow))))
            .ReturnsAsync(2);
        _dashboard
            .Setup(repository => repository.CountAppointmentsAsync(
                DoctorId,
                It.IsAny<DateTime?>(),
                null,
                It.Is<IReadOnlyCollection<string>?>(statuses =>
                    statuses != null
                    && statuses.Count == 1
                    && statuses.Contains(AppointmentStatuses.Scheduled))))
            .ReturnsAsync(5);

        var result = await CreateService().GetSummaryAsync(DoctorUser());

        Assert.Equal("doctor", result.Scope);
        Assert.Equal(2, result.TodayAppointments);
        Assert.Equal(5, result.UpcomingAppointments);
        Assert.Equal(0, result.TotalPatients);
        Assert.Equal(0, result.TotalDoctors);
        Assert.Equal(0m, result.MonthlyRevenue);
        Assert.Empty(result.AppointmentsByStatus);
        _dashboard.Verify(
            repository => repository.CountPatientsAsync(),
            Times.Never);
        _dashboard.Verify(
            repository => repository.CountDoctorsAsync(),
            Times.Never);
        _dashboard.Verify(
            repository => repository.ListPaidInvoicesAsync(
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>()),
            Times.Never);
        _dashboard.Verify(
            repository => repository.CountAppointmentsAsync(
                null,
                It.IsAny<DateTime?>(),
                It.IsAny<DateTime?>(),
                It.IsAny<IReadOnlyCollection<string>?>()),
            Times.Never);
        _dashboard.Verify(
            repository => repository.CountAppointmentsByStatusAsync(It.IsAny<string?>()),
            Times.Never);
    }

    [Theory]
    [InlineData(Roles.Receptionist)]
    [InlineData(Roles.Patient)]
    public async Task GetSummaryAsync_ReceptionistAndPatientAreForbidden(string role)
    {
        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().GetSummaryAsync(new CurrentUser("user-1", role)));

        Assert.Equal(403, exception.StatusCode);
        Assert.Equal("FORBIDDEN", exception.Code);
        _dashboard.Verify(
            repository => repository.CountPatientsAsync(),
            Times.Never);
        _dashboard.Verify(
            repository => repository.ListPaidInvoicesAsync(
                It.IsAny<DateTime>(),
                It.IsAny<DateTime>()),
            Times.Never);
    }

    [Fact]
    public async Task GetSummaryAsync_DoctorWithoutProfileReturnsNotFound()
    {
        var exception = await Assert.ThrowsAsync<ApiException>(
            () => CreateService().GetSummaryAsync(new CurrentUser("missing-doctor", Roles.Doctor)));

        Assert.Equal(404, exception.StatusCode);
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
