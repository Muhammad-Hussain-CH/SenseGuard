using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SenseGuard.Data;

namespace SenseGuard.Dashboard.Services;

/// <summary>
/// Renders a compliance report as a printable A4 PDF with QuestPDF.
/// The document is always light, whatever the app theme, because it is meant to be printed.
/// </summary>
public static class PdfReportWriter
{
    private const string Accent = "#0D9488";
    private const string Ink = "#1F2328";
    private const string Muted = "#59636E";
    private const string Line = "#DDE1E6";
    private const string Soft = "#F6F7F9";
    private const string Green = "#1A7F37";
    private const string Red = "#CF222E";

    public static void Write(ComplianceReport report, string path)
    {
        Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(32);
                page.DefaultTextStyle(text => text.FontSize(9).FontColor(Ink));

                page.Header().Element(container => Header(container, report));
                page.Content().PaddingVertical(16).Element(container => Content(container, report));
                page.Footer().Element(Footer);
            });
        })
        .GeneratePdf(path);
    }

    private static void Header(IContainer container, ComplianceReport report)
    {
        container.BorderBottom(1.5f).BorderColor(Accent).PaddingBottom(10).Row(row =>
        {
            row.RelativeItem().Column(column =>
            {
                column.Item().Text("SenseGuard").FontSize(11).SemiBold().FontColor(Accent);
                column.Item().Text("Environmental Compliance Report").FontSize(20).SemiBold();
                column.Item().Text($"Period: {ReportFormat.LocalTime(report.FromUtc)}  to  {ReportFormat.LocalTime(report.ToUtc)}")
                    .FontColor(Muted);
            });

            row.ConstantItem(200).AlignRight().AlignBottom()
                .Text($"Generated {ReportFormat.LocalTime(report.GeneratedUtc)}").FontColor(Muted);
        });
    }

    private static void Content(IContainer container, ComplianceReport report)
    {
        container.Column(column =>
        {
            column.Spacing(16);

            // Summary boxes
            column.Item().Row(row =>
            {
                row.Spacing(10);
                row.RelativeItem().Element(c => SummaryBox(c, "Devices monitored", report.DevicesMonitored.ToString(), Ink));
                row.RelativeItem().Element(c => SummaryBox(c, "Readings analysed", ReportFormat.Count(report.TotalReadings), Ink));
                row.RelativeItem().Element(c => SummaryBox(c, "Incidents", report.TotalIncidents.ToString(),
                    report.TotalIncidents == 0 ? Green : Red));
                row.RelativeItem().Element(c => SummaryBox(c, "Overall result",
                    report.IsFullyCompliant ? "Compliant" : "Needs review",
                    report.IsFullyCompliant ? Green : Red));
            });

            // Main table: one line per rule and device
            column.Item().Text("Compliance by rule").FontSize(12).SemiBold();
            column.Item().Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(1.3f); // device
                    columns.RelativeColumn(2.2f); // rule
                    columns.RelativeColumn(1.5f); // safe range
                    columns.RelativeColumn(1f);   // readings
                    columns.RelativeColumn(0.8f); // min
                    columns.RelativeColumn(0.8f); // avg
                    columns.RelativeColumn(0.8f); // max
                    columns.RelativeColumn(1f);   // in range
                    columns.RelativeColumn(0.8f); // incidents
                    columns.RelativeColumn(1.1f); // time out of range
                    columns.RelativeColumn(1.1f); // longest
                    columns.RelativeColumn(1.1f); // status
                });

                table.Header(header =>
                {
                    foreach (var title in new[] { "Device", "Rule", "Safe range", "Readings", "Min", "Avg", "Max",
                                                  "In range", "Incidents", "Out of range", "Longest", "Status" })
                    {
                        header.Cell().Element(HeaderCell).Text(title).SemiBold().FontColor(Muted);
                    }
                });

                foreach (var row in report.Rows)
                {
                    table.Cell().Element(BodyCell).Text(row.DeviceName).SemiBold();
                    table.Cell().Element(BodyCell).Text(row.RuleName);
                    table.Cell().Element(BodyCell).Text(row.SafeRange);
                    table.Cell().Element(BodyCell).AlignRight().Text(ReportFormat.Count(row.Readings));
                    table.Cell().Element(BodyCell).AlignRight().Text(ReportFormat.Value(row.Min, row.SensorType));
                    table.Cell().Element(BodyCell).AlignRight().Text(ReportFormat.Value(row.Average, row.SensorType));
                    table.Cell().Element(BodyCell).AlignRight().Text(ReportFormat.Value(row.Max, row.SensorType));
                    table.Cell().Element(BodyCell).AlignRight().Text(ReportFormat.Percent(row.InRangePercent)).SemiBold();
                    table.Cell().Element(BodyCell).AlignRight().Text(row.Incidents.ToString());
                    table.Cell().Element(BodyCell).AlignRight().Text(ReportFormat.Duration(row.TimeOutOfRange));
                    table.Cell().Element(BodyCell).AlignRight().Text(ReportFormat.Duration(row.LongestExcursion));
                    table.Cell().Element(BodyCell).Text(ReportFormat.Status(row.Status)).SemiBold().FontColor(row.Status switch
                    {
                        ComplianceStatus.Compliant => Green,
                        ComplianceStatus.NeedsReview => Red,
                        _ => Muted
                    });
                }
            });

            // Connectivity: did every device keep reporting?
            column.Item().Text("Device connectivity").FontSize(12).SemiBold();
            column.Item().Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(2);
                    columns.RelativeColumn(1);
                    columns.RelativeColumn(2);
                    columns.RelativeColumn(5);
                });

                table.Header(header =>
                {
                    header.Cell().Element(HeaderCell).Text("Device").SemiBold().FontColor(Muted);
                    header.Cell().Element(HeaderCell).AlignRight().Text("Offline events").SemiBold().FontColor(Muted);
                    header.Cell().Element(HeaderCell).Text("Last seen").SemiBold().FontColor(Muted);
                    header.Cell().Element(HeaderCell).Text("");
                });

                foreach (var device in report.Connectivity)
                {
                    table.Cell().Element(BodyCell).Text(device.DeviceName).SemiBold();
                    table.Cell().Element(BodyCell).AlignRight().Text(device.OfflineEvents.ToString())
                        .FontColor(device.OfflineEvents == 0 ? Ink : Red);
                    table.Cell().Element(BodyCell).Text(device.LastSeenUtc is { } seen ? ReportFormat.LocalTime(seen) : "Never");
                    table.Cell().Element(BodyCell).Text("");
                }
            });

            // How the numbers were produced: an inspector will ask.
            column.Item().Background(Soft).Padding(10).Column(notes =>
            {
                notes.Spacing(3);
                notes.Item().Text("How to read this report").SemiBold();
                notes.Item().Text("• In range: the share of all readings that were inside the rule's safe range during the period.").FontColor(Muted);
                notes.Item().Text("• Incidents: an incident is raised only when a value stays out of range longer than the rule's delay, so brief spikes (e.g. a door opened) are not counted.").FontColor(Muted);
                notes.Item().Text("• Out of range / Longest: total and longest time an incident was open within the period.").FontColor(Muted);
                notes.Item().Text("• Offline events: times a device stopped sending data and an alert was raised.").FontColor(Muted);
            });
        });
    }

    private static void SummaryBox(IContainer container, string label, string value, string color)
    {
        container.Border(0.75f).BorderColor(Line).Background(Soft).Padding(10).Column(column =>
        {
            column.Item().Text(label).FontColor(Muted);
            column.Item().PaddingTop(2).Text(value).FontSize(16).SemiBold().FontColor(color);
        });
    }

    private static IContainer HeaderCell(IContainer container) =>
        container.Background(Soft).BorderBottom(0.75f).BorderColor(Line).PaddingVertical(5).PaddingHorizontal(4);

    private static IContainer BodyCell(IContainer container) =>
        container.BorderBottom(0.5f).BorderColor(Line).PaddingVertical(5).PaddingHorizontal(4);

    private static void Footer(IContainer container)
    {
        container.BorderTop(0.5f).BorderColor(Line).PaddingTop(6).Row(row =>
        {
            row.RelativeItem().Text("Generated by SenseGuard, an IoT environmental monitoring system.")
                .FontSize(8).FontColor(Muted);

            row.ConstantItem(90).AlignRight().Text(text =>
            {
                text.DefaultTextStyle(style => style.FontSize(8).FontColor(Muted));
                text.Span("Page ");
                text.CurrentPageNumber();
                text.Span(" of ");
                text.TotalPages();
            });
        });
    }
}
