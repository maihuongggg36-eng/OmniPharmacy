using System;
using System.Text;
using OmniPharmacy.Application.Interfaces;

namespace OmniPharmacy.Infrastructure.Services
{
    public class PasswordHasherService : IPasswordHasherService
    {
        private const int WorkFactor = 12;

        public string HashPassword(string plainPassword)
        {
            if (string.IsNullOrWhiteSpace(plainPassword))
                throw new ArgumentException("Password cannot be empty.", nameof(plainPassword));

            var normalized = plainPassword.Normalize(NormalizationForm.FormC);
            return BCrypt.Net.BCrypt.HashPassword(normalized, workFactor: WorkFactor);
        }

        public bool VerifyPassword(string plainPassword, string passwordHash)
        {
            if (string.IsNullOrWhiteSpace(plainPassword) || string.IsNullOrWhiteSpace(passwordHash))
                return false;

            try
            {
                var normalized = plainPassword.Normalize(NormalizationForm.FormC);
                if (BCrypt.Net.BCrypt.Verify(normalized, passwordHash))
                    return true;

                // Tương thích ngược với mật khẩu cũ nếu từng băm trước khi chuẩn hóa Unicode
                return !string.Equals(plainPassword, normalized, StringComparison.Ordinal)
                       && BCrypt.Net.BCrypt.Verify(plainPassword, passwordHash);
            }
            catch
            {
                return false;
            }
        }
    }
}
