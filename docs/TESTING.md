# TESTING & VERIFICATION REPORT — CA-PMS

## Automated Test Suites
1. **Backend Unit Tests (`CaPms.UnitTests`)**: `dotnet test backend/CaPms.slnx`
   - Indian PAN, GSTIN, TaskStatusEnum (12 states), InvoiceStatusEnum (9 states) — **10 / 10 passed**.
2. **Backend Integration Tests (`CaPms.IntegrationTests`)**:
   - **Phase 2:** Account Lockout (`423`), RBAC module denial (`403`), Client isolation (Article cannot access unassigned client `403`), Duplicate PAN (`409`), Atomic Excel import validation, Fee arrangement Maker-Checker self-approval denial (`403`).
   - **Phase 3:** Dependency BFS cycle detection (`409`), Recurring task generation + checklist copy, Atomic Excel task import, Task RBAC isolation & authorized reopen, Principal Desk billing/collection isolation.
   - **Phase 4–6 (`Phase4To6ComprehensiveTests.cs`):**
     - Review Cycle self-approval `403` vs Partner approval `200`.
     - Document Vault IDOR download denial `403` for unassigned Article vs `200` for Partner.
     - Statutory compliance extension circular propagation to scheduled filings.
     - Gujarat (`24`) Intra-State GST invoice CGST+SGST calculation, Maker-Checker issuance, over-allocation `400` block, partial receipt allocation, zero-variance financial ledger separation (`BillingRaised != RevenueRecognized != CollectionsReceived`), QuestPDF invoice generation, and financial block (`403`) on Articles.
     - Partner 16-KPI Dashboard `ManagementEstimate` flag, Timesheet submission, and MIS PDF export.
   - **Total Integration Tests:** **14 / 14 passed**.
3. **Frontend Checks (`frontend/`)**:
   - `npm run gen:api` (`openapi-typescript ../contracts/openapi.json -o src/api/schema.d.ts`)
   - `npm run typecheck` (`tsc --noEmit`)
   - `npm run lint` (`eslint .`)
   - `npm run test` (`vitest run`)
   - `npm run build` (`tsc -b && vite build`)
