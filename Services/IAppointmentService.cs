using VeterinerKlinigi.Models;
using VeterinerKlinigi.Services.Dtos;

namespace VeterinerKlinigi.Services;

public interface IAppointmentService
{
    Task<AppointmentBookingOptionsDto> GetBookingOptionsAsync(string ownerId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AvailableTimeSlotDto>> GetAvailableSlotsAsync(
        int clinicServiceId,
        DateOnly date,
        int? veterinarianId = null,
        int? excludeAppointmentId = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AppointmentListItemDto>> GetMemberAppointmentsAsync(
        string ownerId,
        AppointmentStatus? status = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AppointmentListItemDto>> GetVeterinarianAppointmentsAsync(
        string veterinarianUserId,
        AppointmentStatus? status = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AppointmentListItemDto>> GetAdminAppointmentsAsync(
        AppointmentStatus? status = null,
        int? clinicId = null,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<AppointmentDetailDto>> GetAppointmentDetailAsync(
        int appointmentId,
        AppointmentActor actor,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<int>> CreateAppointmentAsync(
        string ownerId,
        AppointmentUpsertRequest request,
        CancellationToken cancellationToken = default);

    Task<ServiceResult> UpdateMemberAppointmentAsync(
        int appointmentId,
        string ownerId,
        AppointmentUpsertRequest request,
        CancellationToken cancellationToken = default);

    Task<ServiceResult> DeleteMemberAppointmentAsync(
        int appointmentId,
        string ownerId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult> DeleteAdminAppointmentAsync(
        int appointmentId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult> ChangeStatusAsync(
        int appointmentId,
        AppointmentStatus targetStatus,
        AppointmentActor actor,
        CancellationToken cancellationToken = default);

    Task<ServiceResult> UpsertExaminationNoteAsync(
        int appointmentId,
        string veterinarianUserId,
        string notes,
        CancellationToken cancellationToken = default);
}