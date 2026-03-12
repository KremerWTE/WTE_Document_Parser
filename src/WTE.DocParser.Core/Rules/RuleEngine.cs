using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using WTE.DocParser.Core.Interfaces;
using WTE.DocParser.Core.Models;
using WTE.DocParser.Core.Pipeline;

namespace WTE.DocParser.Core.Rules;

/// <summary>
/// Evaluates loaded rules against a PipelineContext in priority order.
/// Rules are pre-compiled at construction time for performance.
/// </summary>
public sealed class RuleEngine : IRuleEngine
{
    private readonly ILogger<RuleEngine> _logger;
    private readonly IReadOnlyList<CompiledRule> _rules;

    public RuleEngine(IReadOnlyList<RuleDefinition> rules, ILogger<RuleEngine> logger)
    {
        _logger = logger;
        _rules = rules.Select(r => new CompiledRule(r)).ToList();
    }

    public Task RunAsync(PipelineContext context, CancellationToken cancellationToken = default)
    {
        foreach (var rule in _rules)
        {
            cancellationToken.ThrowIfCancellationRequested();
            context.Diagnostics.RecordRuleEvaluated();

            if (!MeetsPreconditions(rule.Definition, context))
                continue;

            var value = ExtractValue(rule, context);
            if (value is null)
                continue;

            // Validate extracted value
            if (rule.ValidatorRegex is not null && !rule.ValidatorRegex.IsMatch(value))
            {
                _logger.LogDebug("Rule {RuleId}: extracted value '{Value}' failed validation", rule.Definition.RuleId, value);
                continue;
            }

            // Only overwrite if field is empty or this rule has higher priority
            if (!context.ExtractedFields.ContainsKey(rule.Definition.TargetField))
            {
                context.ExtractedFields[rule.Definition.TargetField] = value;
                context.Diagnostics.RecordRuleMatched(rule.Definition.RuleId);
                _logger.LogDebug("Rule {RuleId} matched → {Field} = '{Value}'",
                    rule.Definition.RuleId, rule.Definition.TargetField, value);
            }
        }

        return Task.CompletedTask;
    }

    private static bool MeetsPreconditions(RuleDefinition rule, PipelineContext context)
    {
        if (rule.Preconditions is null) return true;

        if (rule.Preconditions.DocumentType is not null &&
            !string.Equals(rule.Preconditions.DocumentType, context.DocumentType, StringComparison.OrdinalIgnoreCase))
            return false;

        if (rule.Preconditions.TextContains is not null &&
            !context.RawText.Contains(rule.Preconditions.TextContains, StringComparison.OrdinalIgnoreCase))
            return false;

        if (rule.Preconditions.TextMatchesRegex is not null &&
            !Regex.IsMatch(context.RawText, rule.Preconditions.TextMatchesRegex, RegexOptions.IgnoreCase))
            return false;

        return true;
    }

    private static string? ExtractValue(CompiledRule rule, PipelineContext context)
    {
        var cfg = rule.Definition.Extraction;

        return cfg.Method switch
        {
            ExtractionMethod.Regex     => ExtractRegex(rule.ExtractionRegex, context.RawText, cfg.GroupIndex ?? 1),
            ExtractionMethod.Filename  => ExtractRegex(rule.ExtractionRegex, context.FileName, cfg.GroupIndex ?? 1),
            ExtractionMethod.DocProperty => context.Structure.DocumentProperties.GetValueOrDefault(cfg.PropertyName ?? string.Empty),
            ExtractionMethod.LabelValue => ExtractLabelValue(cfg.LabelText, context.RawText),
            _ => null
        };
    }

    private static string? ExtractRegex(Regex? regex, string input, int groupIndex)
    {
        if (regex is null) return null;
        var m = regex.Match(input);
        if (!m.Success || m.Groups.Count <= groupIndex) return null;
        return m.Groups[groupIndex].Value.Trim();
    }

    private static string? ExtractLabelValue(string? labelText, string rawText)
    {
        if (labelText is null) return null;
        // Simple label: value pattern — label followed by colon and value on same line
        var pattern = $@"{Regex.Escape(labelText)}\s*:?\s*(.+)";
        var m = Regex.Match(rawText, pattern, RegexOptions.IgnoreCase);
        return m.Success ? m.Groups[1].Value.Trim() : null;
    }
}

internal sealed class CompiledRule
{
    public RuleDefinition Definition { get; }
    public Regex? ExtractionRegex { get; }
    public Regex? ValidatorRegex { get; }

    public CompiledRule(RuleDefinition definition)
    {
        Definition = definition;

        if (definition.Extraction.Pattern is not null)
        {
            ExtractionRegex = new Regex(definition.Extraction.Pattern,
                RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Multiline);
        }

        if (definition.Validators?.Regex is not null)
        {
            ValidatorRegex = new Regex(definition.Validators.Regex, RegexOptions.Compiled);
        }
    }
}
