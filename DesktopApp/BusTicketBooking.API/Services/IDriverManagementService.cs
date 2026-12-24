using BusTicketBooking.API.DTOs;

namespace BusTicketBooking.API.Services;

public interface IDriverManagementService
{
    Task<IReadOnlyList<DriverResponse>> GetAllAsync(
        string? status,
        string? search,
        CancellationToken cancellationToken);

    Task<DriverResponse?> GetByIdAsync(Guid driverId, CancellationToken cancellationToken);

    Task<ServiceResult<DriverResponse>> CreateAsync(
        CreateDriverRequest request,
        CancellationToken cancellationToken);

    Task<ServiceResult<DriverResponse>> UpdateAsync(
        Guid driverId,
        UpdateDriverRequest request,
        CancellationToken cancellationToken);

    Task<ServiceResult<DriverResponse>> UpdateStatusAsync(
        Guid driverId,
        UpdateDriverStatusRequest request,
        CancellationToken cancellationToken);

    Task<ServiceResult<object?>> ResetPasswordAsync(
        Guid driverId,
        ResetDriverPasswordRequest request,
        CancellationToken cancellationToken);
}
