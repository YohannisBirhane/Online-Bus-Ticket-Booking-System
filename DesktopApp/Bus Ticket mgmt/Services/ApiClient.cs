using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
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

        public ApiClient(string baseUrl = "http://localhost:5014")
        {
            _httpClient = new HttpClient
            {
                BaseAddress = new Uri(baseUrl)
            };
        }

        public void SetBearerToken(string? token)
        {
            _httpClient.DefaultRequestHeaders.Authorization = string.IsNullOrWhiteSpace(token)
                ? null
                : new AuthenticationHeaderValue("Bearer", token);
        }

        public async Task<ApiAuthResponseDto?> RegisterAsync(ApiRegisterDto request)
        {
            var response = await _httpClient.PostAsJsonAsync("api/Users/register", request);
            return await response.Content.ReadFromJsonAsync<ApiAuthResponseDto>();
        }

        public async Task<ApiAuthResponseDto?> LoginAsync(ApiLoginDto request)
        {
            var response = await _httpClient.PostAsJsonAsync("api/Users/login", request);
            var auth = await response.Content.ReadFromJsonAsync<ApiAuthResponseDto>();
            if (auth is { Success: true } && !string.IsNullOrWhiteSpace(auth.Token))
            {
                SetBearerToken(auth.Token);
            }
            return auth;
        }

        public async Task<List<ApiUserDto>?> GetAllUsersAsync()
        {
            var response = await _httpClient.GetAsync("api/Users");
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<List<ApiUserDto>>();
        }

        public async Task<ApiUserDto?> CreateUserAsync(ApiCreateUserDto request)
        {
            var response = await _httpClient.PostAsJsonAsync("api/Users", request);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<ApiUserDto>();
        }

        public async Task<ApiUserDto?> UpdateUserAsync(string id, ApiUpdateUserDto request)
        {
            var response = await _httpClient.PutAsJsonAsync($"api/Users/{id}", request);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<ApiUserDto>();
        }

        public async Task DeleteUserAsync(string id)
        {
            var response = await _httpClient.DeleteAsync($"api/Users/{id}");
            response.EnsureSuccessStatusCode();
        }
    }

    public class ApiRegisterDto
    {
        public string? Username { get; set; }
        public string? FullName { get; set; }
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public string Password { get; set; } = string.Empty;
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
        public int Id { get; set; }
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
}
