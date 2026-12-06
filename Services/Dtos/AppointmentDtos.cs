using VeterinerKlinigi.Models;

namespace VeterinerKlinigi.Services.Dtos;

public sealed record AppointmentListItemDto(
    int Id,
    int PetId,
    string PetName,
    string PetSpecies,
    string OwnerEmail,
    int ClinicId,
    string ClinicName,
    int VeterinarianId,
    string VeterinarianName,
    int ClinicServiceId,
    string ServiceName,
    DateTime StartsAtUtc,
    int DurationMinutes,
    decimal Fee,
    AppointmentStatus Status,
    bool HasExaminationNote);

public sealed record ExaminationNoteDto(
    int AppointmentId,
    string Notes,
    DateTime RecordedAtUtc);

public sealed record AppointmentDetailDto(
    int Id,
    int PetId,
    string PetName,
    string PetSpecies,
    string PetBreed,
    string OwnerEmail,
    int ClinicId,
    string ClinicName,
    int VeterinarianId,
    string VeterinarianName,
    int ClinicServiceId,
    string ServiceName,
    DateTime StartsAtUtc,
    int DurationMinutes,
    decimal Fee,
    AppointmentStatus Status,
    ExaminationNoteDto? ExaminationNote);

public sealed record AppointmentBookableServiceDto(
    int Id,
    int ClinicId,
    string ClinicName,
    string Name,
    int DurationMinutes,
    decimal Fee);

public sealed record AppointmentBookableVetDto(
    int VeterinarianId,
    int ClinicId,
    string ClinicName,
    string FullName,
    IReadOnlyList<int> ServiceIds);

public sealed record AppointmentBookingOptionsDto(
    IReadOnlyList<PetListItemDto> Pets,
    IReadOnlyList<AppointmentBookableServiceDto> Services,
    IReadOnlyList<AppointmentBookableVetDto> Veterinarians);

public sealed record AvailableTimeSlotDto(
    int VeterinarianId,
    string VeterinarianName,
    int ClinicId,
    string ClinicName,
    DateOnly Date,
    TimeOnly StartsAt,
    TimeOnly EndsAt);

public sealed record AppointmentUpsertRequest(
    int PetId,
    int VeterinarianId,
    int ClinicServiceId,
    DateOnly Date,
    TimeOnly StartTime);

public sealed record AppointmentActor(
    string UserId,
    bool IsAdmin,
    bool IsVeterinarian);