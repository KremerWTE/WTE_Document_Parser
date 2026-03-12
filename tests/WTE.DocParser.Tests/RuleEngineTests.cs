using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using WTE.DocParser.Core.Models;
using WTE.DocParser.Core.Pipeline;
using WTE.DocParser.Core.Rules;
using Xunit;

namespace WTE.DocParser.Tests;

public class RuleEngineTests
{
    private static RuleEngine BuildEngine(params RuleDefinition[] rules)
        => new(rules, NullLogger<RuleEngine>.Instance);

    [Fact]
    public async Task Regex_rule_extracts_invoice_number()
    {
        var rule = new RuleDefinition
        {
            RuleId = "test_invoice",
            TargetField = "invoiceNumber",
            Priority = 100,
            Enabled = true,
            Extraction = new ExtractionConfig
            {
                Method = ExtractionMethod.Regex,
                Pattern = @"Invoice\s*#?\s*(\d+)",
                GroupIndex = 1
            }
        };

        var engine = BuildEngine(rule);
        var context = new PipelineContext { FilePath = "test.pdf" };
        context.RawText = "Invoice # 98765\nTotal: $100.00";

        await engine.RunAsync(context);

        context.ExtractedFields["invoiceNumber"].Should().Be("98765");
        context.Diagnostics.RulesMatched.Should().Be(1);
    }

    [Fact]
    public async Task Precondition_textContains_blocks_rule_when_missing()
    {
        var rule = new RuleDefinition
        {
            RuleId = "test_blocked",
            TargetField = "invoiceNumber",
            Priority = 100,
            Enabled = true,
            Preconditions = new RulePreconditions { TextContains = "Invoice" },
            Extraction = new ExtractionConfig
            {
                Method = ExtractionMethod.Regex,
                Pattern = @"(\d+)"
            }
        };

        var engine = BuildEngine(rule);
        var context = new PipelineContext { FilePath = "test.pdf" };
        context.RawText = "This document has no relevant keywords";

        await engine.RunAsync(context);

        context.ExtractedFields.Should().NotContainKey("invoiceNumber");
        context.Diagnostics.RulesMatched.Should().Be(0);
    }

    [Fact]
    public async Task Higher_priority_rule_wins_over_lower()
    {
        var highPriority = new RuleDefinition
        {
            RuleId = "high",
            TargetField = "invoiceNumber",
            Priority = 100,
            Enabled = true,
            Extraction = new ExtractionConfig { Method = ExtractionMethod.Regex, Pattern = @"INV-(\d+)" }
        };
        var lowPriority = new RuleDefinition
        {
            RuleId = "low",
            TargetField = "invoiceNumber",
            Priority = 10,
            Enabled = true,
            Extraction = new ExtractionConfig { Method = ExtractionMethod.Regex, Pattern = @"#(\d+)" }
        };

        var engine = BuildEngine(highPriority, lowPriority);
        var context = new PipelineContext { FilePath = "test.pdf" };
        context.RawText = "INV-11111 and also #22222";

        await engine.RunAsync(context);

        context.ExtractedFields["invoiceNumber"].Should().Be("11111");
    }

    [Fact]
    public async Task Validator_regex_rejects_invalid_value()
    {
        var rule = new RuleDefinition
        {
            RuleId = "validated_rule",
            TargetField = "invoiceNumber",
            Priority = 100,
            Enabled = true,
            Extraction = new ExtractionConfig { Method = ExtractionMethod.Regex, Pattern = @"Invoice\s*(\w+)" },
            Validators = new ValidationConfig { Regex = @"^\d{5,12}$" }
        };

        var engine = BuildEngine(rule);
        var context = new PipelineContext { FilePath = "test.pdf" };
        context.RawText = "Invoice ABCDEF";  // letters won't pass ^\d{5,12}$

        await engine.RunAsync(context);

        context.ExtractedFields.Should().NotContainKey("invoiceNumber");
    }
}
