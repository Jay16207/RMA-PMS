# DECISIONS — CA Firm Practice Management System

## Decision Log

### D-001: Backend Stack — ASP.NET Core (.NET 10 LTS) + PostgreSQL
**Status:** Decided  
**Date:** 2026-11-26  

**Decision:** .NET 10 LTS / ASP.NET Core / EF Core 10 / PostgreSQL 16+ / Hangfire / QuestPDF / ClosedXML / Serilog

**Rationale:**
1. **ASP.NET Core** — High-performance Kestrel server, mature middleware pipeline, built-in DI, native OpenAPI support, ProblemDetails for error responses.
2. **EF Core 10 + Npgsql** — Code-first migrations, LINQ composability for multi-tenant queries, `SaveChangesInterceptor` for audit trail, strong async support.
3. **PostgreSQL** — JSONB for flexible metadata, NUMERIC(18,2) for financial precision, partial indexes for soft-delete, managed options everywhere.
4. **Hangfire** — PostgreSQL-backed job storage (no Redis needed), built-in dashboard, recurring + fire-and-forget jobs, retries.
5. **C# strong typing** — `decimal`-only for money, value objects for PAN/GSTIN validation, compile-time safety for complex domain logic.
6. **QuestPDF** — Fluent PDF generation for GST invoices, client statements, MIS reports.
7. **ClosedXML** — Excel import (bulk client upload) and export (MIS reports).

**Alternatives Considered:**
- **Python FastAPI** — Excellent for rapid API development, but C#'s type system and EF Core's interceptors are stronger for financial integrity and audit requirements.
- **Django** — Good ORM but less control over audit interception and financial-precision types.

---

### D-002: Cookie Auth + TOTP MFA (Not JWT)
**Status:** Decided  
**Date:** 2026-11-26  

**Decision:** ASP.NET Core Identity with HttpOnly/Secure/SameSite=Strict cookie authentication + TOTP MFA.

**Rationale:**
- Cookies with HttpOnly+Secure+SameSite=Strict are **immune to XSS token extraction** (unlike localStorage JWTs).
- Server-side session enables **instant revocation** on logout, password change, or account lockout.
- Sliding 30-minute expiry auto-extends on activity without token refresh complexity.
- TOTP MFA provides strong second factor without SMS costs.
- Account lockout (5 failures → 15 min) protects against brute force.

---

### D-003: Clean/Modular Monolith Architecture
**Status:** Decided  
**Date:** 2026-11-26  

**Decision:** Four-layer monolith: Domain → Application → Infrastructure → Api.

**Rationale:**
- CA domain is tightly coupled (tasks reference clients, billing references engagements, compliance generates tasks).
- Clear layer boundaries enable future extraction if needed.
- Single deployment unit: simpler ops, single DB, one monitoring stack.
- Domain layer has zero external dependencies — testable in isolation.

---

### D-004: Hangfire (Not Celery/Redis)
**Status:** Decided  
**Date:** 2026-11-26  

**Decision:** Hangfire with PostgreSQL storage for all background jobs.

**Rationale:**
- No additional infrastructure (Redis) — PostgreSQL serves as both app DB and job storage.
- Built-in web dashboard for monitoring jobs.
- Supports recurring (cron), delayed, and fire-and-forget patterns.
- .NET-native integration with DI container.

---

### D-005: Local Document Vault (Not S3)
**Status:** Decided  
**Date:** 2026-11-26  

**Decision:** Store files on local filesystem outside `wwwroot/` with UUID filenames. Downloads via permission-checked streaming endpoints.

**Rationale:**
- Simpler deployment — no S3/MinIO dependency.
- UUID filenames prevent path traversal and information leakage.
- Magic-byte validation + extension whitelist prevents malicious uploads.
- Permission-checked download endpoint ensures access control.
- Can migrate to S3 later by swapping the `IDocumentStorageService` implementation.

---

### D-006: Versioned Compliance Rules (Not Static Calendar)
**Status:** Decided  
**Date:** 2026-11-26  

**Decision:** Model compliance rules with `compliance_rules` → `compliance_rule_revisions` (versioned), supporting CBDT/CBIC/MCA extension circulars and client-specific applicability.

**Rationale:**
- Indian statutory deadlines change frequently via government circulars.
- Hardcoded dates become stale and require code changes.
- Versioned revisions track the history of changes with circular references.
- Client-specific applicability/exclusions handle different entity types.

---

### D-007: 12-Status Task Workflow
**Status:** Decided  
**Date:** 2026-11-26  

**Decision:** Tasks use 12 configurable statuses: `NotStarted`, `InProgress`, `AwaitingClientInfo`, `AwaitingInternalInfo`, `UnderReview`, `ReworkRequired`, `Approved`, `ReadyForFiling`, `FiledDelivered`, `Completed`, `OnHold`, `Cancelled`.

**Rationale:**
- CA firm workflows have specific intermediate states (awaiting client documents, under partner review, ready for government filing).
- More granular than a simple 6-state machine — reflects real workflow.
- Authorized reopening (Partner only) with audit trail.

---

### D-008: 9-Status Invoice Workflow
**Status:** Decided  
**Date:** 2026-11-26  

**Decision:** Invoices use 9 statuses: `Draft`, `PendingApproval`, `Approved`, `Issued`, `PartiallyPaid`, `Paid`, `Cancelled`, `WrittenOff`, `Disputed`.

**Rationale:**
- Reflects full invoice lifecycle including maker-checker approval.
- Maker-checker required for issuance, cancellation, and write-off.
- Separated `Disputed` status for client-contested invoices.

---

## Open Decisions

### OD-001: Deployment Platform
**Question:** Specific hosting target?  
**Options:** Windows Server VPS (IIS), Linux VPS (Nginx + Kestrel), Azure App Service, DigitalOcean App Platform  
**Current assumption:** Linux VPS with Nginx reverse proxy (most cost-effective for internet hosting).

### OD-002: Email Provider
**Question:** SMTP provider for transactional notifications?  
**Options:** AWS SES, Resend, Postmark, self-hosted SMTP  
**Current assumption:** Configurable SMTP (works with any provider).

### OD-003: Single Firm or Multi-Firm SaaS
**Question:** Single CA firm or multi-tenant SaaS?  
**Current assumption:** Single-firm, schema supports multi-firm via `firm_id`.

### OD-004: Client Portal
**Question:** Client-facing portal for document upload and invoice viewing?  
**Current assumption:** Deferred to future phase.

### OD-005: GST E-Invoice Integration
**Question:** NIC API integration for IRN generation?  
**Current assumption:** Deferred — invoice format supports it, API integration later.
