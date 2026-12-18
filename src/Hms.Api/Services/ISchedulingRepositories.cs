using Hms.Api.Models;

namespace Hms.Api.Services;

public interface IDoctorScheduleRepository
{
    Task<List<DoctorSchedule>> ListByDoctorAsync(string doctorId);

    Task<DoctorSchedule?> FindAsync(string doctorId, int dayOfWeek);

    Task UpsertManyAsync(string doctorId, IEnumerable<DoctorSchedule> schedules);

    Task<List<DoctorLeave>> ListLeavesAsync(string doctorId, DateTime? fromDate, DateTime? toDate);

    Task<List<DoctorLeave>> ListAllLeavesInRangeAsync(DateTime fromDate, DateTime toDate);

    Task<bool> IsOnLeaveAsync(string doctorId, DateOnly date);

    Task InsertLeaveAsync(DoctorLeave leave);

    Task<bool> DeleteLeaveAsync(string id);
}

public interface IHolidayRepository
{
    Task<List<Holiday>> ListAsync(int skip, int limit);

    Task<long> CountAsync();

    Task<List<Holiday>> ListApplicableAsync(DateOnly date, string? departmentCode);

    Task<bool> IsHolidayAsync(DateOnly date, string? departmentCode);

    Task<Holiday?> FindByIdAsync(string id);

    Task InsertAsync(Holiday holiday);

    Task UpdateAsync(Holiday holiday);

    Task<bool> DeleteAsync(string id);
}
