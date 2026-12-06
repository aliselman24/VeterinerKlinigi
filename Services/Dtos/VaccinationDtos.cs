namespace VeterinerKlinigi.Services.Dtos;

public sealed record VaccinationRecordDto(
    int Id,
    int PetId,
    string PetName,
    string PetSpecies,
    string VaccineName,
    DateOnly AdministeredOn,
    DateOnly? NextDoseOn,
    bool IsUpcoming,
    bool IsOverdue);

public sealed record VaccinationPetOptionDto(
    int Id,
    string Name,
    string Species);

public sealed record VaccinationUpsertRequest(
    int PetId,
    string VaccineName,
    DateOnly AdministeredOn,
    DateOnly? NextDoseOn);

public sealed record PetVaccinationScheduleDto(
    int PetId,
    string PetName,
    string Species,
    IReadOnlyList<VaccinationRecordDto> PastVaccinations,
    IReadOnlyList<VaccinationRecordDto> UpcomingDoses);