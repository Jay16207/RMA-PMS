using CaPms.Application.DTOs.Clients;

namespace CaPms.Application.Interfaces;

public interface IClientExcelService
{
    Task<ClientImportResultDto> ImportClientsAsync(Stream xlsxStream, Guid firmId, Guid actorUserId, CancellationToken ct = default);
    Task<byte[]> ExportClientsAsync(Guid firmId, IReadOnlyList<Guid>? scopedClientIds, CancellationToken ct = default);
}
