namespace Hinkelstein.Core.Shell;

// Values come in the order of the request; for a website they are user name and password.
public sealed record ShellAnswer(ShellProblem Problem, IReadOnlyList<string> Values, string Detail = "")
{
    public static ShellAnswer Of(params string[] values) => new(ShellProblem.None, values);

    public static ShellAnswer Failed(ShellProblem problem, string detail = "") => new(problem, [], detail);
}
