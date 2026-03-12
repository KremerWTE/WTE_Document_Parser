# WTE Document Parser — Implementation TODO

## Phase 1 — MVP (Sprint 1–2)

### Infrastructure
- [ ] Create .NET solution and project structure (Console, Core, Tests)
- [ ] Add NuGet dependencies (PdfPig, DocumentFormat.OpenXml, HtmlAgilityPack, YamlDotNet, MimeDetective)
- [ ] Wire up `Microsoft.Extensions.DependencyInjection` and `IConfiguration`
- [ ] Configure `appsettings.json` (input/output paths, thread count, rule pack path)
- [ ] Set up Serilog for structured audit logging

### File Ingestion & Detection
- [ ] Implement `FileIngestionService` — directory watch + batch file enumeration
- [ ] Implement `FileTypeDetector` — magic bytes, MIME sniffing, extension fallback
- [ ] Implement `MagicBytesRegistry` — map byte signatures to MIME types

### Core Pipeline
- [ ] Implement `PipelineContext` — carries file, raw text, structure, metadata, diagnostics through stages
- [ ] Implement `DocumentPipeline` using `System.Threading.Channels` for multi-threaded stage fan-out
- [ ] Implement `CancellationToken` propagation and graceful shutdown

### Parsers (MVP: PDF + DOCX)
- [ ] `PdfParser` — text extraction via PdfPig, page count, born-digital vs scanned detection
- [ ] `DocxParser` — OpenXml core properties, paragraphs, tables, headers/footers
- [ ] `TxtParser` — line reading, encoding detection
- [ ] `CsvParser` — delimiter detection, header row detection
- [ ] Stub remaining parsers: `XlsxParser`, `HtmlParser`, `XmlParser`, `JsonParser`

### Rule Engine
- [ ] Define `RuleDefinition` YAML schema (ruleId, targetField, documentType, priority, extraction, validators)
- [ ] Implement `YamlRuleLoader` — load and validate rules from `rules/` directory
- [ ] Implement `RuleEngine` — evaluate rules by priority, preconditions, fallback chains
- [ ] Support rule types: `regex`, `exact`, `positional`, `label_value`, `filename`, `doc_property`
- [ ] Implement conflict resolution (highest priority wins, ties logged as warnings)

### Metadata Model
- [ ] Define `DocumentMetadata` record with all fields from spec
- [ ] Define `DiagnosticsReport` (rulesEvaluated, rulesMatched, rulesRejected, validationFailures, finalStatus)
- [ ] Define `ParseResult` wrapping metadata + diagnostics + audit trail

### Output
- [ ] `JsonOutputFormatter` — serialize `ParseResult` to JSON file per document
- [ ] `AuditLogger` — per-file structured log with matched rules, warnings, timing

---

## Phase 2 — Classification & Validation

### Document Classification
- [ ] Build `DocumentClassifier` — scoring engine using MIME, extension, magic bytes, regex signatures, label presence
- [ ] Implement `TemplateFingerprinter` — layout/label heuristics per doc type
- [ ] Implement `IssuerLookupTable` — static dictionary of known issuers → doc type mappings
- [ ] Expose `confidenceScore` in metadata output

### Validation Layer
- [ ] Implement `MetadataValidator` — required field checks, regex format checks
- [ ] Implement cross-field validation rules (e.g., statementDate <= today)
- [ ] Implement dictionary validation (known currency codes, country codes)
- [ ] Surface `validationWarnings` in output

### Normalization
- [ ] `ValueNormalizer` — whitespace, unicode NFC, casing normalization
- [ ] Date normalization (ISO 8601 output, multi-format input parsing)
- [ ] Currency normalization (strip symbols, standardize decimal separator)
- [ ] Phone/account number normalization

### Diagnostics
- [ ] Implement `DiagnosticsCollector` — thread-safe accumulation per pipeline run
- [ ] Emit `rulesEvaluated`, `rulesMatched`, `rulesRejected`, `extractedValues` per document
- [ ] Add per-stage timing metrics

### Additional Parsers
- [ ] `XlsxParser` — workbook metadata, sheet selection, named ranges, label/value proximity, merged cells
- [ ] `HtmlParser` — DOM traversal via HtmlAgilityPack, XPath extraction
- [ ] `XmlParser` — XPath-based extraction
- [ ] `JsonParser` — JSONPath-based extraction
- [ ] `EmlParser` / `MsgParser` (optional, via MimeKit)

---

## Phase 3 — Plugin Architecture & Scaling

### Extensibility
- [ ] Define `IParserPlugin` interface for drop-in format parsers
- [ ] Define `IRulePackProvider` interface for tenant-specific rule loading
- [ ] Implement versioned rule pack loading (semver, backward compat checks)
- [ ] Implement rule testing harness — fixture documents + expected metadata assertions
- [ ] Add tenant routing (tenantId → rule pack directory mapping)

### Security & Hardening
- [ ] Add file size limits and zip bomb detection (for DOCX/XLSX which are ZIP containers)
- [ ] Add per-document processing timeout with `CancellationToken`
- [ ] Validate MIME type matches actual magic bytes (reject spoofed extensions)
- [ ] PII field masking option in output (configurable per field)
- [ ] Sandboxed parser execution (process isolation option)

### Performance & Observability
- [ ] Tune `Channel` buffer sizes and degree of parallelism (configurable)
- [ ] Implement rule compilation cache (pre-compiled `Regex` objects)
- [ ] Add structured metrics (docs/sec, avg parse time per format, rule hit rate)
- [ ] Memory-bounded streaming for large files
- [ ] Optional result caching by file checksum

### Testing
- [ ] Rule unit tests — per rule, verify match/no-match against fixture text
- [ ] Parser fixture tests — known input → expected structure
- [ ] Golden document tests — full pipeline, snapshot assert on output JSON
- [ ] Malformed document tests — corrupted PDF, truncated DOCX, invalid CSV
- [ ] Performance benchmarks — BenchmarkDotNet, target throughput per format

---

## Reference Rule Packs
- [ ] `rules/invoice_rules.yaml` — invoiceNumber, vendorName, totalAmount, dueDate
- [ ] `rules/statement_rules.yaml` — accountNumber, statementDate, openingBalance, closingBalance
- [ ] `rules/contract_rules.yaml` — contractId, parties, effectiveDate, terminationDate

---

## Decisions Needed
- [ ] Confirm primary output format (JSON per file vs. batch JSONL vs. database sink)
- [ ] Confirm OCR library if scanned PDFs are in scope (Tesseract.NET vs. Azure Read API)
- [ ] Confirm tenant isolation model (filesystem-based vs. runtime config injection)
- [ ] Confirm PII handling policy (mask in output? strip before logging?)
