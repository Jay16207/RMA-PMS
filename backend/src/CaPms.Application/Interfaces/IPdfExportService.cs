using CaPms.Application.DTOs.Billing;
using CaPms.Application.DTOs.Operations;

namespace CaPms.Application.Interfaces;

public interface IPdfExportService
{
    byte[] GenerateGstInvoicePdf(InvoiceDetailDto invoice, string firmName, string firmAddress, string? firmGstin, string? firmPan);
    byte[] GenerateClientStatementPdf(string clientName, string? clientGstin, IReadOnlyList<InvoiceListDto> invoices, IReadOnlyList<ReceiptDto> receipts, decimal totalOutstanding);
    byte[] GeneratePartnerMisPdf(PartnerDashboardDto dashboard, string firmName);
}
