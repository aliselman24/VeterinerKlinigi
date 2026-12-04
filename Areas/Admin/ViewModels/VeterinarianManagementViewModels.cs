using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using VeterinerKlinigi.Services.Dtos;

namespace VeterinerKlinigi.Areas.Admin.ViewModels;

public sealed class VeterinarianIndexViewModel
{
    public int? SelectedClinicId { get; init; }
    public required IReadOnlyList<SelectListItem> ClinicOptions { get; init; }
    public required IReadOnlyList<VeterinarianListItemDto> Veterinarians { get; init; }
}

public sealed class VeterinarianCreateViewModel
{
    [Display(Name = "Klinik")]
    [Range(1, int.MaxValue, ErrorMessage = "Lütfen bir klinik seçiniz.")]
    public int ClinicId { get; set; }

    [Display(Name = "Ad Soyad")]
    [Required(ErrorMessage = "Hekim adı soyadı zorunludur.")]
    [StringLength(120, ErrorMessage = "Ad soyad en fazla 120 karakter olabilir.")]
    public string FullName { get; set; } = string.Empty;

    [Display(Name = "Giriş E-postası")]
    [Required(ErrorMessage = "E-posta adresi zorunludur.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")]
    public string Email { get; set; } = string.Empty;

    [Display(Name = "Başlangıç Parolası")]
    [Required(ErrorMessage = "Parola zorunludur.")]
    [StringLength(100, MinimumLength = 6, ErrorMessage = "Parola en az 6 karakter olmalıdır.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    public List<int> SelectedSpecialtyIds { get; set; } = [];
    public List<int> SelectedServiceIds { get; set; } = [];

    public IReadOnlyList<SelectListItem> ClinicOptions { get; set; } = [];
    public IReadOnlyList<SpecialtyItemDto> SpecialtyOptions { get; set; } = [];
    public IReadOnlyList<ClinicServiceItemDto> AllServiceOptions { get; set; } = [];
}

public sealed class VeterinarianEditViewModel
{
    public int Id { get; set; }
    public int ClinicId { get; set; }
    public string ClinicName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;

    [Display(Name = "Ad Soyad")]
    [Required(ErrorMessage = "Hekim adı soyadı zorunludur.")]
    [StringLength(120, ErrorMessage = "Ad soyad en fazla 120 karakter olabilir.")]
    public string FullName { get; set; } = string.Empty;

    public List<int> SelectedSpecialtyIds { get; set; } = [];
    public List<int> SelectedServiceIds { get; set; } = [];

    public IReadOnlyList<SpecialtyItemDto> SpecialtyOptions { get; set; } = [];
    public IReadOnlyList<ClinicServiceItemDto> ClinicServiceOptions { get; set; } = [];
}

public sealed class AvailabilityFormViewModel : IValidatableObject
{
    public int Id { get; set; }

    [Required]
    public int VeterinarianId { get; set; }

    public string VeterinarianName { get; set; } = string.Empty;
    public string ClinicName { get; set; } = string.Empty;

    [Display(Name = "Tarih")]
    [Required(ErrorMessage = "Tarih zorunludur.")]
    public DateOnly Date { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(1));

    [Display(Name = "Başlangıç Saati")]
    [Required(ErrorMessage = "Başlangıç saati zorunludur.")]
    public TimeOnly StartsAt { get; set; } = new(9, 0);

    [Display(Name = "Bitiş Saati")]
    [Required(ErrorMessage = "Bitiş saati zorunludur.")]
    public TimeOnly EndsAt { get; set; } = new(17, 0);

    public IReadOnlyList<ClinicWorkingHourDto> ClinicWorkingHours { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (StartsAt >= EndsAt)
        {
            yield return new ValidationResult(
                "Başlangıç saati bitiş saatinden önce olmalıdır.",
                [nameof(EndsAt)]);
        }
    }
}