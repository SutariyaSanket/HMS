namespace Hms.Api.Models;

public static class CollectionNames
{
    public const string Users = "users";
    public const string Patients = "patients";
    public const string Departments = "departments";
    public const string Doctors = "doctors";
    public const string EmergencyRequests = "emergencyRequests";
    public const string Appointments = "appointments";
    public const string MedicalRecords = "medicalRecords";
    public const string Prescriptions = "prescriptions";
    public const string Invoices = "invoices";
    public const string DoctorSchedules = "doctorSchedules";
    public const string DoctorLeaves = "doctorLeaves";
    public const string Holidays = "holidays";
    public const string SeedState = "seedState";
}

public static class Roles
{
    public const string Admin = "Admin";
    public const string Doctor = "Doctor";
    public const string Receptionist = "Receptionist";
    public const string Nurse = "Nurse";
    public const string Patient = "Patient";
    public const string Pharmacist = "Pharmacist";
    public const string LabTechnician = "LabTechnician";
    public const string All = Admin + "," + Doctor + "," + Receptionist + "," + Nurse + "," + Patient + "," + Pharmacist + "," + LabTechnician;
}

public static class AppointmentStatuses
{
    public const string Scheduled = "Scheduled";
    public const string CheckedIn = "CheckedIn";
    public const string InConsultation = "InConsultation";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";
    public const string NoShow = "NoShow";
    public const string Rescheduled = "Rescheduled";
}

public static class AppointmentTypes
{
    public const string Online = "Online";
    public const string Phone = "Phone";
    public const string WalkIn = "WalkIn";
    public const string FollowUp = "FollowUp";
    public const string Emergency = "Emergency";
}

public static class PaymentStatuses
{
    public const string Pending = "Pending";
    public const string Paid = "Paid";
    public const string Refunded = "Refunded";
}

public static class PaymentModes
{
    public const string Cash = "Cash";
    public const string Upi = "UPI";
    public const string Card = "Card";
    public const string Insurance = "Insurance";
}

public static class AppointmentActiveStatuses
{
    public static readonly string[] All =
    {
        AppointmentStatuses.Scheduled,
        AppointmentStatuses.CheckedIn,
        AppointmentStatuses.InConsultation,
        AppointmentStatuses.Completed,
        AppointmentStatuses.NoShow
    };
}

public static class InvoiceStatuses
{
    public const string Unpaid = "Unpaid";
    public const string Paid = "Paid";
    public const string Cancelled = "Cancelled";
}

public static class PaymentMethods
{
    public const string Cash = "Cash";
    public const string Card = "Card";
    public const string Upi = "UPI";
}
