# ARCHITECTURE — CA Firm Practice Management System (CA-PMS)

## 1. Stack Selection

| Layer | Technology | Rationale |
|---|---|---|
| **Language** | C# / .NET 10 LTS | Enterprise-grade, strong typing, async/await, excellent for domain-driven backend |
| **Web Framework** | ASP.NET Core 10 | High-perf Kestrel server, middleware pipeline, built-in DI, OpenAPI/Swagger, ProblemDetails |
| **ORM** | Entity Framework Core 10 + Npgsql | Code-first migrations, LINQ queries, interceptors for audit trail, async support |
| **Database** | PostgreSQL 16+ | JSONB, partial indexes, NUMERIC(18,2) for money, managed options everywhere |
| **Auth** | ASP.NET Core Identity | Cookie auth (HttpOnly/Secure/SameSite=Strict), TOTP MFA, account lockout, password policy |
| **Background Jobs** | Hangfire (PostgreSQL storage) | Dashboard UI, recurring jobs, retries, no Redis dependency |
| **PDF Generation** | QuestPDF | Fluent API for GST invoices, statements, reports |
| **Excel Import/Export** | ClosedXML | Client bulk import, MIS report exports |
| **Logging** | Serilog | Structured logging, multiple sinks (console, file, PostgreSQL) |
| **Reverse Proxy** | Nginx / IIS | TLS termination, rate limiting, security headers |
| **Testing** | xUnit + FluentAssertions | Unit + integration tests |

## 2. Internet Deployment Topology

```
┌─────────────────────────────────────────────────────────────────┐
│                     INTERNET / CLIENT BROWSER                   │
└──────────────────────────────┬──────────────────────────────────┘
                               │ HTTPS (443)
                               ▼
┌──────────────────────────────────────────────────────────────────┐
│               REVERSE PROXY (Nginx or IIS ARR)                   │
│  • TLS termination (Let's Encrypt / win-acme)                    │
│  • Rate limiting, request size limits                            │
│  • /api/* → Kestrel upstream (5000)                              │
│  • /static/* → built frontend assets (future)                    │
│  • Security headers (CSP, HSTS, X-Frame-Options)                 │
└──────────────────────┬───────────────────────────────────────────┘
                       │ HTTP (5000)
                       ▼
┌──────────────────────────────────────────────────────────────────┐
│              ASP.NET CORE (Kestrel)                               │
│  • Cookie authentication middleware                              │
│  • 3-layer RBAC enforcement (Module+Action, Data Scope, Maker-   │
│    Checker)                                                      │
│  • Request validation (FluentValidation / DataAnnotations)       │
│  • EF Core async sessions                                        │
│  • Background task dispatch to Hangfire                           │
│  • Serilog structured logging                                    │
└────────┬───────────┬─────────────────────────────────────────────┘
         │           │
         ▼           ▼
┌──────────┐  ┌──────────────┐
│PostgreSQL│  │ Document     │
│  16+     │  │ Vault (Local │
│(Managed) │  │ Filesystem)  │
│• App DB  │  │ UUID-named   │
│• Hangfire│  │ files outside │
│• Audit   │  │ wwwroot      │
└──────────┘  └──────────────┘
```

## 3. Solution Structure (Clean/Modular Monolith)

```
backend/
├── CaPms.sln
│
├── src/
│   ├── CaPms.Domain/                    # Core domain (no external dependencies)
│   │   ├── Entities/                    # EF Core entity classes
│   │   │   ├── Auth/                    # User, Role, Permission, UserRole, etc.
│   │   │   ├── Firm/                    # Firm, Branch, FirmSettings
│   │   │   ├── Client/                  # Client, ClientGroup, ClientIdentifier, etc.
│   │   │   ├── Engagement/              # Engagement, FeeAgreement/Arrangement
│   │   │   ├── Task/                    # Task, TaskTemplate, TaskChecklist, etc.
│   │   │   ├── Compliance/              # ComplianceRule, ComplianceRuleRevision, etc.
│   │   │   ├── Employee/               # EmployeeProfile, Timesheet, etc.
│   │   │   ├── Document/               # Document, DocumentVersion, etc.
│   │   │   ├── Billing/                # Invoice, InvoiceLine, CreditNote, Receipt, etc.
│   │   │   └── Notification/           # Notification, NotificationPreference
│   │   ├── Enums/                       # Status enums, type enums
│   │   ├── ValueObjects/               # Money, PAN, GSTIN, etc.
│   │   ├── Exceptions/                 # Domain-specific exceptions
│   │   └── Interfaces/                 # Repository & service contracts
│   │
│   ├── CaPms.Application/              # Use cases, DTOs, validation
│   │   ├── DTOs/                       # Request/Response DTOs per module
│   │   ├── Services/                   # Application service implementations
│   │   ├── Validators/                 # FluentValidation validators
│   │   ├── Policies/                   # Authorization policy definitions
│   │   └── Mappings/                   # Entity ↔ DTO mapping profiles
│   │
│   ├── CaPms.Infrastructure/           # External concerns
│   │   ├── Data/
│   │   │   ├── AppDbContext.cs          # EF Core DbContext
│   │   │   ├── Configurations/         # IEntityTypeConfiguration per entity
│   │   │   ├── Migrations/             # EF Core migrations
│   │   │   ├── Interceptors/           # AuditSaveChangesInterceptor
│   │   │   └── Seed/                   # SeedData.cs (synthetic data)
│   │   ├── Identity/                   # ASP.NET Identity stores/managers
│   │   ├── Documents/                  # File vault service (local filesystem)
│   │   ├── Hangfire/                   # Job definitions, recurring schedules
│   │   ├── Email/                      # SMTP notification service
│   │   └── Exports/                    # QuestPDF + ClosedXML generators
│   │
│   └── CaPms.Api/                      # HTTP layer
│       ├── Controllers/
│       │   └── V1/                     # Versioned controllers
│       │       ├── AuthController.cs
│       │       ├── UsersController.cs
│       │       ├── ClientsController.cs
│       │       ├── EngagementsController.cs
│       │       ├── TasksController.cs
│       │       ├── ComplianceController.cs
│       │       ├── BillingController.cs
│       │       ├── DocumentsController.cs
│       │       ├── EmployeesController.cs
│       │       ├── ReportsController.cs
│       │       ├── NotificationsController.cs
│       │       └── AuditController.cs
│       ├── Middleware/                  # Exception handler, audit, rate limiting
│       ├── Filters/                    # Auth filters, RBAC action filters
│       ├── Program.cs                  # App configuration & startup
│       └── appsettings.json            # Configuration
│
├── tests/
│   ├── CaPms.UnitTests/               # Pure logic tests (xUnit)
│   └── CaPms.IntegrationTests/        # API + DB tests (xUnit + WebApplicationFactory)
│
├── contracts/
│   └── openapi.json                   # Generated OpenAPI spec for frontend
│
├── docs/                              # Living documentation
│
└── deploy/                            # Deployment scripts
```

## 4. Key Architectural Decisions

### 4.1 Clean/Modular Monolith
- **Domain** layer has zero external dependencies — pure C# entities, enums, value objects, interfaces.
- **Application** layer depends only on Domain — DTOs, validators, service interfaces.
- **Infrastructure** depends on Domain + Application — EF Core, file I/O, email, Hangfire jobs.
- **Api** depends on all layers — controllers, middleware, DI wiring.
- Tightly coupled CA domain (tasks → clients → billing → compliance) makes microservices premature.

### 4.2 Cookie Authentication (Not JWT)
- HttpOnly + Secure + SameSite=Strict cookies — immune to XSS token extraction.
- Server-side session validation — instant revocation on logout/lockout.
- 30-minute sliding expiry — auto-extends on activity.
- TOTP-based MFA for Partner/Admin roles.
- Account lockout: 5 failed attempts → 15-minute lockout.

### 4.3 Three-Layer Authorization
1. **Module + Action RBAC**: `(Module, Action)` permission matrix — e.g., `(Billing, Approve)`, `(Tasks, Assign)`.
2. **Data Scoping**: `user_client_scopes` — an Employee sees only assigned clients; a Manager sees branch clients; a Partner sees all.
3. **Maker-Checker**: `preparer_id != approver_id` enforced at service + DB level for invoices, credit notes, write-offs, task approvals.

### 4.4 Immutable Audit Log via EF Core Interceptor
- `SaveChangesInterceptor` captures before/after JSONB snapshots on every INSERT/UPDATE.
- Stored in append-only `audit_logs` table (no UPDATE/DELETE grants).
- Covers: auth events, permission changes, task transitions, billing actions, document access.

### 4.5 Document Vault (Not S3)
- Files stored on **local filesystem** outside `wwwroot/` with UUID filenames.
- Extension whitelist + magic-byte validation + max size enforcement on upload.
- Downloads only through permission-checked streaming endpoints — never public URLs.
- SHA-256 checksum stored per version for integrity verification.

### 4.6 Hangfire for Background Jobs
- PostgreSQL-backed storage (no Redis dependency).
- Dashboard at `/hangfire` (admin-only access).
- Recurring jobs: compliance deadline checks, overdue invoice alerts, recurring task generation, materialized view refresh.
- Fire-and-forget: email dispatch, PDF generation, Excel export.

### 4.7 Strict Financial Integrity
- All monetary values: `NUMERIC(18,2)` in PostgreSQL, `decimal` in C# — NEVER `double`/`float`.
- Three separate concerns tracked independently:
  - **Billing Raised** — invoice total at issuance
  - **Revenue Recognized** — per accounting policy (may differ from billing date)
  - **Collections Received** — actual cash/bank receipts
- ACID transactions with row locking for receipt allocation, credit note adjustments.
- Ageing engine: `NotDue`, `0-30`, `31-60`, `61-90`, `91-180`, `>180` days.
