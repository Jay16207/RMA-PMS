using CaPms.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace CaPms.Infrastructure.Hangfire;

public class TaskBackgroundJobs
{
    private readonly ITaskService _taskService;
    private readonly ILogger<TaskBackgroundJobs> _logger;

    public TaskBackgroundJobs(ITaskService taskService, ILogger<TaskBackgroundJobs> logger)
    {
        _taskService = taskService;
        _logger = logger;
    }

    public async Task RunRecurringTaskGenerationAsync()
    {
        var count = await _taskService.GenerateDueRecurringTasksAsync();
        _logger.LogInformation("Recurring task generation completed: {Count} tasks created", count);
    }

    public async Task RunDeadlineEscalationAsync()
    {
        var count = await _taskService.EscalateOverdueTasksAsync();
        _logger.LogInformation("Deadline escalation job completed: {Count} overdue tasks escalated", count);
    }
}
