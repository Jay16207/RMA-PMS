using CaPms.Domain.Enums;

namespace CaPms.Application.Interfaces;

public interface IRbacService
{
    Task<bool> HasPermissionAsync(Guid userId, RbacModule module, RbacAction action, CancellationToken ct = default);
    Task<IReadOnlyList<(RbacModule Module, RbacAction Action)>> GetUserPermissionsAsync(Guid userId, CancellationToken ct = default);
    Task<IReadOnlyList<Guid>?> GetAccessibleClientIdsAsync(Guid userId, Guid firmId, CancellationToken ct = default);
    Task<bool> CanAccessClientAsync(Guid userId, Guid firmId, Guid clientId, CancellationToken ct = default);
}
