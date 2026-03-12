# Deterministic Document Parser & Metadata Extraction Specification

## Role
You are acting as a **principal software architect and implementation engineer**.

Design a **document parser and metadata extraction system** that uses **non-AI deterministic techniques only**.

The system must extract metadata using **explicit parser rules**, pattern matching, and structural analysis.

**Do NOT use:**
- LLM APIs
- embeddings
- vector search
- ML classifiers
- probabilistic AI inference

The system must be **explainable, auditable, and deterministic**.

---

# 1. Problem Framing
Explain how to approach document parsing and metadata extraction **without AI**.

Define:
- Intrinsic metadata
- Embedded metadata
- Deterministically inferred metadata
- Extracted business metadata

Explain limitations of deterministic parsing.

---

# 2. Scope and Supported Document Types

Evaluate support for:
- PDF
- DOCX
- XLSX
- TXT
- CSV
- HTML
- XML
- JSON
- Optional: EML / MSG

For each format describe:
- Reliable metadata extraction
- Limitations without AI
- Preferred parsing methods
- Structural signals available

---

# 3. System Architecture

Pipeline:

File Ingestion → File Type Detector → Document Normalizer → Raw Text Extractor → Structural Parser → Metadata Rule Engine → Validation Layer → Static Enrichment Layer → Output Formatter → Audit Logger

Explain responsibilities and data flow.

---

# 4. Metadata Model

Categories:
- file metadata
- document properties
- content-derived metadata
- business metadata
- diagnostics

Example fields:

```
sourceFileName
fileExtension
detectedMimeType
checksum
fileSize
pageCount
title
author
createdDate
modifiedDate
documentType
customerName
accountNumber
invoiceNumber
statementDate
policyNumber
contractId
language
extractionSource
matchedRules
parserVersion
confidenceScore
validationWarnings
```

Provide JSON schema.

---

# 5. Rule Engine Design

Support rule types:

- exact match
- regex match
- positional match
- section match
- label-value extraction
- table extraction
- filename extraction
- path extraction
- document property extraction

Engine must support:

- priority
- fallback rules
- conflict resolution
- required vs optional fields

Example rule:

```yaml
ruleId: invoice_number_regex
targetField: invoiceNumber
documentType: invoice
priority: 100
enabled: true

preconditions:
  textContains: "Invoice"

extraction:
  method: regex
  pattern: "Invoice\\s*#?:?\\s*(\\d+)"

validators:
  regex: "^\\d{5,12}$"

scoreContribution: 20
```

---

# 6. Parser Strategies by Format

## PDF
- born-digital vs scanned detection
- text extraction
- page segmentation
- header/footer detection
- coordinate extraction
- label/value matching
- optional OCR

## DOCX
- core properties
- custom properties
- paragraphs
- tables
- headers/footers
- styles

## XLSX
- workbook metadata
- sheet selection
- named ranges
- label/value proximity
- merged cells

## HTML/XML/JSON
- XPath
- JSONPath
- DOM traversal

## TXT/CSV
- delimiter detection
- header detection
- row classification
- fixed-width parsing

---

# 7. Deterministic Document Classification

Signals:

- MIME type
- extension
- magic bytes
- regex signatures
- label presence
- template fingerprints
- layout heuristics
- issuer lookup tables
- filename patterns

Define deterministic scoring.

---

# 8. Validation and Normalization

Normalization:
- whitespace
- dates
- currency
- phone numbers
- account identifiers
- casing
- unicode normalization
- multiline values

Validation:
- required fields
- regex checks
- cross-field validation
- checksum validation
- dictionary validation

---

# 9. Error Handling and Diagnostics

Handle:

- unknown document type
- rule conflicts
- missing fields
- encrypted documents
- corrupted files

Diagnostics output:

```
rulesEvaluated
rulesMatched
rulesRejected
extractedValues
validationFailures
finalStatus
```

---

# 10. Extensibility

Support:

- plugin architecture
- versioned rule packs
- tenant-specific rules
- backward compatibility
- rule testing fixtures

---

# 11. Testing Strategy

Include:

- rule unit tests
- parser fixtures
- golden document tests
- regression tests
- malformed document tests
- performance benchmarks

---

# 12. Security Considerations

Address:

- safe file handling
- zip bombs
- malicious PDFs / Office files
- sandboxing
- timeouts
- PII handling
- audit logs

---

# 13. Performance

Discuss:

- batch vs synchronous parsing
- streaming
- memory limits
- caching
- rule compilation
- parallelism
- observability

---

# 14. Suggested Tech Stack

## .NET

Recommend libraries for:

- MIME detection
- PDF parsing
- Office parsing
- HTML/XML parsing
- JSON parsing
- rule loading

## Python

Recommend packages for:

- PDF extraction
- DOCX parsing
- XLSX parsing
- HTML parsing
- JSON parsing
- rule evaluation
- testing

---

# 15. Reference Implementation Outline

Pipeline:

```
detectFileType()
extractRawText()
parseStructure()
classifyDocument()
runRuleEngine()
normalizeFields()
validateMetadata()
emitOutput()
```

Provide folder structure and interface definitions.

---

# 16. Example Walkthrough

Use example documents:

- invoice
- statement
- contract

Show classification, rule matches, normalization, validation, and output metadata.

---

# 17. Implementation Roadmap

## Phase 1 — MVP
- ingestion
- PDF/DOCX parsing
- rule engine
- metadata output

## Phase 2
- classification improvements
- diagnostics
- validation

## Phase 3
- plugin architecture
- tenant rule packs
- scaling

---

# Output Requirements

Responses must be:

- highly technical
- implementation-oriented
- structured
- explicit about tradeoffs

Include pseudocode and examples.

---

# Final Sections

## Recommended Architecture

Provide a concise architecture summary.

## Top Risks and Mitigations

List key risks and mitigations.

## Two-Week MVP Plan

Provide a practical first sprint plan.

