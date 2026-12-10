namespace CinemaAgent.App;

public sealed class ChatMode : IMode
{
    public string Name => "Rozmowa z asystentem";
    public bool IsAvailable(AppState state) => true;

    public async Task RunAsync(ModeContext ctx)
    {
        var (ui, state, chats) = (ctx.Ui, ctx.State, ctx.Chats);
        if (state.Chat is null)
        {
            try { await state.RefreshGroupAsync(); }
            catch (HttpRequestException ex) { ui.Error($"Nie udało się odświeżyć grupy: {ex.Message}"); return; }
            state.Chat = chats.Create(state.Active);
        }

        ui.Info($"Rozmowa jako: {state.ContextName}. Pusta linia lub 'exit' wraca do menu.");
        while (true)
        {
            var question = ui.Ask(">");
            if (question.Length == 0 || question.Equals("exit", StringComparison.OrdinalIgnoreCase))
                return;
            try
            {
                var answer = await state.Chat.AskAsync(question);
                ui.Info(string.IsNullOrWhiteSpace(answer)
                    ? "\n[model zwrócił pustą odpowiedź, sprawdź log Ollamy]\n"
                    : $"\n{answer}\n");
            }
            catch (OperationCanceledException) { ui.Error("Odpowiedź trwa zbyt długo. Spróbuj ponownie."); }
            catch (Exception ex) { ui.Error($"[błąd] {ex.GetType().Name}: {ex.Message}"); }
        }
    }
}