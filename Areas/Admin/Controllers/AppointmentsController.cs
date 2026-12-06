using System.Security.Claims;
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
public sealed class AppointmentsController(
    IAppointmentService appointmentService,
    IClinicManagementService clinicService) : Controller
{
    private readonly IAppointmentService _appointmentService = appointmentService
        ?? throw new ArgumentNullException(nameof(appointmentService));
    private readonly IClinicManagementService _clinicService = clinicService
        ?? throw new ArgumentNullException(nameof(clinicService));

    [HttpGet]
    public async Task<IActionResult> Index(
        AppointmentStatus? status,
        int? clinicId,
        CancellationToken cancellationToken)
    {
        var clinics = await _clinicService.GetClinicsAsync(cancellationToken);
        var appointments = await _appointmentService.GetAdminAppointmentsAsync(status, clinicId, cancellationToken);

        var clinicOptions = clinics
            .Select(clinic => new SelectListItem
            {
                Value = clinic.Id.ToString(),
                Text = clinic.Name,
                Selected = clinicId.HasValue && clinic.Id == clinicId.Value
            })
            .ToList();

        return View(new AdminAppointmentIndexViewModel
        {
            SelectedStatus = status,
            SelectedClinicId = clinicId,
            ClinicOptions = clinicOptions,
            Appointments = appointments
        });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var actor = GetAdminActor();
        if (actor is null)
        {
            return Challenge();
        }

        var result = await _appointmentService.GetAppointmentDetailAsync(id, actor, cancellationToken);
        if (!result.Succeeded)
        {
            return result.ErrorType == ServiceErrorType.NotFound ? NotFound() : Forbid();
        }

        return View(result.Value!);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Approve(int id, CancellationToken cancellationToken) =>
        ChangeStatusCoreAsync(id, AppointmentStatus.Approved, "Randevu onaylandı.", cancellationToken);

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Reject(int id, CancellationToken cancellationToken) =>
        ChangeStatusCoreAsync(id, AppointmentStatus.Rejected, "Randevu reddedildi.", cancellationToken);

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Complete(int id, CancellationToken cancellationToken) =>
        ChangeStatusCoreAsync(id, AppointmentStatus.Completed, "Randevu tamamlandı olarak işaretlendi.", cancellationToken);

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var result = await _appointmentService.DeleteAdminAppointmentAsync(id, cancellationToken);
        if (!result.Succeeded)
        {
            if (result.ErrorType == ServiceErrorType.NotFound)
            {
                return NotFound();
            }

            TempData["ErrorMessage"] = result.ErrorMessage ?? "Randevu silinemedi.";
            return RedirectToAction(nameof(Details), new { id });
        }

        TempData["SuccessMessage"] = "Randevu silindi.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> ChangeStatusCoreAsync(
        int id,
        AppointmentStatus targetStatus,
        string successMessage,
        CancellationToken cancellationToken)
    {
        var actor = GetAdminActor();
        if (actor is null)
        {
            return Challenge();
        }

        var result = await _appointmentService.ChangeStatusAsync(id, targetStatus, actor, cancellationToken);
        if (!result.Succeeded)
        {
            if (result.ErrorType == ServiceErrorType.NotFound)
            {
                return NotFound();
            }

            TempData["ErrorMessage"] = result.ErrorMessage ?? "Randevu durumu güncellenemedi.";
            return RedirectToAction(nameof(Details), new { id });
        }

        TempData["SuccessMessage"] = successMessage;
        return RedirectToAction(nameof(Details), new { id });
    }

    private AppointmentActor? GetAdminActor()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return string.IsNullOrWhiteSpace(userId)
            ? null
            : new AppointmentActor(userId, IsAdmin: true, IsVeterinarian: User.IsInRole(RoleNames.Veterinarian));
    }
}