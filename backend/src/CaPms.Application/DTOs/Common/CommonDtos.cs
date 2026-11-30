namespace CaPms.Application.DTOs.Common;

public record PagedResult<T>(
    IReadOnlyList<T> Data,
    int Total,
    int Page,
    int PageSize
);

public record MessageResponse(string Message);

public record HealthResponse(
    string Status,
    DateTime Timestamp,
    string Database,
    string Version,
    string? Error = null
);
