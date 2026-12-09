using System.Text;

namespace CinemaAgent.App;

public sealed class ConsoleUi : IAppUi
{
    public string Ask(string label)
    {
        Console.Write($"{label} ");
        return Console.ReadLine()?.Trim() ?? "";
    }

    public string AskSecret(string label)
    {
        Console.Write($"{label} ");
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

    public int Choose(string title, IReadOnlyList<string> options)
    {
        Console.WriteLine($"\n{title}");
        for (var i = 0; i < options.Count; i++)
            Console.WriteLine($"  {i + 1}. {options[i]}");
        while (true)
        {
            if (int.TryParse(Ask("Numer:"), out var n) && n >= 1 && n <= options.Count)
                return n - 1;
            Error("Wpisz numer z listy.");
        }
    }

    public void Info(string message) => Console.WriteLine(message);
    public void Error(string message) => Console.Error.WriteLine(message);
}