namespace Hinkelstein.Core.Importing;

public sealed class ImportException : Exception
{
    public ImportException()
    {
    }

    public ImportException(string message)
        : base(message)
    {
    }

    public ImportException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public ImportException(ImportProblem problem)
        : base(problem.ToString()) => this.Problem = problem;

    public ImportProblem Problem { get; }
}
