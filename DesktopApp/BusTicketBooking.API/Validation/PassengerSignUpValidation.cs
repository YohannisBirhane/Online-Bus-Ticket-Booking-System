using System.Globalization;
using System.Net.Mail;
using System.Text.RegularExpressions;
using BusTicketBooking.API.DTOs;

namespace BusTicketBooking.API.Validation;

public static class PassengerSignUpValidation
{
    private static readonly Regex PhonePattern = new(@"^\+?[0-9]{7,19}$", RegexOptions.Compiled);

    public static string? Validate(PassengerSignUpRequest request)
    {
        var fullName = request.FullName?.Trim();
        var email = request.Email?.Trim();
        var password = request.Password;
        var phone = NormalizePhone(request.PhoneNumber);

        if (string.IsNullOrWhiteSpace(fullName) ||
            fullName.Length is < 2 or > 100 ||
            fullName.Any(character =>
                !char.IsLetter(character) &&
                CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark &&
                character is not (' ' or '.' or '\'' or '-')))
        {
            return "Enter your full name using 2 to 100 letters.";
        }

        if (string.IsNullOrWhiteSpace(email) ||
            email.Length > 254 ||
            !MailAddress.TryCreate(email, out var address) ||
            !string.Equals(address.Address, email, StringComparison.OrdinalIgnoreCase))
        {
            return "Enter a valid email address.";
        }

        if (string.IsNullOrEmpty(phone))
        {
            return "Enter a valid phone number with 7 to 20 digits.";
        }

        if (string.IsNullOrEmpty(password) ||
            password.Length is < 8 or > 128 ||
            !password.Any(char.IsLetter) ||
            !password.Any(char.IsDigit))
        {
            return "Use 8 to 128 characters with at least one letter and one number.";
        }

        return null;
    }

    public static string NormalizePhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
        {
            return string.Empty;
        }

        var normalized = new string(phone.Trim().Where(character =>
            char.IsAsciiDigit(character) || character == '+').ToArray());
        return PhonePattern.IsMatch(normalized) ? normalized : string.Empty;
    }
}
