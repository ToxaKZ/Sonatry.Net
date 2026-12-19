using System.Text;

namespace Sonatry.Configuration;

public static class SecretPrompt
{
    public static async Task<string> ReadAsync(string prompt, CancellationToken cancellationToken = default)
    {
        Console.Error.Write(prompt);
        if (Console.IsInputRedirected)
            return await Console.In.ReadLineAsync(cancellationToken)
                ?? throw new SonatryException("credential_input_missing", "No credential was provided on standard input.");

        var value = new StringBuilder();
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!Console.KeyAvailable)
            {
                await Task.Delay(30, cancellationToken);
                continue;
            }

            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Escape || key.Key == ConsoleKey.C && key.Modifiers.HasFlag(ConsoleModifiers.Control))
                throw new OperationCanceledException(cancellationToken);
            if (key.Key == ConsoleKey.Enter)
            {
                Console.Error.WriteLine();
                return value.ToString();
            }

            if (key.Key == ConsoleKey.Backspace && value.Length > 0)
                value.Length--;
            else if (!char.IsControl(key.KeyChar))
            {
                if (value.Length >= 16384)
                    throw new SonatryException("invalid_credential", "Credential exceeds the size limit.");
                value.Append(key.KeyChar);
            }
        }
    }
}
