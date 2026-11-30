# DECISIONS — CA Firm Practice Management System

## Decision Log

### D-001: Backend Stack — Python FastAPI + PostgreSQL
**Status:** Decided  
**Date:** 2026-11-26  

**Decision:** Python 3.12+ / FastAPI / SQLAlchemy 2.x / Alembic / PostgreSQL 16 / Redis / Celery

**Rationale:**
1. **FastAPI** — Best-in-class for async REST APIs, native OpenAPI/Swagger, Pydantic validation, dependency injection for auth/RBAC. Vastly better developer experience than Flask for API-first apps.
2. **SQLAlchemy 2.x** — Full async support, declarative mapping, composable queries essential for multi-tenant firm-scoped filtering, strong migration story with Alembic.
3. **PostgreSQL** — JSONB for flexible metadata (tax forms, custom fields), partial indexes for soft-delete queries, `INET` type for IP logging, array types for tags/reminders, managed options on every cloud (RDS, Cloud SQL, Supabase, etc.).
4. **Celery + Redis** — Battle-tested distributed task queue for background jobs (compliance deadlines, overdue checks, recurring billing, notifications). Redis doubles as cache and rate-limiter.
5. **Python ecosystem** — Rich libraries for Indian formats (PAN/GSTIN validation, number-to-words in INR, date calculations for Indian FY).

**Alternatives Considered:**
- **Node.js/TypeScript** — Excellent for real-time, but Python's data processing libraries, Celery ecosystem, and SQLAlchemy's query composition are stronger for this domain.
- **Django** — Stronger admin panel, but less ideal for API-first apps; FastAPI's async + Pydantic is a better fit.

---

### D-002: Monolith-First Architecture
**Status:** Decided  
**Date:** 2026-11-26  

**Decision:** Single deployable monolith, cleanly modularized by domain. No microservices.

**Rationale:**
- CA firm practice management is a **tightly coupled domain** — tasks reference clients, billing references engagements, compliance generates tasks. Microservices boundaries would create excessive cross-service calls and distributed transaction complexity.
- A well-structured monolith with clear module boundaries can be extracted into services later if scale demands (unlikely for most CA firms; a single PostgreSQL instance easily handles 100K+ clients).
- Operational simplicity: one deployment, one database, one monitoring stack.

---

### D-003: UUID Primary Keys (v4)
**Status:** Decided  
**Date:** 2026-11-26  

**Decision:** UUIDv4 as primary keys across all tables.

**Rationale:**
- No information leakage (sequential IDs reveal record counts, creation patterns).
- Safe for API exposure without obfuscation.
- Merge-friendly if data from multiple firms needs consolidation.
- PostgreSQL handles UUID indexes efficiently.

**Trade-off:** Slightly larger than BIGINT (16 vs 8 bytes), marginally slower inserts due to random distribution. Acceptable for this workload. Consider UUIDv7 (time-ordered) in future if insert performance becomes critical.

---

### D-004: Firm-Scoped Tenant Isolation (Application Level)
**Status:** Decided  
**Date:** 2026-11-26  

**Decision:** Every operational table has `firm_id`. All queries filtered via dependency injection. No PostgreSQL Row-Level Security (RLS) initially.

**Rationale:**
- Application-level filtering is simpler to test, debug, and reason about.
- RLS adds complexity and can silently hide bugs (queries return empty instead of errors).
- Future option: add RLS as a **defense-in-depth** layer once the app is stable.
- For single-firm deployments, `firm_id` filtering has negligible overhead due to composite indexes.

---

### D-005: JWT Authentication Strategy
**Status:** Decided  
**Date:** 2026-11-26  

**Decision:** Short-lived access tokens (15 min) + refresh tokens (7 days). Refresh tokens stored in httpOnly secure cookies. Access tokens in Authorization header.

**Rationale:**
- Stateless API: no server-side session store required.
- Short access token lifetime limits blast radius of token theft.
- httpOnly cookie for refresh token prevents XSS extraction.
- Redis-backed token blacklist for explicit logout/revocation.

---

### D-006: Maker-Checker via State Machine, Not Separate Workflow Engine
**Status:** Decided  
**Date:** 2026-11-26  

**Decision:** Implement maker-checker as state transitions on domain entities (tasks, invoices, credit notes) with RBAC enforcement, not as a generic workflow engine.

**Rationale:**
- Each domain has distinct approval semantics (task review ≠ invoice approval ≠ credit note authorization).
- State machine per entity is simpler, testable, and auditable.
- Generic workflow engines (BPMN, etc.) add significant complexity disproportionate to the need.

---

### D-007: GST Computation Rules
**Status:** Decided  
**Date:** 2026-11-26  

**Decision:**
- **Intra-state supply** (firm and client in same state): CGST (9%) + SGST (9%)
- **Inter-state supply** (different states): IGST (18%)
- Determined by comparing firm's branch GSTIN state code with client's place of supply.
- Rate configurable per firm (default 18% total).

---

### D-008: File Storage — S3-Compatible with Pre-Signed URLs
**Status:** Decided  
**Date:** 2026-11-26  

**Decision:** Store files in S3-compatible storage (MinIO for self-hosted, AWS S3 for cloud). Generate short-lived pre-signed URLs (15 min default) for downloads. Never expose public URLs.

**Rationale:**
- Documents in a CA firm (financial statements, tax returns, client records) are **highly sensitive**.
- Pre-signed URLs with RBAC checks before generation ensure access control.
- S3-compatible API works with MinIO (self-hosted, free) and all cloud providers.

---

## Open Decisions (Requiring Confirmation)

### OD-001: Frontend Technology
**Question:** What frontend framework should be used?  
**Options:** React + Vite, Next.js (SSR), Vue.js + Nuxt, HTMX (server-rendered)  
**Recommendation:** React + Vite (SPA) with Tailwind CSS — good ecosystem, component libraries for data-heavy dashboards (AG Grid, Recharts).

### OD-002: Email/SMS Provider
**Question:** Which provider for transactional notifications?  
**Options:** AWS SES, Resend, Postmark (email); Twilio, MSG91 (SMS, India-focused)  
**Recommendation:** Resend (email, simpler API) + MSG91 (SMS, India rates/templates).

### OD-003: Single Firm or Multi-Firm SaaS
**Question:** Is this for a **single CA firm** deployment or a **multi-tenant SaaS** serving multiple firms?  
**Current assumption:** Single-firm deployment, but schema supports multi-firm.

### OD-004: Client Portal
**Question:** Should clients have a portal to upload documents, view invoices, and check task status?  
**Current assumption:** Phase 5+ (not in initial build).

### OD-005: GST E-Invoice / E-Way Bill Integration
**Question:** Should the system integrate with the GST e-invoice portal (IRN generation via NIC API)?  
**Current assumption:** Deferred to Phase 4+ (invoice format supports it, but API integration is separate).
