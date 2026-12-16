using System;
using System.Net.Mail;

namespace CannibalCafe.SpeedEating
{
    public static class AccountRules
    {
        public static bool ValidEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email) || email.Length > 254) return false;
            try
            {
                var address = new MailAddress(email);
                return address.Address == email && address.User.Length <= 64 &&
                       !address.User.StartsWith(".") && !address.User.EndsWith(".") &&
                       !email.Contains("..") && address.Host.Contains(".") &&
                       Uri.CheckHostName(address.Host) == UriHostNameType.Dns &&
                       !address.Host.EndsWith(".");
            }
            catch (FormatException) { return false; }
        }

        public static bool ValidUsername(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Length < 3 || name.Length > 20) return false;
            foreach (char c in name)
                if (char.IsControl(c) || c == '<' || c == '>') return false;
            return true;
        }

        public static bool ValidPassword(string password)
        {
            if (string.IsNullOrEmpty(password) || password.Length < 12 || password.Length > 100)
                return false;
            bool lower = false, upper = false, digit = false, symbol = false;
            int characters = 0;
            for (int i = 0; i < password.Length; i++)
            {
                if (char.IsControl(password, i)) return false;
                lower |= char.IsLower(password, i);
                upper |= char.IsUpper(password, i);
                digit |= char.IsDigit(password, i);
                symbol |= char.IsSymbol(password, i) || char.IsPunctuation(password, i);
                if (char.IsSurrogatePair(password, i)) i++;
                characters++;
            }
            return characters >= 12 && lower && upper && digit && symbol;
        }
    }
}
