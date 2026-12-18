using Hms.Api.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Hms.Api.Services;

public class MongoDoctorScheduleRepository : IDoctorScheduleRepository
{
    private readonly IMongoCollection<DoctorSchedule> _schedules;
    private readonly IMongoCollection<DoctorLeave> _leaves;

    public MongoDoctorScheduleRepository(IMongoDatabase database)
    {
        _schedules = database.GetCollection<DoctorSchedule>(CollectionNames.DoctorSchedules);
        _leaves = database.GetCollection<DoctorLeave>(CollectionNames.DoctorLeaves);
    }

    public async Task<List<DoctorSchedule>> ListByDoctorAsync(string doctorId)
    {
        return await _schedules
            .Find(schedule => schedule.DoctorId == doctorId)
            .SortBy(schedule => schedule.DayOfWeek)
            .ToListAsync();
    }

    public Task<DoctorSchedule?> FindAsync(string doctorId, int dayOfWeek)
    {
        return _schedules
            .Find(schedule => schedule.DoctorId == doctorId && schedule.DayOfWeek == dayOfWeek)
            .FirstOrDefaultAsync()!;
    }

    public async Task UpsertManyAsync(string doctorId, IEnumerable<DoctorSchedule> schedules)
    {
        foreach (var schedule in schedules)
        {
            schedule.DoctorId = doctorId;
            var existing = await FindAsync(doctorId, schedule.DayOfWeek);

            if (existing is null)
            {
                await _schedules.InsertOneAsync(schedule);
                continue;
            }

            schedule.Id = existing.Id;
            schedule.CreatedAt = existing.CreatedAt;
            schedule.UpdatedAt = DateTime.UtcNow;
            await _schedules.ReplaceOneAsync(item => item.Id == existing.Id, schedule);
        }
    }

    public async Task<List<DoctorLeave>> ListLeavesAsync(
        string doctorId,
        DateTime? fromDate,
        DateTime? toDate)
    {
        var filters = new List<FilterDefinition<DoctorLeave>>
        {
            Builders<DoctorLeave>.Filter.Eq(leave => leave.DoctorId, doctorId)
        };

        if (fromDate.HasValue)
        {
            filters.Add(Builders<DoctorLeave>.Filter.Gte(leave => leave.Date, fromDate.Value));
        }

        if (toDate.HasValue)
        {
            filters.Add(Builders<DoctorLeave>.Filter.Lte(leave => leave.Date, toDate.Value));
        }

        return await _leaves
            .Find(Builders<DoctorLeave>.Filter.And(filters))
            .SortBy(leave => leave.Date)
            .ToListAsync();
    }

    public async Task<List<DoctorLeave>> ListAllLeavesInRangeAsync(DateTime fromDate, DateTime toDate)
    {
        var filter = Builders<DoctorLeave>.Filter.And(
            Builders<DoctorLeave>.Filter.Gte(leave => leave.Date, fromDate),
            Builders<DoctorLeave>.Filter.Lte(leave => leave.Date, toDate));

        return await _leaves.Find(filter).ToListAsync();
    }

    public async Task<bool> IsOnLeaveAsync(string doctorId, DateOnly date)
    {
        var day = DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
        var count = await _leaves.CountDocumentsAsync(
            leave => leave.DoctorId == doctorId && leave.Date == day,
            new CountOptions { Limit = 1 });

        return count > 0;
    }

    public Task InsertLeaveAsync(DoctorLeave leave)
    {
        return _leaves.InsertOneAsync(leave);
    }

    public async Task<bool> DeleteLeaveAsync(string id)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            return false;
        }

        var result = await _leaves.DeleteOneAsync(leave => leave.Id == id);
        return result.DeletedCount > 0;
    }
}

public class MongoHolidayRepository : IHolidayRepository
{
    private readonly IMongoCollection<Holiday> _holidays;

    public MongoHolidayRepository(IMongoDatabase database)
    {
        _holidays = database.GetCollection<Holiday>(CollectionNames.Holidays);
    }

    public async Task<List<Holiday>> ListAsync(int skip, int limit)
    {
        return await _holidays
            .Find(Builders<Holiday>.Filter.Empty)
            .SortBy(holiday => holiday.Date)
            .Skip(skip)
            .Limit(limit)
            .ToListAsync();
    }

    public Task<long> CountAsync()
    {
        return _holidays.CountDocumentsAsync(Builders<Holiday>.Filter.Empty);
    }

    public async Task<List<Holiday>> ListApplicableAsync(DateOnly date, string? departmentCode)
    {
        var all = await _holidays.Find(Builders<Holiday>.Filter.Empty).ToListAsync();

        return all.Where(holiday => IsApplicable(holiday, date, departmentCode)).ToList();
    }

    public async Task<bool> IsHolidayAsync(DateOnly date, string? departmentCode)
    {
        var holidays = await ListApplicableAsync(date, departmentCode);
        return holidays.Count > 0;
    }

    public Task<Holiday?> FindByIdAsync(string id)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            return Task.FromResult<Holiday?>(null);
        }

        return _holidays.Find(holiday => holiday.Id == id).FirstOrDefaultAsync()!;
    }

    public Task InsertAsync(Holiday holiday)
    {
        return _holidays.InsertOneAsync(holiday);
    }

    public Task UpdateAsync(Holiday holiday)
    {
        holiday.UpdatedAt = DateTime.UtcNow;
        return _holidays.ReplaceOneAsync(existing => existing.Id == holiday.Id, holiday);
    }

    public async Task<bool> DeleteAsync(string id)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            return false;
        }

        var result = await _holidays.DeleteOneAsync(holiday => holiday.Id == id);
        return result.DeletedCount > 0;
    }

    private static bool IsApplicable(Holiday holiday, DateOnly date, string? departmentCode)
    {
        var appliesAll = string.IsNullOrWhiteSpace(holiday.AppliesTo)
            || string.Equals(holiday.AppliesTo, "All", StringComparison.OrdinalIgnoreCase);

        if (!appliesAll
            && !string.Equals(holiday.AppliesTo, departmentCode, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (holiday.RecurringAnnual)
        {
            return holiday.Date.Month == date.Month && holiday.Date.Day == date.Day;
        }

        return holiday.Date.Year == date.Year
            && holiday.Date.Month == date.Month
            && holiday.Date.Day == date.Day;
    }
}
