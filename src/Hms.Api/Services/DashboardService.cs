using Hms.Api.Dtos;
using Hms.Api.Middleware;
using Hms.Api.Models;

namespace Hms.Api.Services;

public class DashboardService
{
    private static readonly string[] TodayStatuses =
    {
        AppointmentStatuses.Scheduled,
        AppointmentStatuses.CheckedIn,
        AppointmentStatuses.InConsultation,
        AppointmentStatuses.Completed,
        AppointmentStatuses.NoShow
    };

    private readonly IDashboardRepository _dashboard;
    private readonly IDoctorRepository _doctors;
    private readonly SlotService _slotService;
    private readonly TimeProvider _timeProvider;

    public DashboardService(
        IDashboardRepository dashboard,
        IDoctorRepository doctors,
        SlotService slotService,
        TimeProvider timeProvider)
    {
        _dashboard = dashboard;
        _doctors = doctors;
        _slotService = slotService;
        _timeProvider = timeProvider;
    }

    public async Task<DashboardSummaryDto> GetSummaryAsync(CurrentUser current)
    {
        if (current.Role == Roles.Admin)
        {
            return await GetSystemSummaryAsync();
        }

        if (current.Role == Roles.Doctor)
        {
            return await GetDoctorSummaryAsync(current);
        }

        throw ApiException.Forbidden("You do not have access to the dashboard.");
    }

    public static decimal SumPaidRevenue(IEnumerable<Invoice> invoices)
    {
        return invoices
            .Where(invoice => invoice.Status == InvoiceStatuses.Paid)
            .Sum(invoice => invoice.TotalAmount);
    }

    private async Task<DashboardSummaryDto> GetSystemSummaryAsync()
    {
        var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var today = _slotService.GetClinicDate(nowUtc);
        var (todayFromUtc, todayToUtc) = _slotService.GetUtcDayRange(today);
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var nextMonthStart = monthStart.AddMonths(1);
        var (monthFromUtc, _) = _slotService.GetUtcDayRange(monthStart);
        var (monthToUtc, _) = _slotService.GetUtcDayRange(nextMonthStart);

        var totalPatients = await _dashboard.CountPatientsAsync();
        var totalDoctors = await _dashboard.CountDoctorsAsync();
        var todayAppointments = await _dashboard.CountAppointmentsAsync(
            null,
            todayFromUtc,
            todayToUtc,
            TodayStatuses);
        var statusCounts = await _dashboard.CountAppointmentsByStatusAsync(doctorId: null);
        var paidInvoices = await _dashboard.ListPaidInvoicesAsync(monthFromUtc, monthToUtc);
        var todayRevenue = paidInvoices
            .Where(invoice => invoice.Status == InvoiceStatuses.Paid
                && invoice.PaidAt.HasValue
                && invoice.PaidAt.Value >= todayFromUtc
                && invoice.PaidAt.Value < todayToUtc)
            .Sum(invoice => invoice.TotalAmount);

        return new DashboardSummaryDto
        {
            Scope = "system",
            TotalPatients = totalPatients,
            TotalDoctors = totalDoctors,
            TodayAppointments = todayAppointments,
            MonthlyRevenue = SumPaidRevenue(paidInvoices),
            TodayRevenue = todayRevenue,
            AppointmentsByStatus = statusCounts
        };
    }

    private async Task<DashboardSummaryDto> GetDoctorSummaryAsync(CurrentUser current)
    {
        if (string.IsNullOrWhiteSpace(current.UserId))
        {
            throw ApiException.Unauthorized("Authentication is required.");
        }

        var doctor = await _doctors.FindByUserIdAsync(current.UserId)
            ?? throw ApiException.NotFound("Doctor profile not found.");

        var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var today = _slotService.GetClinicDate(nowUtc);
        var (todayFromUtc, todayToUtc) = _slotService.GetUtcDayRange(today);

        var todayAppointments = await _dashboard.CountAppointmentsAsync(
            doctor.Id,
            todayFromUtc,
            todayToUtc,
            TodayStatuses);
        var upcomingAppointments = await _dashboard.CountAppointmentsAsync(
            doctor.Id,
            nowUtc,
            null,
            new[] { AppointmentStatuses.Scheduled });

        return new DashboardSummaryDto
        {
            Scope = "doctor",
            TodayAppointments = todayAppointments,
            UpcomingAppointments = upcomingAppointments
        };
    }
}
