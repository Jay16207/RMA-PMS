using System.Text.RegularExpressions;
using CaPms.Application.DTOs.Clients;
using CaPms.Application.Interfaces;
using CaPms.Domain.Entities.Client;
using CaPms.Domain.Enums;
using CaPms.Infrastructure.Data;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;

namespace CaPms.Infrastructure.Services;

public partial class ClientExcelService : IClientExcelService
{
    private readonly AppDbContext _db;

    [GeneratedRegex("^[A-Z]{5}[0-9]{4}[A-Z]$")]
    private static partial Regex PanRegex();

    [GeneratedRegex("^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$")]
    private static partial Regex GstinRegex();

    public ClientExcelService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<ClientImportResultDto> ImportClientsAsync(Stream xlsxStream, Guid firmId, Guid actorUserId, CancellationToken ct = default)
    {
        using var workbook = new XLWorkbook(xlsxStream);
        var worksheet = workbook.Worksheets.First();
        var rows = worksheet.RangeUsed()?.RowsUsed().Skip(1).ToList() ?? [];

        var existingPans = (await _db.ClientIdentifiers
            .Where(ci => ci.IdentifierType == IdentifierType.PAN && ci.Client.FirmId == firmId && ci.Client.DeletedAt == null)
            .Select(ci => ci.Value)
            .ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var errors = new List<ClientImportRowErrorDto>();
        var toInsert = new List<(Client Client, string? Pan, string? Gstin)>();

        foreach (var row in rows)
        {
            var rowNum = row.RowNumber();
            var name = row.Cell(1).GetString().Trim();
            var typeStr = row.Cell(2).GetString().Trim();
            var pan = row.Cell(3).GetString().Trim().ToUpperInvariant();
            var gstin = row.Cell(4).GetString().Trim().ToUpperInvariant();
            var email = row.Cell(5).GetString().Trim();
            var city = row.Cell(6).GetString().Trim();
            var state = row.Cell(7).GetString().Trim();
            var stateCode = row.Cell(8).GetString().Trim();

            if (string.IsNullOrWhiteSpace(name))
            {
                errors.Add(new ClientImportRowErrorDto(rowNum, name, pan, "Client Name is required."));
                continue;
            }

            if (!Enum.TryParse<ClientType>(typeStr, true, out var clientType))
            {
                errors.Add(new ClientImportRowErrorDto(rowNum, name, pan, $"Invalid ClientType '{typeStr}'."));
                continue;
            }

            if (!string.IsNullOrEmpty(pan))
            {
                if (!PanRegex().IsMatch(pan))
                {
                    errors.Add(new ClientImportRowErrorDto(rowNum, name, pan, "Invalid PAN format (expected AAAAA9999A)."));
                    continue;
                }
                if (existingPans.Contains(pan))
                {
                    errors.Add(new ClientImportRowErrorDto(rowNum, name, pan, $"Duplicate PAN {pan} already exists."));
                    continue;
                }
                existingPans.Add(pan);
            }

            if (!string.IsNullOrEmpty(gstin) && !GstinRegex().IsMatch(gstin))
            {
                errors.Add(new ClientImportRowErrorDto(rowNum, name, pan, "Invalid 15-character GSTIN format."));
                continue;
            }

            var client = new Client
            {
                FirmId = firmId,
                Name = name,
                ClientType = clientType,
                Status = ClientStatus.Active,
                PrimaryContactEmail = string.IsNullOrEmpty(email) ? null : email,
                City = string.IsNullOrEmpty(city) ? null : city,
                State = string.IsNullOrEmpty(state) ? null : state,
                StateCode = string.IsNullOrEmpty(stateCode) ? null : stateCode,
                OnboardedAt = DateTime.UtcNow,
                CreatedBy = actorUserId
            };
            toInsert.Add((client, string.IsNullOrEmpty(pan) ? null : pan, string.IsNullOrEmpty(gstin) ? null : gstin));
        }

        if (errors.Count == 0 && toInsert.Count > 0)
        {
            foreach (var (client, pan, gstin) in toInsert)
            {
                _db.Clients.Add(client);
                if (pan != null)
                    _db.ClientIdentifiers.Add(new ClientIdentifier { ClientId = client.Id, IdentifierType = IdentifierType.PAN, Value = pan, IsPrimary = true });
                if (gstin != null)
                    _db.ClientIdentifiers.Add(new ClientIdentifier { ClientId = client.Id, IdentifierType = IdentifierType.GSTIN, Value = gstin, StateCode = client.StateCode, IsPrimary = true });
            }
            await _db.SaveChangesAsync(ct);
        }

        return new ClientImportResultDto(rows.Count, errors.Count == 0 ? toInsert.Count : 0, errors.Count, errors);
    }

    public async Task<byte[]> ExportClientsAsync(Guid firmId, IReadOnlyList<Guid>? scopedClientIds, CancellationToken ct = default)
    {
        var query = _db.Clients
            .Include(c => c.Identifiers)
            .Where(c => c.FirmId == firmId);
        if (scopedClientIds != null)
            query = query.Where(c => scopedClientIds.Contains(c.Id));

        var clients = await query.OrderBy(c => c.Name).ToListAsync(ct);

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Clients");
        var headers = new[] { "Client Code", "Name", "Client Type", "Status", "PAN", "GSTIN", "Email", "City", "State", "State Code" };
        for (var i = 0; i < headers.Length; i++)
        {
            ws.Cell(1, i + 1).Value = headers[i];
            ws.Cell(1, i + 1).Style.Font.Bold = true;
        }

        for (var r = 0; r < clients.Count; r++)
        {
            var c = clients[r];
            var row = r + 2;
            ws.Cell(row, 1).Value = c.ClientCode ?? string.Empty;
            ws.Cell(row, 2).Value = c.Name;
            ws.Cell(row, 3).Value = c.ClientType.ToString();
            ws.Cell(row, 4).Value = c.Status.ToString();
            ws.Cell(row, 5).Value = c.Identifiers.FirstOrDefault(i => i.IdentifierType == IdentifierType.PAN)?.Value ?? string.Empty;
            ws.Cell(row, 6).Value = c.Identifiers.FirstOrDefault(i => i.IdentifierType == IdentifierType.GSTIN)?.Value ?? string.Empty;
            ws.Cell(row, 7).Value = c.PrimaryContactEmail ?? string.Empty;
            ws.Cell(row, 8).Value = c.City ?? string.Empty;
            ws.Cell(row, 9).Value = c.State ?? string.Empty;
            ws.Cell(row, 10).Value = c.StateCode ?? string.Empty;
        }
        ws.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }
}
