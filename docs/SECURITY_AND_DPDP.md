# SECURITY & DPDP ACT 2023 / ICAI COMPLIANCE — CA-PMS

| Statutory / Ethical Principle | CA-PMS Technical Enforcement | Verification |
|---|---|---|
| **DPDP Act 2023 — Purpose Limitation & Least Privilege** | 3-Layer RBAC: `(Module, Action)` matrix (`RoleModulePermissions`), Client-Scope data isolation (`UserClientScopes`), and financial role gating (Articles receive `403 Forbidden` on Billing/Profitability). | `RbacModuleDenial_*`, `ClientDataIsolation_*`, `Phase5_GstMath_*` integration tests |
| **ICAI Code of Ethics — Client Confidentiality & Anti-IDOR** | Uploaded working papers & orders live in UUID-named files outside `wwwroot`; downloads stream exclusively via `GET /api/v1/documents/{id}/download` after checking `CanAccessClientAsync`; every access writes to `document_access_logs`. | `Phase4_SelfApprovalForbidden_DocumentVaultIdorDenied_*` integration test |
| **Segregation of Duties (Maker-Checker)** | `preparerId != reviewerId` enforced in Reviews (`ReviewsController`), Invoices/Write-offs/Credit Notes (`BillingController`), Fee Arrangements (`EngagementsController`), and Timesheets (`TimesheetsController`). | `403 Forbidden` verified on self-approval |
| **Non-Repudiation & Immutable Audit Trail** | `AuditSaveChangesInterceptor` records before/after JSON snapshots to `audit_logs` for every entity creation, update, permission change, task status transition, and financial action. | `/admin/audit-logs` viewer + interceptor |
| **Session & Credential Hardening** | `HttpOnly` + `SameSite=Strict` + `Secure` (prod) session cookies, PBKDF2 password hashing via ASP.NET Identity (10+ chars complexity), 5-attempt / 15-min account lockout, and TOTP MFA (`/api/v1/auth/mfa/*`). | `LoginLockout_AfterFiveFailures_Returns423Locked` |
| **Upload Hygiene** | Strict extension whitelist, magic-byte file signature checks (`%PDF`, PNG, JPEG, OpenXML `PK`), max 25 MB limit, and SHA-256 checksum per document version. | `DocumentVaultService.cs` |
| **Synthetic Test Data Only** | Zero real PANs, GSTINs, Aadhaar numbers, or production credentials stored in code, seeders, or documentation. | `SeedData.cs` |
