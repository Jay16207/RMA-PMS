# CHANGELOG — CA Firm Practice Management System

All notable changes to this project will be documented in this file.

## [Unreleased]

### 2026-11-26
#### Changed
- Pivoted technology stack from Python/FastAPI to .NET 10 LTS / ASP.NET Core / EF Core 10
- Adopted Cookie Auth + TOTP MFA (replacing JWT)
- Adopted Hangfire with PostgreSQL storage (replacing Celery + Redis)
- Adopted QuestPDF for invoice/report PDF generation
- Adopted ClosedXML for Excel import/export
- Adopted Serilog for structured logging
- Updated task workflow from 10 states to 12 configurable states
- Updated invoice workflow from basic to 9-status lifecycle
- Updated compliance model from static calendar to versioned rules with revision tracking
- Updated document storage from S3 to local filesystem vault with UUID naming
- Updated review model to configurable multi-level (Preparer → Reviewer → Manager → Partner)

#### Added
- Windows desktop launcher shortcuts (`Start CA-PMS.lnk`, `Start-CA-PMS.cmd`, `Start-Backend.cmd`, `Start-Frontend.cmd`) and local SQLite prototype database (`capms_prototype_v2.db`) so edits persist across restarts
- Phase 4 Backend & Frontend: Compliance Rules + Extension Circulars (`/compliance`), Controlled UUID Document Vault with magic-byte/SHA-256 verification & anti-IDOR streaming (`/documents`), and Maker-Checker Review Queue (`/reviews`)
- Phase 5 Backend & Frontend: GST Invoices (CGST+SGST vs IGST), QuestPDF Invoices & Client Statements, Credit/Debit Notes, Receipts & Multi-Invoice Allocations, Ageing Buckets, and Finance Dashboard (`/billing/*`, `/dashboard/finance`)
- Phase 6 Backend & Frontend: Weekly Timesheets (`/timesheets`), Workload Analytics (`/workload`), Partner 16-KPI MIS & Manager Control View (`/dashboard/partner`, `/dashboard/manager`), QuestPDF/ClosedXML MIS exports, Notifications Bell & Global Search (`/api/v1/search`)
- Phase 8 Production Deployment assets for both Linux VPS (`deploy/linux/*`) and Windows Server IIS (`deploy/windows/*`, `frontend/public/web.config`)
- Workspace rules (`.agents/rules/backend-architecture.md`, `.agents/rules/frontend-standards.md`)
- Phase 1 & 2 Backend (`CaPms.Domain`, `CaPms.Application`, `CaPms.Infrastructure`, `CaPms.Api`, `CaPms.UnitTests`, `CaPms.IntegrationTests`)
- OpenAPI 3.1.1 contract exported to `contracts/openapi.json`
- Phase 1 & 2 Frontend (`frontend/`): React 19, TypeScript, Vite, Tailwind CSS, `openapi-typescript` + `openapi-fetch`, `AppShell`, Auth/MFA pages, RBAC Permission Matrix, Audit Log Viewer, Master Data, Employee Directory, Client 360° Detail, and Bulk Excel Import Wizard
- Option 2A ("Principal's Desk" — Ledger Warmth) UI: `#faf8f5` warm alabaster canvas, `#065f46` Deep Forest Emerald primary, Newsreader/Inter/JetBrains Mono (`tabular-nums`), top horizontal navigation strip (clean single-row responsive fit + Admin dropdown outside-click/`Escape` dismiss), 3-step visual `AssignWorkModal` box picker (Employee boxes → Multi-select Client boxes + One-Time Client → Predefined GST/Audit/IT/ROC Work Pack boxes + Custom Task), 2-column action workspace (Ready for Approval & 1-Click Flexible Billing + Collection Follow-Up Radar with multi-select Excel export), and limited My Desk for non-Principal employees
- `PrincipalDeskController` (`/api/v1/desk/billing-instructions`, `/api/v1/desk/collections-radar`, `/api/v1/desk/collections-radar/export`) with RBAC isolation tests
- Phase 3 Backend (`TaskItem` 12-status workflow, `Subtask`, `TaskChecklist`, `TaskDependency` with BFS cycle detection, `TaskComment`, `TaskStatusHistory`, `TaskTemplate`, `RecurringSchedule`, `TaskBackgroundJobs`, Excel task import/export, and `--prototype` InMemory demo mode)
- Phase 3 Frontend (`/tasks` Table/Kanban/Calendar views, `/tasks/:id` detail page, `/dashboard/employee` work dashboard, Vitest unit tests)
- Updated `docs/ARCHITECTURE.md`, `docs/DECISIONS.md`, `docs/PROJECT_STATUS.md`
