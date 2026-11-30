# PHASED BUILD SEQUENCE

## Overview

The system is built in **9 phases**, each producing a deployable, testable increment. Each phase builds on the previous one and includes documentation updates, tests, and a summary of endpoints added.

---

## Phase 1 — Foundation & Authentication (~2–3 sessions)

### Deliverables
1. **Project scaffold** — `pyproject.toml`, directory structure, `.env.example`, `docker-compose.yml` (PostgreSQL + Redis for dev)
2. **Database setup** — SQLAlchemy async engine, session factory, base model with mixins (`TimestampMixin`, `SoftDeleteMixin`)
3. **Alembic** — Configured with async support, initial migration
4. **Firm model** — Firm table, seed data
5. **User model & auth** — Registration (admin-only), login, JWT (access + refresh), logout, password change
6. **Role & Permission models** — Seed default roles and permissions
7. **RBAC middleware** — `get_current_user`, `require_permissions` dependencies
8. **Audit log** — Immutable `audit_logs` table, writer utility
9. **Health check** — `GET /api/v1/health` (DB + Redis connectivity)
10. **Tests** — Auth flow, RBAC enforcement, audit logging

### Endpoints
| Method | Path | Description |
|--------|------|-------------|
| POST | `/api/v1/auth/login` | Login, returns JWT |
| POST | `/api/v1/auth/refresh` | Refresh access token |
| POST | `/api/v1/auth/logout` | Blacklist token |
| PUT | `/api/v1/auth/password` | Change password |
| GET | `/api/v1/health` | Health check |
| GET | `/api/v1/users/me` | Current user profile |
| POST | `/api/v1/users` | Create user (admin) |
| GET | `/api/v1/users` | List users |
| PUT | `/api/v1/users/{id}` | Update user |
| POST | `/api/v1/users/{id}/roles` | Assign roles |
| GET | `/api/v1/roles` | List roles |
| GET | `/api/v1/permissions` | List permissions |

---

## Phase 2 — Client Master & Engagements (~2 sessions)

### Deliverables
1. **Client CRUD** — Full lifecycle with soft-delete
2. **Client Groups** — Group creation, member management
3. **Client Identifiers** — PAN/TAN/GSTIN/CIN/LLPIN with format validation
4. **Client Entities** — Sub-entities (multiple GSTIN registrations)
5. **Engagement CRUD** — Linked to client, with engagement types
6. **Fee Agreement** — Linked to engagement, with maker-checker approval
7. **Firm-scoping enforcement** — All queries filtered by `firm_id`
8. **Search & filtering** — Text search, filter by type/status
9. **Tests** — CRUD, validation, cross-firm isolation

### Endpoints
| Method | Path | Description |
|--------|------|-------------|
| POST/GET | `/api/v1/clients` | Create / List clients |
| GET/PUT/DELETE | `/api/v1/clients/{id}` | Read / Update / Soft-delete |
| POST/GET | `/api/v1/clients/{id}/identifiers` | Manage identifiers |
| POST/GET | `/api/v1/clients/{id}/entities` | Manage entities |
| POST/GET | `/api/v1/client-groups` | Group management |
| POST/DELETE | `/api/v1/client-groups/{id}/members` | Member management |
| POST/GET | `/api/v1/engagements` | Engagement CRUD |
| POST/PUT | `/api/v1/engagements/{id}/fee-agreements` | Fee agreement management |
| PUT | `/api/v1/fee-agreements/{id}/approve` | Approve fee agreement |

---

## Phase 3 — Task & Compliance Engine (~3 sessions)

### Deliverables
1. **Task CRUD** — Create, read, update, soft-delete
2. **Task state machine** — Full transition logic with RBAC enforcement
3. **Task assignments** — Multi-assignee with roles (assignee, reviewer, partner)
4. **Task checklists** — Item management, completion tracking
5. **Task dependencies** — Finish-to-start, start-to-start
6. **Task templates** — Reusable structures with checklist templates
7. **Recurring task generation** — From templates with recurrence rules
8. **Task state logs** — Immutable transition history
9. **Compliance calendar** — CRUD for calendars and obligations
10. **Deadline extensions** — Track with authority reference
11. **Auto-task generation** — From compliance obligations
12. **Pre-seed compliance deadlines** — GST, IT, ROC, Audit
13. **Tests** — State machine transitions, maker-checker, dependency checks

### Endpoints
| Method | Path | Description |
|--------|------|-------------|
| POST/GET | `/api/v1/tasks` | Task CRUD |
| GET/PUT | `/api/v1/tasks/{id}` | Read / Update |
| PUT | `/api/v1/tasks/{id}/status` | State transition |
| POST/GET | `/api/v1/tasks/{id}/assignments` | Manage assignments |
| POST/PUT/DELETE | `/api/v1/tasks/{id}/checklist` | Checklist management |
| POST/DELETE | `/api/v1/tasks/{id}/dependencies` | Dependency management |
| POST/GET | `/api/v1/task-templates` | Template CRUD |
| GET | `/api/v1/tasks/{id}/history` | State transition log |
| POST/GET | `/api/v1/compliance/calendars` | Calendar management |
| POST/GET | `/api/v1/compliance/obligations` | Obligation management |
| POST | `/api/v1/compliance/obligations/{id}/extend` | Record extension |

---

## Phase 4 — Billing & Revenue (~3 sessions)

### Deliverables
1. **Invoice CRUD** — With line items, GST calculation (CGST/SGST vs IGST)
2. **Invoice state machine** — Draft → Approval → Issue → Payment tracking
3. **Maker-checker on invoices** — Preparer ≠ approver
4. **Credit notes** — With maker-checker approval
5. **Debit notes** — With maker-checker approval
6. **Receipts** — Recording with payment mode, TDS handling
7. **Receipt allocation** — Map receipts to invoices (partial/advance)
8. **Write-offs** — Request + Partner approval
9. **Ageing buckets** — Materialized view, API
10. **Revenue/Receivables/WIP separation** — Distinct tracking
11. **Invoice numbering** — Firm-scoped auto-increment
12. **Amount in words** — INR conversion
13. **Tests** — GST calculation, state machine, maker-checker, ageing

### Endpoints
| Method | Path | Description |
|--------|------|-------------|
| POST/GET | `/api/v1/invoices` | Invoice CRUD |
| GET/PUT | `/api/v1/invoices/{id}` | Read / Update |
| PUT | `/api/v1/invoices/{id}/approve` | Approve (Partner) |
| PUT | `/api/v1/invoices/{id}/issue` | Issue invoice |
| PUT | `/api/v1/invoices/{id}/cancel` | Cancel (with reason) |
| POST/GET | `/api/v1/credit-notes` | Credit note management |
| PUT | `/api/v1/credit-notes/{id}/approve` | Approve credit note |
| POST/GET | `/api/v1/debit-notes` | Debit note management |
| POST/GET | `/api/v1/receipts` | Receipt management |
| PUT | `/api/v1/receipts/{id}/verify` | Verify receipt |
| POST | `/api/v1/receipts/{id}/allocate` | Allocate to invoice |
| POST | `/api/v1/write-offs` | Request write-off |
| PUT | `/api/v1/write-offs/{id}/approve` | Approve write-off |
| GET | `/api/v1/reports/ageing` | Ageing report |

---

## Phase 5 — Employees, Timesheets & Documents (~2 sessions)

### Deliverables
1. **Employee profiles** — Extended user data, billing rates, capacity
2. **Article assistant** — Articleship dates, principal assignment
3. **Timesheet entries** — CRUD with validation, approval workflow
4. **Workload metrics** — Utilization calculation, capacity vs logged
5. **Document management** — Metadata CRUD, versioning
6. **S3 integration** — Upload (pre-signed PUT URL), download (pre-signed GET URL)
7. **Document access logging** — Immutable access trail
8. **Tests** — Timesheet approval, document access control

---

## Phase 6 — Notifications & Background Jobs (~2 sessions)

### Deliverables
1. **Celery configuration** — Workers, beat, queues
2. **Notification system** — In-app + email dispatch
3. **Compliance deadline checks** — Daily job
4. **Overdue invoice checks** — Daily job with escalating reminders
5. **Recurring invoice generation** — Monthly job
6. **Materialized view refresh** — Daily job
7. **Task overdue alerts** — Daily job
8. **Notification preferences** — Per-user, per-type
9. **Tests** — Job execution, notification creation

---

## Phase 7 — Reports & Dashboard APIs (~1–2 sessions)

### Deliverables
1. **Revenue report** — Billed vs recognized vs collected
2. **Receivables report** — Outstanding by client, ageing
3. **WIP report** — Unbilled work by client/engagement
4. **Profitability report** — Revenue vs cost (management-estimated)
5. **Compliance status** — Obligations met/pending/overdue by client
6. **Employee utilization** — Hours logged vs capacity
7. **Dashboard summary** — Key metrics for each role
8. **Export** — CSV/Excel download for reports

---

## Phase 8 — Frontend (React SPA) (~4–5 sessions)

### Deliverables
1. **Login + auth flow** — JWT handling, refresh, logout
2. **Dashboard** — Role-based summary cards, charts
3. **Client management** — CRUD forms, search, group management
4. **Task board** — Kanban/list view, state transitions, checklists
5. **Compliance calendar** — Calendar view with status indicators
6. **Billing** — Invoice creation, line items, GST preview, receipt recording
7. **Timesheet** — Weekly grid entry, approval queue
8. **Document manager** — Upload, browse, download, version history
9. **Notifications** — Bell icon, notification center
10. **Reports** — Data tables with filters, charts, export buttons

---

## Phase 9 — Deployment & Hardening (~1–2 sessions)

### Deliverables
1. **Dockerfile** — Multi-stage build for FastAPI app
2. **docker-compose.prod.yml** — Full stack (app, Celery, beat, PostgreSQL, Redis, Nginx)
3. **Nginx config** — TLS, reverse proxy, security headers
4. **Environment configuration** — `.env` for secrets, database URLs
5. **Database backup** — pg_dump cron job
6. **CI/CD** — GitHub Actions (lint, test, build, deploy)
7. **Rate limiting** — API-level (slowapi/Redis)
8. **Security audit** — OWASP checklist, dependency scan
9. **Performance** — Connection pooling, query optimization, N+1 checks
