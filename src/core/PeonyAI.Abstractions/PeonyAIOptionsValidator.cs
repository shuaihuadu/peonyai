// Copyright (c) ShuaiHua Du. All rights reserved.

namespace PeonyAI;

internal sealed class PeonyAIOptionsValidator : IValidateOptions<PeonyAIOptions>
{
    private static readonly string[] validEnvironments = ["dev", "staging", "prod"];

    public ValidateOptionsResult Validate(string? name, PeonyAIOptions options)
    {
        ValidationContext context = new(options);
        List<ValidationResult> results = [];

        if (!Validator.TryValidateObject(options, context, results, validateAllProperties: true))
        {
            return ValidateOptionsResult.Fail(results.Select(r => r.ErrorMessage ?? "Invalid PeonyAIOptions."));
        }

        if (!validEnvironments.Contains(options.Environment, StringComparer.OrdinalIgnoreCase))
        {
            return ValidateOptionsResult.Fail($"{nameof(options.Environment)} must be one of: {string.Join(", ", validEnvironments)}.");
        }

        return ValidateOptionsResult.Success;
    }
}
