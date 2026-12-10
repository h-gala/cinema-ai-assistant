using System.Globalization;
using CinemaAgent.Users;

namespace CinemaAgent.App;

/// <summary>Formularz profilu przez IAppUi (zastępuje ProfileWizard).</summary>
public static class ProfileForm
{
    public static ProfileData Fill(IAppUi ui)
    {
        var name = Required(ui, "Imię:");
        DateOnly birth;
        while (!DateOnly.TryParseExact(ui.Ask("Data urodzenia (rrrr-mm-dd):"), "yyyy-MM-dd",
                   CultureInfo.InvariantCulture, DateTimeStyles.None, out birth)
               || birth > DateOnly.FromDateTime(DateTime.Today))
            ui.Error("Niepoprawna data.");

        return new ProfileData(
            name, birth,
            ui.Ask("Miasto:"),
            List(ui, "Lubiane gatunki (po przecinku):"),
            List(ui, "Niechciane gatunki (po przecinku):"),
            ui.Ask("Tylko napisy? (t/n):").Equals("t", StringComparison.OrdinalIgnoreCase),
            ui.Ask("Ulubiona sieć (Enter = brak):") is { Length: > 0 } network ? network : null,
            ui.Ask("Pora: afternoon/evening (Enter = evening):") is { Length: > 0 } time ? time : "evening",
            ui.Ask("Opisz swoje preferencje:"));
    }

    private static string Required(IAppUi ui, string label)
    {
        string value;
        do value = ui.Ask(label); while (value.Length == 0);
        return value;
    }

    private static string[] List(IAppUi ui, string label) =>
        ui.Ask(label).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
}