namespace Hinkelstein.Core.Passkeys;

// The answer is the JSON that the website expects.
public sealed record PasskeyResult(PasskeyProblem Problem, string Answer = "");
