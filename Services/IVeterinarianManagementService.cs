using VeterinerKlinigi.Services.Dtos;

namespace VeterinerKlinigi.Services;

public interface IVeterinarianManagementService
{
    Task<IReadOnlyList<VeterinarianListItemDto>> GetVeterinariansAsync(int? clinicId = null, CancellationToken cancellationToken = default);
    Task<VeterinarianDetailDto?> GetVeterinarianDetailAsync(int id, CancellationToken cancellationToken = default);
    Task<ServiceResult<int>> CreateVeterinarianAsync(VeterinarianCreateRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult> UpdateVeterinarianAsync(int id, VeterinarianUpdateRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult> DeleteVeterinarianAsync(int id, CancellationToken cancellationToken = default);

    Task<VeterinarianAvailabilityDto?> GetAvailabilityAsync(int id, CancellationToken cancellationToken = default);
    Task<ServiceResult<int>> CreateAvailabilityAsync(VeterinarianAvailabilityUpsertRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult> UpdateAvailabilityAsync(int id, VeterinarianAvailabilityUpsertRequest request, CancellationToken cancellationToken = default);
    Task<ServiceResult<int>> DeleteAvailabilityAsync(int id, CancellationToken cancellationToken = default);
}