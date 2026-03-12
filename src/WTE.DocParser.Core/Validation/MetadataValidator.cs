using WTE.DocParser.Core.Interfaces;
using WTE.DocParser.Core.Pipeline;

namespace WTE.DocParser.Core.Validation;

public sealed class MetadataValidator : IValidator
{
    // Fields that must be present for a successful result
    private static readonly HashSet<string> RequiredFields = ["documentType"];

    public Task ValidateAsync(PipelineContext context, CancellationToken cancellationToken = default)
    {
        // documentType is satisfied by the classifier setting context.DocumentType
        if (context.DocumentType is null or "unknown")
        {
            context.Diagnostics.RecordWarning("Document type could not be determined");
        }

        // Cross-field: statementDate should be a valid date
        if (context.ExtractedFields.TryGetValue("statementDate", out var dateStr))
        {
            if (!DateTime.TryParse(dateStr, out _))
                context.Diagnostics.RecordWarning($"statementDate '{dateStr}' is not a valid date");
        }

        return Task.CompletedTask;
    }
}
