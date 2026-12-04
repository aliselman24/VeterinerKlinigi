using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinerKlinigi.Models;
using VeterinerKlinigi.Services;
using VeterinerKlinigi.Services.Dtos;
using VeterinerKlinigi.ViewModels;

namespace VeterinerKlinigi.Controllers;

[Authorize(Roles = RoleNames.Member)]
public sealed class PetsController(IPetManagementService petService) : Controller
{
    private readonly IPetManagementService _petService = petService
        ?? throw new ArgumentNullException(nameof(petService));

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var ownerId = GetCurrentUserId();
        if (ownerId is null)
        {
            return Challenge();
        }

        var pets = await _petService.GetOwnerPetsAsync(ownerId, cancellationToken);
        return View(pets);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var ownerId = GetCurrentUserId();
        if (ownerId is null)
        {
            return Challenge();
        }

        var result = await _petService.GetOwnerPetDetailAsync(id, ownerId, cancellationToken);
        if (!result.Succeeded)
        {
            return MapFailureResult(result.ErrorType);
        }

        return View(result.Value!);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View(new PetFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PetFormViewModel model, CancellationToken cancellationToken)
    {
        var ownerId = GetCurrentUserId();
        if (ownerId is null)
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _petService.CreatePetAsync(
            ownerId,
            new PetUpsertRequest(
                model.Name,
                model.Species,
                model.Breed,
                model.BirthDate!.Value,
                model.WeightKg!.Value),
            cancellationToken);

        if (!result.Succeeded)
        {
            if (result.ErrorType == ServiceErrorType.Forbidden)
            {
                return Forbid();
            }

            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Evcil hayvan eklenemedi.");
            return View(model);
        }

        TempData["SuccessMessage"] = "Evcil hayvan başarıyla eklendi.";
        return RedirectToAction(nameof(Details), new { id = result.Value });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var ownerId = GetCurrentUserId();
        if (ownerId is null)
        {
            return Challenge();
        }

        var result = await _petService.GetOwnerPetDetailAsync(id, ownerId, cancellationToken);
        if (!result.Succeeded)
        {
            return MapFailureResult(result.ErrorType);
        }

        var pet = result.Value!;
        return View(new PetFormViewModel
        {
            Id = pet.Id,
            Name = pet.Name,
            Species = pet.Species,
            Breed = pet.Breed,
            BirthDate = pet.BirthDate,
            WeightKg = pet.WeightKg
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, PetFormViewModel model, CancellationToken cancellationToken)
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

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _petService.UpdatePetAsync(
            id,
            ownerId,
            new PetUpsertRequest(
                model.Name,
                model.Species,
                model.Breed,
                model.BirthDate!.Value,
                model.WeightKg!.Value),
            cancellationToken);

        if (!result.Succeeded)
        {
            if (result.ErrorType is ServiceErrorType.Forbidden or ServiceErrorType.NotFound)
            {
                return MapFailureResult(result.ErrorType);
            }

            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Evcil hayvan güncellenemedi.");
            return View(model);
        }

        TempData["SuccessMessage"] = "Evcil hayvan bilgileri güncellendi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var ownerId = GetCurrentUserId();
        if (ownerId is null)
        {
            return Challenge();
        }

        var result = await _petService.GetOwnerPetDetailAsync(id, ownerId, cancellationToken);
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

        var result = await _petService.DeletePetAsync(id, ownerId, cancellationToken);
        if (!result.Succeeded)
        {
            if (result.ErrorType is ServiceErrorType.Forbidden or ServiceErrorType.NotFound)
            {
                return MapFailureResult(result.ErrorType);
            }

            TempData["ErrorMessage"] = result.ErrorMessage ?? "Evcil hayvan silinemedi.";
            return RedirectToAction(nameof(Details), new { id });
        }

        TempData["SuccessMessage"] = "Evcil hayvan kaydı silindi.";
        return RedirectToAction(nameof(Index));
    }

    private string? GetCurrentUserId()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return string.IsNullOrWhiteSpace(userId) ? null : userId;
    }

    private IActionResult MapFailureResult(ServiceErrorType errorType) => errorType switch
    {
        ServiceErrorType.Forbidden => Forbid(),
        ServiceErrorType.NotFound => NotFound(),
        _ => BadRequest()
    };
}