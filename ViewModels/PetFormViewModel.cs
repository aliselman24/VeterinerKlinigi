using System.ComponentModel.DataAnnotations;

namespace VeterinerKlinigi.ViewModels;

public sealed class PetFormViewModel : IValidatableObject
{
    public int Id { get; set; }

    [Display(Name = "Adı")]
    [Required(ErrorMessage = "Evcil hayvan adı zorunludur.")]
    [StringLength(80, ErrorMessage = "Ad en fazla 80 karakter olabilir.")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Türü")]
    [Required(ErrorMessage = "Tür bilgisi zorunludur.")]
    [StringLength(80, ErrorMessage = "Tür en fazla 80 karakter olabilir.")]
    public string Species { get; set; } = string.Empty;

    [Display(Name = "Irkı")]
    [Required(ErrorMessage = "Irk bilgisi zorunludur.")]
    [StringLength(80, ErrorMessage = "Irk en fazla 80 karakter olabilir.")]
    public string Breed { get; set; } = string.Empty;

    [Display(Name = "Doğum Tarihi")]
    [Required(ErrorMessage = "Doğum tarihi zorunludur.")]
    public DateOnly? BirthDate { get; set; }

    [Display(Name = "Kilo (kg)")]
    [Required(ErrorMessage = "Kilo bilgisi zorunludur.")]
    [Range(typeof(decimal), "0.001", "99999.999", ParseLimitsInInvariantCulture = true,
        ErrorMessage = "Kilo 0,001 ile 99.999,999 kg arasında olmalıdır.")]
    public decimal? WeightKg { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (BirthDate.HasValue)
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            if (BirthDate.Value > today)
            {
                yield return new ValidationResult(
                    "Doğum tarihi bugünden ileri bir tarih olamaz.",
                    [nameof(BirthDate)]);
            }
            else if (BirthDate.Value < new DateOnly(1950, 1, 1))
            {
                yield return new ValidationResult(
                    "Geçerli bir doğum tarihi giriniz.",
                    [nameof(BirthDate)]);
            }
        }
    }
}