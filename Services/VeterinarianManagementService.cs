using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinigi.Data;
using VeterinerKlinigi.Infrastructure;
using VeterinerKlinigi.Models;
using VeterinerKlinigi.Services.Dtos;

namespace VeterinerKlinigi.Services;

public sealed class VeterinarianManagementService(
    ApplicationDbContext dbContext,
    UserManager<IdentityUser> userManager,
    ILogger<VeterinarianManagementService> logger) : IVeterinarianManagementService
{
    private readonly ApplicationDbContext _dbContext = dbContext
        ?? throw new ArgumentNullException(nameof(dbContext));
    private readonly UserManager<IdentityUser> _userManager = userManager
        ?? throw new ArgumentNullException(nameof(userManager));
    private readonly ILogger<VeterinarianManagementService> _logger = logger
        ?? throw new ArgumentNullException(nameof(logger));

    public async Task<IReadOnlyList<VeterinarianListItemDto>> GetVeterinariansAsync(
        int? clinicId = null,
        CancellationToken cancellationToken = default)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var query = _dbContext.Veterinarians.AsNoTracking();
        if (clinicId.HasValue)
        {
            query = query.Where(vet => vet.ClinicId == clinicId.Value);
        }

        var rows = await query
            .OrderBy(vet => vet.Clinic.Name)
            .ThenBy(vet => vet.FullName)
            .Select(vet => new
            {
                vet.Id,
                vet.ClinicId,
                ClinicName = vet.Clinic.Name,
                vet.FullName,
                Email = vet.User.Email ?? vet.User.UserName ?? string.Empty,
                Specialties = vet.Specialties.Select(s => s.Name).ToList(),
                ServiceCount = vet.VeterinarianServices.Count,
                AvailabilityDates = vet.Availability.Select(slot => slot.Date).ToList()
            })
            .ToListAsync(cancellationToken);

        return rows
            .Select(vet => new VeterinarianListItemDto(
                vet.Id,
                vet.ClinicId,
                vet.ClinicName,
                vet.FullName,
                vet.Email,
                vet.Specialties.OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase).ToList(),
                vet.ServiceCount,
                vet.AvailabilityDates.Count(date => date >= today)))
            .ToList();
    }

    public async Task<VeterinarianDetailDto?> GetVeterinarianDetailAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var vet = await _dbContext.Veterinarians
            .AsNoTracking()
            .Where(item => item.Id == id)
            .Select(item => new
            {
                item.Id,
                item.ClinicId,
                ClinicName = item.Clinic.Name,
                item.FullName,
                Email = item.User.Email ?? item.User.UserName ?? string.Empty,
                Specialties = item.Specialties
                    .Select(s => new { s.Id, s.Name })
                    .ToList(),
                Services = item.VeterinarianServices
                    .Select(link => new
                    {
                        link.ClinicService.Id,
                        link.ClinicService.ClinicId,
                        link.ClinicService.Name,
                        link.ClinicService.DurationMinutes,
                        link.ClinicService.Fee,
                        AssignedCount = link.ClinicService.VeterinarianServices.Count
                    })
                    .ToList(),
                Availabilities = item.Availability
                    .Select(slot => new
                    {
                        slot.Id,
                        slot.Date,
                        slot.StartsAt,
                        slot.EndsAt
                    })
                    .ToList(),
                WorkingHours = item.Clinic.WorkingHours
                    .Select(hour => new
                    {
                        hour.Id,
                        hour.ClinicId,
                        hour.DayOfWeek,
                        hour.OpensAt,
                        hour.ClosesAt
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (vet is null)
        {
            return null;
        }

        var appointmentCount = await _dbContext.Appointments
            .AsNoTracking()
            .CountAsync(appointment => appointment.VeterinarianId == id, cancellationToken);

        var orderedSpecialties = vet.Specialties
            .OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var orderedServices = vet.Services
            .OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(s => new ClinicServiceItemDto(
                s.Id,
                s.ClinicId,
                vet.ClinicName,
                s.Name,
                s.DurationMinutes,
                s.Fee,
                s.AssignedCount))
            .ToList();

        var orderedAvailabilities = vet.Availabilities
            .OrderBy(slot => slot.Date)
            .ThenBy(slot => slot.StartsAt)
            .Select(slot => new VeterinarianAvailabilityDto(
                slot.Id,
                vet.Id,
                vet.FullName,
                vet.ClinicId,
                vet.ClinicName,
                slot.Date,
                slot.StartsAt,
                slot.EndsAt))
            .ToList();

        var orderedWorkingHours = vet.WorkingHours
            .OrderBy(hour => DayOfWeekHelper.GetSortOrder(hour.DayOfWeek))
            .ThenBy(hour => hour.OpensAt)
            .Select(hour => new ClinicWorkingHourDto(
                hour.Id,
                hour.ClinicId,
                vet.ClinicName,
                hour.DayOfWeek,
                hour.OpensAt,
                hour.ClosesAt))
            .ToList();

        return new VeterinarianDetailDto(
            vet.Id,
            vet.ClinicId,
            vet.ClinicName,
            vet.FullName,
            vet.Email,
            orderedSpecialties.Select(s => s.Id).ToList(),
            orderedSpecialties.Select(s => s.Name).ToList(),
            orderedServices.Select(s => s.Id).ToList(),
            orderedServices,
            orderedAvailabilities,
            orderedWorkingHours,
            appointmentCount);
    }

    public async Task<ServiceResult<int>> CreateVeterinarianAsync(
        VeterinarianCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        var fullName = request.FullName?.Trim() ?? string.Empty;
        var email = request.Email?.Trim() ?? string.Empty;
        var password = request.Password ?? string.Empty;

        if (request.ClinicId <= 0)
        {
            return ServiceResult<int>.Fail(ServiceErrorType.Validation, "Geçerli bir klinik seçiniz.");
        }

        if (string.IsNullOrWhiteSpace(fullName) || fullName.Length > 120)
        {
            return ServiceResult<int>.Fail(
                ServiceErrorType.Validation,
                "Hekim adı soyadı zorunludur ve en fazla 120 karakter olabilir.");
        }

        if (string.IsNullOrWhiteSpace(email) || !new EmailAddressAttribute().IsValid(email))
        {
            return ServiceResult<int>.Fail(ServiceErrorType.Validation, "Geçerli bir e-posta adresi giriniz.");
        }

        if (string.IsNullOrWhiteSpace(password))
        {
            return ServiceResult<int>.Fail(ServiceErrorType.Validation, "Hekim hesabı için parola zorunludur.");
        }

        var clinicExists = await _dbContext.Clinics.AsNoTracking()
            .AnyAsync(clinic => clinic.Id == request.ClinicId, cancellationToken);
        if (!clinicExists)
        {
            return ServiceResult<int>.Fail(ServiceErrorType.NotFound, "Seçilen klinik bulunamadı.");
        }

        var existingUser = await _userManager.FindByEmailAsync(email);
        if (existingUser is not null)
        {
            return ServiceResult<int>.Fail(
                ServiceErrorType.Conflict,
                "Bu e-posta adresi sistemde zaten başka bir kullanıcıya kayıtlı.");
        }

        var distinctSpecialtyIds = (request.SpecialtyIds ?? []).Distinct().ToList();
        var specialties = distinctSpecialtyIds.Count == 0
            ? []
            : await _dbContext.Specialties
                .Where(s => distinctSpecialtyIds.Contains(s.Id))
                .ToListAsync(cancellationToken);

        if (specialties.Count != distinctSpecialtyIds.Count)
        {
            return ServiceResult<int>.Fail(ServiceErrorType.Validation, "Seçilen uzmanlık alanlarından biri geçersiz.");
        }

        var distinctServiceIds = (request.ServiceIds ?? []).Distinct().ToList();
        if (distinctServiceIds.Count > 0)
        {
            var validServiceCount = await _dbContext.ClinicServices
                .AsNoTracking()
                .CountAsync(
                    service => service.ClinicId == request.ClinicId && distinctServiceIds.Contains(service.Id),
                    cancellationToken);

            if (validServiceCount != distinctServiceIds.Count)
            {
                return ServiceResult<int>.Fail(
                    ServiceErrorType.Validation,
                    "Seçilen hizmetlerin tamamı hekimin bağlı olduğu kliniğe ait olmalıdır.");
            }
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var user = new IdentityUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true
            };

            var createUserResult = await _userManager.CreateAsync(user, password);
            if (!createUserResult.Succeeded)
            {
                await transaction.RollbackAsync(cancellationToken);
                return ServiceResult<int>.Fail(
                    ServiceErrorType.Validation,
                    FormatIdentityErrors(createUserResult.Errors));
            }

            var addRoleResult = await _userManager.AddToRoleAsync(user, RoleNames.Veterinarian);
            if (!addRoleResult.Succeeded)
            {
                await transaction.RollbackAsync(cancellationToken);
                return ServiceResult<int>.Fail(
                    ServiceErrorType.Unexpected,
                    "Hekim kullanıcısına Veteriner rolü atanamadı.");
            }

            var veterinarian = new Veterinarian
            {
                ClinicId = request.ClinicId,
                UserId = user.Id,
                FullName = fullName
            };

            foreach (var specialty in specialties)
            {
                veterinarian.Specialties.Add(specialty);
            }

            foreach (var serviceId in distinctServiceIds)
            {
                veterinarian.VeterinarianServices.Add(new VeterinarianService
                {
                    ClinicServiceId = serviceId,
                    ClinicId = request.ClinicId
                });
            }

            _dbContext.Veterinarians.Add(veterinarian);
            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return ServiceResult<int>.Ok(veterinarian.Id);
        }
        catch (Exception exception)
        {
            await transaction.RollbackAsync(cancellationToken);
            _logger.LogError(exception, "Veteriner hekim oluşturulurken hata oluştu. ClinicId={ClinicId}", request.ClinicId);
            return ServiceResult<int>.Fail(ServiceErrorType.Unexpected, "Veteriner hekim kaydedilemedi.");
        }
    }

    public async Task<ServiceResult> UpdateVeterinarianAsync(
        int id,
        VeterinarianUpdateRequest request,
        CancellationToken cancellationToken = default)
    {
        var fullName = request.FullName?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(fullName) || fullName.Length > 120)
        {
            return ServiceResult.Fail(
                ServiceErrorType.Validation,
                "Hekim adı soyadı zorunludur ve en fazla 120 karakter olabilir.");
        }

        var veterinarian = await _dbContext.Veterinarians
            .Include(v => v.Specialties)
            .Include(v => v.VeterinarianServices)
            .FirstOrDefaultAsync(v => v.Id == id, cancellationToken);

        if (veterinarian is null)
        {
            return ServiceResult.Fail(ServiceErrorType.NotFound, "Veteriner hekim kaydı bulunamadı.");
        }

        var distinctSpecialtyIds = (request.SpecialtyIds ?? []).Distinct().ToList();
        var specialties = distinctSpecialtyIds.Count == 0
            ? []
            : await _dbContext.Specialties
                .Where(s => distinctSpecialtyIds.Contains(s.Id))
                .ToListAsync(cancellationToken);

        if (specialties.Count != distinctSpecialtyIds.Count)
        {
            return ServiceResult.Fail(ServiceErrorType.Validation, "Seçilen uzmanlık alanlarından biri geçersiz.");
        }

        var distinctServiceIds = (request.ServiceIds ?? []).Distinct().ToList();
        if (distinctServiceIds.Count > 0)
        {
            var validServiceCount = await _dbContext.ClinicServices
                .AsNoTracking()
                .CountAsync(
                    service => service.ClinicId == veterinarian.ClinicId && distinctServiceIds.Contains(service.Id),
                    cancellationToken);

            if (validServiceCount != distinctServiceIds.Count)
            {
                return ServiceResult.Fail(
                    ServiceErrorType.Validation,
                    "Seçilen hizmetlerin tamamı hekimin kliniğine ait olmalıdır.");
            }
        }

        var currentServiceIds = veterinarian.VeterinarianServices.Select(link => link.ClinicServiceId).ToHashSet();
        var removedServiceIds = currentServiceIds.Except(distinctServiceIds).ToList();

        if (removedServiceIds.Count > 0)
        {
            var blockedServiceIds = await _dbContext.Appointments
                .AsNoTracking()
                .Where(a => a.VeterinarianId == id && removedServiceIds.Contains(a.ClinicServiceId))
                .Select(a => a.ClinicServiceId)
                .Distinct()
                .ToListAsync(cancellationToken);

            if (blockedServiceIds.Count > 0)
            {
                return ServiceResult.Fail(
                    ServiceErrorType.Conflict,
                    "Kaldırmak istediğiniz hizmetlerden en az biri bu hekime ait randevularda kullanıldığı için çıkarılamaz.");
            }
        }

        veterinarian.FullName = fullName;

        veterinarian.Specialties.Clear();
        foreach (var specialty in specialties)
        {
            veterinarian.Specialties.Add(specialty);
        }

        var linksToRemove = veterinarian.VeterinarianServices
            .Where(link => removedServiceIds.Contains(link.ClinicServiceId))
            .ToList();
        foreach (var link in linksToRemove)
        {
            _dbContext.VeterinarianServices.Remove(link);
        }

        var addedServiceIds = distinctServiceIds.Except(currentServiceIds).ToList();
        foreach (var serviceId in addedServiceIds)
        {
            veterinarian.VeterinarianServices.Add(new VeterinarianService
            {
                VeterinarianId = veterinarian.Id,
                ClinicServiceId = serviceId,
                ClinicId = veterinarian.ClinicId
            });
        }

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            return ServiceResult.Ok();
        }
        catch (DbUpdateException exception)
        {
            _logger.LogError(exception, "Veteriner hekim güncellenirken hata oluştu. VeterinarianId={VeterinarianId}", id);
            return ServiceResult.Fail(ServiceErrorType.Conflict, "Veteriner hekim güncellenemedi.");
        }
    }

    public async Task<ServiceResult> DeleteVeterinarianAsync(int id, CancellationToken cancellationToken = default)
    {
        var veterinarian = await _dbContext.Veterinarians
            .Include(v => v.Specialties)
            .Include(v => v.VeterinarianServices)
            .Include(v => v.Availability)
            .FirstOrDefaultAsync(v => v.Id == id, cancellationToken);

        if (veterinarian is null)
        {
            return ServiceResult.Fail(ServiceErrorType.NotFound, "Veteriner hekim kaydı bulunamadı.");
        }

        var hasAppointments = await _dbContext.Appointments
            .AsNoTracking()
            .AnyAsync(appointment => appointment.VeterinarianId == id, cancellationToken);
        if (hasAppointments)
        {
            return ServiceResult.Fail(
                ServiceErrorType.Conflict,
                "Bu hekime ait randevu kayıtları bulunduğu için silinemez.");
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var userId = veterinarian.UserId;

            veterinarian.Specialties.Clear();
            _dbContext.VeterinarianServices.RemoveRange(veterinarian.VeterinarianServices);
            _dbContext.VeterinarianAvailabilities.RemoveRange(veterinarian.Availability);
            _dbContext.Veterinarians.Remove(veterinarian);

            await _dbContext.SaveChangesAsync(cancellationToken);

            var user = await _userManager.FindByIdAsync(userId);
            if (user is not null && await _userManager.IsInRoleAsync(user, RoleNames.Veterinarian))
            {
                var roleRemoval = await _userManager.RemoveFromRoleAsync(user, RoleNames.Veterinarian);
                if (!roleRemoval.Succeeded)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return ServiceResult.Fail(
                        ServiceErrorType.Unexpected,
                        "Hekim rolü kaldırılamadığı için silme işlemi geri alındı.");
                }
            }

            await transaction.CommitAsync(cancellationToken);
            return ServiceResult.Ok();
        }
        catch (Exception exception)
        {
            await transaction.RollbackAsync(cancellationToken);
            _logger.LogError(exception, "Veteriner hekim silinirken hata oluştu. VeterinarianId={VeterinarianId}", id);
            return ServiceResult.Fail(ServiceErrorType.Conflict, "Bağlı kayıtlar nedeniyle veteriner hekim silinemedi.");
        }
    }

    public async Task<VeterinarianAvailabilityDto?> GetAvailabilityAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.VeterinarianAvailabilities
            .AsNoTracking()
            .Where(slot => slot.Id == id)
            .Select(slot => new VeterinarianAvailabilityDto(
                slot.Id,
                slot.VeterinarianId,
                slot.Veterinarian.FullName,
                slot.Veterinarian.ClinicId,
                slot.Veterinarian.Clinic.Name,
                slot.Date,
                slot.StartsAt,
                slot.EndsAt))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<ServiceResult<int>> CreateAvailabilityAsync(
        VeterinarianAvailabilityUpsertRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.StartsAt >= request.EndsAt)
        {
            return ServiceResult<int>.Fail(
                ServiceErrorType.Validation,
                "Başlangıç saati bitiş saatinden önce olmalıdır.");
        }

        var vet = await _dbContext.Veterinarians
            .AsNoTracking()
            .Where(v => v.Id == request.VeterinarianId)
            .Select(v => new { v.Id, v.ClinicId })
            .FirstOrDefaultAsync(cancellationToken);

        if (vet is null)
        {
            return ServiceResult<int>.Fail(ServiceErrorType.NotFound, "Veteriner hekim bulunamadı.");
        }

        var workingHourError = await ValidateWithinClinicWorkingHoursAsync(
            vet.ClinicId,
            request.Date,
            request.StartsAt,
            request.EndsAt,
            cancellationToken);
        if (workingHourError is not null)
        {
            return ServiceResult<int>.Fail(ServiceErrorType.Validation, workingHourError);
        }

        if (await HasOverlappingAvailabilityAsync(
                request.VeterinarianId,
                request.Date,
                request.StartsAt,
                request.EndsAt,
                excludeId: null,
                cancellationToken))
        {
            return ServiceResult<int>.Fail(
                ServiceErrorType.Conflict,
                "Girilen saat aralığı hekimin aynı gündeki mevcut müsaitlik kaydıyla çakışıyor.");
        }

        var entity = new VeterinarianAvailability
        {
            VeterinarianId = request.VeterinarianId,
            Date = request.Date,
            StartsAt = request.StartsAt,
            EndsAt = request.EndsAt
        };

        try
        {
            _dbContext.VeterinarianAvailabilities.Add(entity);
            await _dbContext.SaveChangesAsync(cancellationToken);
            return ServiceResult<int>.Ok(entity.Id);
        }
        catch (DbUpdateException exception)
        {
            _logger.LogError(exception, "Müsaitlik eklenirken hata oluştu. VeterinarianId={VeterinarianId}", request.VeterinarianId);
            return ServiceResult<int>.Fail(ServiceErrorType.Conflict, "Müsaitlik kaydı oluşturulamadı.");
        }
    }

    public async Task<ServiceResult> UpdateAvailabilityAsync(
        int id,
        VeterinarianAvailabilityUpsertRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.StartsAt >= request.EndsAt)
        {
            return ServiceResult.Fail(
                ServiceErrorType.Validation,
                "Başlangıç saati bitiş saatinden önce olmalıdır.");
        }

        var entity = await _dbContext.VeterinarianAvailabilities
            .Include(slot => slot.Veterinarian)
            .FirstOrDefaultAsync(slot => slot.Id == id, cancellationToken);

        if (entity is null)
        {
            return ServiceResult.Fail(ServiceErrorType.NotFound, "Müsaitlik kaydı bulunamadı.");
        }

        var workingHourError = await ValidateWithinClinicWorkingHoursAsync(
            entity.Veterinarian.ClinicId,
            request.Date,
            request.StartsAt,
            request.EndsAt,
            cancellationToken);
        if (workingHourError is not null)
        {
            return ServiceResult.Fail(ServiceErrorType.Validation, workingHourError);
        }

        if (await HasOverlappingAvailabilityAsync(
                entity.VeterinarianId,
                request.Date,
                request.StartsAt,
                request.EndsAt,
                excludeId: id,
                cancellationToken))
        {
            return ServiceResult.Fail(
                ServiceErrorType.Conflict,
                "Girilen saat aralığı hekimin aynı gündeki başka bir müsaitlik kaydıyla çakışıyor.");
        }

        if (await HasBlockingAppointmentOnSlotChangeAsync(
                entity.VeterinarianId,
                entity.Date,
                entity.StartsAt,
                entity.EndsAt,
                request.Date,
                request.StartsAt,
                request.EndsAt,
                cancellationToken))
        {
            return ServiceResult.Fail(
                ServiceErrorType.Conflict,
                "Bu zaman diliminde bekleyen veya onaylı randevu bulunduğu için müsaitlik bu şekilde daraltılamaz.");
        }

        entity.Date = request.Date;
        entity.StartsAt = request.StartsAt;
        entity.EndsAt = request.EndsAt;

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            return ServiceResult.Ok();
        }
        catch (DbUpdateException exception)
        {
            _logger.LogError(exception, "Müsaitlik güncellenirken hata oluştu. AvailabilityId={AvailabilityId}", id);
            return ServiceResult.Fail(ServiceErrorType.Conflict, "Müsaitlik güncellenemedi.");
        }
    }

    public async Task<ServiceResult<int>> DeleteAvailabilityAsync(int id, CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.VeterinarianAvailabilities
            .FirstOrDefaultAsync(slot => slot.Id == id, cancellationToken);

        if (entity is null)
        {
            return ServiceResult<int>.Fail(ServiceErrorType.NotFound, "Müsaitlik kaydı bulunamadı.");
        }

        if (await HasBlockingAppointmentOnSlotChangeAsync(
                entity.VeterinarianId,
                entity.Date,
                entity.StartsAt,
                entity.EndsAt,
                newDate: null,
                newStartsAt: null,
                newEndsAt: null,
                cancellationToken))
        {
            return ServiceResult<int>.Fail(
                ServiceErrorType.Conflict,
                "Bu müsaitlik aralığında bekleyen veya onaylı randevu bulunduğu için silinemez.");
        }

        var veterinarianId = entity.VeterinarianId;
        try
        {
            _dbContext.VeterinarianAvailabilities.Remove(entity);
            await _dbContext.SaveChangesAsync(cancellationToken);
            return ServiceResult<int>.Ok(veterinarianId);
        }
        catch (DbUpdateException exception)
        {
            _logger.LogError(exception, "Müsaitlik silinirken hata oluştu. AvailabilityId={AvailabilityId}", id);
            return ServiceResult<int>.Fail(ServiceErrorType.Unexpected, "Müsaitlik kaydı silinemedi.");
        }
    }

    private async Task<string?> ValidateWithinClinicWorkingHoursAsync(
        int clinicId,
        DateOnly date,
        TimeOnly startsAt,
        TimeOnly endsAt,
        CancellationToken cancellationToken)
    {
        var dayHours = await _dbContext.ClinicWorkingHours
            .AsNoTracking()
            .Where(hour => hour.ClinicId == clinicId && hour.DayOfWeek == date.DayOfWeek)
            .Select(hour => new { hour.OpensAt, hour.ClosesAt })
            .ToListAsync(cancellationToken);

        if (dayHours.Count == 0)
        {
            return $"{DayOfWeekHelper.GetTurkishName(date.DayOfWeek)} günü için klinikte tanımlı çalışma saati bulunmuyor. Önce kliniğin çalışma saatlerini ekleyin.";
        }

        var fitsAnyShift = dayHours.Any(hour => hour.OpensAt <= startsAt && endsAt <= hour.ClosesAt);
        if (!fitsAnyShift)
        {
            var shiftsText = string.Join(
                ", ",
                dayHours
                    .OrderBy(hour => hour.OpensAt)
                    .Select(hour => $"{hour.OpensAt:HH:mm}-{hour.ClosesAt:HH:mm}"));

            return $"Müsaitlik aralığı kliniğin {DayOfWeekHelper.GetTurkishName(date.DayOfWeek)} çalışma saatleri ({shiftsText}) içinde olmalıdır.";
        }

        return null;
    }

    private async Task<bool> HasOverlappingAvailabilityAsync(
        int veterinarianId,
        DateOnly date,
        TimeOnly startsAt,
        TimeOnly endsAt,
        int? excludeId,
        CancellationToken cancellationToken)
    {
        var existingSlots = await _dbContext.VeterinarianAvailabilities
            .AsNoTracking()
            .Where(slot => slot.VeterinarianId == veterinarianId && slot.Date == date)
            .Select(slot => new { slot.Id, slot.StartsAt, slot.EndsAt })
            .ToListAsync(cancellationToken);

        return existingSlots.Any(slot =>
            (!excludeId.HasValue || slot.Id != excludeId.Value) &&
            slot.StartsAt < endsAt &&
            startsAt < slot.EndsAt);
    }

    private async Task<bool> HasBlockingAppointmentOnSlotChangeAsync(
        int veterinarianId,
        DateOnly oldDate,
        TimeOnly oldStartsAt,
        TimeOnly oldEndsAt,
        DateOnly? newDate,
        TimeOnly? newStartsAt,
        TimeOnly? newEndsAt,
        CancellationToken cancellationToken)
    {
        var activeAppointments = await _dbContext.Appointments
            .AsNoTracking()
            .Where(a => a.VeterinarianId == veterinarianId &&
                        (a.Status == AppointmentStatus.Pending || a.Status == AppointmentStatus.Approved))
            .Select(a => new { a.StartsAtUtc, a.DurationMinutes })
            .ToListAsync(cancellationToken);

        foreach (var appointment in activeAppointments)
        {
            var localStart = appointment.StartsAtUtc.ToLocalTime();
            var localEnd = localStart.AddMinutes(appointment.DurationMinutes);

            if (DateOnly.FromDateTime(localStart) != oldDate)
            {
                continue;
            }

            var apptStartTime = TimeOnly.FromDateTime(localStart);
            var apptEndTime = DateOnly.FromDateTime(localEnd) > oldDate
                ? new TimeOnly(23, 59, 59)
                : TimeOnly.FromDateTime(localEnd);

            var overlapsOldSlot = apptStartTime < oldEndsAt && oldStartsAt < apptEndTime;
            if (!overlapsOldSlot)
            {
                continue;
            }

            if (!newDate.HasValue || !newStartsAt.HasValue || !newEndsAt.HasValue)
            {
                return true;
            }

            var stillCovered = newDate.Value == oldDate &&
                               newStartsAt.Value <= apptStartTime &&
                               apptEndTime <= newEndsAt.Value;
            if (!stillCovered)
            {
                return true;
            }
        }

        return false;
    }

    private static string FormatIdentityErrors(IEnumerable<IdentityError> errors)
    {
        var messages = errors.Select(error => error.Code switch
        {
            "DuplicateEmail" or "DuplicateUserName" => "Bu e-posta adresi zaten kullanılıyor.",
            "PasswordTooShort" => "Parola en az 6 karakter olmalıdır.",
            "PasswordRequiresDigit" => "Parola en az bir rakam içermelidir.",
            "PasswordRequiresLower" => "Parola en az bir küçük harf içermelidir.",
            "PasswordRequiresUpper" => "Parola en az bir büyük harf içermelidir.",
            "PasswordRequiresNonAlphanumeric" => "Parola en az bir özel karakter içermelidir.",
            _ => error.Description
        });

        return string.Join(" ", messages.Distinct());
    }
}