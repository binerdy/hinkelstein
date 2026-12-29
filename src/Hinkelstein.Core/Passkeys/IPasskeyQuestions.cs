using Hinkelstein.Core.Filling;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.Core.Passkeys;

public interface IPasskeyQuestions
{
    Task<FoundLogin?> ChooseLoginAsync(IReadOnlyList<FoundLogin> logins);

    Task<Database?> ChooseDatabaseAsync(IReadOnlyList<Database> databases);
}
