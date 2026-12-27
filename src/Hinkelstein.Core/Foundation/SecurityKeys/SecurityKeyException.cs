namespace Hinkelstein.Core.Foundation.SecurityKeys;

public sealed class SecurityKeyException : Exception
{
    public SecurityKeyException()
    {
    }

    public SecurityKeyException(string message)
        : base(message)
    {
    }

    public SecurityKeyException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public SecurityKeyException(SecurityKeyProblem problem)
        : base(problem.ToString()) => this.Problem = problem;

    public SecurityKeyProblem Problem { get; }
}
