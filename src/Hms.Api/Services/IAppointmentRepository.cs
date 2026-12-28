using Hms.Api.Models;

namespace Hms.Api.Services;

public interface IAppointmentRepository
{
    Task<List<Appointment>> GetByDoctorAndRangeAsync(
        string doctorId,
        DateTime fromUtc,
        DateTime toUtc);

    Task<Appointment?> FindByIdAsync(string id);

    Task<List<Appointment>> ListAsync(
        string? doctorId,
        string? patientId,
        DateTime? fromUtc,
        DateTime? toUtc,
        string? status,
        int skip,
        int limit);

    Task<(List<Appointment> Items, long Total)> SearchAsync(string? doctorId, string? patientId,
        DateTime? fromUtc, DateTime? toUtc, string? status, string? search,
        List<string> matches, bool? needsReschedule, int skip, int limit);

    Task<long> CountAsync(
        string? doctorId,
        string? patientId,
        DateTime? fromUtc,
        DateTime? toUtc,
        string? status);

    Task<bool> HasScheduledOrCompletedAppointmentAsync(string doctorId, string patientId);

    Task<List<Appointment>> GetByPatientAndRangeAsync(
        string patientId,
        DateTime fromUtc,
        DateTime toUtc);

    Task<int> GetMaxTokenForDoctorDayAsync(
        string doctorId,
        DateTime fromUtc,
        DateTime toUtc);

    Task<long> FlagFutureAppointmentsForRescheduleAsync(
        string doctorId,
        DateTime fromUtc,
        DateTime? toUtc);

    Task<List<Appointment>> ListByDoctorAndRangeAsync(
        string doctorId,
        DateTime fromUtc,
        DateTime toUtc);

    Task<List<Appointment>> ListActiveForDoctorDayAsync(
        string doctorId,
        DateTime fromUtc,
        DateTime toUtc);

    Task<List<Appointment>> ListByDoctorAndDepartmentAsync(
        string doctorId,
        DateTime fromUtc,
        DateTime toUtc);

    Task InsertAsync(Appointment appointment);

    Task UpdateAsync(Appointment appointment);
}
