# TESTING STRATEGY — CA Firm Practice Management System

## Testing Stack

| Tool | Purpose |
|------|---------|
| **pytest** | Test runner, fixtures, parametrized tests |
| **pytest-asyncio** | Async test support for FastAPI/SQLAlchemy |
| **httpx** | Async test client for FastAPI (via `AsyncClient`) |
| **factory-boy** | Test data factories for models |
| **faker** (Indian locale) | Realistic synthetic data (names, PANs, GSTINs) |
| **testcontainers** | Disposable PostgreSQL/Redis for integration tests |
| **coverage** | Code coverage reporting (target ≥ 85%) |

## Test Pyramid

```
        ╱╲
       ╱  ╲        E2E (Phase 8+)
      ╱────╲       API endpoint + auth + DB (Integration)
     ╱──────╲      Service layer + DB (Integration)
    ╱────────╲     Pure logic, state machines (Unit)
   ╱──────────╲
```

### Unit Tests
- State machine transitions (task, invoice, credit note)
- GST computation logic (CGST/SGST vs IGST, reverse charge)
- PAN/GSTIN/CIN format validation
- RBAC permission checks (allow/deny)
- Fee calculation (hourly, fixed, retainer)
- Ageing bucket classification
- Number-to-words (INR amounts)

### Integration Tests
- Full API endpoint tests with auth (JWT flow)
- CRUD operations with database (create → read → update → soft-delete)
- Maker-checker workflows (prepare → approve → reject → re-approve)
- Multi-step flows (create client → create engagement → create task → log timesheet → invoice → receipt)
- Firm-scoping enforcement (User A in Firm 1 cannot see Firm 2 data)
- Audit log verification (action recorded with correct old/new values)

### Security Tests
- Unauthenticated access denied (401)
- Insufficient permissions denied (403)
- Cross-firm data access denied (404, not 403, to avoid information leakage)
- SQL injection via search parameters
- JWT expiry/blacklist enforcement
- Password policy enforcement

## Test Database Strategy
- Tests run against a **fresh PostgreSQL database** (testcontainers or dedicated test DB)
- Each test module gets a **transaction that rolls back** (fast, isolated)
- Factory-generated synthetic data only — never real client data

## Coverage Targets

| Module | Target |
|--------|--------|
| Core (auth, RBAC, audit) | ≥ 90% |
| Services (business logic) | ≥ 85% |
| API routes | ≥ 80% |
| Workers (Celery tasks) | ≥ 75% |
| Overall | ≥ 85% |

## Running Tests

```bash
# All tests
pytest -v --cov=app --cov-report=html

# Specific module
pytest tests/test_billing.py -v

# Only unit tests
pytest tests/ -m unit -v

# Integration tests (requires DB)
pytest tests/ -m integration -v
```

## Test Status

| Module | Tests Written | Tests Passing | Coverage |
|--------|:---:|:---:|:---:|
| Auth & RBAC | — | — | — |
| Client Master | — | — | — |
| Task Engine | — | — | — |
| Compliance | — | — | — |
| Billing | — | — | — |
| Documents | — | — | — |
| Employees | — | — | — |
| Notifications | — | — | — |

*Will be updated after each phase.*
