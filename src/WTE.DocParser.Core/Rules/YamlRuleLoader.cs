using Microsoft.Extensions.Logging;
using WTE.DocParser.Core.Models;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace WTE.DocParser.Core.Rules;

public sealed class YamlRuleLoader
{
    private readonly ILogger<YamlRuleLoader> _logger;
    private readonly IDeserializer _deserializer;

    public YamlRuleLoader(ILogger<YamlRuleLoader> logger)
    {
        _logger = logger;
        _deserializer = new DeserializerBuilder()
            .WithNamingConvention(CamelCaseNamingConvention.Instance)
            .IgnoreUnmatchedProperties()
            .Build();
    }

    public IReadOnlyList<RuleDefinition> LoadFromDirectory(string directoryPath)
    {
        if (!Directory.Exists(directoryPath))
        {
            _logger.LogWarning("Rules directory not found: {Path}", directoryPath);
            return [];
        }

        var rules = new List<RuleDefinition>();

        foreach (var file in Directory.EnumerateFiles(directoryPath, "*.yaml", SearchOption.AllDirectories))
        {
            try
            {
                var loaded = LoadFromFile(file);
                rules.AddRange(loaded);
                _logger.LogDebug("Loaded {Count} rules from {File}", loaded.Count, file);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load rules from {File}", file);
            }
        }

        var enabled = rules.Where(r => r.Enabled).OrderByDescending(r => r.Priority).ToList();
        _logger.LogInformation("Loaded {Total} rules ({Enabled} enabled) from {Dir}",
            rules.Count, enabled.Count, directoryPath);

        return enabled;
    }

    private List<RuleDefinition> LoadFromFile(string filePath)
    {
        var yaml = File.ReadAllText(filePath);

        // Support both single-rule files and list-of-rules files
        if (yaml.TrimStart().StartsWith("- ") || yaml.TrimStart().StartsWith("rules:"))
        {
            var wrapper = _deserializer.Deserialize<RuleFileWrapper>(yaml);
            return wrapper?.Rules ?? [];
        }

        var single = _deserializer.Deserialize<RuleDefinition>(yaml);
        return single is null ? [] : [single];
    }

    private class RuleFileWrapper
    {
        public List<RuleDefinition> Rules { get; set; } = [];
    }
}
