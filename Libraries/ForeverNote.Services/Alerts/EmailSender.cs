using ForeverNote.Core.Domain.Common;
using ForeverNote.Services.Configuration;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.DataProtection;
using MimeKit;
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace ForeverNote.Services.Alerts
{
    /// <summary>
    /// Sends an email right now, with the account on the Settings page. What isn't a test goes through the <see cref="EmailQueue"/>.
    /// </summary>
    public class EmailSender
    {
        private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(30);

        private readonly ISettingService _settingService;
        private readonly IDataProtector _protector;

        public EmailSender(ISettingService settingService, IDataProtectionProvider dataProtectionProvider)
        {
            _settingService = settingService;
            _protector = dataProtectionProvider.CreateProtector("ForeverNote.EmailPassword");
        }

        public EmailSettings Settings => _settingService.LoadSetting<EmailSettings>();

        public bool IsSetUp => !string.IsNullOrEmpty(Settings.Host);

        /// <param name="password">Empty to keep the one that was saved</param>
        /// <returns>What is wrong, or null when it is saved</returns>
        public async Task<string> Save(EmailSettings settings, string password)
        {
            settings.Host = Clean(settings.Host);
            settings.UserName = Clean(settings.UserName);
            settings.From = Clean(settings.From);
            settings.To = Clean(settings.To);
            settings.ProtectedPassword = null;
            if (settings.Host == null)
            {
                await _settingService.SaveSetting(new EmailSettings());
                return null;
            }

            if (settings.Port is < 1 or > 65535)
                return "The port has to be a number from 1 to 65535.";
            if (!Enum.IsDefined(settings.Security))
                return "Choose one of the kinds of encryption.";
            if (settings.To == null || !MailboxAddress.TryParse(settings.To, out _))
                return "Enter the email address that your alerts go to.";
            settings.From ??= settings.To;
            if (!MailboxAddress.TryParse(settings.From, out _))
                return "The address of the sender isn't an email address.";

            if (settings.UserName != null)
            {
                var old = Settings;
                if (!string.IsNullOrEmpty(password))
                    settings.ProtectedPassword = _protector.Protect(password);
                // Never send the old one to another server
                else if (old.ProtectedPassword != null && old.Host == settings.Host && old.Port == settings.Port && old.UserName == settings.UserName)
                    settings.ProtectedPassword = old.ProtectedPassword;
                else
                    return "Enter the password too.";
                if (settings.Security == EmailSecurity.None && !IsThisComputer(settings.Host))
                    return "Without encryption others could read your password. Choose STARTTLS or SSL/TLS.";
            }

            await _settingService.SaveSetting(settings);
            return null;
        }

        private static string Clean(string text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

        private static bool IsThisComputer(string host) =>
            host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address);

        /// <param name="to">Null for the address on the Settings page</param>
        /// <returns>What went wrong, or null when it is sent</returns>
        public async Task<string> Send(EmailContent content, string to = null, CancellationToken cancellationToken = default)
        {
            var settings = Settings;
            if (string.IsNullOrEmpty(settings.Host))
                return "Email isn't set up on the Settings page.";

            string password = null;
            try
            {
                if (settings.UserName != null)
                    password = _protector.Unprotect(settings.ProtectedPassword);
            }
            catch (CryptographicException)
            {
                return "The password of the email account can't be read, because the app was moved. Enter it again on the Settings page.";
            }

            using var message = new MimeMessage();
            message.From.Add(MailboxAddress.Parse(settings.From));
            if (!MailboxAddress.TryParse(to ?? settings.To, out var address))
                return $"{to ?? settings.To} isn't an email address.";
            message.To.Add(address);
            message.Subject = content.Subject.ReplaceLineEndings(" ");
            message.Body = content.IsHtml
                ? new MultipartAlternative
                {
                    new TextPart("plain") { Text = EmailTemplates.ToText(content.Body) + "\n" },
                    new TextPart("html") { Text = $"<!DOCTYPE html>\n<html><body>\n{content.Body}\n</body></html>\n" },
                }
                : new TextPart("plain") { Text = content.Body };

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(_timeout);
            try
            {
                using var client = new SmtpClient();
                // A mail program on this computer, like Proton Mail Bridge, makes its own certificate. Nothing leaves the computer there.
                if (IsThisComputer(settings.Host))
                    client.ServerCertificateValidationCallback = (_, _, _, _) => true;
                await client.ConnectAsync(settings.Host, settings.Port, settings.Security switch
                {
                    EmailSecurity.Ssl => SecureSocketOptions.SslOnConnect,
                    EmailSecurity.None => SecureSocketOptions.None,
                    _ => SecureSocketOptions.StartTls,
                }, timeout.Token);
                if (settings.UserName != null)
                    await client.AuthenticateAsync(settings.UserName, password, timeout.Token);
                // Throws when the server refuses the address
                _ = await client.SendAsync(new MailKit.SendRequest(message), timeout.Token);
                try
                {
                    await client.DisconnectAsync(true, timeout.Token);
                }
                catch (Exception exception) when (exception is IOException or SocketException or OperationCanceledException or MailKit.ProtocolException)
                {
                    // It was sent already
                }
                return null;
            }
            catch (MailKit.Security.AuthenticationException)
            {
                return "The mail server didn't accept the user name and password.";
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return $"The mail server {settings.Host} didn't answer in time.";
            }
            catch (Exception exception) when (exception is IOException or SocketException or SslHandshakeException or System.Security.Authentication.AuthenticationException
                or MailKit.ProtocolException or MailKit.CommandException or NotSupportedException or InvalidOperationException)
            {
                return $"The mail server {settings.Host} reported a problem: {exception.Message}";
            }
        }
    }
}
