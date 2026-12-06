using VeterinerKlinigi.Services.Dtos;

namespace VeterinerKlinigi.Services;

public interface IVaccinationService
{
    Task<IReadOnlyList<VaccinationPetOptionDto>> GetAccessiblePetsAsync(
        AppointmentActor actor,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<IReadOnlyList<VaccinationRecordDto>>> GetRecordsAsync(
        AppointmentActor actor,
        int? petId = null,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<VaccinationRecordDto>> GetRecordAsync(
        int recordId,
        AppointmentActor actor,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<int>> CreateRecordAsync(
        VaccinationUpsertRequest request,
        AppointmentActor actor,
        CancellationToken cancellationToken = default);

    Task<ServiceResult> UpdateRecordAsync(
        int recordId,
        VaccinationUpsertRequest request,
        AppointmentActor actor,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<int>> DeleteRecordAsync(
        int recordId,
        AppointmentActor actor,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PetVaccinationScheduleDto>> GetOwnerPetScheduleByNameAsync(
        string ownerId,
        string petName,
        CancellationToken cancellationToken = default);
}