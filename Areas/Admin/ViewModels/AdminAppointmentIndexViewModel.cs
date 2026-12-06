using Microsoft.AspNetCore.Mvc.Rendering;
using VeterinerKlinigi.Models;
using VeterinerKlinigi.Services.Dtos;

namespace VeterinerKlinigi.Areas.Admin.ViewModels;

public sealed class AdminAppointmentIndexViewModel
{
    public AppointmentStatus? SelectedStatus { get; init; }
    public int? SelectedClinicId { get; init; }
    public required IReadOnlyList<SelectListItem> ClinicOptions { get; init; }
    public required IReadOnlyList<AppointmentListItemDto> Appointments { get; init; }
}