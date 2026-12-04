namespace VeterinerKlinigi.Services.Dtos;

public sealed record VeterinarianListItemDto(
    int Id,
    int ClinicId,
    string ClinicName,
    string FullName,
    string Email,
    IReadOnlyList<string> Specialties,
    int ServiceCount,
    int UpcomingAvailabilityCount);

public sealed record VeterinarianAvailabilityDto(
    int Id,
    int VeterinarianId,
    string VeterinarianName,
    int ClinicId,
    string ClinicName,
    DateOnly Date,
    TimeOnly StartsAt,
    TimeOnly EndsAt);

public sealed record VeterinarianDetailDto(
    int Id,
    int ClinicId,
    string ClinicName,
    string FullName,
    string Email,
    IReadOnlyList<int> SpecialtyIds,
    IReadOnlyList<string> SpecialtyNames,
    IReadOnlyList<int> ServiceIds,
    IReadOnlyList<ClinicServiceItemDto> AssignedServices,
    IReadOnlyList<VeterinarianAvailabilityDto> Availabilities,
    IReadOnlyList<ClinicWorkingHourDto> ClinicWorkingHours,
    int AppointmentCount);

public sealed record VeterinarianCreateRequest(
    int ClinicId,
    string FullName,
    string Email,
    string Password,
    IReadOnlyCollection<int> SpecialtyIds,
    IReadOnlyCollection<int> ServiceIds);

public sealed record VeterinarianUpdateRequest(
    string FullName,
    IReadOnlyCollection<int> SpecialtyIds,
    IReadOnlyCollection<int> ServiceIds);

public sealed record VeterinarianAvailabilityUpsertRequest(
    int VeterinarianId,
    DateOnly Date,
    TimeOnly StartsAt,
    TimeOnly EndsAt);