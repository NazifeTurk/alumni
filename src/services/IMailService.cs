namespace Alumni.Services;

/// <summary>
/// Outbound Mailing Service contract (Out Service Layer).
/// Decouples domain workflows from specific SMTP / transactional email providers (e.g., Mailtrap.io).
/// </summary>
public interface IMailService
{
    Task<bool> SendEmailAsync(string toEmail, string subject, string htmlBody);
    Task<bool> SendWelcomeEmailAsync(string toEmail, string name, string department, int graduationYear);
    Task<bool> SendPasswordResetEmailAsync(string toEmail, string name, string resetUrl);
    Task<bool> SendPasswordChangedEmailAsync(string toEmail, string name);
    Task<bool> SendRoleUpdatedEmailAsync(string toEmail, string name, string newRole);
}
