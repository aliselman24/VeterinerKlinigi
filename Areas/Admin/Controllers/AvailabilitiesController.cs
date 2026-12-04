using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinerKlinigi.Areas.Admin.ViewModels;
using VeterinerKlinigi.Models;
using VeterinerKlinigi.Services;
using VeterinerKlinigi.Services.Dtos;

namespace VeterinerKlinigi.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = RoleNames.Admin)]
public sealed class AvailabilitiesController(IVeterinarianManagementService veterinarianService) : Controller
{
    private readonly IVeterinarianManagementService _veterinarianService = veterinarianService
        ?? throw new ArgumentNullException(nameof(veterinarianService));

    [HttpGet]
    public async Task<IActionResult> Create(int veterinarianId, CancellationToken cancellationToken)
    {
        var vet = await _veterinarianService.GetVeterinarianDetailAsync(veterinarianId, cancellationToken);
        if (vet is null)
        {
            return NotFound();
        }

        return View(new AvailabilityFormViewModel
        {
            VeterinarianId = vet.Id,
            VeterinarianName = vet.FullName,
            ClinicName = vet.ClinicName,
            ClinicWorkingHours = vet.ClinicWorkingHours
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AvailabilityFormViewModel model, CancellationToken cancellationToken)
    {
        var vet = await _veterinarianService.GetVeterinarianDetailAsync(model.VeterinarianId, cancellationToken);
        if (vet is null)
        {
            return NotFound();
        }

        model.VeterinarianName = vet.FullName;
        model.ClinicName = vet.ClinicName;
        model.ClinicWorkingHours = vet.ClinicWorkingHours;

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _veterinarianService.CreateAvailabilityAsync(
            new VeterinarianAvailabilityUpsertRequest(model.VeterinarianId, model.Date, model.StartsAt, model.EndsAt),
            cancellationToken);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Müsaitlik kaydı eklenemedi.");
            return View(model);
        }

        TempData["SuccessMessage"] = "Müsaitlik saati eklendi.";
        return RedirectToAction("Details", "Veterinarians", new { area = "Admin", id = model.VeterinarianId });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var availability = await _veterinarianService.GetAvailabilityAsync(id, cancellationToken);
        if (availability is null)
        {
            return NotFound();
        }

        var vet = await _veterinarianService.GetVeterinarianDetailAsync(availability.VeterinarianId, cancellationToken);
        if (vet is null)
        {
            return NotFound();
        }

        return View(new AvailabilityFormViewModel
        {
            Id = availability.Id,
            VeterinarianId = availability.VeterinarianId,
            VeterinarianName = availability.VeterinarianName,
            ClinicName = availability.ClinicName,
            Date = availability.Date,
            StartsAt = availability.StartsAt,
            EndsAt = availability.EndsAt,
            ClinicWorkingHours = vet.ClinicWorkingHours
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, AvailabilityFormViewModel model, CancellationToken cancellationToken)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        var existing = await _veterinarianService.GetAvailabilityAsync(id, cancellationToken);
        if (existing is null)
        {
            return NotFound();
        }

        var vet = await _veterinarianService.GetVeterinarianDetailAsync(existing.VeterinarianId, cancellationToken);
        if (vet is null)
        {
            return NotFound();
        }

        model.VeterinarianId = existing.VeterinarianId;
        model.VeterinarianName = existing.VeterinarianName;
        model.ClinicName = existing.ClinicName;
        model.ClinicWorkingHours = vet.ClinicWorkingHours;

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _veterinarianService.UpdateAvailabilityAsync(
            id,
            new VeterinarianAvailabilityUpsertRequest(existing.VeterinarianId, model.Date, model.StartsAt, model.EndsAt),
            cancellationToken);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Müsaitlik kaydı güncellenemedi.");
            return View(model);
        }

        TempData["SuccessMessage"] = "Müsaitlik saati güncellendi.";
        return RedirectToAction("Details", "Veterinarians", new { area = "Admin", id = existing.VeterinarianId });
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var availability = await _veterinarianService.GetAvailabilityAsync(id, cancellationToken);
        if (availability is null)
        {
            return NotFound();
        }

        return View(availability);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
    {
        var existing = await _veterinarianService.GetAvailabilityAsync(id, cancellationToken);
        var result = await _veterinarianService.DeleteAvailabilityAsync(id, cancellationToken);

        if (!result.Succeeded)
        {
            if (result.ErrorType == ServiceErrorType.NotFound)
            {
                return NotFound();
            }

            TempData["ErrorMessage"] = result.ErrorMessage ?? "Müsaitlik kaydı silinemedi.";
            return RedirectToAction("Details", "Veterinarians", new { area = "Admin", id = existing?.VeterinarianId });
        }

        TempData["SuccessMessage"] = "Müsaitlik saati silindi.";
        return RedirectToAction("Details", "Veterinarians", new { area = "Admin", id = result.Value });
    }
}