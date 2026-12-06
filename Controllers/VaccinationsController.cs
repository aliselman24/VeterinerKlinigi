using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using VeterinerKlinigi.Models;
using VeterinerKlinigi.Services;
using VeterinerKlinigi.Services.Dtos;
using VeterinerKlinigi.ViewModels;

namespace VeterinerKlinigi.Controllers;

[Authorize(Roles = $"{RoleNames.Member},{RoleNames.Veterinarian},{RoleNames.Admin}")]
public sealed class VaccinationsController(IVaccinationService vaccinationService) : Controller
{
    private readonly IVaccinationService _vaccinationService = vaccinationService
        ?? throw new ArgumentNullException(nameof(vaccinationService));

    [HttpGet]
    public async Task<IActionResult> Index(int? petId, CancellationToken cancellationToken)
    {
        var actor = GetActor();
        if (actor is null)
        {
            return Challenge();
        }

        var recordsResult = await _vaccinationService.GetRecordsAsync(actor, petId, cancellationToken);
        if (!recordsResult.Succeeded)
        {
            return MapFailureResult(recordsResult.ErrorType);
        }

        var petOptions = await GetPetSelectListAsync(actor, petId, cancellationToken);
        return View(new VaccinationIndexViewModel
        {
            SelectedPetId = petId,
            PetOptions = petOptions,
            Records = recordsResult.Value!
        });
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? petId, CancellationToken cancellationToken)
    {
        var actor = GetActor();
        if (actor is null)
        {
            return Challenge();
        }

        var petOptions = await GetPetSelectListAsync(actor, petId, cancellationToken);
        if (petOptions.Count == 0)
        {
            TempData["ErrorMessage"] = "Aşı kaydı ekleyebileceğiniz bir evcil hayvan bulunmuyor.";
            return RedirectToAction(nameof(Index));
        }

        if (petId.HasValue && !petOptions.Any(option => option.Value == petId.Value.ToString()))
        {
            return Forbid();
        }

        var selectedPetId = petId ?? int.Parse(petOptions[0].Value);
        return View(new VaccinationFormViewModel
        {
            PetId = selectedPetId,
            PetOptions = petOptions
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(VaccinationFormViewModel model, CancellationToken cancellationToken)
    {
        var actor = GetActor();
        if (actor is null)
        {
            return Challenge();
        }

        model.PetOptions = await GetPetSelectListAsync(actor, model.PetId, cancellationToken);

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _vaccinationService.CreateRecordAsync(
            new VaccinationUpsertRequest(
                model.PetId,
                model.VaccineName,
                model.AdministeredOn!.Value,
                model.NextDoseOn),
            actor,
            cancellationToken);

        if (!result.Succeeded)
        {
            if (result.ErrorType is ServiceErrorType.Forbidden or ServiceErrorType.NotFound)
            {
                return MapFailureResult(result.ErrorType);
            }

            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Aşı kaydı eklenemedi.");
            return View(model);
        }

        TempData["SuccessMessage"] = "Aşı kaydı eklendi.";
        return RedirectToAction(nameof(Index), new { petId = model.PetId });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var actor = GetActor();
        if (actor is null)
        {
            return Challenge();
        }

        var result = await _vaccinationService.GetRecordAsync(id, actor, cancellationToken);
        if (!result.Succeeded)
        {
            return MapFailureResult(result.ErrorType);
        }

        var record = result.Value!;
        return View(new VaccinationFormViewModel
        {
            Id = record.Id,
            PetId = record.PetId,
            VaccineName = record.VaccineName,
            AdministeredOn = record.AdministeredOn,
            NextDoseOn = record.NextDoseOn,
            PetOptions = await GetPetSelectListAsync(actor, record.PetId, cancellationToken)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, VaccinationFormViewModel model, CancellationToken cancellationToken)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        var actor = GetActor();
        if (actor is null)
        {
            return Challenge();
        }

        model.PetOptions = await GetPetSelectListAsync(actor, model.PetId, cancellationToken);

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _vaccinationService.UpdateRecordAsync(
            id,
            new VaccinationUpsertRequest(
                model.PetId,
                model.VaccineName,
                model.AdministeredOn!.Value,
                model.NextDoseOn),
            actor,
            cancellationToken);

        if (!result.Succeeded)
        {
            if (result.ErrorType is ServiceErrorType.Forbidden or ServiceErrorType.NotFound)
            {
                return MapFailureResult(result.ErrorType);
            }

            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Aşı kaydı güncellenemedi.");
            return View(model);
        }

        TempData["SuccessMessage"] = "Aşı kaydı güncellendi.";
        return RedirectToAction(nameof(Index), new { petId = model.PetId });
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var actor = GetActor();
        if (actor is null)
        {
            return Challenge();
        }

        var result = await _vaccinationService.GetRecordAsync(id, actor, cancellationToken);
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
        var actor = GetActor();
        if (actor is null)
        {
            return Challenge();
        }

        var result = await _vaccinationService.DeleteRecordAsync(id, actor, cancellationToken);
        if (!result.Succeeded)
        {
            if (result.ErrorType is ServiceErrorType.Forbidden or ServiceErrorType.NotFound)
            {
                return MapFailureResult(result.ErrorType);
            }

            TempData["ErrorMessage"] = result.ErrorMessage ?? "Aşı kaydı silinemedi.";
            return RedirectToAction(nameof(Index));
        }

        TempData["SuccessMessage"] = "Aşı kaydı silindi.";
        return RedirectToAction(nameof(Index), new { petId = result.Value });
    }

    private async Task<IReadOnlyList<SelectListItem>> GetPetSelectListAsync(
        AppointmentActor actor,
        int? selectedPetId,
        CancellationToken cancellationToken)
    {
        var pets = await _vaccinationService.GetAccessiblePetsAsync(actor, cancellationToken);
        return pets
            .Select(pet => new SelectListItem
            {
                Value = pet.Id.ToString(),
                Text = $"{pet.Name} ({pet.Species})",
                Selected = selectedPetId.HasValue && pet.Id == selectedPetId.Value
            })
            .ToList();
    }

    private AppointmentActor? GetActor()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return null;
        }

        return new AppointmentActor(
            userId,
            IsAdmin: User.IsInRole(RoleNames.Admin),
            IsVeterinarian: User.IsInRole(RoleNames.Veterinarian));
    }

    private IActionResult MapFailureResult(ServiceErrorType errorType) => errorType switch
    {
        ServiceErrorType.Forbidden => Forbid(),
        ServiceErrorType.NotFound => NotFound(),
        _ => BadRequest()
    };
}