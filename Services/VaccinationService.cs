using Microsoft.EntityFrameworkCore;
using VeterinerKlinigi.Data;
using VeterinerKlinigi.Models;
using VeterinerKlinigi.Services.Dtos;

namespace VeterinerKlinigi.Services;

public sealed class VaccinationService(
    ApplicationDbContext dbContext,
    ILogger<VaccinationService> logger) : IVaccinationService
{
    private static readonly DateOnly MinVaccinationDate = new(1990, 1, 1);

    private readonly ApplicationDbContext _dbContext = dbContext
        ?? throw new ArgumentNullException(nameof(dbContext));
    private readonly ILogger<VaccinationService> _logger = logger
        ?? throw new ArgumentNullException(nameof(logger));

    public async Task<IReadOnlyList<VaccinationPetOptionDto>> GetAccessiblePetsAsync(
        AppointmentActor actor,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(actor.UserId))
        {
            return [];
        }

        IQueryable<Pet> query = _dbContext.Pets.AsNoTracking();

        if (!actor.IsAdmin)
        {
            if (actor.IsVeterinarian)
            {
                query = query.Where(pet =>
                    pet.OwnerId == actor.UserId ||
                    pet.Appointments.Any(a => a.VeterinarianService.Veterinarian.UserId == actor.UserId));
            }
            else
            {
                query = query.Where(pet => pet.OwnerId == actor.UserId);
            }
        }

        return await query
            .OrderBy(pet => pet.Name)
            .Select(pet => new VaccinationPetOptionDto(pet.Id, pet.Name, pet.Species))
            .ToListAsync(cancellationToken);
    }

    public async Task<ServiceResult<IReadOnlyList<VaccinationRecordDto>>> GetRecordsAsync(
        AppointmentActor actor,
        int? petId = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(actor.UserId))
        {
            return ServiceResult<IReadOnlyList<VaccinationRecordDto>>.Fail(
                ServiceErrorType.Forbidden,
                "Kullanıcı oturumu doğrulanamadı.");
        }

        if (petId.HasValue)
        {
            var accessCheck = await EnsurePetAccessAsync(petId.Value, actor, cancellationToken);
            if (!accessCheck.Succeeded)
            {
                return ServiceResult<IReadOnlyList<VaccinationRecordDto>>.Fail(
                    accessCheck.ErrorType,
                    accessCheck.ErrorMessage!);
            }
        }

        IQueryable<VaccinationRecord> query = _dbContext.VaccinationRecords.AsNoTracking();

        if (petId.HasValue)
        {
            query = query.Where(record => record.PetId == petId.Value);
        }
        else if (!actor.IsAdmin)
        {
            if (actor.IsVeterinarian)
            {
                query = query.Where(record =>
                    record.Pet.OwnerId == actor.UserId ||
                    record.Pet.Appointments.Any(a => a.VeterinarianService.Veterinarian.UserId == actor.UserId));
            }
            else
            {
                query = query.Where(record => record.Pet.OwnerId == actor.UserId);
            }
        }

        var rows = await query
            .OrderByDescending(record => record.AdministeredOn)
            .ThenBy(record => record.VaccineName)
            .Select(record => new
            {
                record.Id,
                record.PetId,
                PetName = record.Pet.Name,
                PetSpecies = record.Pet.Species,
                record.VaccineName,
                record.AdministeredOn,
                record.NextDoseOn
            })
            .ToListAsync(cancellationToken);

        var today = DateOnly.FromDateTime(DateTime.Today);
        var dtos = rows
            .Select(r => ToDto(r.Id, r.PetId, r.PetName, r.PetSpecies, r.VaccineName, r.AdministeredOn, r.NextDoseOn, today))
            .ToList();

        return ServiceResult<IReadOnlyList<VaccinationRecordDto>>.Ok(dtos);
    }

    public async Task<ServiceResult<VaccinationRecordDto>> GetRecordAsync(
        int recordId,
        AppointmentActor actor,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(actor.UserId))
        {
            return ServiceResult<VaccinationRecordDto>.Fail(ServiceErrorType.Forbidden, "Oturum doğrulanamadı.");
        }

        var row = await _dbContext.VaccinationRecords
            .AsNoTracking()
            .Where(record => record.Id == recordId)
            .Select(record => new
            {
                record.Id,
                record.PetId,
                PetName = record.Pet.Name,
                PetSpecies = record.Pet.Species,
                record.VaccineName,
                record.AdministeredOn,
                record.NextDoseOn
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return ServiceResult<VaccinationRecordDto>.Fail(ServiceErrorType.NotFound, "Aşı kaydı bulunamadı.");
        }

        var accessCheck = await EnsurePetAccessAsync(row.PetId, actor, cancellationToken);
        if (!accessCheck.Succeeded)
        {
            return ServiceResult<VaccinationRecordDto>.Fail(accessCheck.ErrorType, accessCheck.ErrorMessage!);
        }

        var today = DateOnly.FromDateTime(DateTime.Today);
        return ServiceResult<VaccinationRecordDto>.Ok(
            ToDto(row.Id, row.PetId, row.PetName, row.PetSpecies, row.VaccineName, row.AdministeredOn, row.NextDoseOn, today));
    }

    public async Task<ServiceResult<int>> CreateRecordAsync(
        VaccinationUpsertRequest request,
        AppointmentActor actor,
        CancellationToken cancellationToken = default)
    {
        var validationError = ValidateRequest(request);
        if (validationError is not null)
        {
            return ServiceResult<int>.Fail(ServiceErrorType.Validation, validationError);
        }

        var accessCheck = await EnsurePetAccessAsync(request.PetId, actor, cancellationToken);
        if (!accessCheck.Succeeded)
        {
            return ServiceResult<int>.Fail(accessCheck.ErrorType, accessCheck.ErrorMessage!);
        }

        var entity = new VaccinationRecord
        {
            PetId = request.PetId,
            VaccineName = request.VaccineName.Trim(),
            AdministeredOn = request.AdministeredOn,
            NextDoseOn = request.NextDoseOn
        };

        try
        {
            _dbContext.VaccinationRecords.Add(entity);
            await _dbContext.SaveChangesAsync(cancellationToken);
            return ServiceResult<int>.Ok(entity.Id);
        }
        catch (DbUpdateException exception)
        {
            _logger.LogError(exception, "Aşı kaydı oluşturulamadı. PetId={PetId}", request.PetId);
            return ServiceResult<int>.Fail(ServiceErrorType.Unexpected, "Aşı kaydı oluşturulamadı.");
        }
    }

    public async Task<ServiceResult> UpdateRecordAsync(
        int recordId,
        VaccinationUpsertRequest request,
        AppointmentActor actor,
        CancellationToken cancellationToken = default)
    {
        var validationError = ValidateRequest(request);
        if (validationError is not null)
        {
            return ServiceResult.Fail(ServiceErrorType.Validation, validationError);
        }

        var entity = await _dbContext.VaccinationRecords
            .FirstOrDefaultAsync(record => record.Id == recordId, cancellationToken);

        if (entity is null)
        {
            return ServiceResult.Fail(ServiceErrorType.NotFound, "Aşı kaydı bulunamadı.");
        }

        var existingAccess = await EnsurePetAccessAsync(entity.PetId, actor, cancellationToken);
        if (!existingAccess.Succeeded)
        {
            return existingAccess;
        }

        if (entity.PetId != request.PetId)
        {
            var targetAccess = await EnsurePetAccessAsync(request.PetId, actor, cancellationToken);
            if (!targetAccess.Succeeded)
            {
                return targetAccess;
            }
        }

        entity.PetId = request.PetId;
        entity.VaccineName = request.VaccineName.Trim();
        entity.AdministeredOn = request.AdministeredOn;
        entity.NextDoseOn = request.NextDoseOn;

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            return ServiceResult.Ok();
        }
        catch (DbUpdateException exception)
        {
            _logger.LogError(exception, "Aşı kaydı güncellenemedi. RecordId={RecordId}", recordId);
            return ServiceResult.Fail(ServiceErrorType.Unexpected, "Aşı kaydı güncellenemedi.");
        }
    }

    public async Task<ServiceResult<int>> DeleteRecordAsync(
        int recordId,
        AppointmentActor actor,
        CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.VaccinationRecords
            .FirstOrDefaultAsync(record => record.Id == recordId, cancellationToken);

        if (entity is null)
        {
            return ServiceResult<int>.Fail(ServiceErrorType.NotFound, "Aşı kaydı bulunamadı.");
        }

        var accessCheck = await EnsurePetAccessAsync(entity.PetId, actor, cancellationToken);
        if (!accessCheck.Succeeded)
        {
            return ServiceResult<int>.Fail(accessCheck.ErrorType, accessCheck.ErrorMessage!);
        }

        var petId = entity.PetId;
        try
        {
            _dbContext.VaccinationRecords.Remove(entity);
            await _dbContext.SaveChangesAsync(cancellationToken);
            return ServiceResult<int>.Ok(petId);
        }
        catch (DbUpdateException exception)
        {
            _logger.LogError(exception, "Aşı kaydı silinemedi. RecordId={RecordId}", recordId);
            return ServiceResult<int>.Fail(ServiceErrorType.Unexpected, "Aşı kaydı silinemedi.");
        }
    }

    public async Task<ServiceResult<PetVaccinationScheduleDto>> GetOwnerPetScheduleByNameAsync(
        string ownerId,
        string petName,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return ServiceResult<PetVaccinationScheduleDto>.Fail(ServiceErrorType.Forbidden, "Oturum doğrulanamadı.");
        }

        var trimmedName = petName?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            return ServiceResult<PetVaccinationScheduleDto>.Fail(ServiceErrorType.Validation, "Evcil hayvan adı zorunludur.");
        }

        var ownerPets = await _dbContext.Pets
            .AsNoTracking()
            .Where(pet => pet.OwnerId == ownerId)
            .Select(pet => new { pet.Id, pet.Name, pet.Species })
            .ToListAsync(cancellationToken);

        var matchedPet = ownerPets.FirstOrDefault(pet =>
            string.Equals(pet.Name, trimmedName, StringComparison.CurrentCultureIgnoreCase));

        if (matchedPet is null)
        {
            return ServiceResult<PetVaccinationScheduleDto>.Fail(
                ServiceErrorType.NotFound,
                $"'{trimmedName}' adına sahip evcil hayvanınız bulunamadı.");
        }

        var records = await _dbContext.VaccinationRecords
            .AsNoTracking()
            .Where(record => record.PetId == matchedPet.Id)
            .OrderByDescending(record => record.AdministeredOn)
            .Select(record => new
            {
                record.Id,
                record.PetId,
                record.VaccineName,
                record.AdministeredOn,
                record.NextDoseOn
            })
            .ToListAsync(cancellationToken);

        var today = DateOnly.FromDateTime(DateTime.Today);
        var dtos = records
            .Select(r => ToDto(r.Id, r.PetId, matchedPet.Name, matchedPet.Species, r.VaccineName, r.AdministeredOn, r.NextDoseOn, today))
            .ToList();

        var upcoming = dtos
            .Where(dto => dto.NextDoseOn.HasValue && dto.NextDoseOn.Value >= today)
            .OrderBy(dto => dto.NextDoseOn)
            .ToList();

        return ServiceResult<PetVaccinationScheduleDto>.Ok(new PetVaccinationScheduleDto(
            matchedPet.Id,
            matchedPet.Name,
            matchedPet.Species,
            dtos,
            upcoming));
    }

    private async Task<ServiceResult> EnsurePetAccessAsync(
        int petId,
        AppointmentActor actor,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(actor.UserId))
        {
            return ServiceResult.Fail(ServiceErrorType.Forbidden, "Oturum doğrulanamadı.");
        }

        var pet = await _dbContext.Pets
            .AsNoTracking()
            .Where(p => p.Id == petId)
            .Select(p => new { p.Id, p.OwnerId })
            .FirstOrDefaultAsync(cancellationToken);

        if (pet is null)
        {
            return ServiceResult.Fail(ServiceErrorType.NotFound, "Evcil hayvan kaydı bulunamadı.");
        }

        if (actor.IsAdmin || string.Equals(pet.OwnerId, actor.UserId, StringComparison.Ordinal))
        {
            return ServiceResult.Ok();
        }

        if (actor.IsVeterinarian)
        {
            var hasRelationship = await _dbContext.Appointments
                .AsNoTracking()
                .AnyAsync(a => a.PetId == petId && a.VeterinarianService.Veterinarian.UserId == actor.UserId, cancellationToken);

            if (hasRelationship)
            {
                return ServiceResult.Ok();
            }
        }

        return ServiceResult.Fail(
            ServiceErrorType.Forbidden,
            "Bu evcil hayvanın aşı kayıtlarına erişim yetkiniz yok.");
    }

    private static string? ValidateRequest(VaccinationUpsertRequest request)
    {
        var name = request.VaccineName?.Trim() ?? string.Empty;
        var today = DateOnly.FromDateTime(DateTime.Today);

        if (request.PetId <= 0)
        {
            return "Geçerli bir evcil hayvan seçiniz.";
        }

        if (string.IsNullOrWhiteSpace(name) || name.Length > 120)
        {
            return "Aşı adı zorunludur ve en fazla 120 karakter olabilir.";
        }

        if (request.AdministeredOn < MinVaccinationDate || request.AdministeredOn > today)
        {
            return "Yapıldığı tarih 01.01.1990 ile bugün arasında olmalıdır.";
        }

        if (request.NextDoseOn.HasValue && request.NextDoseOn.Value < request.AdministeredOn)
        {
            return "Sonraki doz tarihi aşının yapıldığı tarihten önce olamaz.";
        }

        return null;
    }

    private static VaccinationRecordDto ToDto(
        int id,
        int petId,
        string petName,
        string petSpecies,
        string vaccineName,
        DateOnly administeredOn,
        DateOnly? nextDoseOn,
        DateOnly today)
    {
        var isUpcoming = nextDoseOn.HasValue && nextDoseOn.Value >= today;
        var isOverdue = nextDoseOn.HasValue && nextDoseOn.Value < today;
        return new VaccinationRecordDto(
            id,
            petId,
            petName,
            petSpecies,
            vaccineName,
            administeredOn,
            nextDoseOn,
            isUpcoming,
            isOverdue);
    }
}