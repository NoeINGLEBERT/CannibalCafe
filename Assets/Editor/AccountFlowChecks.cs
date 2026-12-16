using System;

namespace CannibalCafe.SpeedEating
{
    public static class AccountFlowChecks
    {
        public static void Run()
        {
            if (!AccountRules.ValidEmail("cafe+guest@example.org"))
                throw new InvalidOperationException("Valid e-mail rejected.");
            foreach (var email in new[] { null, "", "cafe", "cafe@", "@example.org", "user@localhost",
                         "two..dots@example.org", "name <user@example.org>", "guest@example.org." })
                if (AccountRules.ValidEmail(email))
                    throw new InvalidOperationException("Invalid e-mail accepted.");

            if (!AccountRules.ValidUsername("Amy") || !AccountRules.ValidUsername(new string('a', 20)) ||
                AccountRules.ValidUsername("Hi") || AccountRules.ValidUsername(new string('a', 21)) ||
                AccountRules.ValidUsername("<b>test</b>"))
                throw new InvalidOperationException("Incorrect username validation.");

            if (!AccountRules.ValidPassword("Abcdefghij9!") || !AccountRules.ValidPassword("Abcdefghij9$"))
                throw new InvalidOperationException("Valid password rejected.");
            foreach (var value in new[] { null, "Abcdefghi9!", "abcdefghij9!", "ABCDEFGHIJ9!",
                         "Abcdefghijk!", "Abcdefghij9 ", "Abcdefghij90", "Aa9!" + new string('x', 97) })
                if (AccountRules.ValidPassword(value))
                    throw new InvalidOperationException("Invalid password accepted.");
        }
    }
}
