using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SmartParking.Web.Models.Entities;

namespace SmartParking.Web.Services.Implementations;

public interface IPdfInvoiceService
{
    byte[] GenerateInvoicePdf(Invoice invoice);
}

public class PdfInvoiceService : IPdfInvoiceService
{
    static PdfInvoiceService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] GenerateInvoicePdf(Invoice invoice)
    {
        var customerName = invoice.Payment?.Reservation?.Customer?.FullName ?? "Walk-In Customer";
        var customerEmail = invoice.Payment?.Reservation?.Customer?.Email ?? "-";
        var plate = invoice.Payment?.Session?.Vehicle?.RegistrationNumber
            ?? invoice.Payment?.Reservation?.Vehicle?.RegistrationNumber ?? "-";
        var facility = invoice.Payment?.Session?.Space?.Zone?.Facility?.Name
            ?? invoice.Payment?.Reservation?.Space?.Zone?.Facility?.Name ?? "SmartPark Facility";
        var spaceCode = invoice.Payment?.Session?.Space?.SpaceCode
            ?? invoice.Payment?.Reservation?.Space?.SpaceCode ?? "-";
        var bookingRef = invoice.Payment?.Reservation?.BookingReference ?? "Walk-In";

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.DefaultTextStyle(x => x.FontSize(10).FontColor(Colors.Grey.Darken4));

                page.Header().Row(row =>
                {
                    row.RelativeItem().Column(col =>
                    {
                        col.Item().Text("SMARTPARK").Bold().FontSize(22).FontColor(Colors.Blue.Darken3);
                        col.Item().Text("Smart Parking Reservation & Billing System").FontSize(9).FontColor(Colors.Grey.Darken1);
                        col.Item().Text("Abbottabad, Pakistan").FontSize(9).FontColor(Colors.Grey.Darken1);
                    });

                    row.ConstantItem(180).AlignRight().Column(col =>
                    {
                        col.Item().Text("INVOICE").Bold().FontSize(18).FontColor(Colors.Grey.Darken3);
                        col.Item().Text(invoice.InvoiceNumber).SemiBold().FontSize(11).FontColor(Colors.Blue.Darken2);
                        col.Item().Text($"Issued: {invoice.IssuedAt:MMM dd, yyyy HH:mm}").FontSize(9).FontColor(Colors.Grey.Darken1);
                        col.Item().PaddingTop(4).Background(Colors.Green.Lighten4).PaddingHorizontal(8).PaddingVertical(2)
                            .Text("PAID").Bold().FontSize(9).FontColor(Colors.Green.Darken3);
                    });
                });

                page.Content().PaddingVertical(24).Column(col =>
                {
                    col.Spacing(16);

                    col.Item().LineHorizontal(1).LineColor(Colors.Grey.Lighten2);

                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("BILLED TO").Bold().FontSize(8).FontColor(Colors.Grey.Darken1);
                            c.Item().Text(customerName).Bold().FontSize(12);
                            c.Item().Text(customerEmail).FontColor(Colors.Grey.Darken2);
                            c.Item().Text($"Vehicle Plate: {plate}");
                        });

                        row.RelativeItem().AlignRight().Column(c =>
                        {
                            c.Item().Text("PARKING DETAILS").Bold().FontSize(8).FontColor(Colors.Grey.Darken1);
                            c.Item().Text(facility).Bold().FontSize(11);
                            c.Item().Text($"Bay: {spaceCode}  |  Ref: {bookingRef}");
                            if (invoice.Payment?.Session != null)
                            {
                                c.Item().Text($"Entry: {invoice.Payment.Session.EntryTime:g}");
                                c.Item().Text($"Exit: {invoice.Payment.Session.ExitTime:g}");
                            }
                        });
                    });

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(3);
                            columns.RelativeColumn(1);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Background(Colors.Blue.Darken3).Padding(8).Text("Description").Bold().FontColor(Colors.White);
                            header.Cell().Background(Colors.Blue.Darken3).Padding(8).AlignRight().Text("Amount (PKR)").Bold().FontColor(Colors.White);
                        });

                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(8).Text("Parking Charges");
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(8).AlignRight().Text($"{invoice.Subtotal:N2}");

                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(8).Text("Discount Applied");
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(8).AlignRight().Text($"- {invoice.Discount:N2}").FontColor(Colors.Green.Darken2);

                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(8).Text("Tax");
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(8).AlignRight().Text($"+ {invoice.Tax:N2}");

                        table.Cell().Background(Colors.Grey.Lighten4).Padding(10).Text($"Total Paid ({invoice.Payment?.Method})").Bold().FontSize(12);
                        table.Cell().Background(Colors.Grey.Lighten4).Padding(10).AlignRight().Text($"PKR {invoice.Total:N2}").Bold().FontSize(12).FontColor(Colors.Blue.Darken3);
                    });

                    col.Item().PaddingTop(8).Text($"Payment Reference: {invoice.Payment?.Reference ?? "-"}")
                        .FontSize(9).FontColor(Colors.Grey.Darken1);
                });

                page.Footer().AlignCenter().Text("Thank you for parking with SmartPark — Computer-generated receipt.")
                    .FontSize(8).FontColor(Colors.Grey.Darken1);
            });
        });

        return document.GeneratePdf();
    }
}
