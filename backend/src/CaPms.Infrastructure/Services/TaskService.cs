using System.Text.Json;
using CaPms.Application.DTOs.Tasks;
using CaPms.Application.Interfaces;
using CaPms.Domain.Entities.Task;
using CaPms.Domain.Enums;
using CaPms.Infrastructure.Data;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;

namespace CaPms.Infrastructure.Services;

public class TaskService : ITaskService
{
    private readonly AppDbContext _db;

    public TaskService(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// BFS/DFS cycle detection on the directed dependency graph:
    /// Adding edge (taskId -> dependsOnTaskId) creates a cycle iff taskId is already reachable from dependsOnTaskId.
    /// </summary>
    public async Task<bool> WouldCreateCycleAsync(Guid taskId, Guid dependsOnTaskId, CancellationToken ct = default)
    {
        if (taskId == dependsOnTaskId) return true;

        var edges = await _db.TaskDependencies
            .Select(d => new { d.TaskId, d.DependsOnTaskId })
            .ToListAsync(ct);

        var adj = edges
            .GroupBy(e => e.TaskId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.DependsOnTaskId).ToList());

        var visited = new HashSet<Guid>();
        var queue = new Queue<Guid>();
        queue.Enqueue(dependsOnTaskId);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (current == taskId) return true;
            if (!visited.Add(current)) continue;

            if (adj.TryGetValue(current, out var nextList))
            {
                foreach (var next in nextList)
                {
                    if (!visited.Contains(next))
                        queue.Enqueue(next);
                }
            }
        }

        return false;
    }

    public async Task<int> GenerateDueRecurringTasksAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow.Date;
        var dueSchedules = await _db.RecurringSchedules
            .Include(s => s.Template)
            .Where(s => s.IsActive && s.NextRunDate <= now)
            .ToListAsync(ct);

        var createdCount = 0;
        foreach (var sched in dueSchedules)
        {
            var dueDate = new DateTime(now.Year, now.Month, Math.Min(sched.DueDayOfMonth, DateTime.DaysInMonth(now.Year, now.Month)), 0, 0, 0, DateTimeKind.Utc);
            if (dueDate < now) dueDate = dueDate.AddMonths(1);

            var task = new TaskItem
            {
                FirmId = sched.FirmId,
                TemplateId = sched.TemplateId,
                ClientId = sched.ClientId,
                EngagementId = sched.EngagementId,
                ServiceId = sched.ServiceId ?? sched.Template?.ServiceId,
                RecurringScheduleId = sched.Id,
                Title = $"{sched.Name} — {dueDate:MMM yyyy}",
                FinancialYear = sched.FinancialYear,
                CompliancePeriod = $"{dueDate:MMM yyyy}",
                Status = TaskStatusEnum.NotStarted,
                Priority = sched.Template?.DefaultPriority ?? TaskPriority.Medium,
                DueDate = dueDate,
                StatutoryDueDate = dueDate,
                EstimatedHours = sched.Template?.EstimatedHours ?? 2m,
                AssigneeId = sched.DefaultAssigneeId,
                ReviewerId = sched.DefaultReviewerId,
                ManagerId = sched.DefaultManagerId,
                PartnerId = sched.DefaultPartnerId
            };

            _db.Tasks.Add(task);

            if (!string.IsNullOrWhiteSpace(sched.Template?.ChecklistJson))
            {
                try
                {
                    var items = JsonSerializer.Deserialize<List<ChecklistSeedItem>>(sched.Template.ChecklistJson);
                    if (items != null)
                    {
                        var order = 1;
                        foreach (var item in items)
                        {
                            _db.TaskChecklists.Add(new TaskChecklist
                            {
                                TaskId = task.Id,
                                ItemText = item.ItemText,
                                IsRequired = item.IsRequired,
                                SortOrder = order++
                            });
                        }
                    }
                }
                catch
                {
                    // Ignore malformed template JSON
                }
            }

            sched.LastRunDate = now;
            sched.NextRunDate = sched.Frequency switch
            {
                "Quarterly" => sched.NextRunDate.AddMonths(3),
                "Annually" => sched.NextRunDate.AddYears(1),
                _ => sched.NextRunDate.AddMonths(1)
            };
            createdCount++;
        }

        if (createdCount > 0)
            await _db.SaveChangesAsync(ct);

        return createdCount;
    }

    public async Task<int> EscalateOverdueTasksAsync(CancellationToken ct = default)
    {
        var today = DateTime.UtcNow.Date;
        var overdueTasks = await _db.Tasks
            .Where(t => t.DueDate.HasValue
                && t.DueDate.Value < today
                && !t.IsEscalated
                && t.Status != TaskStatusEnum.Completed
                && t.Status != TaskStatusEnum.Cancelled
                && t.Status != TaskStatusEnum.FiledDelivered)
            .ToListAsync(ct);

        foreach (var t in overdueTasks)
        {
            t.IsEscalated = true;
        }

        if (overdueTasks.Count > 0)
            await _db.SaveChangesAsync(ct);

        return overdueTasks.Count;
    }

    public async Task<TaskImportResultDto> ImportTasksAsync(Stream xlsxStream, Guid firmId, Guid actorUserId, CancellationToken ct = default)
    {
        using var wb = new XLWorkbook(xlsxStream);
        var ws = wb.Worksheets.First();
        var rows = ws.RangeUsed()?.RowsUsed().Skip(1).ToList() ?? [];

        var clientsByCodeOrName = await _db.Clients
            .Where(c => c.FirmId == firmId)
            .Select(c => new { c.Id, c.Name, c.ClientCode })
            .ToListAsync(ct);

        var errors = new List<TaskImportRowErrorDto>();
        var toInsert = new List<TaskItem>();

        foreach (var row in rows)
        {
            var rowNum = row.RowNumber();
            var title = row.Cell(1).GetString().Trim();
            var clientKey = row.Cell(2).GetString().Trim();
            var priorityStr = row.Cell(3).GetString().Trim();
            var dueStr = row.Cell(4).GetString().Trim();
            var estHoursStr = row.Cell(5).GetString().Trim();
            var fy = row.Cell(6).GetString().Trim();
            var period = row.Cell(7).GetString().Trim();

            if (string.IsNullOrWhiteSpace(title))
            {
                errors.Add(new TaskImportRowErrorDto(rowNum, title, "Task Title is required."));
                continue;
            }

            var client = clientsByCodeOrName.FirstOrDefault(c =>
                string.Equals(c.ClientCode, clientKey, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c.Name, clientKey, StringComparison.OrdinalIgnoreCase));

            if (client == null)
            {
                errors.Add(new TaskImportRowErrorDto(rowNum, title, $"Client '{clientKey}' not found."));
                continue;
            }

            var priority = TaskPriority.Medium;
            if (!string.IsNullOrWhiteSpace(priorityStr) && !Enum.TryParse(priorityStr, true, out priority))
            {
                errors.Add(new TaskImportRowErrorDto(rowNum, title, $"Invalid Priority '{priorityStr}'."));
                continue;
            }

            DateTime? dueDate = null;
            if (!string.IsNullOrWhiteSpace(dueStr))
            {
                if (DateTime.TryParse(dueStr, out var parsedDue))
                    dueDate = DateTime.SpecifyKind(parsedDue, DateTimeKind.Utc);
                else
                {
                    errors.Add(new TaskImportRowErrorDto(rowNum, title, $"Invalid Due Date '{dueStr}'."));
                    continue;
                }
            }

            var estHours = 2m;
            if (!string.IsNullOrWhiteSpace(estHoursStr) && !decimal.TryParse(estHoursStr, out estHours))
            {
                errors.Add(new TaskImportRowErrorDto(rowNum, title, $"Invalid Estimated Hours '{estHoursStr}'."));
                continue;
            }

            toInsert.Add(new TaskItem
            {
                FirmId = firmId,
                ClientId = client.Id,
                Title = title,
                Priority = priority,
                DueDate = dueDate,
                StatutoryDueDate = dueDate,
                EstimatedHours = estHours,
                FinancialYear = string.IsNullOrWhiteSpace(fy) ? "2026-27" : fy,
                CompliancePeriod = string.IsNullOrWhiteSpace(period) ? null : period,
                Status = TaskStatusEnum.NotStarted,
                CreatedBy = actorUserId
            });
        }

        if (errors.Count == 0 && toInsert.Count > 0)
        {
            _db.Tasks.AddRange(toInsert);
            await _db.SaveChangesAsync(ct);
        }

        return new TaskImportResultDto(rows.Count, errors.Count == 0 ? toInsert.Count : 0, errors.Count, errors);
    }

    public async Task<byte[]> ExportTasksAsync(Guid firmId, IReadOnlyList<Guid>? scopedClientIds, CancellationToken ct = default)
    {
        var query = _db.Tasks
            .Include(t => t.Client)
            .Include(t => t.Assignee)
            .Where(t => t.FirmId == firmId);
        if (scopedClientIds != null)
            query = query.Where(t => scopedClientIds.Contains(t.ClientId));

        var tasks = await query.OrderBy(t => t.DueDate).ToListAsync(ct);

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Tasks");
        var headers = new[] { "Task Code", "Title", "Client", "Status", "Priority", "Due Date", "Assignee", "Est. Hours", "Actual Hours", "FY", "Period" };
        for (var i = 0; i < headers.Length; i++)
        {
            ws.Cell(1, i + 1).Value = headers[i];
            ws.Cell(1, i + 1).Style.Font.Bold = true;
        }

        for (var r = 0; r < tasks.Count; r++)
        {
            var t = tasks[r];
            var row = r + 2;
            ws.Cell(row, 1).Value = t.TaskCode ?? string.Empty;
            ws.Cell(row, 2).Value = t.Title;
            ws.Cell(row, 3).Value = t.Client.Name;
            ws.Cell(row, 4).Value = t.Status.ToString();
            ws.Cell(row, 5).Value = t.Priority.ToString();
            ws.Cell(row, 6).Value = t.DueDate?.ToString("dd-MMM-yyyy") ?? string.Empty;
            ws.Cell(row, 7).Value = t.Assignee?.FullName ?? string.Empty;
            ws.Cell(row, 8).Value = t.EstimatedHours;
            ws.Cell(row, 9).Value = t.ActualHours;
            ws.Cell(row, 10).Value = t.FinancialYear ?? string.Empty;
            ws.Cell(row, 11).Value = t.CompliancePeriod ?? string.Empty;
        }
        ws.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private record ChecklistSeedItem(string ItemText, bool IsRequired);
}
