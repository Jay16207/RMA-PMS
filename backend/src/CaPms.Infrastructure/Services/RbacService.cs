using CaPms.Application.Interfaces;
using CaPms.Domain.Enums;
using CaPms.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CaPms.Infrastructure.Services;

public class RbacService : IRbacService
{
    private readonly AppDbContext _db;

    public RbacService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<bool> HasPermissionAsync(Guid userId, RbacModule module, RbacAction action, CancellationToken ct = default)
    {
        var roleIds = await _db.UserRoles
            .Where(ur => ur.UserId == userId)
            .Select(ur => ur.RoleId)
            .ToListAsync(ct);

        if (roleIds.Count == 0) return false;

        // SuperAdmin bypass or explicit permission check
        var isSuperAdmin = await _db.Roles
            .AnyAsync(r => roleIds.Contains(r.Id) && r.Slug == "super-admin" && r.IsActive, ct);
        if (isSuperAdmin) return true;

        return await _db.RoleModulePermissions
            .AnyAsync(p => roleIds.Contains(p.RoleId)
                && p.Module == module
                && p.Action == action
                && p.IsAllowed, ct);
    }

    public async Task<IReadOnlyList<(RbacModule Module, RbacAction Action)>> GetUserPermissionsAsync(Guid userId, CancellationToken ct = default)
    {
        var roleIds = await _db.UserRoles
            .Where(ur => ur.UserId == userId)
            .Select(ur => ur.RoleId)
            .ToListAsync(ct);

        if (roleIds.Count == 0) return [];

        var isSuperAdmin = await _db.Roles
            .AnyAsync(r => roleIds.Contains(r.Id) && r.Slug == "super-admin" && r.IsActive, ct);

        if (isSuperAdmin)
        {
            var all = new List<(RbacModule, RbacAction)>();
            foreach (var mod in Enum.GetValues<RbacModule>())
                foreach (var act in Enum.GetValues<RbacAction>())
                    all.Add((mod, act));
            return all;
        }

        var perms = await _db.RoleModulePermissions
            .Where(p => roleIds.Contains(p.RoleId) && p.IsAllowed)
            .Select(p => new { p.Module, p.Action })
            .Distinct()
            .ToListAsync(ct);

        return perms.Select(p => (p.Module, p.Action)).ToList();
    }

    /// <summary>
    /// Layer 2 RBAC: Returns null if user has firm-wide client access (SuperAdmin, Partner, Manager, FinanceBillingAdmin, ReadOnlyManagement).
    /// Returns explicit list of permitted ClientIds for EmployeeArticle / SeniorReviewer.
    /// </summary>
    public async Task<IReadOnlyList<Guid>?> GetAccessibleClientIdsAsync(Guid userId, Guid firmId, CancellationToken ct = default)
    {
        var roleSlugs = await _db.UserRoles
            .Where(ur => ur.UserId == userId)
            .Join(_db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => r.Slug)
            .ToListAsync(ct);

        if (roleSlugs.Any(s => s is "super-admin" or "partner" or "manager" or "finance-billing-admin" or "read-only-management"))
            return null; // Firm-wide visibility

        var scopedIds = await _db.UserClientScopes
            .Where(s => s.UserId == userId)
            .Select(s => s.ClientId)
            .ToListAsync(ct);

        var assignedIds = await _db.Clients
            .Where(c => c.FirmId == firmId && (c.AssignedPartnerId == userId || c.AssignedManagerId == userId))
            .Select(c => c.Id)
            .ToListAsync(ct);

        return scopedIds.Union(assignedIds).Distinct().ToList();
    }

    public async Task<bool> CanAccessClientAsync(Guid userId, Guid firmId, Guid clientId, CancellationToken ct = default)
    {
        var allowed = await GetAccessibleClientIdsAsync(userId, firmId, ct);
        return allowed == null || allowed.Contains(clientId);
    }
}
