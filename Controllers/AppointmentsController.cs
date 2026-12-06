using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using VeterinerKlinigi.Models;
using VeterinerKlinigi.Services;
using VeterinerKlinigi.Services.Dtos;
using VeterinerKlinigi.ViewModels;

namespace VeterinerKlinigi.Controllers;

[Authorize(Roles = RoleNames.Member)]
public sealed class AppointmentsController(IAppointmentService appointmentService) : Controller
{
    private readonly IAppointmentService _appointmentService = appointmentService
        ?? throw new ArgumentNullException(nameof(appointmentService));

    [HttpGet]
    public async Task<IActionResult> Index(AppointmentStatus? status, CancellationToken cancellationToken)
    {
        var ownerId = GetCurrentUserId();
        if (ownerId is null)
        {
            return Challenge();
        }

        var appointments = await _appointmentService.GetMemberAppointmentsAsync(ownerId, status, cancellationToken);
        return View(new AppointmentListViewModel
        {
            SelectedStatus = status,
            Appointments = appointments
        });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var actor = GetMemberActor();
        if (actor is null)
        {
            return Challenge();
        }

        var result = await _appointmentService.GetAppointmentDetailAsync(id, actor, cancellationToken);
        if (!result.Succeeded)
        {
            return MapFailureResult(result.ErrorType);
        }

        return View(result.Value!);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? petId, CancellationToken cancellationToken)
    {
        var ownerId = GetCurrentUserId();
        if (ownerId is null)
        {
            return Challenge();
        }

        var options = await _appointmentService.GetBookingOptionsAsync(ownerId, cancellationToken);
        if (options.Pets.Count == 0)
        {
            TempData["ErrorMessage"] = "Randevu almadan önce en az bir evcil hayvan eklemeniz gerekir.";
            return RedirectToAction("Create", "Pets");
        }

        if (options.Services.Count == 0 || options.Veterinarians.Count == 0)
        {
            TempData["ErrorMessage"] = "Şu anda randevu alınabilecek aktif hizmet ve veteriner hekim bulunmuyor.";
            return RedirectToAction(nameof(Index));
        }

        var selectedPetId = petId.HasValue && options.Pets.Any(p => p.Id == petId.Value)
            ? petId.Value
            : options.Pets[0].Id;

        var firstService = options.Services[0];
        var firstVet = options.Veterinarians.FirstOrDefault(v => v.ServiceIds.Contains(firstService.Id));

        var model = new AppointmentFormViewModel
        {
            PetId = selectedPetId,
            ClinicServiceId = firstService.Id,
            VeterinarianId = firstVet?.VeterinarianId ?? 0
        };

        ApplyBookingOptions(model, options);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AppointmentFormViewModel model, CancellationToken cancellationToken)
    {
        var ownerId = GetCurrentUserId();
        if (ownerId is null)
        {
            return Challenge();
        }

        var options = await _appointmentService.GetBookingOptionsAsync(ownerId, cancellationToken);
        ApplyBookingOptions(model, options);

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _appointmentService.CreateAppointmentAsync(
            ownerId,
            new AppointmentUpsertRequest(
                model.PetId,
                model.VeterinarianId,
                model.ClinicServiceId,
                model.Date,
                model.StartTime),
            cancellationToken);

        if (!result.Succeeded)
        {
            if (result.ErrorType == ServiceErrorType.Forbidden)
            {
                return Forbid();
            }

            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Randevu oluşturulamadı.");
            return View(model);
        }

        TempData["SuccessMessage"] = "Randevu talebiniz 'Bekliyor' durumunda oluşturuldu. Onaylandığında buradan takip edebilirsiniz.";
        return RedirectToAction(nameof(Details), new { id = result.Value });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var actor = GetMemberActor();
        if (actor is null)
        {
            return Challenge();
        }

        var detailResult = await _appointmentService.GetAppointmentDetailAsync(id, actor, cancellationToken);
        if (!detailResult.Succeeded)
        {
            return MapFailureResult(detailResult.ErrorType);
        }

        var detail = detailResult.Value!;
        if (detail.Status != AppointmentStatus.Pending)
        {
            TempData["ErrorMessage"] = "Yalnızca 'Bekliyor' durumundaki randevular düzenlenebilir.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var localStart = detail.StartsAtUtc.ToLocalTime();
        var model = new AppointmentFormViewModel
        {
            Id = detail.Id,
            PetId = detail.PetId,
            ClinicServiceId = detail.ClinicServiceId,
            VeterinarianId = detail.VeterinarianId,
            Date = DateOnly.FromDateTime(localStart),
            StartTime = TimeOnly.FromDateTime(localStart)
        };

        var options = await _appointmentService.GetBookingOptionsAsync(actor.UserId, cancellationToken);
        ApplyBookingOptions(model, options);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, AppointmentFormViewModel model, CancellationToken cancellationToken)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        var ownerId = GetCurrentUserId();
        if (ownerId is null)
        {
            return Challenge();
        }

        var options = await _appointmentService.GetBookingOptionsAsync(ownerId, cancellationToken);
        ApplyBookingOptions(model, options);

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _appointmentService.UpdateMemberAppointmentAsync(
            id,
            ownerId,
            new AppointmentUpsertRequest(
                model.PetId,
                model.VeterinarianId,
                model.ClinicServiceId,
                model.Date,
                model.StartTime),
            cancellationToken);

        if (!result.Succeeded)
        {
            if (result.ErrorType is ServiceErrorType.Forbidden or ServiceErrorType.NotFound)
            {
                return MapFailureResult(result.ErrorType);
            }

            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Randevu güncellenemedi.");
            return View(model);
        }

        TempData["SuccessMessage"] = "Randevu bilgileri güncellendi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var actor = GetMemberActor();
        if (actor is null)
        {
            return Challenge();
        }

        var result = await _appointmentService.GetAppointmentDetailAsync(id, actor, cancellationToken);
        if (!result.Succeeded)
        {
            return MapFailureResult(result.ErrorType);
        }

        return View(result.Value!);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
    {
        var ownerId = GetCurrentUserId();
        if (ownerId is null)
        {
            return Challenge();
        }

        var result = await _appointmentService.DeleteMemberAppointmentAsync(id, ownerId, cancellationToken);
        if (!result.Succeeded)
        {
            if (result.ErrorType is ServiceErrorType.Forbidden or ServiceErrorType.NotFound)
            {
                return MapFailureResult(result.ErrorType);
            }

            TempData["ErrorMessage"] = result.ErrorMessage ?? "Randevu silinemedi.";
            return RedirectToAction(nameof(Details), new { id });
        }

        TempData["SuccessMessage"] = "Randevu kaydı silindi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> AvailableSlots(
        int serviceId,
        DateOnly date,
        int? veterinarianId,
        int? excludeAppointmentId,
        CancellationToken cancellationToken)
    {
        if (serviceId <= 0)
        {
            return Ok(Array.Empty<object>());
        }

        var slots = await _appointmentService.GetAvailableSlotsAsync(
            serviceId,
            date,
            veterinarianId,
            excludeAppointmentId,
            cancellationToken);

        return Ok(slots.Select(slot => new
        {
            slot.VeterinarianId,
            slot.VeterinarianName,
            startsAt = slot.StartsAt.ToString("HH:mm"),
            endsAt = slot.EndsAt.ToString("HH:mm")
        }));
    }

    private static void ApplyBookingOptions(AppointmentFormViewModel model, AppointmentBookingOptionsDto options)
    {
        model.PetOptions = options.Pets
            .Select(pet => new SelectListItem
            {
                Value = pet.Id.ToString(),
                Text = $"{pet.Name} ({pet.Species})",
                Selected = pet.Id == model.PetId
            })
            .ToList();

        model.ServiceOptions = options.Services;
        model.VeterinarianOptions = options.Veterinarians;
    }

    private string? GetCurrentUserId()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return string.IsNullOrWhiteSpace(userId) ? null : userId;
    }

    private AppointmentActor? GetMemberActor()
    {
        var userId = GetCurrentUserId();
        return userId is null ? null : new AppointmentActor(userId, IsAdmin: false, IsVeterinarian: false);
    }

    private IActionResult MapFailureResult(ServiceErrorType errorType) => errorType switch
    {
        ServiceErrorType.Forbidden => Forbid(),
        ServiceErrorType.NotFound => NotFound(),
        _ => BadRequest()
    };
}