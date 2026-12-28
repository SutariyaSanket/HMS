using System.ComponentModel.DataAnnotations;

namespace Hms.Api.Dtos;

public sealed record EmergencySubmission(
    Guid RequestKey, [StringLength(20)] string? Callback, [StringLength(240)] string? Reason,
    string? Source, string? PatientId, bool HandedOff = false);

public sealed record EmergencyUpdate(string Action, string? PatientId, string? DoctorId);
public sealed record EmergencyLookup([Required, StringLength(120, MinimumLength = 2)] string Search);
public sealed record EmergencyArrival(string Id, DateTime StartTime, string Status, int TokenNumber);
public sealed record EmergencyDto(
    string Id, string Reference, DateTime SubmittedAt, string Source, string Status,
    bool Acknowledged, bool Contacted, bool HandedOff, string? PatientName, string? Uhid,
    string? Callback, string? Reason, EmergencyArrival? Arrival);
