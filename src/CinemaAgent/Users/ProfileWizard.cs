using System.Globalization;
using System.Text;

namespace CinemaAgent.Users;

/// <summary>Tylko pytania w konsoli.</summary>
public static class ProfileWizard
{
    public static string Ask(string label)
    {
        Console.Write($"{label}: ");
        return Console.ReadLine()?.Trim() ?? "";
    }

    public static string AskPassword()
    {
        Console.Write("Hasło (min. 8 znaków): ");
        if (Console.IsInputRedirected) return Console.ReadLine() ?? "";

        var password = new StringBuilder();
        while (Console.ReadKey(intercept: true) is var key && key.Key != ConsoleKey.Enter)
        {
            if (key.Key == ConsoleKey.Backspace && password.Length > 0) password.Length--;
            else if (!char.IsControl(key.KeyChar)) password.Append(key.KeyChar);
        }
        Console.WriteLine();
        return password.ToString();
    }

    public static ProfileData CreateProfile()
    {
        var name = Required("Imię");
        DateOnly birth;
        while (!DateOnly.TryParseExact(Ask("Data urodzenia (rrrr-mm-dd)"), "yyyy-MM-dd",
                   CultureInfo.InvariantCulture, DateTimeStyles.None, out birth)
               || birth > DateOnly.FromDateTime(DateTime.Today))
            Console.WriteLine("Niepoprawna data.");

        return new ProfileData(
            name, birth,
            Ask("Miasto"),
            List("Lubiane gatunki (po przecinku)"),
            List("Niechciane gatunki (po przecinku)"),
            Ask("Tylko napisy? (t/n)").Equals("t", StringComparison.OrdinalIgnoreCase),
            Ask("Ulubiona sieć (Enter = brak)") is { Length: > 0 } network ? network : null,
            Ask("Pora: afternoon/evening (Enter = evening)") is { Length: > 0 } time ? time : "evening",
            Ask("Opisz swoje preferencje"));
    }

    private static string Required(string label)
    {
        string value;
        do value = Ask(label); while (value.Length == 0);
        return value;
    }

    private static string[] List(string label) =>
        Ask(label).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
}