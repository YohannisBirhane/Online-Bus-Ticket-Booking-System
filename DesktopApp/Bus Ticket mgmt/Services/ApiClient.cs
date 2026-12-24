using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;

namespace Bus_Ticket_mgmt.Services
{
    /// <summary>
    /// Presentation-layer HTTP client for communicating with BusTicketBooking.API (Three-Tier Architecture).
    /// Matches the Chapter 5 reference pattern without referencing Data or API projects directly.
    /// </summary>
    internal class ApiClient
    {
        private readonly HttpClient _httpClient;

        public ApiClient(string? baseUrl = null)
        {
            _httpClient = new HttpClient
            {
                BaseAddress = new Uri(
                    baseUrl ??
                    Environment.GetEnvironmentVariable("BUS_TICKET_API_URL") ??
                    "http://localhost:5014")
            };
        }

        public void SetBearerToken(string? token)
        {
            _httpClient.DefaultRequestHeaders.Authorization = string.IsNullOrWhiteSpace(token)
                ? null
                : new AuthenticationHeaderValue("Bearer", token);
        }

        public async Task<ApiAuthResponseDto?> LoginAsync(ApiLoginDto request)
        {
            SetBearerToken(null);
            var response = await _httpClient.PostAsJsonAsync("api/auth/login", request).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                response.Dispose();
                response = await _httpClient.PostAsJsonAsync("api/Users/login", request).ConfigureAwait(false);
            }

            using (response)
            {
                if (response.StatusCode != HttpStatusCode.OK &&
                    response.StatusCode != HttpStatusCode.Unauthorized &&
                    response.StatusCode != HttpStatusCode.BadRequest)
                {
                    await EnsureSuccessAsync(response).ConfigureAwait(false);
                }

                var auth = await response.Content.ReadFromJsonAsync<ApiAuthResponseDto>().ConfigureAwait(false);
                if (auth is { Success: true } && !string.IsNullOrWhiteSpace(auth.Token))
                {
                    SetBearerToken(auth.Token);
                }
                return auth;
            }
        }

        public async Task<List<ApiUserDto>?> GetAllUsersAsync(
            string? role = null,
            string? status = null,
            string? search = null)
        {
            var query = new List<string>();
            if (!string.IsNullOrWhiteSpace(role))
            {
                query.Add("role=" + Uri.EscapeDataString(role));
            }
            if (!string.IsNullOrWhiteSpace(status))
            {
                query.Add("status=" + Uri.EscapeDataString(status));
            }
            if (!string.IsNullOrWhiteSpace(search))
            {
                query.Add("search=" + Uri.EscapeDataString(search));
            }

            var path = "api/Users";
            if (query.Count > 0)
            {
                path += "?" + string.Join("&", query);
            }
            var response = await _httpClient.GetAsync(path).ConfigureAwait(false);
            await EnsureSuccessAsync(response).ConfigureAwait(false);
            return await response.Content.ReadFromJsonAsync<List<ApiUserDto>>().ConfigureAwait(false);
        }

        public Task<List<ApiUserDto>?> GetActiveDriversAsync() =>
            GetAsync<List<ApiUserDto>>("api/Users/drivers/active");

        public async Task<ApiUserDto?> CreateUserAsync(ApiCreateUserDto request)
        {
            var response = await _httpClient.PostAsJsonAsync("api/Users", request).ConfigureAwait(false);
            await EnsureSuccessAsync(response).ConfigureAwait(false);
            return await response.Content.ReadFromJsonAsync<ApiUserDto>().ConfigureAwait(false);
        }

        public async Task<ApiUserDto?> UpdateUserAsync(string id, ApiUpdateUserDto request)
        {
            var response = await _httpClient.PutAsJsonAsync($"api/Users/{Uri.EscapeDataString(id)}", request).ConfigureAwait(false);
            await EnsureSuccessAsync(response).ConfigureAwait(false);
            return await response.Content.ReadFromJsonAsync<ApiUserDto>().ConfigureAwait(false);
        }

        public Task<ApiUserDto?> CreatePassengerAsync(ApiCreatePassengerDto request) =>
            PostAsync<ApiCreatePassengerDto, ApiUserDto>("api/desktop/passengers", request);

        public Task<ApiUserDto?> UpdatePassengerAsync(string id, ApiUpdatePassengerDto request) =>
            PutAsync<ApiUpdatePassengerDto, ApiUserDto>(
                $"api/desktop/passengers/{Encode(id)}",
                request);

        public async Task ToggleUserStatusAsync(string id)
        {
            var response = await _httpClient.PatchAsync($"api/Users/{Uri.EscapeDataString(id)}/toggle-status", null).ConfigureAwait(false);
            await EnsureSuccessAsync(response).ConfigureAwait(false);
        }

        public async Task ResetUserPasswordAsync(string id, string newPassword)
        {
            var response = await _httpClient.PostAsJsonAsync(
                $"api/Users/{Uri.EscapeDataString(id)}/reset-password",
                new ApiResetPasswordDto { NewPassword = newPassword, ConfirmNewPassword = newPassword }).ConfigureAwait(false);
            await EnsureSuccessAsync(response).ConfigureAwait(false);
        }

        public async Task DeleteUserAsync(string id)
        {
            var response = await _httpClient.DeleteAsync($"api/Users/{Uri.EscapeDataString(id)}").ConfigureAwait(false);
            await EnsureSuccessAsync(response).ConfigureAwait(false);
        }

        public async Task<List<ApiDriverDto>> GetDriversAsync(string? status = null, string? search = null)
        {
            var query = new List<string>();
            if (!string.IsNullOrWhiteSpace(status))
            {
                query.Add("status=" + Uri.EscapeDataString(status));
            }
            if (!string.IsNullOrWhiteSpace(search))
            {
                query.Add("search=" + Uri.EscapeDataString(search));
            }

            var path = "api/drivers";
            if (query.Count > 0)
            {
                path += "?" + string.Join("&", query);
            }

            using var response = await _httpClient.GetAsync(path).ConfigureAwait(false);
            await EnsureSuccessAsync(response).ConfigureAwait(false);
            return await response.Content.ReadFromJsonAsync<List<ApiDriverDto>>().ConfigureAwait(false)
                ?? throw new InvalidDataException("The API returned no driver list.");
        }

        public Task<ApiDriverDto?> CreateDriverAsync(ApiCreateDriverDto request) =>
            PostAsync<ApiCreateDriverDto, ApiDriverDto>("api/drivers", request);

        public Task<ApiDriverDto?> UpdateDriverAsync(Guid driverId, ApiUpdateDriverDto request) =>
            PutAsync<ApiUpdateDriverDto, ApiDriverDto>($"api/drivers/{driverId:D}", request);

        public Task<ApiDriverDto?> UpdateDriverStatusAsync(Guid driverId, string accountStatus) =>
            PatchAsync<ApiUpdateDriverStatusDto, ApiDriverDto>(
                $"api/drivers/{driverId:D}/status",
                new ApiUpdateDriverStatusDto { AccountStatus = accountStatus });

        public async Task ResetDriverPasswordAsync(Guid driverId, string newPassword)
        {
            using var response = await _httpClient.PostAsJsonAsync(
                $"api/drivers/{driverId:D}/reset-password",
                new ApiResetDriverPasswordDto
                {
                    NewPassword = newPassword,
                    ConfirmNewPassword = newPassword
                }).ConfigureAwait(false);
            await EnsureSuccessAsync(response).ConfigureAwait(false);
        }

        public Task<List<ApiBusDto>?> GetBusesAsync() => GetAsync<List<ApiBusDto>>("api/desktop/buses");
        public Task<ApiBusDto?> CreateBusAsync(ApiBusDto dto) => PostAsync<ApiBusDto, ApiBusDto>("api/desktop/buses", dto);
        public Task<ApiBusDto?> UpdateBusAsync(string code, ApiBusDto dto) => PutAsync<ApiBusDto, ApiBusDto>($"api/desktop/buses/{Encode(code)}", dto);
        public Task DeleteBusAsync(string code) => DeleteAsync($"api/desktop/buses/{Encode(code)}");

        public Task<List<ApiRouteDto>?> GetRoutesAsync() => GetAsync<List<ApiRouteDto>>("api/desktop/routes");
        public Task<ApiRouteDto?> CreateRouteAsync(ApiRouteDto dto) => PostAsync<ApiRouteDto, ApiRouteDto>("api/desktop/routes", dto);
        public Task<ApiRouteDto?> UpdateRouteAsync(string code, ApiRouteDto dto) => PutAsync<ApiRouteDto, ApiRouteDto>($"api/desktop/routes/{Encode(code)}", dto);
        public Task DeleteRouteAsync(string code) => DeleteAsync($"api/desktop/routes/{Encode(code)}");

        public Task<List<ApiTripDto>?> GetTripsAsync() => GetAsync<List<ApiTripDto>>("api/desktop/trips");
        public Task<ApiTripDto?> CreateTripAsync(ApiTripDto dto) => PostAsync<ApiTripDto, ApiTripDto>("api/desktop/trips", dto);
        public Task<ApiTripDto?> UpdateTripAsync(string code, ApiTripDto dto) => PutAsync<ApiTripDto, ApiTripDto>($"api/desktop/trips/{Encode(code)}", dto);
        public Task<ApiTripDto?> UpdateTripStatusAsync(string code, string status) => PatchAsync<string, ApiTripDto>($"api/desktop/trips/{Encode(code)}/status", status);
        public Task DeleteTripAsync(string code) => DeleteAsync($"api/desktop/trips/{Encode(code)}");

        public Task<List<ApiBookingDto>?> GetBookingsAsync() => GetAsync<List<ApiBookingDto>>("api/desktop/bookings");
        public Task<HashSet<int>?> GetBookedSeatsAsync(string tripCode, string? excludeBookingCode)
        {
            var path = "api/desktop/bookings/booked-seats?tripCode=" + Encode(tripCode);
            if (!string.IsNullOrWhiteSpace(excludeBookingCode))
                path += "&excludeBookingCode=" + Encode(excludeBookingCode);
            return GetAsync<HashSet<int>>(path);
        }
        public Task<ApiBookingDto?> CreateBookingAsync(ApiBookingDto dto) => PostAsync<ApiBookingDto, ApiBookingDto>("api/desktop/bookings", dto);
        public Task<ApiBookingDto?> UpdateBookingAsync(string code, ApiBookingDto dto) => PutAsync<ApiBookingDto, ApiBookingDto>($"api/desktop/bookings/{Encode(code)}", dto);
        public Task<ApiBookingDto?> CancelBookingAsync(string code) => PatchAsync<object, ApiBookingDto>($"api/desktop/bookings/{Encode(code)}/cancel", new { });
        public Task DeleteBookingAsync(string code) => DeleteAsync($"api/desktop/bookings/{Encode(code)}");

        public Task<List<ApiTicketDto>?> GetTicketsAsync() => GetAsync<List<ApiTicketDto>>("api/desktop/tickets");
        public Task<ApiTicketDto?> CreateTicketAsync(ApiTicketDto dto) => PostAsync<ApiTicketDto, ApiTicketDto>("api/desktop/tickets", dto);
        public Task<ApiTicketDto?> UpdateTicketAsync(string code, ApiTicketDto dto) => PutAsync<ApiTicketDto, ApiTicketDto>($"api/desktop/tickets/{Encode(code)}", dto);
        public Task<ApiTicketDto?> VerifyTicketAsync(ApiVerifyTicketDto dto) => PostAsync<ApiVerifyTicketDto, ApiTicketDto>("api/desktop/tickets/verify", dto);
        public Task<ApiTicketDto?> CancelTicketAsync(string code) => PatchAsync<object, ApiTicketDto>($"api/desktop/tickets/{Encode(code)}/cancel", new { });
        public Task DeleteTicketAsync(string code) => DeleteAsync($"api/desktop/tickets/{Encode(code)}");

        public Task<List<ApiPaymentDto>?> GetPaymentsAsync() => GetAsync<List<ApiPaymentDto>>("api/desktop/payments");
        public Task<ApiPaymentDto?> CreatePaymentAsync(ApiPaymentDto dto) => PostAsync<ApiPaymentDto, ApiPaymentDto>("api/desktop/payments", dto);
        public Task<ApiPaymentDto?> RefundPaymentAsync(string receiptNumber, string notes) =>
            PatchAsync<string, ApiPaymentDto>($"api/desktop/payments/{Encode(receiptNumber)}/refund", notes);

        public Task<List<ApiInquiryDto>?> GetInquiriesAsync() => GetAsync<List<ApiInquiryDto>>("api/desktop/inquiries");
        public Task<ApiInquiryDto?> CreateInquiryAsync(ApiInquiryDto dto) => PostAsync<ApiInquiryDto, ApiInquiryDto>("api/desktop/inquiries", dto);
        public Task<ApiInquiryDto?> ResolveInquiryAsync(string code, string resolution) =>
            PatchAsync<string, ApiInquiryDto>($"api/desktop/inquiries/{Encode(code)}/resolve", resolution);

        public Task<ApiSystemSettingsBundleDto?> GetSystemSettingsAsync() =>
            GetAsync<ApiSystemSettingsBundleDto>("api/settings");

        public Task<ApiSystemSettingsDto?> UpdateSystemSettingsAsync(ApiSystemSettingsDto dto) =>
            PutAsync<ApiSystemSettingsDto, ApiSystemSettingsDto>("api/settings", dto);

        public Task<ApiRolePermissionDto?> UpdateRolePermissionsAsync(short roleId, ApiUpdateRolePermissionDto dto) =>
            PutAsync<ApiUpdateRolePermissionDto, ApiRolePermissionDto>($"api/settings/roles/{roleId}", dto);

        public Task<ApiSystemSettingsBundleDto?> ResetSystemSettingsAsync() =>
            PostAsync<object, ApiSystemSettingsBundleDto>("api/settings/reset", new { });

        public Task<ApiProfileDetailsDto?> GetMyProfileDetailsAsync() =>
            GetAsync<ApiProfileDetailsDto>("api/Users/me");

        public Task<ApiProfileDetailsDto?> UpdateMyProfileAsync(ApiUpdateProfileDto dto) =>
            PutAsync<ApiUpdateProfileDto, ApiProfileDetailsDto>("api/Users/me", dto);

        public Task<object?> ChangeMyPasswordAsync(ApiChangePasswordDto dto) =>
            PostAsync<ApiChangePasswordDto, object>("api/Users/change-password", dto);

        public Task<ApiOperationalPoliciesDto?> GetOperationalPoliciesAsync() =>
            GetAsync<ApiOperationalPoliciesDto>("api/desktop/policies");

        public Task<T?> GetAsync<T>(string path) => SendAsync<T>(_httpClient.GetAsync(path));

        public Task<TResponse?> PostAsync<TRequest, TResponse>(string path, TRequest request) =>
            SendAsync<TResponse>(_httpClient.PostAsJsonAsync(path, request));

        public Task<TResponse?> PutAsync<TRequest, TResponse>(string path, TRequest request) =>
            SendAsync<TResponse>(_httpClient.PutAsJsonAsync(path, request));

        public Task<TResponse?> PatchAsync<TRequest, TResponse>(string path, TRequest request) =>
            SendAsync<TResponse>(_httpClient.PatchAsJsonAsync(path, request));

        public async Task DeleteAsync(string path)
        {
            using var response = await _httpClient.DeleteAsync(path).ConfigureAwait(false);
            await EnsureSuccessAsync(response).ConfigureAwait(false);
        }

        private static string Encode(string value) => Uri.EscapeDataString(value);

        private static async Task<T?> SendAsync<T>(Task<HttpResponseMessage> responseTask)
        {
            using var response = await responseTask.ConfigureAwait(false);
            await EnsureSuccessAsync(response).ConfigureAwait(false);
            if (response.StatusCode == System.Net.HttpStatusCode.NoContent)
                return default;
            return await response.Content.ReadFromJsonAsync<T>().ConfigureAwait(false);
        }

        private static async Task EnsureSuccessAsync(HttpResponseMessage response)
        {
            if (response.IsSuccessStatusCode)
            {
                return;
            }

            var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            var message = body;
            if (!string.IsNullOrWhiteSpace(body))
            {
                try
                {
                    using var document = JsonDocument.Parse(body);
                    if (document.RootElement.TryGetProperty("message", out var messageElement))
                    {
                        message = messageElement.GetString() ?? body;
                    }
                    else if (document.RootElement.TryGetProperty("title", out var titleElement))
                    {
                        message = titleElement.GetString() ?? body;
                    }
                }
                catch (JsonException)
                {
                    message = body;
                }
            }

            throw new HttpRequestException(
                string.IsNullOrWhiteSpace(message)
                    ? $"The API returned {(int)response.StatusCode} ({response.ReasonPhrase})."
                    : message,
                null,
                response.StatusCode);
        }
    }

    public class ApiLoginDto
    {
        public string? Username { get; set; }
        public string? Email { get; set; }
        public string Password { get; set; } = string.Empty;
    }

    public class ApiAuthResponseDto
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public string? Token { get; set; }
        public ApiUserSummaryDto? User { get; set; }
    }

    public class ApiUserSummaryDto
    {
        public string Id { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public string Role { get; set; } = string.Empty;
    }

    public class ApiUserDto
    {
        public string Id { get; set; } = string.Empty;
        public string UserCode { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    public class ApiCreateUserDto
    {
        public string FullName { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public string Role { get; set; } = "Passenger";
        public string Status { get; set; } = "Active";
        public string Password { get; set; } = string.Empty;
        public string? ConfirmPassword { get; set; }
    }

    public class ApiUpdateUserDto
    {
        public string FullName { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public string Status { get; set; } = "Active";
        public string? NewPassword { get; set; }
        public string? ConfirmNewPassword { get; set; }
    }

    public class ApiCreatePassengerDto
    {
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }

    public class ApiUpdatePassengerDto
    {
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
    }

    public class ApiResetPasswordDto
    {
        public string NewPassword { get; set; } = string.Empty;
        public string? ConfirmNewPassword { get; set; }
    }
}
