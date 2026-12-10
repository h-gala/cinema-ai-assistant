namespace CinemaAgent.App;

/// <summary>Wszystko, czego aplikacja potrzebuje od interfejsu. Konsola to jedna z implementacji.</summary>
public interface IAppUi
{
    string Ask(string label);
    string AskSecret(string label);
    /// <returns>indeks wybranej opcji (od 0)</returns>
    int Choose(string title, IReadOnlyList<string> options);
    void Info(string message);
    void Error(string message);
}