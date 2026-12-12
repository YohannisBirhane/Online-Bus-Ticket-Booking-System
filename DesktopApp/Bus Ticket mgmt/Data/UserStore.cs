using System;
using System.Collections.Generic;
using System.Linq;
using Bus_Ticket_mgmt.Models;
using Bus_Ticket_mgmt.Services;

namespace Bus_Ticket_mgmt.Data
{
    public static class UserStore
    {
        public static List<User> GetAll()
        {
            var records = ApiStoreRuntime.Wait(ApiStoreRuntime.Client.GetAllUsersAsync());
            return (records ?? new List<ApiUserDto>()).Select(Map).ToList();
        }

        public static User? GetById(string id) =>
            GetAll().FirstOrDefault(user =>
                user.UserId.Equals(id, StringComparison.OrdinalIgnoreCase) ||
                user.Username.Equals(id, StringComparison.OrdinalIgnoreCase) ||
                user.Email.Equals(id, StringComparison.OrdinalIgnoreCase));

        public static string GenerateNextId()
        {
            int max = GetAll()
                .Select(user => user.UserId.StartsWith("USR", StringComparison.OrdinalIgnoreCase) &&
                                int.TryParse(user.UserId.Substring(3), out int number) ? number : 0)
                .DefaultIfEmpty(0)
                .Max();
            return $"USR{max + 1:D3}";
        }

        public static bool IsUsernameUnique(string username, string? excludeUserId = null) =>
            !GetAll().Any(user =>
                user.Username.Equals(username.Trim(), StringComparison.OrdinalIgnoreCase) &&
                (string.IsNullOrEmpty(excludeUserId) ||
                 !user.UserId.Equals(excludeUserId, StringComparison.OrdinalIgnoreCase)));

        public static bool IsEmailUnique(string email, string? excludeUserId = null) =>
            !GetAll().Any(user =>
                user.Email.Equals(email.Trim(), StringComparison.OrdinalIgnoreCase) &&
                (string.IsNullOrEmpty(excludeUserId) ||
                 !user.UserId.Equals(excludeUserId, StringComparison.OrdinalIgnoreCase)));

        public static void Add(User user) =>
            throw new InvalidOperationException("Passenger accounts must be registered through the mobile app. Ticket Officers are created by an Administrator.");

        public static bool Update(User user) =>
            throw new InvalidOperationException("Passenger account changes are not available in the desktop application.");

        public static bool Delete(string id) =>
            throw new InvalidOperationException("User deletion must be performed through the authenticated Administrator API.");

        public static bool ToggleStatus(string id) =>
            throw new InvalidOperationException("User status changes must be performed through the authenticated Administrator API.");

        public static bool ResetPassword(string id, string newPassword) =>
            throw new InvalidOperationException("Password resets must be performed through the authenticated Administrator API.");

        private static User Map(ApiUserDto record) => new(
            record.UserCode,
            record.FullName,
            record.Username,
            record.Email,
            record.Phone,
            record.Address,
            string.Empty,
            record.Role,
            record.Status,
            record.CreatedAt);
    }
}
