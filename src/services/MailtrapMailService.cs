using System.Net;
using System.Net.Mail;
using System.Text;

namespace Alumni.Services;

/// <summary>
/// Outbound SMTP Mailing Service adapter configured for Mailtrap.io Sandbox SMTP.
/// Reads credentials exclusively from environment variables (.env) with fault isolation.
/// </summary>
public class MailtrapMailService : IMailService
{
    private readonly string _host;
    private readonly int _port;
    private readonly string _username;
    private readonly string _password;
    private readonly string _fromAddress;
    private readonly string _fromName;

    public MailtrapMailService(IConfiguration configuration)
    {
        _host = configuration["SMTP_HOST"] ?? Environment.GetEnvironmentVariable("SMTP_HOST") ?? "sandbox.smtp.mailtrap.io";
        var portStr = configuration["SMTP_PORT"] ?? Environment.GetEnvironmentVariable("SMTP_PORT") ?? "587";
        _port = int.TryParse(portStr, out var parsedPort) ? parsedPort : 587;
        _username = configuration["SMTP_USER"] ?? Environment.GetEnvironmentVariable("SMTP_USER") ?? string.Empty;
        _password = configuration["SMTP_PASSWORD"] ?? Environment.GetEnvironmentVariable("SMTP_PASSWORD") ?? string.Empty;
        _fromAddress = configuration["MAIL_FROM_ADDRESS"] ?? Environment.GetEnvironmentVariable("MAIL_FROM_ADDRESS") ?? "noreply@alumni.iu.edu.tr";
        _fromName = configuration["MAIL_FROM_NAME"] ?? Environment.GetEnvironmentVariable("MAIL_FROM_NAME") ?? "İstanbul Üniversitesi Mezun Ağı";
    }

    public async Task<bool> SendEmailAsync(string toEmail, string subject, string htmlBody)
    {
        if (string.IsNullOrWhiteSpace(toEmail))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(_username) || string.IsNullOrWhiteSpace(_password))
        {
            Console.WriteLine($"[MailtrapMailService] SMTP credentials missing; skipped sending '{subject}' to {toEmail}.");
            return false;
        }

        try
        {
            using var client = new SmtpClient(_host, _port)
            {
                Credentials = new NetworkCredential(_username, _password),
                EnableSsl = true,
                DeliveryMethod = SmtpDeliveryMethod.Network,
                Timeout = 10000
            };

            using var message = new MailMessage
            {
                From = new MailAddress(_fromAddress, _fromName, Encoding.UTF8),
                Subject = subject,
                SubjectEncoding = Encoding.UTF8,
                Body = htmlBody,
                BodyEncoding = Encoding.UTF8,
                IsBodyHtml = true
            };

            message.To.Add(new MailAddress(toEmail));

            await client.SendMailAsync(message);
            Console.WriteLine($"[MailtrapMailService] Email sent successfully to {toEmail} via {_host}:{_port} (Subject: {subject})");
            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[MailtrapMailService] Outbound mail error for {toEmail}: {ex.Message}");
            FileErrorLogger.LogError(502, "SMTP", $"outbound://{_host}:{_port}", $"Failed to deliver email to {toEmail}: {ex.Message}", null, ex);
            return false;
        }
    }

    public Task<bool> SendWelcomeEmailAsync(string toEmail, string name, string department, int graduationYear)
    {
        var safeName = WebUtility.HtmlEncode(name);
        var safeDept = string.IsNullOrWhiteSpace(department) ? "Belirtilmedi" : WebUtility.HtmlEncode(department);
        var subject = "İstanbul Üniversitesi Mezun Ağına Hoş Geldiniz";

        var html = $$"""
            <!DOCTYPE html>
            <html lang="tr">
            <head>
              <meta charset="UTF-8">
              <meta name="viewport" content="width=device-width, initial-scale=1.0">
            </head>
            <body style="margin:0;padding:24px;background-color:#FAF9F6;font-family:'Inter',-apple-system,BlinkMacSystemFont,'Segoe UI',sans-serif;color:#1C2920;">
              <div style="max-width:560px;margin:0 auto;background:#FFFFFF;border:1px solid #E2DFD6;border-radius:4px;overflow:hidden;">
                <div style="background:#004225;padding:24px 28px;color:#FFFFFF;">
                  <div style="font-size:11px;letter-spacing:0.08em;text-transform:uppercase;opacity:0.85;">İstanbul Üniversitesi &bull; 1453</div>
                  <h1 style="margin:6px 0 0;font-size:22px;font-weight:700;">Mezun Takip Sistemine Hoş Geldiniz</h1>
                </div>
                <div style="padding:28px;">
                  <p style="margin:0 0 14px;font-size:15px;line-height:1.6;">Sayın <strong>{{safeName}}</strong>,</p>
                  <p style="margin:0 0 18px;font-size:14px;line-height:1.6;color:#55685C;">
                    İstanbul Üniversitesi Mezun Ağı kaydınız başarıyla tamamlandı. Mezun rehberine, kariyer fırsatlarına ve akademik duyurulara hemen erişebilirsiniz.
                  </p>
                  <div style="background:#F5F4EE;border:1px solid #E2DFD6;border-radius:4px;padding:16px;margin-bottom:22px;font-size:13px;line-height:1.8;">
                    <div><strong>E-posta:</strong> {{WebUtility.HtmlEncode(toEmail)}}</div>
                    <div><strong>Bölüm / Fakülte:</strong> {{safeDept}}</div>
                    <div><strong>Mezuniyet Yılı:</strong> {{graduationYear}}</div>
                    <div><strong>Sistem Rolü:</strong> alumni</div>
                  </div>
                  <a href="http://localhost:8000/profile" style="display:inline-block;background:#004225;color:#FFFFFF;text-decoration:none;padding:10px 22px;border-radius:9999px;font-size:14px;font-weight:600;">
                    Profilime Git
                  </a>
                </div>
                <div style="border-top:1px solid #E2DFD6;padding:16px 28px;font-size:12px;color:#7E9084;">
                  &copy; 1453 &ndash; 2026 İstanbul Üniversitesi Mezun Takip Sistemi &bull; Mailtrap.io Outbound Service
                </div>
              </div>
            </body>
            </html>
            """;

        return SendEmailAsync(toEmail, subject, html);
    }

    public Task<bool> SendRoleUpdatedEmailAsync(string toEmail, string name, string newRole)
    {
        var safeName = WebUtility.HtmlEncode(name);
        var safeRole = WebUtility.HtmlEncode(newRole);
        var subject = "Sistem Rolünüz Güncellendi — İstanbul Üniversitesi Mezun Ağı";

        var html = $$"""
            <!DOCTYPE html>
            <html lang="tr">
            <body style="margin:0;padding:24px;background-color:#FAF9F6;font-family:'Inter',-apple-system,BlinkMacSystemFont,'Segoe UI',sans-serif;color:#1C2920;">
              <div style="max-width:560px;margin:0 auto;background:#FFFFFF;border:1px solid #E2DFD6;border-radius:4px;padding:28px;">
                <h2 style="margin:0 0 12px;color:#004225;font-size:20px;">Hesap Yetki Bildirimi</h2>
                <p style="font-size:14px;line-height:1.6;">Sayın <strong>{{safeName}}</strong>,</p>
                <p style="font-size:14px;line-height:1.6;color:#55685C;">
                  İstanbul Üniversitesi Mezun Takip Sistemindeki rolünüz yönetici tarafından <strong style="color:#004225;">{{safeRole}}</strong> olarak güncellenmiştir.
                </p>
                <p style="margin-top:20px;font-size:12px;color:#7E9084;">İstanbul Üniversitesi Mezun Takip Sistemi</p>
              </div>
            </body>
            </html>
            """;

        return SendEmailAsync(toEmail, subject, html);
    }

    public Task<bool> SendPasswordResetEmailAsync(string toEmail, string name, string resetUrl)
    {
        var safeName = WebUtility.HtmlEncode(name);
        var safeUrl = WebUtility.HtmlEncode(resetUrl);
        var subject = "Şifre Sıfırlama Talebi — İstanbul Üniversitesi Mezun Ağı";

        var html = $$"""
            <!DOCTYPE html>
            <html lang="tr">
            <head>
              <meta charset="UTF-8">
              <meta name="viewport" content="width=device-width, initial-scale=1.0">
            </head>
            <body style="margin:0;padding:24px;background-color:#FAF9F6;font-family:'Inter',-apple-system,BlinkMacSystemFont,'Segoe UI',sans-serif;color:#1C2920;">
              <div style="max-width:560px;margin:0 auto;background:#FFFFFF;border:1px solid #E2DFD6;border-radius:4px;overflow:hidden;">
                <div style="background:#004225;padding:24px 28px;color:#FFFFFF;">
                  <div style="font-size:11px;letter-spacing:0.08em;text-transform:uppercase;opacity:0.85;">İstanbul Üniversitesi &bull; Hesap Güvenliği</div>
                  <h1 style="margin:6px 0 0;font-size:21px;font-weight:700;">Şifre Sıfırlama Talebi</h1>
                </div>
                <div style="padding:28px;">
                  <p style="margin:0 0 14px;font-size:15px;line-height:1.6;">Sayın <strong>{{safeName}}</strong>,</p>
                  <p style="margin:0 0 20px;font-size:14px;line-height:1.6;color:#55685C;">
                    İstanbul Üniversitesi Mezun Takip Sistemi hesabınız için bir şifre sıfırlama talebi aldık. Yeni şifrenizi belirlemek için aşağıdaki butona tıklayın:
                  </p>
                  <div style="margin:22px 0;">
                    <a href="{{safeUrl}}" style="display:inline-block;background:#004225;color:#FFFFFF;text-decoration:none;padding:12px 26px;border-radius:9999px;font-size:14px;font-weight:600;">
                      🔐 Şifremi Sıfırla
                    </a>
                  </div>
                  <div style="background:#F5F4EE;border:1px solid #E2DFD6;border-radius:4px;padding:14px 16px;font-size:12px;color:#55685C;line-height:1.6;">
                    <div><strong>Geçerlilik Süresi:</strong> Bu bağlantı 30 dakika boyunca geçerlidir ve tek kullanımlıktır.</div>
                    <div style="margin-top:6px;word-break:break-all;"><strong>Doğrudan Bağlantı:</strong> <a href="{{safeUrl}}" style="color:#004225;">{{safeUrl}}</a></div>
                  </div>
                  <p style="margin:18px 0 0;font-size:12px;color:#7E9084;">
                    Bu talebi siz oluşturmadıysanız bu e-postayı güvenle görmezden gelebilirsiniz.
                  </p>
                </div>
                <div style="border-top:1px solid #E2DFD6;padding:14px 28px;font-size:12px;color:#7E9084;">
                  &copy; 1453 &ndash; 2026 İstanbul Üniversitesi Mezun Takip Sistemi &bull; Mailtrap.io Outbound Service
                </div>
              </div>
            </body>
            </html>
            """;

        return SendEmailAsync(toEmail, subject, html);
    }

    public Task<bool> SendPasswordChangedEmailAsync(string toEmail, string name)
    {
        var safeName = WebUtility.HtmlEncode(name);
        var subject = "Şifreniz Güncellendi — İstanbul Üniversitesi Mezun Ağı";

        var html = $$"""
            <!DOCTYPE html>
            <html lang="tr">
            <body style="margin:0;padding:24px;background-color:#FAF9F6;font-family:'Inter',-apple-system,BlinkMacSystemFont,'Segoe UI',sans-serif;color:#1C2920;">
              <div style="max-width:560px;margin:0 auto;background:#FFFFFF;border:1px solid #E2DFD6;border-radius:4px;overflow:hidden;">
                <div style="background:#004225;padding:22px 28px;color:#FFFFFF;">
                  <div style="font-size:11px;letter-spacing:0.08em;text-transform:uppercase;opacity:0.85;">İstanbul Üniversitesi &bull; Güvenlik Bildirimi</div>
                  <h1 style="margin:6px 0 0;font-size:20px;font-weight:700;">Şifreniz Başarıyla Güncellendi</h1>
                </div>
                <div style="padding:26px 28px;">
                  <p style="margin:0 0 12px;font-size:14px;line-height:1.6;">Sayın <strong>{{safeName}}</strong>,</p>
                  <p style="margin:0 0 18px;font-size:14px;line-height:1.6;color:#55685C;">
                    İstanbul Üniversitesi Mezun Takip Sistemi hesabınızın şifresi <strong>{{DateTime.UtcNow:dd.MM.yyyy HH:mm}} UTC</strong> tarihinde güncellenmiştir.
                  </p>
                  <a href="http://localhost:8000/auth/login" style="display:inline-block;background:#004225;color:#FFFFFF;text-decoration:none;padding:10px 22px;border-radius:9999px;font-size:14px;font-weight:600;">
                    Giriş Yap
                  </a>
                </div>
              </div>
            </body>
            </html>
            """;

        return SendEmailAsync(toEmail, subject, html);
    }
}
