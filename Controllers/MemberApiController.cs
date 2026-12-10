using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinerKlinigi.Models;
using VeterinerKlinigi.Services;
using VeterinerKlinigi.Services.Dtos;

namespace VeterinerKlinigi.Controllers;

[ApiController]
[Authorize(Roles = RoleNames.Member)]
[Route("api/member")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MemberApiController(IAppointmentService appointments, IVaccinationService vaccinations) : ControllerBase
{
    [HttpGet("available-slots")]
    public async Task<IActionResult> AvailableSlots(
        [Range(1, int.MaxValue)] int serviceId,
        [FromQuery, Required] DateOnly? date,
        [Range(1, int.MaxValue)] int? veterinarianId,
        [Range(1, int.MaxValue)] int? excludeAppointmentId,
        CancellationToken cancellationToken)
    {
        if (excludeAppointmentId is int appointmentId)
        {
            var detail = await appointments.GetAppointmentDetailAsync(appointmentId, CurrentActor(), cancellationToken);
            if (!detail.Succeeded)
            {
                return Failure(detail);
            }

            if (detail.Value!.Status != AppointmentStatus.Pending)
            {
                return Problem(statusCode: 409, detail: "Yalnızca bekleyen randevu düzenlenebilir.");
            }
        }

        var slots = await appointments.GetAvailableSlotsAsync(
            serviceId, date!.Value, veterinarianId, excludeAppointmentId, cancellationToken);
        return Ok(slots);
    }

    [HttpGet("pets/{petId:int}/vaccinations")]
    public async Task<IActionResult> Vaccinations(int petId, CancellationToken cancellationToken)
    {
        if (petId <= 0)
        {
            return Problem(statusCode: 400, detail: "Evcil hayvan kimliği pozitif olmalıdır.");
        }

        var result = await vaccinations.GetRecordsAsync(CurrentActor(), petId, cancellationToken);
        return result.Succeeded ? Ok(result.Value) : Failure(result);
    }

    private AppointmentActor CurrentActor() => new(User.FindFirstValue(ClaimTypes.NameIdentifier)!, false, false);

    private ObjectResult Failure(ServiceResult result) => result.ErrorType switch
    {
        ServiceErrorType.Validation => Problem(statusCode: 400, detail: result.ErrorMessage),
        ServiceErrorType.NotFound or ServiceErrorType.Forbidden => Problem(statusCode: 404),
        _ => Problem(statusCode: 500)
    };
}
