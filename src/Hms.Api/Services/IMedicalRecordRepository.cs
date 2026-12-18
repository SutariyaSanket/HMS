using Hms.Api.Models;

namespace Hms.Api.Services;

public interface IMedicalRecordRepository
{
    Task<MedicalRecord?> FindByIdAsync(string id);

    Task<List<MedicalRecord>> ListByPatientAsync(string patientId, int skip, int limit);

    Task<long> CountByPatientAsync(string patientId);

    Task<bool> ExistsByAppointmentIdAsync(string appointmentId);

    Task InsertAsync(MedicalRecord record);
}
