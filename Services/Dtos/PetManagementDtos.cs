namespace VeterinerKlinigi.Services.Dtos;

public sealed record PetListItemDto(
    int Id,
    string Name,
    string Species,
    string Breed,
    DateOnly BirthDate,
    decimal WeightKg,
    int VaccinationCount,
    int AppointmentCount);

public sealed record PetDetailDto(
    int Id,
    string Name,
    string Species,
    string Breed,
    DateOnly BirthDate,
    decimal WeightKg,
    int VaccinationCount,
    int AppointmentCount);

public sealed record PetUpsertRequest(
    string Name,
    string Species,
    string Breed,
    DateOnly BirthDate,
    decimal WeightKg);

public static class PetAgeFormatter
{
    public static string Format(DateOnly birthDate, DateOnly? referenceDate = null)
    {
        var today = referenceDate ?? DateOnly.FromDateTime(DateTime.Today);
        if (birthDate > today)
        {
            return "Geçersiz tarih";
        }

        var years = today.Year - birthDate.Year;
        var months = today.Month - birthDate.Month;

        if (today.Day < birthDate.Day)
        {
            months--;
        }

        if (months < 0)
        {
            years--;
            months += 12;
        }

        if (years <= 0)
        {
            return months <= 0 ? "1 aydan küçük" : $"{months} aylık";
        }

        return months == 0 ? $"{years} yaş" : $"{years} yaş {months} ay";
    }
}