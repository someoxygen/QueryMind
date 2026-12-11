using System.Diagnostics;
using System.Diagnostics.Metrics;
using FluentValidation;
using System.Text.RegularExpressions;
namespace QueryMind.Intelligence;

public static class Diagnostics
{
    public const string Name = "QueryMind.Intelligence";
    public static readonly ActivitySource Traces = new(Name);
    private static readonly Meter Meter = new(Name);
    public static readonly Counter<long> Steps = Meter.CreateCounter<long>("querymind.agent.steps");
}
public sealed partial class QuestionValidator : AbstractValidator<Question>
{
    public QuestionValidator()
    {
        RuleFor(x => x.Text).NotEmpty().MaximumLength(2000).Must(s => s != null && !SecretPattern().IsMatch(s)).WithErrorCode("sensitive_input");
    }
    [GeneratedRegex(@"(?:[\w.+-]+@[\w.-]+\.[a-z]{2,}|(?:password|pwd|api[_ -]?key|authorization)\s*[:=]|-----BEGIN\s+.*PRIVATE KEY|\b(?:\d[ -]?){13,19}\b)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex SecretPattern();
}
