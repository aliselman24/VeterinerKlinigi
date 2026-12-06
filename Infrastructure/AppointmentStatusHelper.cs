using VeterinerKlinigi.Models;

namespace VeterinerKlinigi.Infrastructure;

public static class AppointmentStatusHelper
{
    public static string GetTurkishName(AppointmentStatus status) => status switch
    {
        AppointmentStatus.Pending => "Bekliyor",
        AppointmentStatus.Approved => "Onaylandı",
        AppointmentStatus.Rejected => "Reddedildi",
        AppointmentStatus.Completed => "Tamamlandı",
        _ => status.ToString()
    };

    public static string GetBadgeCssClass(AppointmentStatus status) => status switch
    {
        AppointmentStatus.Pending => "status-badge status-pending",
        AppointmentStatus.Approved => "status-badge status-approved",
        AppointmentStatus.Rejected => "status-badge status-rejected",
        AppointmentStatus.Completed => "status-badge status-completed",
        _ => "status-badge"
    };
}