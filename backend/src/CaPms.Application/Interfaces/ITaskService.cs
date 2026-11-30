using CaPms.Application.DTOs.Tasks;

namespace CaPms.Application.Interfaces;

public interface ITaskService
{
    Task<bool> WouldCreateCycleAsync(Guid taskId, Guid dependsOnTaskId, CancellationToken ct = default);
    Task<int> GenerateDueRecurringTasksAsync(CancellationToken ct = default);
    Task<int> EscalateOverdueTasksAsync(CancellationToken ct = default);
    Task<TaskImportResultDto> ImportTasksAsync(Stream xlsxStream, Guid firmId, Guid actorUserId, CancellationToken ct = default);
    Task<byte[]> ExportTasksAsync(Guid firmId, IReadOnlyList<Guid>? scopedClientIds, CancellationToken ct = default);
}
