using System.Text.RegularExpressions;
using WTE.DocParser.Core.Interfaces;
using WTE.DocParser.Core.Pipeline;

namespace WTE.DocParser.Core.Classification;

/// <summary>
/// Deterministic document classifier using weighted signal scoring.
/// No AI — all signals are explicit rules evaluated against filename, MIME type, and raw text.
/// </summary>
public sealed class DocumentClassifier : IDocumentClassifier
{
    private static readonly IReadOnlyList<ClassifierProfile> Profiles =
    [
        new ClassifierProfile("invoice",
            FilenamePatterns: [@"INV[-_]?\d+", @"INVOICE"],
            TextKeywords:
            [
                ("invoice number",   15),
                ("invoice #",        15),
                ("bill to",          12),
                ("amount due",       12),
                ("invoice date",     10),
                ("remit to",         10),
                ("purchase order",    8),
                ("payment terms",     8),
                ("subtotal",          5),
            ]),

        new ClassifierProfile("statement",
            FilenamePatterns: [@"STMT[-_]?\d*", @"STATEMENT"],
            TextKeywords:
            [
                ("account statement", 20),
                ("statement date",    15),
                ("opening balance",   15),
                ("closing balance",   15),
                ("account number",    10),
                ("previous balance",  10),
                ("new balance",       10),
                ("minimum payment",    8),
            ]),

        new ClassifierProfile("contract",
            FilenamePatterns: [@"CONTRACT", @"AGMT", @"AGREEMENT"],
            TextKeywords:
            [
                ("this agreement",    20),
                ("whereas",           12),
                ("hereinafter",       12),
                ("effective date",    10),
                ("termination",       10),
                ("party",              8),
                ("obligations",        8),
                ("governing law",      8),
                ("in witness whereof", 8),
            ]),

        new ClassifierProfile("report",
            FilenamePatterns: [@"REPORT", @"RPT[-_]?\d*"],
            TextKeywords:
            [
                ("executive summary", 15),
                ("table of contents", 10),
                ("findings",          10),
                ("recommendations",   10),
                ("conclusion",         8),
                ("analysis",           5),
            ]),

        // CAD / Manufacturing profiles
        new ClassifierProfile("cad-model",
            FilenamePatterns: [@"\.STL$", @"\.STEP$", @"\.STP$", @"\.3MF$", @"\.OBJ$", @"\.IGES$"],
            TextKeywords:
            [
                ("solid ",           20),
                ("facet normal",     25),
                ("ISO-10303-21",     30),
                ("FILE_DESCRIPTION", 20),
                ("FILE_SCHEMA",      20),
                ("triangleCount",    15),
                ("3d model",         10),
                ("vertex",            5),
            ]),

        new ClassifierProfile("cad-drawing",
            FilenamePatterns: [@"\.DXF$", @"DRAWING", @"DWG[-_]"],
            TextKeywords:
            [
                ("SECTION",          10),
                ("$ACADVER",         30),
                ("$INSUNITS",        20),
                ("ENTITIES",         15),
                ("AutoCAD",          20),
                ("LAYER",            10),
            ]),

        new ClassifierProfile("gcode",
            FilenamePatterns: [@"\.GCODE$", @"\.NC$", @"\.NGc$", @"\.GC$"],
            TextKeywords:
            [
                ("G28",              20),
                ("G92",              15),
                ("M104",             20),
                ("M140",             15),
                ("layer height",     20),
                ("filament used",    20),
                ("print time",       20),
                ("Cura",             15),
                ("PrusaSlicer",      15),
                ("Simplify3D",       15),
            ]),
    ];

    public int Classify(PipelineContext context)
    {
        string? bestType = null;
        int bestScore = 0;

        foreach (var profile in Profiles)
        {
            int score = ScoreProfile(profile, context);
            if (score > bestScore)
            {
                bestScore = score;
                bestType = profile.DocumentType;
            }
        }

        // Only commit if we have a meaningful signal
        if (bestScore >= 15 && bestType is not null)
        {
            context.DocumentType = bestType;
        }
        else
        {
            context.DocumentType = "unknown";
        }

        return Math.Min(bestScore, 100);
    }

    private static int ScoreProfile(ClassifierProfile profile, PipelineContext context)
    {
        int score = 0;

        // Filename + extension signals (high value — explicit naming)
        var fileNameUpper = context.FileName.ToUpperInvariant();
        var fullPathUpper = context.FilePath.ToUpperInvariant();
        foreach (var pattern in profile.FilenamePatterns)
        {
            if (Regex.IsMatch(fileNameUpper, pattern, RegexOptions.IgnoreCase)
             || Regex.IsMatch(fullPathUpper, pattern, RegexOptions.IgnoreCase))
            {
                score += 30;
                break;
            }
        }

        // Text keyword signals
        var textLower = context.RawText.ToLowerInvariant();
        foreach (var (keyword, weight) in profile.TextKeywords)
        {
            if (textLower.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                score += weight;
        }

        return score;
    }

    private record ClassifierProfile(
        string DocumentType,
        string[] FilenamePatterns,
        (string Keyword, int Weight)[] TextKeywords);
}
