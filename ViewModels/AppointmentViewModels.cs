using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using VeterinerKlinigi.Models;
using VeterinerKlinigi.Services.Dtos;

namespace VeterinerKlinigi.ViewModels;

public sealed class AppointmentListViewModel
{
    public AppointmentStatus? SelectedStatus { get; init; }
    public required IReadOnlyList<AppointmentListItemDto> Appointments { get; init; }
}

public sealed class AppointmentFormViewModel
{
    public int Id { get; set; }

    [Display(Name = "Evcil Hayvan")]
    [Range(1, int.MaxValue, ErrorMessage = "Lütfen bir evcil hayvan seçiniz.")]
    public int PetId { get; set; }

    [Display(Name = "Klinik Hizmeti")]
    [Range(1, int.MaxValue, ErrorMessage = "Lütfen bir hizmet seçiniz.")]
    public int ClinicServiceId { get; set; }

    [Display(Name = "Veteriner Hekim")]
    [Range(1, int.MaxValue, ErrorMessage = "Lütfen bir veteriner hekim seçiniz.")]
    public int VeterinarianId { get; set; }

    [Display(Name = "Randevu Tarihi")]
    [Required(ErrorMessage = "Randevu tarihi zorunludur.")]
    public DateOnly Date { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(1));

    [Display(Name = "Başlangıç Saati")]
    [Required(ErrorMessage = "Randevu saati zorunludur.")]
    public TimeOnly StartTime { get; set; } = new(10, 0);

    public IReadOnlyList<SelectListItem> PetOptions { get; set; } = [];
    public IReadOnlyList<AppointmentBookableServiceDto> ServiceOptions { get; set; } = [];
    public IReadOnlyList<AppointmentBookableVetDto> VeterinarianOptions { get; set; } = [];
}

public sealed class VetAppointmentDetailViewModel
{
    public required AppointmentDetailDto Appointment { get; init; }

    [Display(Name = "Muayene Notu")]
    [Required(ErrorMessage = "Muayene notu zorunludur.")]
    [StringLength(2000, ErrorMessage = "Muayene notu en fazla 2000 karakter olabilir.")]
    public string Notes { get; set; } = string.Empty;
}