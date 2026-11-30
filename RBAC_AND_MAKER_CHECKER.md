# RBAC & MAKER-CHECKER MODEL

## 1. Role Hierarchy

```
┌──────────────────────────────────────────────────────────────────────┐
│                        SUPER ADMINISTRATOR                          │
│  Full system access, firm settings, user management, all modules    │
├──────────────────────────────────────────────────────────────────────┤
│                        PARTNER / OWNER                              │
│  All operations, final approvals, write-offs, billing override      │
├──────────────────────────────────────────────────────────────────────┤
│  MANAGER                    │  FINANCE / BILLING ADMIN              │
│  Task management, reviews,  │  Invoice/receipt management,          │
│  client management,         │  credit/debit notes, ageing,          │
│  compliance oversight       │  financial reports                    │
├─────────────────────────────┼────────────────────────────────────────┤
│  SENIOR / REVIEWER                                                  │
│  Task execution, reviews (maker), checklist completion              │
├──────────────────────────────────────────────────────────────────────┤
│  EMPLOYEE / ARTICLE ASSISTANT                                       │
│  Assigned tasks only, timesheet entry, document upload              │
├──────────────────────────────────────────────────────────────────────┤
│  READ-ONLY / MANAGEMENT USER                                        │
│  View dashboards, reports, task status — no create/edit/delete      │
└──────────────────────────────────────────────────────────────────────┘
```

## 2. Permission Matrix

### Module Permissions

| Module | Action | Super Admin | Partner | Manager | Senior | Employee | Finance | Read-Only |
|--------|--------|:-:|:-:|:-:|:-:|:-:|:-:|:-:|
| **Users** | create | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ | ❌ |
| | read | ✅ | ✅ | ✅ (branch) | ✅ (team) | ✅ (self) | ✅ | ✅ |
| | update | ✅ | ✅ | ❌ | ❌ | ✅ (self) | ❌ | ❌ |
| | delete | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ | ❌ |
| | assign_roles | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ | ❌ |
| **Clients** | create | ✅ | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ |
| | read | ✅ | ✅ | ✅ | ✅ (assigned) | ✅ (assigned) | ✅ | ✅ |
| | update | ✅ | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ |
| | delete | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ | ❌ |
| **Tasks** | create | ✅ | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ |
| | read | ✅ | ✅ | ✅ | ✅ (assigned) | ✅ (assigned) | ✅ | ✅ |
| | assign | ✅ | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ |
| | update_status | ✅ | ✅ | ✅ | ✅ (own) | ✅ (own) | ❌ | ❌ |
| | review | ✅ | ✅ | ✅ | ✅ | ❌ | ❌ | ❌ |
| | partner_review | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ | ❌ |
| | approve | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ | ❌ |
| | reopen | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ | ❌ |
| **Invoices** | create | ✅ | ✅ | ✅ | ❌ | ❌ | ✅ | ❌ |
| | read | ✅ | ✅ | ✅ | ✅ | ❌ | ✅ | ✅ |
| | approve | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ | ❌ |
| | issue | ✅ | ✅ | ❌ | ❌ | ❌ | ✅ | ❌ |
| | cancel | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ | ❌ |
| **Credit Notes** | create | ✅ | ✅ | ❌ | ❌ | ❌ | ✅ | ❌ |
| | approve | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ | ❌ |
| **Receipts** | record | ✅ | ✅ | ✅ | ❌ | ❌ | ✅ | ❌ |
| | verify | ✅ | ✅ | ❌ | ❌ | ❌ | ✅ (≠maker) | ❌ |
| | allocate | ✅ | ✅ | ❌ | ❌ | ❌ | ✅ | ❌ |
| **Write-Offs** | request | ✅ | ✅ | ✅ | ❌ | ❌ | ✅ | ❌ |
| | approve | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ | ❌ |
| **Documents** | upload | ✅ | ✅ | ✅ | ✅ | ✅ | ❌ | ❌ |
| | download | ✅ | ✅ | ✅ | ✅ (assigned) | ✅ (assigned) | ✅ | ✅ |
| | delete | ✅ | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ |
| **Compliance** | manage_calendar | ✅ | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ |
| | view | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| **Timesheets** | create | ✅ | ✅ | ✅ | ✅ | ✅ (self) | ❌ | ❌ |
| | approve | ✅ | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ |
| **Reports** | financial | ✅ | ✅ | ❌ | ❌ | ❌ | ✅ | ✅ |
| | operational | ✅ | ✅ | ✅ | ❌ | ❌ | ❌ | ✅ |
| **Audit Logs** | read | ✅ | ✅ | ❌ | ❌ | ❌ | ❌ | ❌ |

## 3. Scope Types

Permissions have a **scope** that narrows what records a role can access:

| Scope | Meaning |
|-------|---------|
| `all` | All records in the firm |
| `branch` | Only records in the user's branch |
| `assigned_clients` | Only clients assigned to the user (as partner/manager) |
| `own` | Only records created by or assigned to the user |
| `self` | Only the user's own profile/entries |

## 4. Maker-Checker Enforcement

### Principle
> **The person who creates/prepares a record CANNOT be the person who approves it.**

### Enforced On:

| Entity | Maker (Preparer) | Checker (Approver) | Additional Rules |
|--------|-------------------|--------------------|------------------|
| **Invoice** | Manager / Finance Admin / Senior | Partner only | `prepared_by ≠ approved_by` enforced at API level |
| **Credit Note** | Finance Admin | Partner only | Same person cannot prepare and approve |
| **Debit Note** | Finance Admin | Partner only | Same as credit note |
| **Receipt** | Manager / Finance Admin | Finance Admin or Partner (different person) | `recorded_by ≠ verified_by` |
| **Write-Off** | Manager / Finance Admin | Partner only | Financial materiality requires Partner approval |
| **Task Completion** | Employee/Senior (preparer) | Senior/Manager (reviewer) → Partner (final) | Multi-stage: preparer → reviewer → partner |
| **Role/Permission Change** | Super Admin / Partner | Partner (different person) | Logged in audit trail |
| **Fee Agreement** | Manager | Partner | Approval before billing can reference it |
| **Timesheet** | Employee (self) | Manager | Cannot approve own timesheet |

### Implementation

```python
# Pseudo-code for maker-checker enforcement
class MakerCheckerMixin:
    """
    Applied to service methods that require maker-checker.
    """
    @staticmethod
    def enforce_segregation(entity, approver_id: UUID):
        """Raises ForbiddenError if same person prepared and approves."""
        maker_id = getattr(entity, 'prepared_by', None) or \
                   getattr(entity, 'recorded_by', None) or \
                   getattr(entity, 'created_by', None)
        if maker_id == approver_id:
            raise ForbiddenError(
                "Segregation of duties violation: "
                "The preparer cannot approve their own record."
            )
```

## 5. Task State Machine

```mermaid
stateDiagram-v2
    [*] --> created
    created --> assigned : assign_to_user
    assigned --> in_progress : start_work
    in_progress --> review_pending : submit_for_review
    review_pending --> in_progress : reviewer_rejects
    review_pending --> partner_review : reviewer_approves
    partner_review --> in_progress : partner_rejects
    partner_review --> approved : partner_approves
    approved --> completed : mark_complete

    in_progress --> on_hold : put_on_hold
    on_hold --> in_progress : resume

    completed --> in_progress : reopen (Partner only, audit logged)

    created --> cancelled : cancel
    assigned --> cancelled : cancel
    in_progress --> cancelled : cancel (Manager+ only)
```

### State Transition Rules

| Transition | Allowed Roles | Maker-Checker | Audit Logged |
|------------|---------------|:---:|:---:|
| created → assigned | Manager+ | ❌ | ✅ |
| assigned → in_progress | Assignee | ❌ | ✅ |
| in_progress → review_pending | Assignee (preparer) | ❌ | ✅ |
| review_pending → partner_review | Senior/Manager (reviewer ≠ preparer) | ✅ | ✅ |
| review_pending → in_progress (reject) | Senior/Manager | ❌ | ✅ |
| partner_review → approved | Partner (≠ preparer, ≠ reviewer) | ✅ | ✅ |
| partner_review → in_progress (reject) | Partner | ❌ | ✅ |
| approved → completed | Manager+ | ❌ | ✅ |
| completed → in_progress (reopen) | Partner only | ❌ | ✅ (with reason) |
| any → cancelled | Manager+ | ❌ | ✅ |
| any → on_hold / resume | Manager+ | ❌ | ✅ |

## 6. Invoice State Machine

```mermaid
stateDiagram-v2
    [*] --> draft
    draft --> pending_approval : submit
    pending_approval --> draft : approver_rejects
    pending_approval --> approved : approver_approves (Partner, ≠ preparer)
    approved --> issued : issue (Finance Admin)
    issued --> partially_paid : partial_receipt_allocated
    issued --> paid : full_receipt_allocated
    partially_paid --> paid : remaining_allocated
    issued --> cancelled : cancel (Partner only, with reason)
    issued --> written_off : write_off_approved (Partner)
```
