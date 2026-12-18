namespace Hms.Api.Dtos;

public class DashboardSummaryDto
{
    public string Scope { get; set; } = string.Empty;

    public long TotalPatients { get; set; }

    public long TotalDoctors { get; set; }

    public long TodayAppointments { get; set; }

    public long UpcomingAppointments { get; set; }

    public decimal MonthlyRevenue { get; set; }

    public decimal TodayRevenue { get; set; }

    public Dictionary<string, long> AppointmentsByStatus { get; set; } = new();
}
