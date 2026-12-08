namespace Lander.src.Common.Validation;

/// <summary>
/// Passwords that pass the length/upper/lower/digit rules but are the first ones every attacker tries
/// ("Password1", "Qwerty123", "Lozinka1", "Summer2026"...). A password is common when, after the digits
/// and symbols at its end are cut off and look-alike characters are read as letters (0→o, @→a, $→s...),
/// what is left is a well-known word or a short stub like "abc".
/// </summary>
public static class CommonPasswords
{
    private static readonly HashSet<string> Words = new(StringComparer.Ordinal)
    {
        "password", "pass", "passwort", "parol", "qwerty", "qwertz", "qwertyuiop", "asdf", "asdfgh", "zxcvbn",
        "welcome", "admin", "administrator", "letmein", "iloveyou", "monkey", "football", "baseball",
        "soccer", "sunshine", "princess", "dragon", "master", "hello", "freedom", "whatever", "trustno",
        "shadow", "superman", "batman", "michael", "jennifer", "charlie", "secret", "changeme", "default",
        "summer", "winter", "spring", "autumn", "january", "test", "tester", "user", "login", "guest",
        "computer", "internet", "samsung", "iphone", "google", "facebook", "starwars", "pokemon",
        // Serbian and local
        "lozinka", "sifra", "šifra", "beograd", "novisad", "srbija", "zvezda", "partizan", "volimte",
        "turentaj", "stan", "stanovi", "kirija", "zakup",
    };

    public static bool IsCommon(string? password)
    {
        if (string.IsNullOrEmpty(password)) return false;

        var lower = password.Trim().ToLowerInvariant();
        var end = lower.Length;
        while (end > 0 && !char.IsLetter(lower[end - 1])) end--;
        var stem = Unleet(lower[..end]);

        // Nothing but a short stub before the numbers: "Abc12345", "Ab123456".
        if (stem.Length < 4) return true;
        if (Words.Contains(stem)) return true;
        // "Password", "PasswordPassword", "Qwerty" twice...
        foreach (var word in Words)
            if (word.Length >= 4 && stem.Replace(word, string.Empty).Length == 0)
                return true;
        return false;
    }

    private static string Unleet(string s) => string.Create(s.Length, s, (span, src) =>
    {
        for (var i = 0; i < src.Length; i++)
            span[i] = src[i] switch
            {
                '0' => 'o', '1' => 'i', '3' => 'e', '4' => 'a', '5' => 's', '7' => 't',
                '@' => 'a', '$' => 's', '!' => 'i',
                _ => src[i]
            };
    });
}
