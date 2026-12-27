namespace Hinkelstein.Core.Foundation.SecurityKeys.Ctap;

public interface IPinPrompt
{
    // Null means the user gave up. Attempts is null as long as no wrong PIN was entered.
    Task<string?> AskAsync(int? attemptsLeft, CancellationToken cancellation);
}
