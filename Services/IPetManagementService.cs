using VeterinerKlinigi.Services.Dtos;

namespace VeterinerKlinigi.Services;

public interface IPetManagementService
{
    Task<IReadOnlyList<PetListItemDto>> GetOwnerPetsAsync(string ownerId, CancellationToken cancellationToken = default);
    Task<ServiceResult<PetDetailDto>> GetOwnerPetDetailAsync(int petId, string ownerId, CancellationToken cancellationToken = default);
    Task<ServiceResult<int>> CreatePetAsync(string ownerId, PetUpsertRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult> UpdatePetAsync(int petId, string ownerId, PetUpsertRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult> DeletePetAsync(int petId, string ownerId, CancellationToken cancellationToken = default);
}