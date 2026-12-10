using System.ComponentModel;
using System.Security.Claims;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using VeterinerKlinigi.Services;
using VeterinerKlinigi.Services.Dtos;

namespace VeterinerKlinigi.Infrastructure;

[McpServerToolType]
public sealed class MemberMcpTools(
    IHttpContextAccessor context,
    IAppointmentService appointments,
    IVaccinationService vaccinations)
{
    [McpServerTool(Name = "uygun_saatler", ReadOnly = true)]
    [Description("Bir hizmet için seçilen tarihte rezervasyona açık hekim ve saatleri listeler.")]
    public Task<IReadOnlyList<AvailableTimeSlotDto>> AvailableSlots(
        int hizmetId, DateOnly tarih, CancellationToken cancellationToken)
    {
        _ = OwnerId();
        if (hizmetId <= 0 || tarih == default)
        {
            throw new McpException("Pozitif hizmet kimliği ve geçerli bir tarih gereklidir.");
        }

        return appointments.GetAvailableSlotsAsync(hizmetId, tarih, cancellationToken: cancellationToken);
    }

    [McpServerTool(Name = "asi_takvimi", ReadOnly = true)]
    [Description("Üyenin kendi evcil hayvanının aşı geçmişini ve yaklaşan dozlarını getirir.")]
    public async Task<PetVaccinationScheduleDto> VaccinationSchedule(string hayvanAdi, CancellationToken cancellationToken)
    {
        var result = await vaccinations.GetOwnerPetScheduleByNameAsync(OwnerId(), hayvanAdi, cancellationToken);
        return ValueOrError(result);
    }

    [McpServerTool(Name = "randevu_olustur", Destructive = false, Idempotent = false)]
    [Description("Üyenin kendi evcil hayvanı için bekleyen randevu oluşturur. Yazmadan önce kullanıcı onayı alın.")]
    public async Task<object> CreateAppointment(
        int hayvanId, int hekimId, int hizmetId, DateOnly tarih, TimeOnly saat, CancellationToken cancellationToken)
    {
        var request = new AppointmentUpsertRequest(hayvanId, hekimId, hizmetId, tarih, saat);
        var result = await appointments.CreateAppointmentAsync(OwnerId(), request, cancellationToken);
        return new { id = ValueOrError(result), durum = "Bekliyor" };
    }

    private string OwnerId() =>
        context.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new McpException("Üye oturumu doğrulanamadı.");

    private static TValue ValueOrError<TValue>(ServiceResult<TValue> result)
    {
        if (result.Succeeded)
        {
            return result.Value!;
        }

        throw new McpException(result.ErrorType switch
        {
            ServiceErrorType.Forbidden or ServiceErrorType.NotFound => "Kayıt bulunamadı veya erişim yok.",
            ServiceErrorType.Unexpected => "İşlem tamamlanamadı.",
            _ => result.ErrorMessage ?? "İşlem tamamlanamadı."
        });
    }
}
