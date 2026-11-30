using System.Globalization;
using CaPms.Application.DTOs.Billing;
using CaPms.Application.DTOs.Operations;
using CaPms.Application.Interfaces;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CaPms.Infrastructure.Services;

public class PdfExportService : IPdfExportService
{
    private static readonly CultureInfo IndianCulture = CultureInfo.GetCultureInfo("en-IN");

    private static string FmtInr(decimal amount) => "₹" + amount.ToString("#,##0.00", IndianCulture);

    public byte[] GenerateGstInvoicePdf(InvoiceDetailDto invoice, string firmName, string firmAddress, string? firmGstin, string? firmPan)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(9.5f).FontColor("#1c1917"));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(left =>
                        {
                            left.Item().Text(firmName).Bold().FontSize(14).FontColor("#065f46");
                            left.Item().Text(firmAddress).FontSize(8.5f).FontColor("#57534e");
                            left.Item().Text($"GSTIN: {firmGstin ?? "Unregistered"} | PAN: {firmPan ?? "-"}").FontSize(8.5f);
                        });
                        row.ConstantItem(175).AlignRight().Column(right =>
                        {
                            right.Item().Text("TAX INVOICE").Bold().FontSize(15).FontColor("#065f46");
                            right.Item().Text($"No: {invoice.InvoiceNumber}").Bold();
                            right.Item().Text($"Date: {invoice.InvoiceDate:dd-MMM-yyyy}");
                            right.Item().Text($"Due: {invoice.DueDate:dd-MMM-yyyy}");
                        });
                    });
                    col.Item().PaddingTop(8).LineHorizontal(1).LineColor("#d6d3d1");
                });

                page.Content().PaddingVertical(12).Column(col =>
                {
                    col.Item().Background("#faf8f5").Border(1).BorderColor("#e7e5e4").Padding(10).Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("BILL TO").Bold().FontSize(8).FontColor("#78716c");
                            c.Item().Text(invoice.BillToName).Bold().FontSize(11);
                            if (!string.IsNullOrWhiteSpace(invoice.BillToAddress))
                                c.Item().Text(invoice.BillToAddress).FontSize(8.5f);
                            c.Item().Text($"GSTIN: {invoice.BillToGstin ?? "Unregistered"} | State Code: {invoice.BillToStateCode}").FontSize(8.5f);
                        });
                        row.ConstantItem(180).AlignRight().Column(c =>
                        {
                            c.Item().Text("TAX REGIME").Bold().FontSize(8).FontColor("#78716c");
                            c.Item().Text($"Place of Supply: State {invoice.PlaceOfSupplyCode}");
                            c.Item().Text(invoice.IsInterState ? "Supply: Inter-State (IGST)" : "Supply: Intra-State (CGST + SGST)");
                            c.Item().Text($"FY: {invoice.FinancialYear} | Status: {invoice.Status}");
                        });
                    });

                    col.Item().PaddingTop(14).Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.ConstantColumn(28);
                            cols.RelativeColumn(4);
                            cols.ConstantColumn(56);
                            cols.ConstantColumn(40);
                            cols.ConstantColumn(72);
                            cols.ConstantColumn(50);
                            cols.ConstantColumn(80);
                        });

                        table.Header(h =>
                        {
                            void CellHdr(string txt, bool right = false)
                            {
                                var item = h.Cell().Background("#065f46").Padding(5);
                                var t = right ? item.AlignRight().Text(txt) : item.Text(txt);
                                t.Bold().FontSize(8.5f).FontColor("#ffffff");
                            }
                            CellHdr("#");
                            CellHdr("Particulars / SAC Description");
                            CellHdr("HSN/SAC");
                            CellHdr("Qty", true);
                            CellHdr("Rate", true);
                            CellHdr("GST %", true);
                            CellHdr("Total", true);
                        });

                        var idx = 1;
                        foreach (var line in invoice.LineItems)
                        {
                            var bg = idx % 2 == 0 ? "#faf8f5" : "#ffffff";
                            table.Cell().Background(bg).BorderBottom(1).BorderColor("#e7e5e4").Padding(5).Text(idx.ToString());
                            table.Cell().Background(bg).BorderBottom(1).BorderColor("#e7e5e4").Padding(5).Text(line.Description);
                            table.Cell().Background(bg).BorderBottom(1).BorderColor("#e7e5e4").Padding(5).Text(line.HsnSacCode);
                            table.Cell().Background(bg).BorderBottom(1).BorderColor("#e7e5e4").Padding(5).AlignRight().Text(line.Quantity.ToString("0.##"));
                            table.Cell().Background(bg).BorderBottom(1).BorderColor("#e7e5e4").Padding(5).AlignRight().Text(FmtInr(line.UnitPrice));
                            table.Cell().Background(bg).BorderBottom(1).BorderColor("#e7e5e4").Padding(5).AlignRight().Text($"{line.GstRatePercent:0.#}%");
                            table.Cell().Background(bg).BorderBottom(1).BorderColor("#e7e5e4").Padding(5).AlignRight().Text(FmtInr(line.LineTotal));
                            idx++;
                        }
                    });

                    col.Item().PaddingTop(14).AlignRight().Width(240).Column(sum =>
                    {
                        void SumRow(string lbl, string val, bool bold = false)
                        {
                            sum.Item().BorderBottom(1).BorderColor("#e7e5e4").PaddingVertical(3).Row(r =>
                            {
                                var l = r.RelativeItem().Text(lbl);
                                var v = r.ConstantItem(100).AlignRight().Text(val);
                                if (bold) { l.Bold(); v.Bold().FontColor("#065f46"); }
                            });
                        }
                        SumRow("Sub-Total", FmtInr(invoice.SubTotal));
                        if (invoice.DiscountAmount > 0) SumRow("Less: Discount", "-" + FmtInr(invoice.DiscountAmount));
                        SumRow("Taxable Value", FmtInr(invoice.TaxableAmount));
                        if (invoice.IsInterState)
                            SumRow("IGST", FmtInr(invoice.IgstAmount));
                        else
                        {
                            SumRow("CGST", FmtInr(invoice.CgstAmount));
                            SumRow("SGST", FmtInr(invoice.SgstAmount));
                        }
                        SumRow("Grand Total", FmtInr(invoice.TotalAmount), true);
                        if (invoice.PaidAmount > 0) SumRow("Paid / Adjusted", FmtInr(invoice.PaidAmount + invoice.AdvanceAdjustedAmount));
                        SumRow("Balance Due", FmtInr(invoice.BalanceAmount), true);
                    });

                    if (!string.IsNullOrWhiteSpace(invoice.Notes))
                    {
                        col.Item().PaddingTop(12).Text($"Notes: {invoice.Notes}").FontSize(8.5f).FontColor("#57534e");
                    }
                });

                page.Footer().AlignCenter().Text("System generated GST Invoice — RMA & Associates CA-PMS").FontSize(8).FontColor("#78716c");
            });
        }).GeneratePdf();
    }

    public byte[] GenerateClientStatementPdf(string clientName, string? clientGstin, IReadOnlyList<InvoiceListDto> invoices, IReadOnlyList<ReceiptDto> receipts, decimal totalOutstanding)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(9));

                page.Header().Column(c =>
                {
                    c.Item().Text("CLIENT LEDGER & OUTSTANDING STATEMENT").Bold().FontSize(14).FontColor("#065f46");
                    c.Item().Text($"Client: {clientName} | GSTIN: {clientGstin ?? "Unregistered"} | As on: {DateTime.UtcNow:dd-MMM-yyyy}");
                    c.Item().PaddingTop(6).LineHorizontal(1).LineColor("#d6d3d1");
                });

                page.Content().PaddingVertical(10).Column(col =>
                {
                    col.Item().Text("Invoices Raised").Bold().FontSize(10);
                    col.Item().PaddingTop(4).Table(t =>
                    {
                        t.ColumnsDefinition(d => { d.RelativeColumn(2); d.RelativeColumn(2); d.RelativeColumn(2); d.RelativeColumn(2); d.RelativeColumn(2); });
                        t.Header(h =>
                        {
                            h.Cell().Background("#065f46").Padding(4).Text("Invoice No").FontColor("#fff").Bold();
                            h.Cell().Background("#065f46").Padding(4).Text("Date").FontColor("#fff").Bold();
                            h.Cell().Background("#065f46").Padding(4).Text("Status").FontColor("#fff").Bold();
                            h.Cell().Background("#065f46").Padding(4).AlignRight().Text("Total").FontColor("#fff").Bold();
                            h.Cell().Background("#065f46").Padding(4).AlignRight().Text("Balance").FontColor("#fff").Bold();
                        });
                        foreach (var inv in invoices)
                        {
                            t.Cell().BorderBottom(1).BorderColor("#e7e5e4").Padding(4).Text(inv.InvoiceNumber);
                            t.Cell().BorderBottom(1).BorderColor("#e7e5e4").Padding(4).Text(inv.InvoiceDate.ToString("dd-MMM-yyyy"));
                            t.Cell().BorderBottom(1).BorderColor("#e7e5e4").Padding(4).Text(inv.Status.ToString());
                            t.Cell().BorderBottom(1).BorderColor("#e7e5e4").Padding(4).AlignRight().Text(FmtInr(inv.TotalAmount));
                            t.Cell().BorderBottom(1).BorderColor("#e7e5e4").Padding(4).AlignRight().Text(FmtInr(inv.BalanceAmount));
                        }
                    });

                    col.Item().PaddingTop(14).Text("Receipts Recorded").Bold().FontSize(10);
                    col.Item().PaddingTop(4).Table(t =>
                    {
                        t.ColumnsDefinition(d => { d.RelativeColumn(2); d.RelativeColumn(2); d.RelativeColumn(2); d.RelativeColumn(2); d.RelativeColumn(2); });
                        t.Header(h =>
                        {
                            h.Cell().Background("#1c1917").Padding(4).Text("Receipt No").FontColor("#fff").Bold();
                            h.Cell().Background("#1c1917").Padding(4).Text("Date").FontColor("#fff").Bold();
                            h.Cell().Background("#1c1917").Padding(4).Text("Mode").FontColor("#fff").Bold();
                            h.Cell().Background("#1c1917").Padding(4).AlignRight().Text("Amount").FontColor("#fff").Bold();
                            h.Cell().Background("#1c1917").Padding(4).AlignRight().Text("Unallocated").FontColor("#fff").Bold();
                        });
                        foreach (var rec in receipts)
                        {
                            t.Cell().BorderBottom(1).BorderColor("#e7e5e4").Padding(4).Text(rec.ReceiptNumber);
                            t.Cell().BorderBottom(1).BorderColor("#e7e5e4").Padding(4).Text(rec.ReceiptDate.ToString("dd-MMM-yyyy"));
                            t.Cell().BorderBottom(1).BorderColor("#e7e5e4").Padding(4).Text(rec.PaymentMode.ToString());
                            t.Cell().BorderBottom(1).BorderColor("#e7e5e4").Padding(4).AlignRight().Text(FmtInr(rec.Amount));
                            t.Cell().BorderBottom(1).BorderColor("#e7e5e4").Padding(4).AlignRight().Text(FmtInr(rec.UnallocatedAmount));
                        }
                    });

                    col.Item().PaddingTop(14).AlignRight().Text($"Closing Net Receivable: {FmtInr(totalOutstanding)}").Bold().FontSize(11).FontColor("#065f46");
                });
            });
        }).GeneratePdf();
    }

    public byte[] GeneratePartnerMisPdf(PartnerDashboardDto dashboard, string firmName)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontSize(9));

                page.Header().Column(c =>
                {
                    c.Item().Text($"{firmName} — PARTNER EXECUTIVE MIS REPORT").Bold().FontSize(13).FontColor("#065f46");
                    c.Item().Text($"Financial Year: FY {dashboard.FinancialYear} | Generated: {DateTime.UtcNow:dd-MMM-yyyy}");
                    c.Item().PaddingTop(6).LineHorizontal(1).LineColor("#d6d3d1");
                });

                page.Content().PaddingVertical(10).Column(col =>
                {
                    col.Item().Text("Financial Ledger Summary (Strictly Separated Concerns)").Bold().FontSize(10);
                    col.Item().PaddingTop(4).Table(t =>
                    {
                        t.ColumnsDefinition(d => { d.RelativeColumn(3); d.RelativeColumn(2); });
                        void Row(string k, string v)
                        {
                            t.Cell().BorderBottom(1).BorderColor("#e7e5e4").Padding(4).Text(k);
                            t.Cell().BorderBottom(1).BorderColor("#e7e5e4").Padding(4).AlignRight().Text(v).Bold();
                        }
                        Row("Total Billing Raised (Distinct Ledger)", FmtInr(dashboard.TotalBillingRaised));
                        Row("Total Revenue Recognized (Distinct Ledger)", FmtInr(dashboard.TotalRevenueRecognized));
                        Row("Total Collections Received (Distinct Ledger)", FmtInr(dashboard.TotalCollectionsReceived));
                        Row("Total Outstanding Receivables", FmtInr(dashboard.TotalOutstanding));
                        Row("Overdue Receivables", FmtInr(dashboard.OverdueReceivables));
                        Row("Unbilled Completed Work", FmtInr(dashboard.UnbilledWorkValue));
                        Row("Work In Progress (WIP)", FmtInr(dashboard.WorkInProgressValue));
                        Row("Collection Efficiency", $"{dashboard.CollectionEfficiencyPercent:0.0}%");
                        Row("Overall Margin % [Management Estimate]", $"{dashboard.OverallEstimatedProfitMarginPercent:0.0}%");
                    });

                    col.Item().PaddingTop(10).Background("#fef3c7").Padding(6)
                        .Text($"Disclaimer: {dashboard.ManagementEstimateDisclaimer}").FontSize(8);

                    col.Item().PaddingTop(12).Text("Client Profitability Snapshot [Management Estimate]").Bold().FontSize(10);
                    col.Item().PaddingTop(4).Table(t =>
                    {
                        t.ColumnsDefinition(d => { d.RelativeColumn(3); d.RelativeColumn(2); d.RelativeColumn(2); d.RelativeColumn(2); d.RelativeColumn(1); });
                        t.Header(h =>
                        {
                            h.Cell().Background("#065f46").Padding(4).Text("Client").FontColor("#fff").Bold();
                            h.Cell().Background("#065f46").Padding(4).AlignRight().Text("Billed").FontColor("#fff").Bold();
                            h.Cell().Background("#065f46").Padding(4).AlignRight().Text("Est. Cost*").FontColor("#fff").Bold();
                            h.Cell().Background("#065f46").Padding(4).AlignRight().Text("Est. Margin*").FontColor("#fff").Bold();
                            h.Cell().Background("#065f46").Padding(4).AlignRight().Text("Margin %").FontColor("#fff").Bold();
                        });
                        foreach (var r in dashboard.ClientProfitability.Take(10))
                        {
                            t.Cell().BorderBottom(1).BorderColor("#e7e5e4").Padding(4).Text(r.ClientName);
                            t.Cell().BorderBottom(1).BorderColor("#e7e5e4").Padding(4).AlignRight().Text(FmtInr(r.BilledAmount));
                            t.Cell().BorderBottom(1).BorderColor("#e7e5e4").Padding(4).AlignRight().Text(FmtInr(r.EstimatedInternalCost));
                            t.Cell().BorderBottom(1).BorderColor("#e7e5e4").Padding(4).AlignRight().Text(FmtInr(r.EstimatedMarginAmount));
                            t.Cell().BorderBottom(1).BorderColor("#e7e5e4").Padding(4).AlignRight().Text($"{r.EstimatedMarginPercent:0.0}%");
                        }
                    });
                });
            });
        }).GeneratePdf();
    }
}
