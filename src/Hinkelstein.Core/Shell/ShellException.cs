namespace Hinkelstein.Core.Shell;

public sealed class ShellException : Exception
{
    public ShellException()
    {
    }

    public ShellException(string message)
        : base(message)
    {
    }

    public ShellException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public ShellException(ShellProblem problem, string detail)
        : base($"{problem}: {detail}")
    {
        this.Problem = problem;
        this.Detail = detail;
    }

    public ShellProblem Problem { get; }

    public string Detail { get; } = string.Empty;
}
