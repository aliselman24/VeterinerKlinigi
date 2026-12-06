using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using VeterinerKlinigi.Services.Dtos;

namespace VeterinerKlinigi.ViewModels;

public sealed class VaccinationIndexViewModel
{
    public int? SelectedPetId { get; init; }
    public required IReadOnlyList<SelectListItem> PetOptions { get; init; }
    public required IReadOnlyList<VaccinationRecordDto> Records { get; init; }
}

public sealed class VaccinationFormViewModel : IValidatableObject
{
    public int Id { get; set; }

    [Display(Name = "Evcil Hayvan")]
    [Range(1, int.MaxValue, ErrorMessage = "Lütfen bir evcil hayvan seçiniz.")]
    public int PetId { get; set; }

    [Display(Name = "Aşı Adı")]
    [Required(ErrorMessage = "Aşı adı zorunludur.")]
    [StringLength(120, ErrorMessage = "Aşı adı en fazla 120 karakter olabilir.")]
    public string VaccineName { get; set; } = string.Empty;

    [Display(Name = "Yapıldığı Tarih")]
    [Required(ErrorMessage = "Yapıldığı tarih zorunludur.")]
    public DateOnly? AdministeredOn { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    [Display(Name = "Bir Sonraki Doz Tarihi (Opsiyonel)")]
    public DateOnly? NextDoseOn { get; set; }

    public IReadOnlyList<SelectListItem> PetOptions { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (AdministeredOn.HasValue)
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            if (AdministeredOn.Value > today)
            {
                yield return new ValidationResult(
                    "Yapıldığı tarih bugünden ileri olamaz.",
                    [nameof(AdministeredOn)]);
            }

            if (NextDoseOn.HasValue && NextDoseOn.Value < AdministeredOn.Value)
            {
                yield return new ValidationResult(
                    "Bir sonraki doz tarihi yapıldığı tarihten önce olamaz.",
                    [nameof(NextDoseOn)]);
            }
        }
    }
}