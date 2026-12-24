using BusTicketBooking.API.DTOs;

namespace BusTicketBooking.API.Services;

public interface IUserService
{
    Task<AuthResponseDto> RegisterAsync(RegisterDto dto);
    Task<ServiceResult<SignUpResponse>> RegisterMobilePassengerAsync(PassengerSignUpRequest request, CancellationToken cancellationToken = default);
    Task<AuthResponseDto> LoginAsync(LoginDto dto);
    Task<ServiceResult<BasicApiResponse>> RequestPasswordResetAsync(ForgotPasswordDto dto, CancellationToken cancellationToken = default);
    Task<ServiceResult<BasicApiResponse>> ResetPasswordWithCodeAsync(ResetPasswordWithCodeDto dto, CancellationToken cancellationToken = default);
    Task<ServiceResult<UserAuthDto>> GetProfileAsync(string userIdentifier);
    Task<ServiceResult<ProfileDetailsDto>> GetProfileDetailsAsync(string userIdentifier);
    Task<ServiceResult<ProfileDetailsDto>> UpdateProfileAsync(string userIdentifier, UpdateProfileDto dto);
    Task<ServiceResult<object?>> ChangePasswordAsync(string userIdentifier, ChangePasswordDto dto);

    // Admin User Management
    Task<IReadOnlyList<AdminUserDto>> GetAllUsersAsync(string? role = null, string? status = null, string? search = null);
    Task<UserSummaryDto> GetSummaryAsync();
    Task<IReadOnlyList<AdminUserDto>> GetActiveDriversAsync();
    Task<ServiceResult<AdminUserDto>> GetByIdAsync(string idOrCode);
    Task<ServiceResult<AdminUserDto>> CreateUserAsync(CreateUserDto dto);
    Task<ServiceResult<AdminUserDto>> UpdateUserAsync(string idOrCode, UpdateUserDto dto);
    Task<ServiceResult<AdminUserDto>> CreatePassengerAsync(CreatePassengerRequest dto);
    Task<ServiceResult<AdminUserDto>> GetPassengerAsync(string idOrCode);
    Task<ServiceResult<AdminUserDto>> UpdatePassengerAsync(string idOrCode, UpdatePassengerRequest dto);
    Task<ServiceResult<AdminUserDto>> ToggleStatusAsync(string idOrCode, string? currentAdminIdentifier);
    Task<ServiceResult<object?>> ResetPasswordAsync(string idOrCode, ResetPasswordDto dto);
    Task<ServiceResult<object?>> DeleteUserAsync(string idOrCode, string? currentAdminIdentifier);
}
