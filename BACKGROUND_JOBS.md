# BACKGROUND JOBS & AUTOMATION ARCHITECTURE

## 1. Technology Stack

| Component | Technology | Purpose |
|-----------|-----------|---------|
| **Task Queue** | Celery 5.x | Async task execution, retries, priority queues |
| **Scheduler** | Celery Beat (database-backed) | Cron-like periodic task scheduling |
| **Broker** | Redis 7+ | Message broker for Celery |
| **Result Backend** | Redis (short TTL) or PostgreSQL | Task result storage |

## 2. Queue Architecture

```
┌───────────────────────────────────────────────────────────────┐
│                        CELERY BEAT                            │
│  Periodic schedule → dispatches tasks to queues               │
└───────────┬──────────────┬──────────────┬─────────────────────┘
            │              │              │
            ▼              ▼              ▼
    ┌──────────────┐ ┌──────────────┐ ┌──────────────┐
    │  Q: default  │ │ Q: billing   │ │ Q: notif     │
    │  (tasks,     │ │ (invoices,   │ │ (email, SMS, │
    │  compliance) │ │  receipts,   │ │  in-app)     │
    │              │ │  ageing)     │ │              │
    └──────┬───────┘ └──────┬───────┘ └──────┬───────┘
           │                │                │
           ▼                ▼                ▼
    ┌──────────────────────────────────────────────┐
    │            CELERY WORKERS (2-4)              │
    │  concurrency=4 per worker (prefork)          │
    └──────────────────────────────────────────────┘
```

## 3. Scheduled Jobs (Celery Beat)

### Daily Jobs

| Job | Schedule | Queue | Description |
|-----|----------|-------|-------------|
| `check_compliance_deadlines` | Daily 06:00 IST | default | Scan upcoming obligations (15/7/3/1 days), create notifications |
| `auto_generate_compliance_tasks` | Daily 06:30 IST | default | For obligations with `auto_generate_tasks=true`, create tasks 15 days before due |
| `check_overdue_invoices` | Daily 07:00 IST | billing | Flag overdue invoices, send reminders at 7/15/30/60/90 day marks |
| `refresh_ageing_view` | Daily 02:00 IST | billing | `REFRESH MATERIALIZED VIEW CONCURRENTLY mv_invoice_ageing` |
| `refresh_wip_view` | Daily 02:30 IST | billing | `REFRESH MATERIALIZED VIEW CONCURRENTLY mv_wip_summary` |
| `check_overdue_tasks` | Daily 08:00 IST | default | Flag tasks past due_date, notify assignee + manager |
| `cleanup_expired_tokens` | Daily 03:00 IST | default | Remove expired refresh tokens and blacklisted access tokens from Redis |

### Weekly Jobs

| Job | Schedule | Queue | Description |
|-----|----------|-------|-------------|
| `generate_weekly_workload_report` | Monday 07:00 IST | default | Compute workload metrics per employee, flag over/under-utilization |
| `send_weekly_summary` | Monday 08:00 IST | notif | Send weekly digest to managers/partners (pending tasks, upcoming deadlines, overdue invoices) |

### Monthly Jobs

| Job | Schedule | Queue | Description |
|-----|----------|-------|-------------|
| `generate_recurring_invoices` | 1st of month 09:00 IST | billing | For retainer/monthly fee agreements, auto-generate draft invoices |
| `generate_monthly_compliance_snapshot` | 1st of month 06:00 IST | default | Snapshot compliance status for the previous month |
| `archive_old_notifications` | 1st of month 03:00 IST | default | Soft-delete notifications older than 90 days |

### Event-Driven Jobs (Triggered by API Actions)

| Job | Trigger | Queue | Description |
|-----|---------|-------|-------------|
| `send_notification` | Task assigned, status changed, etc. | notif | Send email/SMS/in-app based on user preferences |
| `send_invoice_email` | Invoice issued | notif | Email PDF invoice to client |
| `generate_invoice_pdf` | Invoice approved | billing | Render invoice as PDF, store in S3 |
| `log_document_access` | Document downloaded | default | Record access in `document_access_logs` |
| `recalculate_task_hours` | Timesheet approved | default | Update `tasks.actual_hours` from approved timesheets |
| `process_receipt_allocation` | Receipt allocated | billing | Update invoice status (partially_paid / paid) |

## 4. Retry & Error Handling

```python
@celery_app.task(
    bind=True,
    max_retries=3,
    default_retry_delay=300,     # 5 minutes
    retry_backoff=True,          # exponential backoff
    retry_jitter=True,           # add randomness to prevent thundering herd
    acks_late=True,              # acknowledge after completion (at-least-once)
    reject_on_worker_lost=True,  # re-queue if worker dies
)
def send_notification(self, notification_id: str):
    try:
        # ... send email/SMS
        pass
    except TemporaryError as exc:
        raise self.retry(exc=exc)
    except PermanentError:
        # Log and mark notification as failed
        pass
```

## 5. Job Monitoring

| Metric | Source | Alert Threshold |
|--------|--------|-----------------|
| Queue depth | Redis `LLEN` | > 1000 pending tasks |
| Task failure rate | Celery events | > 5% in 1 hour |
| Worker heartbeat | Celery inspect | Missing for > 5 min |
| Job execution time | Task instrumentation | 2x median |

## 6. Compliance Calendar Pre-Seed

The system will pre-seed the following Indian compliance deadlines (editable by firm admin):

### GST Deadlines (Monthly/Quarterly)
- **GSTR-1** — 11th of next month (monthly filers), 13th of month after quarter (quarterly QRMP)
- **GSTR-3B** — 20th of next month (monthly), 22nd/24th of month after quarter (quarterly)
- **GSTR-2B** — Auto-generated by GSTN (available 14th), reconciliation task generated
- **GSTR-9** — Annual return, 31st December
- **GSTR-9C** — Reconciliation statement, 31st December
- **ITC Reconciliation** — Monthly/Quarterly (internal task)

### Income Tax Deadlines
- **ITR Filing** — 31st July (non-audit), 31st October (audit), 30th November (TP)
- **Tax Audit (3CA/3CB/3CD)** — 30th September
- **Advance Tax** — 15th June (15%), 15th Sep (45%), 15th Dec (75%), 15th Mar (100%)
- **TDS Returns** — 31st July / 31st Oct / 31st Jan / 31st May (quarterly)
- **TCS Returns** — Same quarterly schedule
- **26AS/AIS-TIS Download** — Before ITR filing (internal task)
- **Form 15CA/15CB** — Before foreign remittance
- **Income Tax Notices** — Response deadlines (manual entry)

### ROC/MCA Deadlines
- **AOC-4** — 30th October (financial statements)
- **MGT-7/7A** — 28th November (annual return)
- **DIR-3 KYC** — 30th September
- **ADT-1** — Within 15 days of AGM (auditor appointment)
- **INC-20A** — Within 180 days of incorporation (business commencement)
- **DPT-3** — 30th June (return of deposits)
- **MSME-1** — Half-yearly (outstanding payments to MSMEs)

### Audit Deadlines
- **Statutory Audit** — Before AGM (30th September for companies)
- **Tax Audit** — 30th September
- **Internal Audit** — Quarterly (as per engagement)
- **GST Audit** — Part of GSTR-9C (31st December)
