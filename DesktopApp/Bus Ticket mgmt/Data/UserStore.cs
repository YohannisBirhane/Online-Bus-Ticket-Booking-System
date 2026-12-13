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

        public static void Add(User user)
        {
            var saved = ApiStoreRuntime.Wait(ApiStoreRuntime.Client.CreatePassengerAsync(new ApiCreatePassengerDto
            {
                FullName = user.FullName,
                Email = user.Email,
                Phone = user.Phone,
                Password = user.Password
            }));
            if (saved == null) throw new InvalidOperationException("The API returned no registered passenger.");
            Copy(saved, user);
        }

        public static bool Update(User user)
        {
            var saved = ApiStoreRuntime.Wait(ApiStoreRuntime.Client.UpdatePassengerAsync(user.UserId, new ApiUpdatePassengerDto
            {
                FullName = user.FullName,
                Email = user.Email,
                Phone = user.Phone
            }));
            if (saved == null) throw new InvalidOperationException("The API returned no updated passenger.");
            Copy(saved, user);
            return true;
        }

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

        private static void Copy(ApiUserDto source, User target)
        {
            target.UserId = source.UserCode;
            target.FullName = source.FullName;
            target.Username = source.Username;
            target.Email = source.Email;
            target.Phone = source.Phone;
            target.Address = source.Address;
            target.Role = source.Role;
            target.Status = source.Status;
            target.CreatedDate = source.CreatedAt;
        }
    }
}
