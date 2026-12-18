using Hms.Api.Models;

namespace Hms.Api.Services;

public interface IPrescriptionRepository
{
    Task<List<Prescription>> ListByPatientAsync(string patientId, int skip, int limit);

    Task<long> CountByPatientAsync(string patientId);

    Task InsertAsync(Prescription prescription);
}
