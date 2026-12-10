namespace CinemaAgent.App;

public sealed record ModeContext(IAppUi Ui, AppState State, IChatSessionFactory Chats);

/// <summary>Tryb pracy widoczny w menu. Nowy tryb = nowa klasa + wpis w AppBootstrap.</summary>
public interface IMode
{
    string Name { get; }
    bool IsAvailable(AppState state);
    Task RunAsync(ModeContext ctx);
}