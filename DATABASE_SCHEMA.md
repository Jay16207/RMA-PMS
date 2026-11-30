# DATABASE SCHEMA — CA Firm Practice Management System

## Schema Design Principles
1. **Normalized to 3NF** with strategic denormalization only for reporting materialized views
2. **Firm-scoped**: Every operational table carries `firm_id` for tenant isolation
3. **Soft-delete**: `deleted_at` timestamp (nullable) instead of physical deletes
4. **Audit columns**: `created_at`, `updated_at`, `created_by`, `updated_by` on all tables
5. **UUIDs** as primary keys (v7 for time-ordered, or v4 for compatibility)
6. **JSONB** for extensible metadata fields (tax-form-specific data, custom fields)

---

## Entity-Relationship Overview

```mermaid
erDiagram
    FIRM ||--o{ BRANCH : has
    FIRM ||--o{ USER : employs
    FIRM ||--o{ CLIENT : manages
    FIRM ||--o{ COMPLIANCE_CALENDAR : configures

    USER ||--o{ USER_ROLE : assigned
    ROLE ||--o{ USER_ROLE : grants
    ROLE ||--o{ ROLE_PERMISSION : contains
    PERMISSION ||--o{ ROLE_PERMISSION : granted_via

    CLIENT ||--o{ CLIENT_ENTITY : owns
    CLIENT ||--o{ CLIENT_IDENTIFIER : has
    CLIENT ||--o{ CLIENT_GROUP_MEMBER : belongs_to
    CLIENT_GROUP ||--o{ CLIENT_GROUP_MEMBER : contains

    CLIENT ||--o{ ENGAGEMENT : contracted_for
    ENGAGEMENT ||--o{ FEE_AGREEMENT : governed_by
    ENGAGEMENT ||--o{ TASK : produces

    TASK ||--o{ TASK_ASSIGNMENT : assigned_to
    TASK ||--o{ TASK_CHECKLIST_ITEM : contains
    TASK ||--o{ TASK_DEPENDENCY : depends_on
    TASK ||--o{ TASK_STATE_LOG : transitions
    TASK_TEMPLATE ||--o{ TASK : instantiated_from

    COMPLIANCE_CALENDAR ||--o{ COMPLIANCE_OBLIGATION : schedules
    COMPLIANCE_OBLIGATION ||--o{ TASK : generates

    USER ||--o{ TIMESHEET_ENTRY : logs
    TASK ||--o{ TIMESHEET_ENTRY : tracked_against

    DOCUMENT ||--o{ DOCUMENT_VERSION : versioned
    DOCUMENT ||--o{ DOCUMENT_ACCESS_LOG : accessed

    ENGAGEMENT ||--o{ INVOICE : billed_via
    INVOICE ||--o{ INVOICE_LINE : contains
    INVOICE ||--o{ CREDIT_NOTE : adjusted_by
    INVOICE ||--o{ DEBIT_NOTE : adjusted_by
    INVOICE ||--o{ RECEIPT_ALLOCATION : paid_via
    RECEIPT ||--o{ RECEIPT_ALLOCATION : allocated_to
```

---

## Core Tables

### 1. Firm & Organization

```sql
-- Firm (top-level tenant)
CREATE TABLE firms (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    name            VARCHAR(255) NOT NULL,
    registration_no VARCHAR(50),           -- ICAI Firm Registration Number
    pan             VARCHAR(10),
    gstin           VARCHAR(15),
    address         JSONB,                 -- {line1, line2, city, state, pincode}
    contact_email   VARCHAR(255),
    contact_phone   VARCHAR(20),
    logo_url        VARCHAR(500),
    settings        JSONB DEFAULT '{}',    -- firm-level config
    is_active       BOOLEAN DEFAULT true,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT now()
);

-- Branches
CREATE TABLE branches (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    firm_id         UUID NOT NULL REFERENCES firms(id),
    name            VARCHAR(255) NOT NULL,
    code            VARCHAR(20),
    address         JSONB,
    gstin           VARCHAR(15),           -- branch-level GSTIN if different
    is_head_office  BOOLEAN DEFAULT false,
    is_active       BOOLEAN DEFAULT true,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    UNIQUE(firm_id, code)
);
```

### 2. Authentication & RBAC

```sql
-- Users (employees, partners, admins)
CREATE TABLE users (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    firm_id         UUID NOT NULL REFERENCES firms(id),
    branch_id       UUID REFERENCES branches(id),
    email           VARCHAR(255) NOT NULL,
    password_hash   VARCHAR(255) NOT NULL,
    full_name       VARCHAR(255) NOT NULL,
    employee_code   VARCHAR(50),
    designation     VARCHAR(100),          -- e.g., 'Partner', 'Manager', 'Article Assistant'
    phone           VARCHAR(20),
    is_active       BOOLEAN DEFAULT true,
    is_2fa_enabled  BOOLEAN DEFAULT false,
    totp_secret     VARCHAR(255),
    last_login_at   TIMESTAMPTZ,
    password_changed_at TIMESTAMPTZ,
    deleted_at      TIMESTAMPTZ,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    created_by      UUID REFERENCES users(id),
    updated_by      UUID REFERENCES users(id),
    UNIQUE(firm_id, email)
);

-- Roles (firm-scoped, pre-seeded + custom)
CREATE TABLE roles (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    firm_id         UUID NOT NULL REFERENCES firms(id),
    name            VARCHAR(100) NOT NULL,  -- 'Super Administrator', 'Partner', etc.
    slug            VARCHAR(100) NOT NULL,
    description     TEXT,
    is_system       BOOLEAN DEFAULT false,  -- cannot be deleted
    is_active       BOOLEAN DEFAULT true,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    UNIQUE(firm_id, slug)
);

-- Permissions (global, not firm-scoped)
CREATE TABLE permissions (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    module          VARCHAR(100) NOT NULL,  -- 'clients', 'tasks', 'billing', etc.
    action          VARCHAR(50) NOT NULL,   -- 'create', 'read', 'update', 'delete', 'approve', 'export'
    resource        VARCHAR(100),           -- optional sub-resource
    description     TEXT,
    UNIQUE(module, action, resource)
);

-- Role ↔ Permission mapping
CREATE TABLE role_permissions (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    role_id         UUID NOT NULL REFERENCES roles(id) ON DELETE CASCADE,
    permission_id   UUID NOT NULL REFERENCES permissions(id) ON DELETE CASCADE,
    scope_type      VARCHAR(50) DEFAULT 'all', -- 'all', 'own', 'branch', 'assigned_clients'
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    UNIQUE(role_id, permission_id)
);

-- User ↔ Role mapping (a user can have multiple roles)
CREATE TABLE user_roles (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id         UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    role_id         UUID NOT NULL REFERENCES roles(id) ON DELETE CASCADE,
    assigned_by     UUID REFERENCES users(id),
    assigned_at     TIMESTAMPTZ NOT NULL DEFAULT now(),
    UNIQUE(user_id, role_id)
);
```

### 3. Client Master

```sql
-- Clients
CREATE TABLE clients (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    firm_id         UUID NOT NULL REFERENCES firms(id),
    client_code     VARCHAR(50),
    name            VARCHAR(500) NOT NULL,
    client_type     VARCHAR(50) NOT NULL,   -- 'individual', 'huf', 'partnership', 'llp', 'company', 'trust', 'aop'
    constitution    VARCHAR(100),
    status          VARCHAR(50) DEFAULT 'active', -- 'active', 'inactive', 'prospective', 'closed'
    primary_contact_name  VARCHAR(255),
    primary_contact_email VARCHAR(255),
    primary_contact_phone VARCHAR(20),
    address         JSONB,
    metadata        JSONB DEFAULT '{}',     -- custom fields
    assigned_partner_id UUID REFERENCES users(id),
    assigned_manager_id UUID REFERENCES users(id),
    onboarded_at    DATE,
    deleted_at      TIMESTAMPTZ,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    created_by      UUID REFERENCES users(id),
    updated_by      UUID REFERENCES users(id),
    UNIQUE(firm_id, client_code)
);

CREATE INDEX idx_clients_firm_status ON clients(firm_id, status) WHERE deleted_at IS NULL;
CREATE INDEX idx_clients_firm_type ON clients(firm_id, client_type) WHERE deleted_at IS NULL;

-- Client Groups (for related entities like holding/subsidiary)
CREATE TABLE client_groups (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    firm_id         UUID NOT NULL REFERENCES firms(id),
    name            VARCHAR(255) NOT NULL,
    description     TEXT,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT now()
);

CREATE TABLE client_group_members (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    group_id        UUID NOT NULL REFERENCES client_groups(id) ON DELETE CASCADE,
    client_id       UUID NOT NULL REFERENCES clients(id) ON DELETE CASCADE,
    relationship    VARCHAR(100),          -- 'parent', 'subsidiary', 'associate', 'related'
    UNIQUE(group_id, client_id)
);

-- Client Identifiers (PAN, TAN, GSTIN, CIN, LLPIN, etc.)
CREATE TABLE client_identifiers (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    client_id       UUID NOT NULL REFERENCES clients(id) ON DELETE CASCADE,
    identifier_type VARCHAR(20) NOT NULL,  -- 'PAN', 'TAN', 'GSTIN', 'CIN', 'LLPIN', 'AADHAAR_REF'
    identifier_value VARCHAR(50) NOT NULL,
    state_code      VARCHAR(5),            -- for GSTIN
    is_primary      BOOLEAN DEFAULT false,
    is_active       BOOLEAN DEFAULT true,
    valid_from      DATE,
    valid_to        DATE,
    metadata        JSONB DEFAULT '{}',
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    UNIQUE(client_id, identifier_type, identifier_value)
);

CREATE INDEX idx_client_identifiers_type_value ON client_identifiers(identifier_type, identifier_value);

-- Client Entities (sub-entities under a client, e.g., multiple GSTINs = multiple registrations)
CREATE TABLE client_entities (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    client_id       UUID NOT NULL REFERENCES clients(id) ON DELETE CASCADE,
    entity_name     VARCHAR(500) NOT NULL,
    entity_type     VARCHAR(50),           -- 'gst_registration', 'branch', 'division'
    state_code      VARCHAR(5),
    gstin           VARCHAR(15),
    is_active       BOOLEAN DEFAULT true,
    metadata        JSONB DEFAULT '{}',
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT now()
);
```

### 4. Engagements & Fee Agreements

```sql
-- Engagements (scope of work between firm and client)
CREATE TABLE engagements (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    firm_id         UUID NOT NULL REFERENCES firms(id),
    client_id       UUID NOT NULL REFERENCES clients(id),
    engagement_code VARCHAR(50),
    name            VARCHAR(500) NOT NULL,
    engagement_type VARCHAR(100) NOT NULL,  -- 'statutory_audit', 'tax_audit', 'itr_filing', 'gst_compliance', 'roc_filing', 'advisory', etc.
    financial_year  VARCHAR(10),            -- '2025-26'
    assessment_year VARCHAR(10),            -- '2026-27'
    period_start    DATE,
    period_end      DATE,
    status          VARCHAR(50) DEFAULT 'active', -- 'draft', 'active', 'completed', 'cancelled'
    partner_id      UUID REFERENCES users(id),
    manager_id      UUID REFERENCES users(id),
    metadata        JSONB DEFAULT '{}',
    deleted_at      TIMESTAMPTZ,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    created_by      UUID REFERENCES users(id),
    updated_by      UUID REFERENCES users(id),
    UNIQUE(firm_id, engagement_code)
);

-- Fee Agreements
CREATE TABLE fee_agreements (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    engagement_id   UUID NOT NULL REFERENCES engagements(id),
    fee_type        VARCHAR(50) NOT NULL,   -- 'fixed', 'hourly', 'retainer', 'milestone', 'hybrid'
    total_amount    NUMERIC(15,2),
    currency        VARCHAR(3) DEFAULT 'INR',
    billing_frequency VARCHAR(50),          -- 'one_time', 'monthly', 'quarterly', 'on_completion'
    hourly_rate     NUMERIC(10,2),
    retainer_amount NUMERIC(15,2),
    effective_from  DATE,
    effective_to    DATE,
    terms_text      TEXT,
    is_approved     BOOLEAN DEFAULT false,
    approved_by     UUID REFERENCES users(id),
    approved_at     TIMESTAMPTZ,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    created_by      UUID REFERENCES users(id)
);
```

### 5. Task & Assignment Engine

```sql
-- Task Templates (reusable task structures)
CREATE TABLE task_templates (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    firm_id         UUID NOT NULL REFERENCES firms(id),
    name            VARCHAR(500) NOT NULL,
    category        VARCHAR(100),           -- 'gst', 'income_tax', 'roc', 'audit', 'advisory'
    default_priority VARCHAR(20) DEFAULT 'medium',
    estimated_hours NUMERIC(6,1),
    checklist_template JSONB DEFAULT '[]',  -- [{item, is_required}]
    recurrence_rule JSONB,                  -- {frequency, interval, day_of_month, ...}
    is_active       BOOLEAN DEFAULT true,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT now()
);

-- Tasks
CREATE TABLE tasks (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    firm_id         UUID NOT NULL REFERENCES firms(id),
    template_id     UUID REFERENCES task_templates(id),
    engagement_id   UUID REFERENCES engagements(id),
    client_id       UUID REFERENCES clients(id),
    obligation_id   UUID REFERENCES compliance_obligations(id),  -- if generated from compliance calendar
    parent_task_id  UUID REFERENCES tasks(id),                   -- sub-tasks
    task_code       VARCHAR(50),
    title           VARCHAR(500) NOT NULL,
    description     TEXT,
    category        VARCHAR(100),
    priority        VARCHAR(20) DEFAULT 'medium',  -- 'critical', 'high', 'medium', 'low'

    -- State machine
    status          VARCHAR(50) NOT NULL DEFAULT 'created',
    -- created → assigned → in_progress → review_pending → partner_review
    -- → approved → completed | rejected (→ in_progress)
    -- also: on_hold, cancelled

    due_date        DATE,
    statutory_due_date DATE,                -- original deadline
    extended_due_date  DATE,                -- if extension granted
    started_at      TIMESTAMPTZ,
    completed_at    TIMESTAMPTZ,
    estimated_hours NUMERIC(6,1),
    actual_hours    NUMERIC(6,1),           -- aggregated from timesheets

    -- Maker-Checker
    prepared_by     UUID REFERENCES users(id),
    reviewed_by     UUID REFERENCES users(id),
    partner_reviewed_by UUID REFERENCES users(id),
    approved_by     UUID REFERENCES users(id),

    budget_amount   NUMERIC(15,2),
    billable        BOOLEAN DEFAULT true,
    metadata        JSONB DEFAULT '{}',
    deleted_at      TIMESTAMPTZ,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    created_by      UUID REFERENCES users(id),
    updated_by      UUID REFERENCES users(id)
);

CREATE INDEX idx_tasks_firm_status ON tasks(firm_id, status) WHERE deleted_at IS NULL;
CREATE INDEX idx_tasks_firm_client ON tasks(firm_id, client_id) WHERE deleted_at IS NULL;
CREATE INDEX idx_tasks_due_date ON tasks(firm_id, due_date) WHERE deleted_at IS NULL AND status NOT IN ('completed', 'cancelled');

-- Task Assignments (many-to-many: a task can have multiple assignees)
CREATE TABLE task_assignments (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    task_id         UUID NOT NULL REFERENCES tasks(id) ON DELETE CASCADE,
    user_id         UUID NOT NULL REFERENCES users(id),
    role_in_task    VARCHAR(50) DEFAULT 'assignee', -- 'assignee', 'reviewer', 'partner_reviewer'
    assigned_at     TIMESTAMPTZ NOT NULL DEFAULT now(),
    assigned_by     UUID REFERENCES users(id),
    UNIQUE(task_id, user_id, role_in_task)
);

-- Task Checklist Items
CREATE TABLE task_checklist_items (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    task_id         UUID NOT NULL REFERENCES tasks(id) ON DELETE CASCADE,
    item_text       VARCHAR(500) NOT NULL,
    is_required     BOOLEAN DEFAULT false,
    is_completed    BOOLEAN DEFAULT false,
    completed_by    UUID REFERENCES users(id),
    completed_at    TIMESTAMPTZ,
    sort_order      INTEGER DEFAULT 0,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now()
);

-- Task Dependencies
CREATE TABLE task_dependencies (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    task_id         UUID NOT NULL REFERENCES tasks(id) ON DELETE CASCADE,
    depends_on_task_id UUID NOT NULL REFERENCES tasks(id),
    dependency_type VARCHAR(50) DEFAULT 'finish_to_start', -- 'finish_to_start', 'start_to_start'
    UNIQUE(task_id, depends_on_task_id),
    CHECK(task_id != depends_on_task_id)
);

-- Task State Transition Log (immutable)
CREATE TABLE task_state_logs (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    task_id         UUID NOT NULL REFERENCES tasks(id),
    from_status     VARCHAR(50),
    to_status       VARCHAR(50) NOT NULL,
    transitioned_by UUID NOT NULL REFERENCES users(id),
    comment         TEXT,
    metadata        JSONB DEFAULT '{}',
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now()
);

CREATE INDEX idx_task_state_logs_task ON task_state_logs(task_id, created_at);
```

### 6. Compliance Calendar & Obligations

```sql
-- Compliance Calendar (firm-editable master calendar)
CREATE TABLE compliance_calendars (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    firm_id         UUID NOT NULL REFERENCES firms(id),
    name            VARCHAR(255) NOT NULL,  -- 'GST Calendar FY 2025-26'
    financial_year  VARCHAR(10) NOT NULL,
    is_active       BOOLEAN DEFAULT true,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT now()
);

-- Compliance Obligations (individual deadlines)
CREATE TABLE compliance_obligations (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    calendar_id     UUID NOT NULL REFERENCES compliance_calendars(id),
    firm_id         UUID NOT NULL REFERENCES firms(id),
    compliance_type VARCHAR(50) NOT NULL,   -- 'gst', 'income_tax', 'tds', 'roc', 'audit'
    sub_type        VARCHAR(100),           -- 'gstr1', 'gstr3b', 'gstr2b_recon', 'gstr9', 'itr', 'tds_return', '26as_download', etc.
    title           VARCHAR(500) NOT NULL,
    description     TEXT,
    applicable_to   JSONB DEFAULT '{}',     -- {client_types: [...], turnover_above: ..., entity_types: [...]}
    period_label    VARCHAR(50),            -- 'Oct 2025', 'Q2 2025-26', 'FY 2025-26'
    period_start    DATE,
    period_end      DATE,
    due_date        DATE NOT NULL,
    extended_due_date DATE,
    extension_reference VARCHAR(255),       -- notification/circular reference
    auto_generate_tasks BOOLEAN DEFAULT true,
    reminder_days_before INTEGER[] DEFAULT '{15, 7, 3, 1}',
    is_active       BOOLEAN DEFAULT true,
    metadata        JSONB DEFAULT '{}',
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT now()
);

CREATE INDEX idx_compliance_obligations_due ON compliance_obligations(firm_id, due_date, compliance_type)
    WHERE is_active = true;

-- Deadline Extensions (tracked separately for audit)
CREATE TABLE deadline_extensions (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    obligation_id   UUID NOT NULL REFERENCES compliance_obligations(id),
    original_due_date DATE NOT NULL,
    extended_due_date DATE NOT NULL,
    authority_reference VARCHAR(500),       -- 'CBDT Notification No. XX dated ...'
    reason          TEXT,
    applied_by      UUID REFERENCES users(id),
    applied_at      TIMESTAMPTZ NOT NULL DEFAULT now()
);
```

### 7. Employee & Timesheet Management

```sql
-- Employee extended profile (extends users)
CREATE TABLE employee_profiles (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id         UUID NOT NULL UNIQUE REFERENCES users(id),
    firm_id         UUID NOT NULL REFERENCES firms(id),
    employee_type   VARCHAR(50) NOT NULL,   -- 'partner', 'manager', 'senior', 'assistant', 'article_assistant', 'intern'
    enrollment_no   VARCHAR(50),            -- CA Membership number
    articleship_start DATE,
    articleship_end   DATE,
    principal_id    UUID REFERENCES users(id), -- for article assistants
    hourly_cost_rate  NUMERIC(10,2),        -- internal cost for profitability
    hourly_billing_rate NUMERIC(10,2),      -- standard billing rate
    weekly_capacity_hours NUMERIC(5,1) DEFAULT 40,
    is_billable     BOOLEAN DEFAULT true,
    metadata        JSONB DEFAULT '{}',
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT now()
);

-- Timesheet Entries
CREATE TABLE timesheet_entries (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    firm_id         UUID NOT NULL REFERENCES firms(id),
    user_id         UUID NOT NULL REFERENCES users(id),
    task_id         UUID REFERENCES tasks(id),
    client_id       UUID REFERENCES clients(id),
    entry_date      DATE NOT NULL,
    hours           NUMERIC(5,2) NOT NULL CHECK(hours > 0 AND hours <= 24),
    description     TEXT,
    is_billable     BOOLEAN DEFAULT true,
    billing_rate    NUMERIC(10,2),          -- rate at time of entry
    status          VARCHAR(50) DEFAULT 'draft', -- 'draft', 'submitted', 'approved', 'rejected'
    approved_by     UUID REFERENCES users(id),
    approved_at     TIMESTAMPTZ,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    created_by      UUID REFERENCES users(id)
);

CREATE INDEX idx_timesheet_user_date ON timesheet_entries(firm_id, user_id, entry_date);
CREATE INDEX idx_timesheet_task ON timesheet_entries(task_id) WHERE task_id IS NOT NULL;
```

### 8. Document Management

```sql
-- Documents (metadata only; files in S3)
CREATE TABLE documents (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    firm_id         UUID NOT NULL REFERENCES firms(id),
    client_id       UUID REFERENCES clients(id),
    engagement_id   UUID REFERENCES engagements(id),
    task_id         UUID REFERENCES tasks(id),
    folder_path     VARCHAR(1000),          -- logical folder structure
    file_name       VARCHAR(500) NOT NULL,
    file_type       VARCHAR(100),
    mime_type       VARCHAR(255),
    file_size_bytes BIGINT,
    current_version INTEGER DEFAULT 1,
    access_level    VARCHAR(50) DEFAULT 'team', -- 'private', 'team', 'partner_only', 'client_shared'
    tags            VARCHAR(100)[],
    description     TEXT,
    is_confidential BOOLEAN DEFAULT false,
    deleted_at      TIMESTAMPTZ,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    created_by      UUID REFERENCES users(id),
    updated_by      UUID REFERENCES users(id)
);

CREATE INDEX idx_documents_firm_client ON documents(firm_id, client_id) WHERE deleted_at IS NULL;

-- Document Versions
CREATE TABLE document_versions (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    document_id     UUID NOT NULL REFERENCES documents(id) ON DELETE CASCADE,
    version_number  INTEGER NOT NULL,
    s3_key          VARCHAR(1000) NOT NULL,  -- S3 object key
    s3_bucket       VARCHAR(255) NOT NULL,
    file_size_bytes BIGINT,
    checksum_sha256 VARCHAR(64),
    upload_status   VARCHAR(50) DEFAULT 'pending', -- 'pending', 'uploaded', 'scanned', 'failed'
    uploaded_by     UUID NOT NULL REFERENCES users(id),
    uploaded_at     TIMESTAMPTZ NOT NULL DEFAULT now(),
    comment         TEXT,
    UNIQUE(document_id, version_number)
);

-- Document Access Log (immutable)
CREATE TABLE document_access_logs (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    document_id     UUID NOT NULL REFERENCES documents(id),
    version_id      UUID REFERENCES document_versions(id),
    user_id         UUID NOT NULL REFERENCES users(id),
    action          VARCHAR(50) NOT NULL,   -- 'view', 'download', 'upload', 'delete', 'share'
    ip_address      INET,
    user_agent      TEXT,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now()
);
```

### 9. Billing, Invoicing & Revenue

```sql
-- Invoices
CREATE TABLE invoices (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    firm_id         UUID NOT NULL REFERENCES firms(id),
    client_id       UUID NOT NULL REFERENCES clients(id),
    engagement_id   UUID REFERENCES engagements(id),
    invoice_number  VARCHAR(50) NOT NULL,   -- firm-scoped sequence
    invoice_date    DATE NOT NULL,
    due_date        DATE NOT NULL,
    place_of_supply VARCHAR(5),             -- state code for GST
    is_reverse_charge BOOLEAN DEFAULT false,

    -- Amounts
    subtotal        NUMERIC(15,2) NOT NULL DEFAULT 0,
    cgst_rate       NUMERIC(5,2) DEFAULT 9.00,
    cgst_amount     NUMERIC(15,2) DEFAULT 0,
    sgst_rate       NUMERIC(5,2) DEFAULT 9.00,
    sgst_amount     NUMERIC(15,2) DEFAULT 0,
    igst_rate       NUMERIC(5,2) DEFAULT 18.00,
    igst_amount     NUMERIC(15,2) DEFAULT 0,
    total_tax       NUMERIC(15,2) NOT NULL DEFAULT 0,
    total_amount    NUMERIC(15,2) NOT NULL DEFAULT 0,
    amount_in_words VARCHAR(500),
    currency        VARCHAR(3) DEFAULT 'INR',

    -- Revenue recognition (strict separation)
    revenue_recognized_amount NUMERIC(15,2) DEFAULT 0,
    revenue_recognition_date  DATE,

    -- Status & Workflow
    status          VARCHAR(50) NOT NULL DEFAULT 'draft',
    -- draft → pending_approval → approved → issued → partially_paid → paid → cancelled → written_off
    prepared_by     UUID REFERENCES users(id),
    approved_by     UUID REFERENCES users(id),   -- maker-checker
    approved_at     TIMESTAMPTZ,
    issued_at       TIMESTAMPTZ,
    cancelled_at    TIMESTAMPTZ,
    cancellation_reason TEXT,

    -- HSN/SAC
    hsn_sac_code    VARCHAR(20) DEFAULT '998231', -- Accounting & auditing services

    notes           TEXT,
    terms           TEXT,
    metadata        JSONB DEFAULT '{}',
    deleted_at      TIMESTAMPTZ,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    created_by      UUID REFERENCES users(id),
    updated_by      UUID REFERENCES users(id),
    UNIQUE(firm_id, invoice_number)
);

CREATE INDEX idx_invoices_firm_status ON invoices(firm_id, status) WHERE deleted_at IS NULL;
CREATE INDEX idx_invoices_firm_client ON invoices(firm_id, client_id) WHERE deleted_at IS NULL;
CREATE INDEX idx_invoices_due_date ON invoices(firm_id, due_date)
    WHERE deleted_at IS NULL AND status NOT IN ('paid', 'cancelled', 'written_off');

-- Invoice Line Items
CREATE TABLE invoice_lines (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    invoice_id      UUID NOT NULL REFERENCES invoices(id) ON DELETE CASCADE,
    task_id         UUID REFERENCES tasks(id),
    description     VARCHAR(1000) NOT NULL,
    hsn_sac_code    VARCHAR(20),
    quantity        NUMERIC(10,2) DEFAULT 1,
    unit_price      NUMERIC(15,2) NOT NULL,
    amount          NUMERIC(15,2) NOT NULL,
    sort_order      INTEGER DEFAULT 0,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now()
);

-- Credit Notes
CREATE TABLE credit_notes (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    firm_id         UUID NOT NULL REFERENCES firms(id),
    invoice_id      UUID NOT NULL REFERENCES invoices(id),
    credit_note_number VARCHAR(50) NOT NULL,
    credit_note_date DATE NOT NULL,
    reason          TEXT NOT NULL,
    subtotal        NUMERIC(15,2) NOT NULL,
    cgst_amount     NUMERIC(15,2) DEFAULT 0,
    sgst_amount     NUMERIC(15,2) DEFAULT 0,
    igst_amount     NUMERIC(15,2) DEFAULT 0,
    total_amount    NUMERIC(15,2) NOT NULL,
    status          VARCHAR(50) DEFAULT 'draft', -- draft → pending_approval → approved → issued
    prepared_by     UUID REFERENCES users(id),
    approved_by     UUID REFERENCES users(id),   -- maker-checker required
    approved_at     TIMESTAMPTZ,
    metadata        JSONB DEFAULT '{}',
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    UNIQUE(firm_id, credit_note_number)
);

-- Debit Notes
CREATE TABLE debit_notes (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    firm_id         UUID NOT NULL REFERENCES firms(id),
    invoice_id      UUID NOT NULL REFERENCES invoices(id),
    debit_note_number VARCHAR(50) NOT NULL,
    debit_note_date DATE NOT NULL,
    reason          TEXT NOT NULL,
    subtotal        NUMERIC(15,2) NOT NULL,
    cgst_amount     NUMERIC(15,2) DEFAULT 0,
    sgst_amount     NUMERIC(15,2) DEFAULT 0,
    igst_amount     NUMERIC(15,2) DEFAULT 0,
    total_amount    NUMERIC(15,2) NOT NULL,
    status          VARCHAR(50) DEFAULT 'draft',
    prepared_by     UUID REFERENCES users(id),
    approved_by     UUID REFERENCES users(id),
    approved_at     TIMESTAMPTZ,
    metadata        JSONB DEFAULT '{}',
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    UNIQUE(firm_id, debit_note_number)
);

-- Receipts (payments received)
CREATE TABLE receipts (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    firm_id         UUID NOT NULL REFERENCES firms(id),
    client_id       UUID NOT NULL REFERENCES clients(id),
    receipt_number  VARCHAR(50) NOT NULL,
    receipt_date    DATE NOT NULL,
    amount          NUMERIC(15,2) NOT NULL,
    payment_mode    VARCHAR(50) NOT NULL,   -- 'bank_transfer', 'upi', 'cheque', 'cash', 'card'
    reference_number VARCHAR(255),          -- UTR, cheque number, etc.
    bank_account    VARCHAR(255),
    is_advance      BOOLEAN DEFAULT false,  -- advance payment before invoicing
    tds_deducted    NUMERIC(15,2) DEFAULT 0,
    tds_section     VARCHAR(20),            -- '194J', '194C', etc.
    status          VARCHAR(50) DEFAULT 'recorded', -- 'recorded', 'verified', 'allocated', 'reversed'
    recorded_by     UUID REFERENCES users(id),
    verified_by     UUID REFERENCES users(id),  -- maker-checker
    verified_at     TIMESTAMPTZ,
    notes           TEXT,
    metadata        JSONB DEFAULT '{}',
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    UNIQUE(firm_id, receipt_number)
);

-- Receipt ↔ Invoice Allocations
CREATE TABLE receipt_allocations (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    receipt_id      UUID NOT NULL REFERENCES receipts(id),
    invoice_id      UUID NOT NULL REFERENCES invoices(id),
    allocated_amount NUMERIC(15,2) NOT NULL CHECK(allocated_amount > 0),
    allocated_at    TIMESTAMPTZ NOT NULL DEFAULT now(),
    allocated_by    UUID REFERENCES users(id),
    notes           TEXT,
    UNIQUE(receipt_id, invoice_id)
);

-- Write-Offs
CREATE TABLE write_offs (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    firm_id         UUID NOT NULL REFERENCES firms(id),
    invoice_id      UUID NOT NULL REFERENCES invoices(id),
    amount          NUMERIC(15,2) NOT NULL,
    reason          TEXT NOT NULL,
    status          VARCHAR(50) DEFAULT 'pending', -- pending → approved → applied
    requested_by    UUID REFERENCES users(id),
    approved_by     UUID REFERENCES users(id),     -- must be Partner+
    approved_at     TIMESTAMPTZ,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT now()
);
```

### 10. Notifications & Reminders

```sql
-- Notifications
CREATE TABLE notifications (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    firm_id         UUID NOT NULL REFERENCES firms(id),
    user_id         UUID NOT NULL REFERENCES users(id),
    notification_type VARCHAR(50) NOT NULL,  -- 'task_assigned', 'deadline_approaching', 'invoice_overdue', 'approval_needed', etc.
    title           VARCHAR(500) NOT NULL,
    body            TEXT,
    entity_type     VARCHAR(50),            -- 'task', 'invoice', 'compliance_obligation'
    entity_id       UUID,
    priority        VARCHAR(20) DEFAULT 'normal', -- 'low', 'normal', 'high', 'urgent'
    is_read         BOOLEAN DEFAULT false,
    read_at         TIMESTAMPTZ,
    channels        VARCHAR(20)[] DEFAULT '{in_app}', -- 'in_app', 'email', 'sms'
    email_sent_at   TIMESTAMPTZ,
    sms_sent_at     TIMESTAMPTZ,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now()
);

CREATE INDEX idx_notifications_user_unread ON notifications(user_id, is_read, created_at DESC)
    WHERE is_read = false;

-- Notification Preferences
CREATE TABLE notification_preferences (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id         UUID NOT NULL REFERENCES users(id),
    notification_type VARCHAR(50) NOT NULL,
    channel_email   BOOLEAN DEFAULT true,
    channel_sms     BOOLEAN DEFAULT false,
    channel_in_app  BOOLEAN DEFAULT true,
    is_enabled      BOOLEAN DEFAULT true,
    UNIQUE(user_id, notification_type)
);
```

### 11. Audit Log (Immutable)

```sql
-- Audit Logs (append-only, no UPDATE/DELETE)
CREATE TABLE audit_logs (
    id              UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    firm_id         UUID,                   -- nullable for system-level events
    actor_id        UUID REFERENCES users(id),
    actor_email     VARCHAR(255),           -- denormalized for immutability
    action          VARCHAR(100) NOT NULL,  -- 'create', 'update', 'delete', 'approve', 'reject', 'login', 'download', etc.
    entity_type     VARCHAR(100) NOT NULL,  -- 'task', 'invoice', 'user', 'role_permission', 'document', etc.
    entity_id       UUID,
    old_values      JSONB,
    new_values      JSONB,
    ip_address      INET,
    user_agent      TEXT,
    metadata        JSONB DEFAULT '{}',
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now()
);

-- Partition by month for performance (optional, recommended for high-volume)
-- CREATE TABLE audit_logs (...) PARTITION BY RANGE (created_at);

CREATE INDEX idx_audit_logs_entity ON audit_logs(entity_type, entity_id, created_at DESC);
CREATE INDEX idx_audit_logs_actor ON audit_logs(actor_id, created_at DESC);
CREATE INDEX idx_audit_logs_firm ON audit_logs(firm_id, created_at DESC);
```

---

## Materialized Views (for Reporting)

```sql
-- Ageing Buckets (refreshed periodically by Celery)
CREATE MATERIALIZED VIEW mv_invoice_ageing AS
SELECT
    i.firm_id,
    i.client_id,
    c.name AS client_name,
    i.id AS invoice_id,
    i.invoice_number,
    i.invoice_date,
    i.due_date,
    i.total_amount,
    COALESCE(SUM(ra.allocated_amount), 0) AS paid_amount,
    COALESCE(SUM(cn.total_amount), 0) AS credit_note_amount,
    COALESCE(SUM(wo.amount) FILTER(WHERE wo.status = 'applied'), 0) AS written_off_amount,
    i.total_amount - COALESCE(SUM(ra.allocated_amount), 0)
        - COALESCE(SUM(cn.total_amount), 0)
        - COALESCE(SUM(wo.amount) FILTER(WHERE wo.status = 'applied'), 0) AS outstanding,
    CASE
        WHEN CURRENT_DATE - i.due_date <= 0 THEN 'not_due'
        WHEN CURRENT_DATE - i.due_date BETWEEN 1 AND 30 THEN '1-30'
        WHEN CURRENT_DATE - i.due_date BETWEEN 31 AND 60 THEN '31-60'
        WHEN CURRENT_DATE - i.due_date BETWEEN 61 AND 90 THEN '61-90'
        WHEN CURRENT_DATE - i.due_date BETWEEN 91 AND 180 THEN '91-180'
        ELSE '180+'
    END AS ageing_bucket
FROM invoices i
JOIN clients c ON c.id = i.client_id
LEFT JOIN receipt_allocations ra ON ra.invoice_id = i.id
LEFT JOIN credit_notes cn ON cn.invoice_id = i.id AND cn.status = 'issued'
LEFT JOIN write_offs wo ON wo.invoice_id = i.id
WHERE i.deleted_at IS NULL
  AND i.status NOT IN ('draft', 'cancelled')
GROUP BY i.firm_id, i.client_id, c.name, i.id, i.invoice_number, i.invoice_date, i.due_date, i.total_amount;

-- WIP Summary
CREATE MATERIALIZED VIEW mv_wip_summary AS
SELECT
    t.firm_id,
    t.client_id,
    t.engagement_id,
    t.id AS task_id,
    t.title AS task_title,
    SUM(te.hours) AS total_hours,
    SUM(te.hours * COALESCE(te.billing_rate, ep.hourly_billing_rate, 0)) AS wip_value,
    COALESCE(SUM(il.amount), 0) AS billed_amount,
    SUM(te.hours * COALESCE(te.billing_rate, ep.hourly_billing_rate, 0))
        - COALESCE(SUM(il.amount), 0) AS unbilled_wip
FROM tasks t
LEFT JOIN timesheet_entries te ON te.task_id = t.id AND te.is_billable = true AND te.status = 'approved'
LEFT JOIN employee_profiles ep ON ep.user_id = te.user_id
LEFT JOIN invoice_lines il ON il.task_id = t.id
WHERE t.deleted_at IS NULL
GROUP BY t.firm_id, t.client_id, t.engagement_id, t.id, t.title;
```
