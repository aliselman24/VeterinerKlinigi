using Microsoft.EntityFrameworkCore;
using VeterinerKlinigi.Data;
using VeterinerKlinigi.Models;
using VeterinerKlinigi.Services.Dtos;

namespace VeterinerKlinigi.Services;

public sealed class PetManagementService(
    ApplicationDbContext dbContext,
    ILogger<PetManagementService> logger) : IPetManagementService
{
    private static readonly DateOnly MinBirthDate = new(1950, 1, 1);

    private readonly ApplicationDbContext _dbContext = dbContext
        ?? throw new ArgumentNullException(nameof(dbContext));
    private readonly ILogger<PetManagementService> _logger = logger
        ?? throw new ArgumentNullException(nameof(logger));

    public async Task<IReadOnlyList<PetListItemDto>> GetOwnerPetsAsync(
        string ownerId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return [];
        }

        return await _dbContext.Pets
            .AsNoTracking()
            .Where(pet => pet.OwnerId == ownerId)
            .OrderBy(pet => pet.Name)
            .Select(pet => new PetListItemDto(
                pet.Id,
                pet.Name,
                pet.Species,
                pet.Breed,
                pet.BirthDate,
                pet.WeightKg,
                pet.VaccinationRecords.Count,
                pet.Appointments.Count))
            .ToListAsync(cancellationToken);
    }

    public async Task<ServiceResult<PetDetailDto>> GetOwnerPetDetailAsync(
        int petId,
        string ownerId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return ServiceResult<PetDetailDto>.Fail(ServiceErrorType.Forbidden, "Kullanıcı oturumu doğrulanamadı.");
        }

        var pet = await _dbContext.Pets
            .AsNoTracking()
            .Where(item => item.Id == petId)
            .Select(item => new
            {
                item.Id,
                item.OwnerId,
                item.Name,
                item.Species,
                item.Breed,
                item.BirthDate,
                item.WeightKg,
                VaccinationCount = item.VaccinationRecords.Count,
                AppointmentCount = item.Appointments.Count
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (pet is null)
        {
            return ServiceResult<PetDetailDto>.Fail(ServiceErrorType.NotFound, "Evcil hayvan kaydı bulunamadı.");
        }

        if (!string.Equals(pet.OwnerId, ownerId, StringComparison.Ordinal))
        {
            return ServiceResult<PetDetailDto>.Fail(
                ServiceErrorType.Forbidden,
                "Bu evcil hayvan kaydına erişim yetkiniz yok.");
        }

        return ServiceResult<PetDetailDto>.Ok(new PetDetailDto(
            pet.Id,
            pet.Name,
            pet.Species,
            pet.Breed,
            pet.BirthDate,
            pet.WeightKg,
            pet.VaccinationCount,
            pet.AppointmentCount));
    }

    public async Task<ServiceResult<int>> CreatePetAsync(
        string ownerId,
        PetUpsertRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return ServiceResult<int>.Fail(ServiceErrorType.Forbidden, "Kullanıcı oturumu doğrulanamadı.");
        }

        var validationError = ValidatePet(request);
        if (validationError is not null)
        {
            return ServiceResult<int>.Fail(ServiceErrorType.Validation, validationError);
        }

        var ownerExists = await _dbContext.Users
            .AsNoTracking()
            .AnyAsync(user => user.Id == ownerId, cancellationToken);
        if (!ownerExists)
        {
            return ServiceResult<int>.Fail(ServiceErrorType.Forbidden, "Kullanıcı kaydı bulunamadı.");
        }

        var entity = new Pet
        {
            OwnerId = ownerId,
            Name = request.Name.Trim(),
            Species = request.Species.Trim(),
            Breed = request.Breed.Trim(),
            BirthDate = request.BirthDate,
            WeightKg = decimal.Round(request.WeightKg, 3, MidpointRounding.AwayFromZero)
        };

        try
        {
            _dbContext.Pets.Add(entity);
            await _dbContext.SaveChangesAsync(cancellationToken);
            return ServiceResult<int>.Ok(entity.Id);
        }
        catch (DbUpdateException exception)
        {
            _logger.LogError(exception, "Evcil hayvan kaydedilirken hata oluştu. OwnerId={OwnerId}", ownerId);
            return ServiceResult<int>.Fail(ServiceErrorType.Unexpected, "Evcil hayvan kaydı oluşturulamadı.");
        }
    }

    public async Task<ServiceResult> UpdatePetAsync(
        int petId,
        string ownerId,
        PetUpsertRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return ServiceResult.Fail(ServiceErrorType.Forbidden, "Kullanıcı oturumu doğrulanamadı.");
        }

        var validationError = ValidatePet(request);
        if (validationError is not null)
        {
            return ServiceResult.Fail(ServiceErrorType.Validation, validationError);
        }

        var entity = await _dbContext.Pets.FirstOrDefaultAsync(pet => pet.Id == petId, cancellationToken);
        if (entity is null)
        {
            return ServiceResult.Fail(ServiceErrorType.NotFound, "Evcil hayvan kaydı bulunamadı.");
        }

        if (!string.Equals(entity.OwnerId, ownerId, StringComparison.Ordinal))
        {
            return ServiceResult.Fail(ServiceErrorType.Forbidden, "Bu evcil hayvan kaydını düzenleme yetkiniz yok.");
        }

        entity.Name = request.Name.Trim();
        entity.Species = request.Species.Trim();
        entity.Breed = request.Breed.Trim();
        entity.BirthDate = request.BirthDate;
        entity.WeightKg = decimal.Round(request.WeightKg, 3, MidpointRounding.AwayFromZero);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            return ServiceResult.Ok();
        }
        catch (DbUpdateException exception)
        {
            _logger.LogError(exception, "Evcil hayvan güncellenirken hata oluştu. PetId={PetId}", petId);
            return ServiceResult.Fail(ServiceErrorType.Unexpected, "Evcil hayvan bilgileri güncellenemedi.");
        }
    }

    public async Task<ServiceResult> DeletePetAsync(
        int petId,
        string ownerId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return ServiceResult.Fail(ServiceErrorType.Forbidden, "Kullanıcı oturumu doğrulanamadı.");
        }

        var entity = await _dbContext.Pets.FirstOrDefaultAsync(pet => pet.Id == petId, cancellationToken);
        if (entity is null)
        {
            return ServiceResult.Fail(ServiceErrorType.NotFound, "Evcil hayvan kaydı bulunamadı.");
        }

        if (!string.Equals(entity.OwnerId, ownerId, StringComparison.Ordinal))
        {
            return ServiceResult.Fail(ServiceErrorType.Forbidden, "Bu evcil hayvan kaydını silme yetkiniz yok.");
        }

        var hasAppointments = await _dbContext.Appointments
            .AsNoTracking()
            .AnyAsync(appointment => appointment.PetId == petId, cancellationToken);
        if (hasAppointments)
        {
            return ServiceResult.Fail(
                ServiceErrorType.Conflict,
                "Bu evcil hayvana ait randevu kayıtları bulunduğu için silinemez.");
        }

        var hasVaccinations = await _dbContext.VaccinationRecords
            .AsNoTracking()
            .AnyAsync(record => record.PetId == petId, cancellationToken);
        if (hasVaccinations)
        {
            return ServiceResult.Fail(
                ServiceErrorType.Conflict,
                "Bu evcil hayvana ait aşı kayıtları bulunduğu için önce aşı kayıtlarını kaldırmalısınız.");
        }

        try
        {
            _dbContext.Pets.Remove(entity);
            await _dbContext.SaveChangesAsync(cancellationToken);
            return ServiceResult.Ok();
        }
        catch (DbUpdateException exception)
        {
            _logger.LogError(exception, "Evcil hayvan silinirken hata oluştu. PetId={PetId}", petId);
            return ServiceResult.Fail(ServiceErrorType.Conflict, "Bağlı kayıtlar nedeniyle evcil hayvan silinemedi.");
        }
    }

    private static string? ValidatePet(PetUpsertRequest request)
    {
        var name = request.Name?.Trim() ?? string.Empty;
        var species = request.Species?.Trim() ?? string.Empty;
        var breed = request.Breed?.Trim() ?? string.Empty;
        var today = DateOnly.FromDateTime(DateTime.Today);

        if (string.IsNullOrWhiteSpace(name) || name.Length > 80)
        {
            return "Evcil hayvan adı zorunludur ve en fazla 80 karakter olabilir.";
        }

        if (string.IsNullOrWhiteSpace(species) || species.Length > 80)
        {
            return "Tür bilgisi zorunludur ve en fazla 80 karakter olabilir.";
        }

        if (string.IsNullOrWhiteSpace(breed) || breed.Length > 80)
        {
            return "Irk bilgisi zorunludur ve en fazla 80 karakter olabilir.";
        }

        if (request.BirthDate < MinBirthDate || request.BirthDate > today)
        {
            return "Doğum tarihi 01.01.1950 ile bugün arasında olmalıdır.";
        }

        if (request.WeightKg is <= 0m or > 99999.999m)
        {
            return "Kilo 0,001 ile 99.999,999 kg arasında olmalıdır.";
        }

        return null;
    }
}