using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using BusTicket.Data.Entities.ScriptSchema;
using BusTicketBooking.API.DTOs;
using Microsoft.EntityFrameworkCore;

namespace BusTicketBooking.API.Services;

public sealed partial class UserService
{
    private const int ResetCodeMaxAttempts = 5;
    private static readonly TimeSpan ResetCodeLifetime = TimeSpan.FromMinutes(10);

    public async Task<ServiceResult<BasicApiResponse>> RequestPasswordResetAsync(
        ForgotPasswordDto dto,
        CancellationToken cancellationToken = default)
    {
        var email = dto.Email?.Trim().ToLowerInvariant() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(email) || !MailAddress.TryCreate(email, out _))
        {
            return new ServiceResult<BasicApiResponse>(
                false,
                StatusCodes.Status400BadRequest,
                "Enter a valid email address.",
                new BasicApiResponse(false, "Enter a valid email address."));
        }

        const string genericMessage = "If an account with that email exists, a verification code has been sent.";
        var user = await _context.Users.FirstOrDefaultAsync(
            item => item.Email.ToLower() == email || item.Username.ToLower() == email,
            cancellationToken);

        if (user is null || !user.AccountStatus.Equals("Active", StringComparison.OrdinalIgnoreCase))
        {
            return new ServiceResult<BasicApiResponse>(
                true,
                StatusCodes.Status200OK,
                genericMessage,
                new BasicApiResponse(true, genericMessage));
        }

        var now = DateTime.UtcNow;
        var activeTokens = await _context.PasswordResetTokens
            .Where(t => t.UserId == user.UserId && t.UsedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var existing in activeTokens)
        {
            existing.UsedAt = now;
        }

        var code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString("D6");
        _context.PasswordResetTokens.Add(new PasswordResetToken
        {
            UserId = user.UserId,
            CodeHash = HashResetCode(user.UserId, code),
            ExpiresAt = now.Add(ResetCodeLifetime),
            Attempts = 0,
            CreatedAt = now
        });

        await _context.SaveChangesAsync(cancellationToken);

        var body =
            $"Hello {user.FullName},\n\n" +
            $"Your Debre Berhan Bus Booking password reset code is: {code}\n\n" +
            $"This code expires in 10 minutes. If you did not request a password reset, ignore this email.";

        try
        {
            await _emailSender.SendAsync(user.Email, "Password Reset Verification Code", body, cancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            return new ServiceResult<BasicApiResponse>(
                false,
                StatusCodes.Status503ServiceUnavailable,
                ex.Message,
                new BasicApiResponse(false, ex.Message));
        }
        catch (SmtpException)
        {
            return new ServiceResult<BasicApiResponse>(
                false,
                StatusCodes.Status503ServiceUnavailable,
                "Could not send reset email. Check the SMTP configuration and try again.",
                new BasicApiResponse(false, "Could not send reset email. Check the SMTP configuration and try again."));
        }

        return new ServiceResult<BasicApiResponse>(
            true,
            StatusCodes.Status200OK,
            genericMessage,
            new BasicApiResponse(true, genericMessage));
    }

    public async Task<ServiceResult<BasicApiResponse>> ResetPasswordWithCodeAsync(
        ResetPasswordWithCodeDto dto,
        CancellationToken cancellationToken = default)
    {
        var email = dto.Email?.Trim().ToLowerInvariant() ?? string.Empty;
        var code = dto.Code?.Trim() ?? string.Empty;
        var newPassword = dto.NewPassword ?? string.Empty;

        if (string.IsNullOrWhiteSpace(email) || code.Length != 6 || !code.All(char.IsDigit))
        {
            return ResetFailure("Enter your email and the 6-digit verification code.");
        }

        if (newPassword.Length is < 8 or > 128 || !newPassword.Any(char.IsLetter) || !newPassword.Any(char.IsDigit))
        {
            return ResetFailure("Use 8 to 128 characters with at least one letter and one number.");
        }

        if (dto.ConfirmNewPassword is not null && newPassword != dto.ConfirmNewPassword)
        {
            return ResetFailure("New passwords do not match.");
        }

        var user = await _context.Users.FirstOrDefaultAsync(
            item => item.Email.ToLower() == email || item.Username.ToLower() == email,
            cancellationToken);
        if (user is null || !user.AccountStatus.Equals("Active", StringComparison.OrdinalIgnoreCase))
        {
            return ResetFailure("Reset code is invalid or has expired.");
        }

        var token = await _context.PasswordResetTokens
            .Where(t => t.UserId == user.UserId && t.UsedAt == null)
            .OrderByDescending(t => t.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        var now = DateTime.UtcNow;
        if (token is null || token.ExpiresAt <= now || token.Attempts >= ResetCodeMaxAttempts)
        {
            return ResetFailure("Reset code is invalid or has expired. Request a new code.");
        }

        var expectedBytes = Encoding.ASCII.GetBytes(token.CodeHash);
        var actualBytes = Encoding.ASCII.GetBytes(HashResetCode(user.UserId, code));
        if (!CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes))
        {
            token.Attempts += 1;
            await _context.SaveChangesAsync(cancellationToken);
            return ResetFailure("Reset code is invalid or has expired. Request a new code.");
        }

        user.PasswordHash = _passwordHasher.HashPassword(user, newPassword);
        user.UpdatedAt = now;
        token.UsedAt = now;
        await _context.SaveChangesAsync(cancellationToken);

        return new ServiceResult<BasicApiResponse>(
            true,
            StatusCodes.Status200OK,
            "Password reset successfully. You can now sign in.",
            new BasicApiResponse(true, "Password reset successfully. You can now sign in."));
    }

    private static string HashResetCode(Guid userId, string code)
    {
        var input = Encoding.UTF8.GetBytes($"{userId:N}:{code}");
        return Convert.ToHexString(SHA256.HashData(input));
    }

    private static ServiceResult<BasicApiResponse> ResetFailure(string message) =>
        new(false, StatusCodes.Status400BadRequest, message, new BasicApiResponse(false, message));
}
