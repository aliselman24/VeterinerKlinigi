using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinerKlinigi.Models;
using VeterinerKlinigi.Services;
using VeterinerKlinigi.Services.Dtos;
using VeterinerKlinigi.ViewModels;

namespace VeterinerKlinigi.Controllers;

[Authorize(Roles = RoleNames.Veterinarian)]
public sealed class VetAppointmentsController(IAppointmentService appointmentService) : Controller
{
    private readonly IAppointmentService _appointmentService = appointmentService
        ?? throw new ArgumentNullException(nameof(appointmentService));

    [HttpGet]
    public async Task<IActionResult> Index(AppointmentStatus? status, CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId is null)
        {
            return Challenge();
        }

        var appointments = await _appointmentService.GetVeterinarianAppointmentsAsync(userId, status, cancellationToken);
        return View(new AppointmentListViewModel
        {
            SelectedStatus = status,
            Appointments = appointments
        });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var actor = GetVetActor();
        if (actor is null)
        {
            return Challenge();
        }

        var result = await _appointmentService.GetAppointmentDetailAsync(id, actor, cancellationToken);
        if (!result.Succeeded)
        {
            return MapFailureResult(result.ErrorType);
        }

        var appointment = result.Value!;
        return View(new VetAppointmentDetailViewModel
        {
            Appointment = appointment,
            Notes = appointment.ExaminationNote?.Notes ?? string.Empty
        });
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
        ChangeStatusCoreAsync(id, AppointmentStatus.Completed, "Randevu tamamlandı. Şimdi muayene notu girebilirsiniz.", cancellationToken);

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveExaminationNote(int id, string notes, CancellationToken cancellationToken)
    {
        var actor = GetVetActor();
        if (actor is null)
        {
            return Challenge();
        }

        var result = await _appointmentService.UpsertExaminationNoteAsync(id, actor.UserId, notes, cancellationToken);
        if (!result.Succeeded)
        {
            if (result.ErrorType is ServiceErrorType.Forbidden or ServiceErrorType.NotFound)
            {
                return MapFailureResult(result.ErrorType);
            }

            TempData["ErrorMessage"] = result.ErrorMessage ?? "Muayene notu kaydedilemedi.";
            return RedirectToAction(nameof(Details), new { id });
        }

        TempData["SuccessMessage"] = "Muayene notu kaydedildi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task<IActionResult> ChangeStatusCoreAsync(
        int id,
        AppointmentStatus targetStatus,
        string successMessage,
        CancellationToken cancellationToken)
    {
        var actor = GetVetActor();
        if (actor is null)
        {
            return Challenge();
        }

        var result = await _appointmentService.ChangeStatusAsync(id, targetStatus, actor, cancellationToken);
        if (!result.Succeeded)
        {
            if (result.ErrorType is ServiceErrorType.Forbidden or ServiceErrorType.NotFound)
            {
                return MapFailureResult(result.ErrorType);
            }

            TempData["ErrorMessage"] = result.ErrorMessage ?? "Randevu durumu güncellenemedi.";
            return RedirectToAction(nameof(Details), new { id });
        }

        TempData["SuccessMessage"] = successMessage;
        return RedirectToAction(nameof(Details), new { id });
    }

    private string? GetCurrentUserId()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return string.IsNullOrWhiteSpace(userId) ? null : userId;
    }

    private AppointmentActor? GetVetActor()
    {
        var userId = GetCurrentUserId();
        return userId is null ? null : new AppointmentActor(userId, IsAdmin: false, IsVeterinarian: true);
    }

    private IActionResult MapFailureResult(ServiceErrorType errorType) => errorType switch
    {
        ServiceErrorType.Forbidden => Forbid(),
        ServiceErrorType.NotFound => NotFound(),
        _ => BadRequest()
    };
}