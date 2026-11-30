# ARCHITECTURE — CA Firm Practice Management System

## 1. Stack Selection

| Layer | Technology | Rationale |
|---|---|---|
| **Language** | Python 3.12+ | Mature ecosystem, strong typing (Pydantic v2), async-ready, vast library support for Indian tax/compliance formats |
| **Web Framework** | FastAPI 0.115+ | Native async, automatic OpenAPI docs, Pydantic validation, dependency injection for auth/RBAC, high performance |
| **ORM / SQL** | SQLAlchemy 2.x (async) | Declarative models, 2.0-style queries, relationship loading strategies, composable queries for multi-tenant filtering |
| **Migrations** | Alembic | SQLAlchemy-native, auto-generation, branch merging, CI-friendly |
| **Database** | PostgreSQL 16+ | JSONB for flexible metadata, row-level security, partial indexes, strong ACID, managed options everywhere |
| **Cache / Queue Broker** | Redis 7+ | Session cache, rate-limiting, Celery broker, pub/sub for real-time events |
| **Task Queue** | Celery 5.x + celery-beat | Distributed workers, periodic scheduling, retries, result backend, priority queues |
| **Auth** | JWT (access + refresh) via python-jose + passlib[bcrypt] | Stateless API auth, token rotation, bcrypt password hashing |
| **File Storage** | S3-compatible (MinIO self-hosted or AWS S3) | Pre-signed URLs for secure downloads, versioning, lifecycle policies |
| **Reverse Proxy** | Nginx + Certbot (Let's Encrypt) | TLS termination, rate limiting, static file serving, upstream proxy |
| **Process Manager** | systemd (or Docker Compose) | Service management, restart policies, log aggregation |
| **Monitoring** | Prometheus + Grafana (optional Phase 5) | Metrics, alerting, dashboard |

## 2. Internet Deployment Topology

```
┌─────────────────────────────────────────────────────────────────┐
│                     INTERNET / CLIENT BROWSER                   │
└──────────────────────────────┬──────────────────────────────────┘
                               │ HTTPS (443)
                               ▼
┌──────────────────────────────────────────────────────────────────┐
│                      NGINX REVERSE PROXY                         │
│  • TLS termination (Let's Encrypt / Certbot)                     │
│  • Rate limiting, request size limits                            │
│  • /api/* → FastAPI upstream                                     │
│  • /static/* → built frontend assets (future)                    │
│  • Security headers (CSP, HSTS, X-Frame-Options)                 │
└──────────────────────┬───────────────────────────────────────────┘
                       │ HTTP (8000)
                       ▼
┌──────────────────────────────────────────────────────────────────┐
│                 FASTAPI APPLICATION (Uvicorn)                    │
│  • Gunicorn + Uvicorn workers (production)                       │
│  • JWT authentication middleware                                 │
│  • RBAC enforcement (dependency injection)                       │
│  • Request validation (Pydantic v2)                              │
│  • Async SQLAlchemy sessions                                     │
│  • Background task dispatch to Celery                            │
└────────┬───────────┬─────────────┬───────────────────────────────┘
         │           │             │
         ▼           ▼             ▼
┌──────────┐  ┌───────────┐  ┌──────────────┐
│PostgreSQL│  │   Redis    │  │ S3 / MinIO   │
│  16+     │  │   7+       │  │ File Storage │
│(Managed) │  │(Broker +   │  │              │
│          │  │ Cache)     │  │              │
└──────────┘  └─────┬─────┘  └──────────────┘
                    │
                    ▼
         ┌────────────────────┐
         │   Celery Workers   │
         │  + Celery Beat     │
         │  (Background Jobs) │
         └────────────────────┘
```

## 3. Application Layer Architecture

```
app/
├── main.py                    # FastAPI app factory, middleware, lifespan
├── config.py                  # Settings (pydantic-settings, env-based)
├── database.py                # Async engine, session factory, base model
│
├── core/                      # Cross-cutting concerns
│   ├── security.py            # JWT encode/decode, password hashing
│   ├── dependencies.py        # get_current_user, require_roles, require_permissions
│   ├── rbac.py                # Permission engine, maker-checker decorators
│   ├── audit.py               # Immutable audit log writer
│   ├── exceptions.py          # Custom exception classes + handlers
│   ├── pagination.py          # Cursor/offset pagination helpers
│   └── tenant.py              # Firm-scoped query filters
│
├── models/                    # SQLAlchemy ORM models (one file per domain)
│   ├── base.py                # Mixins: TimestampMixin, SoftDeleteMixin, AuditMixin
│   ├── auth.py                # User, Role, Permission, RolePermission, UserRole
│   ├── firm.py                # Firm, Branch, FirmSettings
│   ├── client.py              # Client, ClientGroup, ClientEntity, PANRecord, etc.
│   ├── engagement.py          # Engagement, FeeAgreement, EngagementScope
│   ├── task.py                # Task, TaskTemplate, TaskChecklist, TaskDependency, etc.
│   ├── compliance.py          # ComplianceCalendar, ComplianceObligation, DeadlineExtension
│   ├── employee.py            # Employee, ArticleAssistant, Timesheet, WorkloadMetric
│   ├── document.py            # Document, DocumentVersion, DocumentAccess
│   ├── billing.py             # Invoice, InvoiceLine, CreditNote, DebitNote, Receipt, etc.
│   ├── notification.py        # Notification, NotificationPreference, ReminderSchedule
│   └── audit_log.py           # AuditLog (immutable, append-only)
│
├── schemas/                   # Pydantic v2 request/response schemas
│   ├── auth.py
│   ├── client.py
│   ├── task.py
│   ├── compliance.py
│   ├── billing.py
│   └── ...
│
├── api/                       # FastAPI routers
│   ├── v1/
│   │   ├── auth.py            # Login, refresh, password change, 2FA
│   │   ├── users.py           # User CRUD, role assignment
│   │   ├── firms.py           # Firm settings, branches
│   │   ├── clients.py         # Client CRUD, groups, entities, identifiers
│   │   ├── engagements.py     # Engagement & fee agreement management
│   │   ├── tasks.py           # Task CRUD, templates, assignments, state machine
│   │   ├── compliance.py      # Calendar, obligations, deadline management
│   │   ├── employees.py       # Employee CRUD, timesheets, workload
│   │   ├── documents.py       # Upload, version, download (pre-signed URLs)
│   │   ├── billing.py         # Invoices, credit/debit notes, receipts, ageing
│   │   ├── reports.py         # Revenue, receivables, WIP, profitability
│   │   ├── notifications.py   # Notification preferences, history
│   │   └── audit.py           # Audit log queries (read-only)
│   └── deps.py                # Shared dependencies
│
├── services/                  # Business logic layer
│   ├── auth_service.py
│   ├── client_service.py
│   ├── task_service.py
│   ├── compliance_service.py
│   ├── billing_service.py
│   ├── document_service.py
│   ├── notification_service.py
│   └── report_service.py
│
├── workers/                   # Celery tasks
│   ├── celery_app.py          # Celery configuration
│   ├── compliance_tasks.py    # Deadline checks, calendar sync
│   ├── billing_tasks.py       # Overdue checks, recurring invoice generation
│   ├── notification_tasks.py  # Email/SMS dispatch, reminder scheduling
│   ├── document_tasks.py      # Cleanup expired links, virus scan integration
│   └── report_tasks.py        # Scheduled report generation
│
├── migrations/                # Alembic
│   ├── env.py
│   └── versions/
│
└── tests/
    ├── conftest.py            # Fixtures: test DB, async client, auth helpers
    ├── test_auth.py
    ├── test_clients.py
    ├── test_tasks.py
    ├── test_compliance.py
    ├── test_billing.py
    └── ...
```

## 4. Key Architectural Decisions

### 4.1 Single-Tenant-First, Multi-Firm-Ready
- Every table has a `firm_id` foreign key (except `Firm` and `AuditLog`).
- All queries are scoped via a `firm_filter()` dependency injected from the authenticated user's firm.
- This enables future multi-tenancy with zero schema changes.

### 4.2 Stateless API + JWT
- Short-lived access tokens (15 min), longer refresh tokens (7 days) stored in httpOnly cookies.
- Token blacklist in Redis for logout/revocation.
- All API endpoints are stateless — no server-side sessions.

### 4.3 Immutable Audit Log
- Append-only `audit_logs` table with `INSERT`-only grants.
- Captures: actor, action, entity_type, entity_id, old_value (JSONB), new_value (JSONB), ip_address, timestamp.
- No UPDATE or DELETE permitted at database level.

### 4.4 Document Security
- Files stored in S3/MinIO with server-side encryption.
- Never exposed via public URLs — only pre-signed URLs with configurable expiry (default 15 min).
- Access logged in audit trail.

### 4.5 Indian Compliance Calendar
- Pre-seeded calendar of GST, Income Tax, ROC deadlines (editable by firm admin).
- Deadline extensions tracked with authority reference.
- Automatic task generation from calendar obligations.
