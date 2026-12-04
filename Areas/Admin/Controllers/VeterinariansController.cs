using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using VeterinerKlinigi.Areas.Admin.ViewModels;
using VeterinerKlinigi.Models;
using VeterinerKlinigi.Services;
using VeterinerKlinigi.Services.Dtos;

namespace VeterinerKlinigi.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = RoleNames.Admin)]
public sealed class VeterinariansController(
    IVeterinarianManagementService veterinarianService,
    IClinicManagementService clinicService) : Controller
{
    private readonly IVeterinarianManagementService _veterinarianService = veterinarianService
        ?? throw new ArgumentNullException(nameof(veterinarianService));
    private readonly IClinicManagementService _clinicService = clinicService
        ?? throw new ArgumentNullException(nameof(clinicService));

    [HttpGet]
    public async Task<IActionResult> Index(int? clinicId, CancellationToken cancellationToken)
    {
        var clinics = await _clinicService.GetClinicsAsync(cancellationToken);
        var veterinarians = await _veterinarianService.GetVeterinariansAsync(clinicId, cancellationToken);

        var options = clinics
            .Select(clinic => new SelectListItem
            {
                Value = clinic.Id.ToString(),
                Text = clinic.Name,
                Selected = clinicId.HasValue && clinic.Id == clinicId.Value
            })
            .ToList();

        return View(new VeterinarianIndexViewModel
        {
            SelectedClinicId = clinicId,
            ClinicOptions = options,
            Veterinarians = veterinarians
        });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var detail = await _veterinarianService.GetVeterinarianDetailAsync(id, cancellationToken);
        if (detail is null)
        {
            return NotFound();
        }

        return View(detail);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? clinicId, CancellationToken cancellationToken)
    {
        var clinics = await _clinicService.GetClinicsAsync(cancellationToken);
        if (clinics.Count == 0)
        {
            TempData["ErrorMessage"] = "Veteriner eklemeden önce en az bir klinik tanımlamanız gerekir.";
            return RedirectToAction("Create", "Clinics", new { area = "Admin" });
        }

        var selectedClinicId = clinicId.HasValue && clinics.Any(c => c.Id == clinicId.Value)
            ? clinicId.Value
            : clinics[0].Id;

        var model = new VeterinarianCreateViewModel { ClinicId = selectedClinicId };
        await PopulateCreateOptionsAsync(model, clinics, cancellationToken);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(VeterinarianCreateViewModel model, CancellationToken cancellationToken)
    {
        var clinics = await _clinicService.GetClinicsAsync(cancellationToken);
        await PopulateCreateOptionsAsync(model, clinics, cancellationToken);

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _veterinarianService.CreateVeterinarianAsync(
            new VeterinarianCreateRequest(
                model.ClinicId,
                model.FullName,
                model.Email,
                model.Password,
                model.SelectedSpecialtyIds ?? [],
                model.SelectedServiceIds ?? []),
            cancellationToken);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Veteriner hekim oluşturulamadı.");
            return View(model);
        }

        TempData["SuccessMessage"] = "Veteriner hekim ve giriş hesabı başarıyla oluşturuldu.";
        return RedirectToAction(nameof(Details), new { id = result.Value });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var detail = await _veterinarianService.GetVeterinarianDetailAsync(id, cancellationToken);
        if (detail is null)
        {
            return NotFound();
        }

        var model = new VeterinarianEditViewModel
        {
            Id = detail.Id,
            ClinicId = detail.ClinicId,
            ClinicName = detail.ClinicName,
            Email = detail.Email,
            FullName = detail.FullName,
            SelectedSpecialtyIds = detail.SpecialtyIds.ToList(),
            SelectedServiceIds = detail.ServiceIds.ToList(),
            SpecialtyOptions = await _clinicService.GetSpecialtiesAsync(cancellationToken),
            ClinicServiceOptions = await _clinicService.GetClinicServicesAsync(detail.ClinicId, cancellationToken)
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, VeterinarianEditViewModel model, CancellationToken cancellationToken)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        var detail = await _veterinarianService.GetVeterinarianDetailAsync(id, cancellationToken);
        if (detail is null)
        {
            return NotFound();
        }

        model.ClinicId = detail.ClinicId;
        model.ClinicName = detail.ClinicName;
        model.Email = detail.Email;
        model.SpecialtyOptions = await _clinicService.GetSpecialtiesAsync(cancellationToken);
        model.ClinicServiceOptions = await _clinicService.GetClinicServicesAsync(detail.ClinicId, cancellationToken);

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _veterinarianService.UpdateVeterinarianAsync(
            id,
            new VeterinarianUpdateRequest(
                model.FullName,
                model.SelectedSpecialtyIds ?? [],
                model.SelectedServiceIds ?? []),
            cancellationToken);

        if (!result.Succeeded)
        {
            if (result.ErrorType == ServiceErrorType.NotFound)
            {
                return NotFound();
            }

            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Veteriner hekim güncellenemedi.");
            return View(model);
        }

        TempData["SuccessMessage"] = "Veteriner hekim bilgileri güncellendi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var detail = await _veterinarianService.GetVeterinarianDetailAsync(id, cancellationToken);
        if (detail is null)
        {
            return NotFound();
        }

        return View(detail);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
    {
        var result = await _veterinarianService.DeleteVeterinarianAsync(id, cancellationToken);
        if (!result.Succeeded)
        {
            if (result.ErrorType == ServiceErrorType.NotFound)
            {
                return NotFound();
            }

            TempData["ErrorMessage"] = result.ErrorMessage ?? "Veteriner hekim silinemedi.";
            return RedirectToAction(nameof(Details), new { id });
        }

        TempData["SuccessMessage"] = "Veteriner hekim kaydı silindi.";
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateCreateOptionsAsync(
        VeterinarianCreateViewModel model,
        IReadOnlyList<ClinicListItemDto> clinics,
        CancellationToken cancellationToken)
    {
        model.ClinicOptions = clinics
            .Select(clinic => new SelectListItem
            {
                Value = clinic.Id.ToString(),
                Text = clinic.Name,
                Selected = clinic.Id == model.ClinicId
            })
            .ToList();

        model.SpecialtyOptions = await _clinicService.GetSpecialtiesAsync(cancellationToken);
        model.AllServiceOptions = await _clinicService.GetClinicServicesAsync(clinicId: null, cancellationToken);
    }
}