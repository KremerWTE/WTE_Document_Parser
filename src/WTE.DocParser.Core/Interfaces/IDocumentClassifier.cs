using WTE.DocParser.Core.Pipeline;

namespace WTE.DocParser.Core.Interfaces;

public interface IDocumentClassifier
{
    /// <summary>
    /// Examines the context (filename, MIME type, raw text) and sets context.DocumentType
    /// using deterministic scoring. Returns the confidence score (0–100).
    /// </summary>
    int Classify(PipelineContext context);
}
