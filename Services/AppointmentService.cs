using Microsoft.EntityFrameworkCore;
using VeterinerKlinigi.Data;
using VeterinerKlinigi.Models;
using VeterinerKlinigi.Services.Dtos;

namespace VeterinerKlinigi.Services;

public sealed class AppointmentService(
    ApplicationDbContext dbContext,
    ILogger<AppointmentService> logger) : IAppointmentService
{
    private const int SlotStepMinutes = 15;

    private readonly ApplicationDbContext _dbContext = dbContext
        ?? throw new ArgumentNullException(nameof(dbContext));
    private readonly ILogger<AppointmentService> _logger = logger
        ?? throw new ArgumentNullException(nameof(logger));

    public async Task<AppointmentBookingOptionsDto> GetBookingOptionsAsync(
        string ownerId,
        CancellationToken cancellationToken = default)
    {
        var pets = await _dbContext.Pets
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

        var services = await _dbContext.ClinicServices
            .AsNoTracking()
            .Where(service => service.VeterinarianServices.Any())
            .OrderBy(service => service.Clinic.Name)
            .ThenBy(service => service.Name)
            .Select(service => new AppointmentBookableServiceDto(
                service.Id,
                service.ClinicId,
                service.Clinic.Name,
                service.Name,
                service.DurationMinutes,
                service.Fee))
            .ToListAsync(cancellationToken);

        var vets = await _dbContext.Veterinarians
            .AsNoTracking()
            .Where(vet => vet.VeterinarianServices.Any())
            .OrderBy(vet => vet.Clinic.Name)
            .ThenBy(vet => vet.FullName)
            .Select(vet => new
            {
                vet.Id,
                vet.ClinicId,
                ClinicName = vet.Clinic.Name,
                vet.FullName,
                ServiceIds = vet.VeterinarianServices.Select(link => link.ClinicServiceId).ToList()
            })
            .ToListAsync(cancellationToken);

        var bookableVets = vets
            .Select(vet => new AppointmentBookableVetDto(
                vet.Id,
                vet.ClinicId,
                vet.ClinicName,
                vet.FullName,
                vet.ServiceIds))
            .ToList();

        return new AppointmentBookingOptionsDto(pets, services, bookableVets);
    }

    public async Task<IReadOnlyList<AvailableTimeSlotDto>> GetAvailableSlotsAsync(
        int clinicServiceId,
        DateOnly date,
        int? veterinarianId = null,
        int? excludeAppointmentId = null,
        CancellationToken cancellationToken = default)
    {
        var service = await _dbContext.ClinicServices
            .AsNoTracking()
            .Where(s => s.Id == clinicServiceId)
            .Select(s => new { s.Id, s.ClinicId, s.DurationMinutes })
            .FirstOrDefaultAsync(cancellationToken);

        if (service is null)
        {
            return [];
        }

        var vetQuery = _dbContext.VeterinarianServices
            .AsNoTracking()
            .Where(link => link.ClinicServiceId == clinicServiceId);

        if (veterinarianId.HasValue)
        {
            vetQuery = vetQuery.Where(link => link.VeterinarianId == veterinarianId.Value);
        }

        var eligibleVets = await vetQuery
            .Select(link => new
            {
                link.VeterinarianId,
                link.Veterinarian.FullName,
                link.ClinicId,
                ClinicName = link.Veterinarian.Clinic.Name
            })
            .Distinct()
            .OrderBy(item => item.FullName)
            .ToListAsync(cancellationToken);

        if (eligibleVets.Count == 0)
        {
            return [];
        }

        var vetIds = eligibleVets.Select(item => item.VeterinarianId).ToList();

        var availabilities = await _dbContext.VeterinarianAvailabilities
            .AsNoTracking()
            .Where(slot => vetIds.Contains(slot.VeterinarianId) && slot.Date == date)
            .Select(slot => new { slot.VeterinarianId, slot.StartsAt, slot.EndsAt })
            .ToListAsync(cancellationToken);

        if (availabilities.Count == 0)
        {
            return [];
        }

        var activeAppointments = await _dbContext.Appointments
            .AsNoTracking()
            .Where(a => vetIds.Contains(a.VeterinarianId) &&
                        (a.Status == AppointmentStatus.Pending || a.Status == AppointmentStatus.Approved))
            .Select(a => new { a.Id, a.VeterinarianId, a.StartsAtUtc, a.DurationMinutes })
            .ToListAsync(cancellationToken);

        var nowUtc = DateTime.UtcNow;
        var results = new List<AvailableTimeSlotDto>();

        foreach (var vet in eligibleVets)
        {
            var vetSlots = availabilities
                .Where(slot => slot.VeterinarianId == vet.VeterinarianId)
                .OrderBy(slot => slot.StartsAt)
                .ToList();

            var vetAppointments = activeAppointments
                .Where(a => a.VeterinarianId == vet.VeterinarianId &&
                            (!excludeAppointmentId.HasValue || a.Id != excludeAppointmentId.Value))
                .Select(a => (StartUtc: a.StartsAtUtc, EndUtc: a.StartsAtUtc.AddMinutes(a.DurationMinutes)))
                .ToList();

            foreach (var slot in vetSlots)
            {
                var cursor = DateTime.SpecifyKind(date.ToDateTime(slot.StartsAt), DateTimeKind.Local);
                var slotEndLocal = DateTime.SpecifyKind(date.ToDateTime(slot.EndsAt), DateTimeKind.Local);

                while (cursor.AddMinutes(service.DurationMinutes) <= slotEndLocal)
                {
                    var candidateEndLocal = cursor.AddMinutes(service.DurationMinutes);
                    var candidateStartUtc = cursor.ToUniversalTime();
                    var candidateEndUtc = candidateEndLocal.ToUniversalTime();

                    if (candidateStartUtc >= nowUtc)
                    {
                        var hasConflict = vetAppointments.Any(existing =>
                            existing.StartUtc < candidateEndUtc && candidateStartUtc < existing.EndUtc);

                        if (!hasConflict)
                        {
                            results.Add(new AvailableTimeSlotDto(
                                vet.VeterinarianId,
                                vet.FullName,
                                vet.ClinicId,
                                vet.ClinicName,
                                date,
                                TimeOnly.FromDateTime(cursor),
                                TimeOnly.FromDateTime(candidateEndLocal)));
                        }
                    }

                    cursor = cursor.AddMinutes(SlotStepMinutes);
                }
            }
        }

        return results
            .OrderBy(slot => slot.StartsAt)
            .ThenBy(slot => slot.VeterinarianName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public async Task<IReadOnlyList<AppointmentListItemDto>> GetMemberAppointmentsAsync(
        string ownerId,
        AppointmentStatus? status = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return [];
        }

        var query = _dbContext.Appointments
            .AsNoTracking()
            .Where(a => a.Pet.OwnerId == ownerId);

        if (status.HasValue)
        {
            query = query.Where(a => a.Status == status.Value);
        }

        return await ProjectListItemsAsync(query, cancellationToken);
    }

    public async Task<IReadOnlyList<AppointmentListItemDto>> GetVeterinarianAppointmentsAsync(
        string veterinarianUserId,
        AppointmentStatus? status = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(veterinarianUserId))
        {
            return [];
        }

        var query = _dbContext.Appointments
            .AsNoTracking()
            .Where(a => a.VeterinarianService.Veterinarian.UserId == veterinarianUserId);

        if (status.HasValue)
        {
            query = query.Where(a => a.Status == status.Value);
        }

        return await ProjectListItemsAsync(query, cancellationToken);
    }

    public async Task<IReadOnlyList<AppointmentListItemDto>> GetAdminAppointmentsAsync(
        AppointmentStatus? status = null,
        int? clinicId = null,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Appointments.AsNoTracking();

        if (status.HasValue)
        {
            query = query.Where(a => a.Status == status.Value);
        }

        if (clinicId.HasValue)
        {
            query = query.Where(a => a.VeterinarianService.ClinicId == clinicId.Value);
        }

        return await ProjectListItemsAsync(query, cancellationToken);
    }

    public async Task<ServiceResult<AppointmentDetailDto>> GetAppointmentDetailAsync(
        int appointmentId,
        AppointmentActor actor,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(actor.UserId))
        {
            return ServiceResult<AppointmentDetailDto>.Fail(ServiceErrorType.Forbidden, "Oturum doğrulanamadı.");
        }

        var row = await _dbContext.Appointments
            .AsNoTracking()
            .Where(a => a.Id == appointmentId)
            .Select(a => new
            {
                a.Id,
                a.PetId,
                PetName = a.Pet.Name,
                PetSpecies = a.Pet.Species,
                PetBreed = a.Pet.Breed,
                OwnerId = a.Pet.OwnerId,
                OwnerEmail = a.Pet.Owner.Email ?? a.Pet.Owner.UserName ?? string.Empty,
                ClinicId = a.VeterinarianService.ClinicId,
                ClinicName = a.VeterinarianService.Veterinarian.Clinic.Name,
                a.VeterinarianId,
                VeterinarianName = a.VeterinarianService.Veterinarian.FullName,
                VeterinarianUserId = a.VeterinarianService.Veterinarian.UserId,
                a.ClinicServiceId,
                ServiceName = a.VeterinarianService.ClinicService.Name,
                a.StartsAtUtc,
                a.DurationMinutes,
                a.Fee,
                a.Status,
                Note = a.ExaminationNote == null
                    ? null
                    : new ExaminationNoteDto(
                        a.ExaminationNote.AppointmentId,
                        a.ExaminationNote.Notes,
                        a.ExaminationNote.RecordedAtUtc)
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return ServiceResult<AppointmentDetailDto>.Fail(ServiceErrorType.NotFound, "Randevu kaydı bulunamadı.");
        }

        var canAccess = actor.IsAdmin
            || string.Equals(row.OwnerId, actor.UserId, StringComparison.Ordinal)
            || (actor.IsVeterinarian && string.Equals(row.VeterinarianUserId, actor.UserId, StringComparison.Ordinal));

        if (!canAccess)
        {
            return ServiceResult<AppointmentDetailDto>.Fail(
                ServiceErrorType.Forbidden,
                "Bu randevu kaydını görüntüleme yetkiniz yok.");
        }

        return ServiceResult<AppointmentDetailDto>.Ok(new AppointmentDetailDto(
            row.Id,
            row.PetId,
            row.PetName,
            row.PetSpecies,
            row.PetBreed,
            row.OwnerEmail,
            row.ClinicId,
            row.ClinicName,
            row.VeterinarianId,
            row.VeterinarianName,
            row.ClinicServiceId,
            row.ServiceName,
            row.StartsAtUtc,
            row.DurationMinutes,
            row.Fee,
            row.Status,
            row.Note));
    }

    public async Task<ServiceResult<int>> CreateAppointmentAsync(
        string ownerId,
        AppointmentUpsertRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return ServiceResult<int>.Fail(ServiceErrorType.Forbidden, "Kullanıcı oturumu doğrulanamadı.");
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        var validation = await ValidateBookingRequestAsync(ownerId, request, excludeAppointmentId: null, cancellationToken);
        if (!validation.Succeeded)
        {
            return ServiceResult<int>.Fail(validation.ErrorType, validation.ErrorMessage!);
        }

        var validated = validation.Value!;
        var entity = new Appointment
        {
            PetId = request.PetId,
            VeterinarianId = request.VeterinarianId,
            ClinicServiceId = request.ClinicServiceId,
            StartsAtUtc = validated.StartsAtUtc,
            DurationMinutes = validated.DurationMinutes,
            Fee = validated.Fee,
            Status = AppointmentStatus.Pending
        };

        try
        {
            _dbContext.Appointments.Add(entity);
            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ServiceResult<int>.Ok(entity.Id);
        }
        catch (DbUpdateException exception)
        {
            _logger.LogError(exception, "Randevu oluşturulurken hata oluştu. OwnerId={OwnerId}", ownerId);
            return ServiceResult<int>.Fail(ServiceErrorType.Unexpected, "Randevu kaydedilemedi.");
        }
    }

    public async Task<ServiceResult> UpdateMemberAppointmentAsync(
        int appointmentId,
        string ownerId,
        AppointmentUpsertRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return ServiceResult.Fail(ServiceErrorType.Forbidden, "Kullanıcı oturumu doğrulanamadı.");
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        var entity = await _dbContext.Appointments
            .Include(a => a.Pet)
            .FirstOrDefaultAsync(a => a.Id == appointmentId, cancellationToken);

        if (entity is null)
        {
            return ServiceResult.Fail(ServiceErrorType.NotFound, "Randevu kaydı bulunamadı.");
        }

        if (!string.Equals(entity.Pet.OwnerId, ownerId, StringComparison.Ordinal))
        {
            return ServiceResult.Fail(ServiceErrorType.Forbidden, "Bu randevuyu düzenleme yetkiniz yok.");
        }

        if (entity.Status != AppointmentStatus.Pending)
        {
            return ServiceResult.Fail(
                ServiceErrorType.Conflict,
                "Yalnızca 'Bekliyor' durumundaki randevular düzenlenebilir.");
        }

        var validation = await ValidateBookingRequestAsync(ownerId, request, excludeAppointmentId: appointmentId, cancellationToken);
        if (!validation.Succeeded)
        {
            return ServiceResult.Fail(validation.ErrorType, validation.ErrorMessage!);
        }

        var validated = validation.Value!;
        entity.PetId = request.PetId;
        entity.VeterinarianId = request.VeterinarianId;
        entity.ClinicServiceId = request.ClinicServiceId;
        entity.StartsAtUtc = validated.StartsAtUtc;
        entity.DurationMinutes = validated.DurationMinutes;
        entity.Fee = validated.Fee;

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return ServiceResult.Ok();
        }
        catch (DbUpdateException exception)
        {
            _logger.LogError(exception, "Randevu güncellenirken hata oluştu. AppointmentId={AppointmentId}", appointmentId);
            return ServiceResult.Fail(ServiceErrorType.Unexpected, "Randevu güncellenemedi.");
        }
    }

    public async Task<ServiceResult> DeleteMemberAppointmentAsync(
        int appointmentId,
        string ownerId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return ServiceResult.Fail(ServiceErrorType.Forbidden, "Kullanıcı oturumu doğrulanamadı.");
        }

        var entity = await _dbContext.Appointments
            .Include(a => a.Pet)
            .Include(a => a.ExaminationNote)
            .FirstOrDefaultAsync(a => a.Id == appointmentId, cancellationToken);

        if (entity is null)
        {
            return ServiceResult.Fail(ServiceErrorType.NotFound, "Randevu kaydı bulunamadı.");
        }

        if (!string.Equals(entity.Pet.OwnerId, ownerId, StringComparison.Ordinal))
        {
            return ServiceResult.Fail(ServiceErrorType.Forbidden, "Bu randevuyu silme yetkiniz yok.");
        }

        if (entity.Status is not (AppointmentStatus.Pending or AppointmentStatus.Rejected))
        {
            return ServiceResult.Fail(
                ServiceErrorType.Conflict,
                "Onaylanmış veya tamamlanmış randevular üye tarafından silinemez.");
        }

        if (entity.ExaminationNote is not null)
        {
            return ServiceResult.Fail(
                ServiceErrorType.Conflict,
                "Muayene notu bulunan randevu silinemez.");
        }

        try
        {
            _dbContext.Appointments.Remove(entity);
            await _dbContext.SaveChangesAsync(cancellationToken);
            return ServiceResult.Ok();
        }
        catch (DbUpdateException exception)
        {
            _logger.LogError(exception, "Randevu silinirken hata oluştu. AppointmentId={AppointmentId}", appointmentId);
            return ServiceResult.Fail(ServiceErrorType.Conflict, "Randevu silinemedi.");
        }
    }

    public async Task<ServiceResult> DeleteAdminAppointmentAsync(
        int appointmentId,
        CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.Appointments
            .Include(a => a.ExaminationNote)
            .FirstOrDefaultAsync(a => a.Id == appointmentId, cancellationToken);

        if (entity is null)
        {
            return ServiceResult.Fail(ServiceErrorType.NotFound, "Randevu kaydı bulunamadı.");
        }

        if (entity.ExaminationNote is not null)
        {
            return ServiceResult.Fail(
                ServiceErrorType.Conflict,
                "Muayene notu kayıtlı olan tamamlanmış randevular silinemez.");
        }

        try
        {
            _dbContext.Appointments.Remove(entity);
            await _dbContext.SaveChangesAsync(cancellationToken);
            return ServiceResult.Ok();
        }
        catch (DbUpdateException exception)
        {
            _logger.LogError(exception, "Admin randevu silerken hata oluştu. AppointmentId={AppointmentId}", appointmentId);
            return ServiceResult.Fail(ServiceErrorType.Conflict, "Randevu silinemedi.");
        }
    }

    public async Task<ServiceResult> ChangeStatusAsync(
        int appointmentId,
        AppointmentStatus targetStatus,
        AppointmentActor actor,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(actor.UserId))
        {
            return ServiceResult.Fail(ServiceErrorType.Forbidden, "Oturum doğrulanamadı.");
        }

        var entity = await _dbContext.Appointments
            .Include(a => a.VeterinarianService)
                .ThenInclude(link => link.Veterinarian)
            .FirstOrDefaultAsync(a => a.Id == appointmentId, cancellationToken);

        if (entity is null)
        {
            return ServiceResult.Fail(ServiceErrorType.NotFound, "Randevu kaydı bulunamadı.");
        }

        var isAssignedVet = actor.IsVeterinarian &&
            string.Equals(entity.VeterinarianService.Veterinarian.UserId, actor.UserId, StringComparison.Ordinal);

        if (!actor.IsAdmin && !isAssignedVet)
        {
            return ServiceResult.Fail(
                ServiceErrorType.Forbidden,
                "Bu randevunun durumunu değiştirme yetkiniz yok.");
        }

        if (targetStatus == AppointmentStatus.Pending)
        {
            return ServiceResult.Fail(ServiceErrorType.Validation, "Randevu tekrar 'Bekliyor' durumuna alınamaz.");
        }

        if (entity.Status == AppointmentStatus.Completed)
        {
            return ServiceResult.Fail(ServiceErrorType.Conflict, "Tamamlanmış randevunun durumu değiştirilemez.");
        }

        if (targetStatus == AppointmentStatus.Approved)
        {
            if (entity.Status != AppointmentStatus.Pending)
            {
                return ServiceResult.Fail(ServiceErrorType.Conflict, "Yalnızca 'Bekliyor' durumundaki randevular onaylanabilir.");
            }

            var endUtc = entity.StartsAtUtc.AddMinutes(entity.DurationMinutes);
            var existingApproved = await _dbContext.Appointments
                .AsNoTracking()
                .Where(a => a.Id != entity.Id &&
                            a.VeterinarianId == entity.VeterinarianId &&
                            a.Status == AppointmentStatus.Approved)
                .Select(a => new { a.StartsAtUtc, a.DurationMinutes })
                .ToListAsync(cancellationToken);

            var hasApprovedConflict = existingApproved.Any(a =>
                a.StartsAtUtc < endUtc && entity.StartsAtUtc < a.StartsAtUtc.AddMinutes(a.DurationMinutes));

            if (hasApprovedConflict)
            {
                return ServiceResult.Fail(
                    ServiceErrorType.Conflict,
                    "Hekimin bu zaman aralığında onaylanmış başka bir randevusu bulunduğu için onaylanamıyor.");
            }
        }
        else if (targetStatus == AppointmentStatus.Rejected)
        {
            if (entity.Status is not (AppointmentStatus.Pending or AppointmentStatus.Approved))
            {
                return ServiceResult.Fail(ServiceErrorType.Conflict, "Bu randevu zaten reddedilmiş veya tamamlanmış.");
            }
        }
        else if (targetStatus == AppointmentStatus.Completed)
        {
            if (entity.Status != AppointmentStatus.Approved)
            {
                return ServiceResult.Fail(
                    ServiceErrorType.Conflict,
                    "Yalnızca 'Onaylandı' durumundaki randevular tamamlandı olarak işaretlenebilir.");
            }
        }

        entity.Status = targetStatus;

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            return ServiceResult.Ok();
        }
        catch (DbUpdateException exception)
        {
            _logger.LogError(exception, "Randevu durumu güncellenemedi. AppointmentId={AppointmentId}", appointmentId);
            return ServiceResult.Fail(ServiceErrorType.Unexpected, "Randevu durumu güncellenemedi.");
        }
    }

    public async Task<ServiceResult> UpsertExaminationNoteAsync(
        int appointmentId,
        string veterinarianUserId,
        string notes,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(veterinarianUserId))
        {
            return ServiceResult.Fail(ServiceErrorType.Forbidden, "Hekim oturumu doğrulanamadı.");
        }

        var trimmedNotes = notes?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmedNotes) || trimmedNotes.Length > 2000)
        {
            return ServiceResult.Fail(
                ServiceErrorType.Validation,
                "Muayene notu zorunludur ve en fazla 2000 karakter olabilir.");
        }

        var appointment = await _dbContext.Appointments
            .Include(a => a.VeterinarianService)
                .ThenInclude(link => link.Veterinarian)
            .Include(a => a.ExaminationNote)
            .FirstOrDefaultAsync(a => a.Id == appointmentId, cancellationToken);

        if (appointment is null)
        {
            return ServiceResult.Fail(ServiceErrorType.NotFound, "Randevu kaydı bulunamadı.");
        }

        if (!string.Equals(appointment.VeterinarianService.Veterinarian.UserId, veterinarianUserId, StringComparison.Ordinal))
        {
            return ServiceResult.Fail(
                ServiceErrorType.Forbidden,
                "Yalnızca randevuya atanan veteriner hekim muayene notu girebilir.");
        }

        if (appointment.Status != AppointmentStatus.Completed)
        {
            return ServiceResult.Fail(
                ServiceErrorType.Conflict,
                "Muayene notu yalnızca 'Tamamlandı' durumundaki randevular için girilebilir.");
        }

        if (appointment.ExaminationNote is null)
        {
            _dbContext.ExaminationNotes.Add(new ExaminationNote
            {
                AppointmentId = appointment.Id,
                Notes = trimmedNotes,
                RecordedAtUtc = DateTime.UtcNow
            });
        }
        else
        {
            appointment.ExaminationNote.Notes = trimmedNotes;
            appointment.ExaminationNote.RecordedAtUtc = DateTime.UtcNow;
        }

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            return ServiceResult.Ok();
        }
        catch (DbUpdateException exception)
        {
            _logger.LogError(exception, "Muayene notu kaydedilemedi. AppointmentId={AppointmentId}", appointmentId);
            return ServiceResult.Fail(ServiceErrorType.Unexpected, "Muayene notu kaydedilemedi.");
        }
    }

    private async Task<IReadOnlyList<AppointmentListItemDto>> ProjectListItemsAsync(
        IQueryable<Appointment> query,
        CancellationToken cancellationToken)
    {
        return await query
            .OrderByDescending(a => a.StartsAtUtc)
            .Select(a => new AppointmentListItemDto(
                a.Id,
                a.PetId,
                a.Pet.Name,
                a.Pet.Species,
                a.Pet.Owner.Email ?? a.Pet.Owner.UserName ?? string.Empty,
                a.VeterinarianService.ClinicId,
                a.VeterinarianService.Veterinarian.Clinic.Name,
                a.VeterinarianId,
                a.VeterinarianService.Veterinarian.FullName,
                a.ClinicServiceId,
                a.VeterinarianService.ClinicService.Name,
                a.StartsAtUtc,
                a.DurationMinutes,
                a.Fee,
                a.Status,
                a.ExaminationNote != null))
            .ToListAsync(cancellationToken);
    }

    private async Task<ServiceResult<ValidatedBooking>> ValidateBookingRequestAsync(
        string ownerId,
        AppointmentUpsertRequest request,
        int? excludeAppointmentId,
        CancellationToken cancellationToken)
    {
        var pet = await _dbContext.Pets
            .AsNoTracking()
            .Where(p => p.Id == request.PetId)
            .Select(p => new { p.Id, p.OwnerId, p.Name })
            .FirstOrDefaultAsync(cancellationToken);

        if (pet is null)
        {
            return ServiceResult<ValidatedBooking>.Fail(ServiceErrorType.NotFound, "Seçilen evcil hayvan bulunamadı.");
        }

        if (!string.Equals(pet.OwnerId, ownerId, StringComparison.Ordinal))
        {
            return ServiceResult<ValidatedBooking>.Fail(
                ServiceErrorType.Forbidden,
                "Yalnızca kendi evcil hayvanlarınız için randevu oluşturabilirsiniz.");
        }

        var vetService = await _dbContext.VeterinarianServices
            .AsNoTracking()
            .Where(link => link.VeterinarianId == request.VeterinarianId &&
                           link.ClinicServiceId == request.ClinicServiceId)
            .Select(link => new
            {
                link.VeterinarianId,
                VetName = link.Veterinarian.FullName,
                link.ClinicServiceId,
                ServiceName = link.ClinicService.Name,
                link.ClinicService.DurationMinutes,
                link.ClinicService.Fee
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (vetService is null)
        {
            return ServiceResult<ValidatedBooking>.Fail(
                ServiceErrorType.Validation,
                "Seçilen veteriner hekim bu hizmeti vermemektedir.");
        }

        var localStart = DateTime.SpecifyKind(request.Date.ToDateTime(request.StartTime), DateTimeKind.Local);
        var localEnd = localStart.AddMinutes(vetService.DurationMinutes);
        if (DateOnly.FromDateTime(localEnd) != request.Date)
        {
            return ServiceResult<ValidatedBooking>.Fail(
                ServiceErrorType.Validation,
                $"Seçilen saat ve hizmet süresi ({vetService.DurationMinutes} dk) gün sonunu aşıyor.");
        }

        var startsAtUtc = localStart.ToUniversalTime();
        var endsAtUtc = localEnd.ToUniversalTime();
        if (startsAtUtc < DateTime.UtcNow)
        {
            return ServiceResult<ValidatedBooking>.Fail(
                ServiceErrorType.Validation,
                "Geçmiş bir tarih veya saat için randevu oluşturulamaz.");
        }

        var endTime = TimeOnly.FromDateTime(localEnd);
        var dayAvailabilities = await _dbContext.VeterinarianAvailabilities
            .AsNoTracking()
            .Where(slot => slot.VeterinarianId == request.VeterinarianId && slot.Date == request.Date)
            .Select(slot => new { slot.StartsAt, slot.EndsAt })
            .ToListAsync(cancellationToken);

        if (dayAvailabilities.Count == 0)
        {
            return ServiceResult<ValidatedBooking>.Fail(
                ServiceErrorType.Conflict,
                $"{vetService.VetName} için {request.Date:dd.MM.yyyy} tarihinde tanımlı müsaitlik bulunmuyor.");
        }

        var fitsAvailability = dayAvailabilities.Any(slot =>
            slot.StartsAt <= request.StartTime && endTime <= slot.EndsAt);

        if (!fitsAvailability)
        {
            var ranges = string.Join(
                ", ",
                dayAvailabilities
                    .OrderBy(slot => slot.StartsAt)
                    .Select(slot => $"{slot.StartsAt:HH:mm}-{slot.EndsAt:HH:mm}"));

            return ServiceResult<ValidatedBooking>.Fail(
                ServiceErrorType.Conflict,
                $"Randevu ({request.StartTime:HH:mm}-{endTime:HH:mm}, {vetService.DurationMinutes} dk) hekimin müsaitlik saatleri ({ranges}) dışında kalıyor.");
        }

        var vetAppointments = await _dbContext.Appointments
            .AsNoTracking()
            .Where(a => a.VeterinarianId == request.VeterinarianId &&
                        (a.Status == AppointmentStatus.Pending || a.Status == AppointmentStatus.Approved))
            .Select(a => new { a.Id, a.StartsAtUtc, a.DurationMinutes })
            .ToListAsync(cancellationToken);

        var vetConflict = vetAppointments.FirstOrDefault(a =>
            (!excludeAppointmentId.HasValue || a.Id != excludeAppointmentId.Value) &&
            a.StartsAtUtc < endsAtUtc &&
            startsAtUtc < a.StartsAtUtc.AddMinutes(a.DurationMinutes));

        if (vetConflict is not null)
        {
            var conflictStart = vetConflict.StartsAtUtc.ToLocalTime();
            var conflictEnd = conflictStart.AddMinutes(vetConflict.DurationMinutes);
            return ServiceResult<ValidatedBooking>.Fail(
                ServiceErrorType.Conflict,
                $"{vetService.VetName} seçilen saat aralığında dolu ({conflictStart:HH:mm}-{conflictEnd:HH:mm} arasında başka bir randevu var; {vetService.DurationMinutes} dk hizmet süresi çakışıyor).");
        }

        var petAppointments = await _dbContext.Appointments
            .AsNoTracking()
            .Where(a => a.PetId == request.PetId &&
                        (a.Status == AppointmentStatus.Pending || a.Status == AppointmentStatus.Approved))
            .Select(a => new { a.Id, a.StartsAtUtc, a.DurationMinutes })
            .ToListAsync(cancellationToken);

        var petConflict = petAppointments.FirstOrDefault(a =>
            (!excludeAppointmentId.HasValue || a.Id != excludeAppointmentId.Value) &&
            a.StartsAtUtc < endsAtUtc &&
            startsAtUtc < a.StartsAtUtc.AddMinutes(a.DurationMinutes));

        if (petConflict is not null)
        {
            var conflictStart = petConflict.StartsAtUtc.ToLocalTime();
            var conflictEnd = conflictStart.AddMinutes(petConflict.DurationMinutes);
            return ServiceResult<ValidatedBooking>.Fail(
                ServiceErrorType.Conflict,
                $"{pet.Name} için {conflictStart:HH:mm}-{conflictEnd:HH:mm} saatleri arasında zaten başka bir aktif randevu bulunuyor.");
        }

        return ServiceResult<ValidatedBooking>.Ok(new ValidatedBooking(
            startsAtUtc,
            vetService.DurationMinutes,
            vetService.Fee));
    }

    private sealed record ValidatedBooking(DateTime StartsAtUtc, int DurationMinutes, decimal Fee);
}
