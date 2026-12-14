using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SenseGuard.Dashboard.Services;
using SenseGuard.Data;

namespace SenseGuard.Dashboard.ViewModels;

/// <summary>One line of the on-screen report preview, already formatted for display.</summary>
public sealed record ReportRowItem(
    string Device,
    string Rule,
    string SafeRange,
    string Readings,
    string MinAvgMax,
    string InRange,
    string Incidents,
    string Longest,
    string Status,
    ComplianceStatus Kind);

/// <summary>
/// The Reports screen: build a compliance report for a period, preview it, and export it as a PDF.
/// </summary>
public partial class ReportsViewModel : ObservableObject
{
    private readonly ComplianceReportBuilder _builder;
    private readonly FileDialogService _files;
    private ComplianceReport? _report;

    public ReportsViewModel(ComplianceReportBuilder builder, FileDialogService files)
    {
        _builder = builder;
        _files = files;

        PeriodOptions =
        [
            new("Last 24 hours", TimeSpan.FromHours(24)),
            new("Last 7 days", TimeSpan.FromDays(7)),
            new("Last 30 days", TimeSpan.FromDays(30)),
        ];
        SelectedPeriod = PeriodOptions[1];

        StatusText = "";
        PeriodText = "";
        DevicesText = "–";
        ReadingsText = "–";
        IncidentsText = "–";
        OverallText = "–";
    }

    public IReadOnlyList<TimeRangeOption> PeriodOptions { get; }

    public ObservableCollection<ReportRowItem> Rows { get; } = new();

    [ObservableProperty]
    public partial TimeRangeOption SelectedPeriod { get; set; }

    [ObservableProperty]
    public partial bool HasReport { get; set; }

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial string StatusText { get; set; }

    [ObservableProperty]
    public partial bool StatusIsError { get; set; }

    [ObservableProperty]
    public partial string PeriodText { get; set; }

    [ObservableProperty]
    public partial string DevicesText { get; set; }

    [ObservableProperty]
    public partial string ReadingsText { get; set; }

    [ObservableProperty]
    public partial string IncidentsText { get; set; }

    [ObservableProperty]
    public partial string OverallText { get; set; }

    [ObservableProperty]
    public partial bool IsCompliant { get; set; }

    // Changing the period makes the old preview outdated.
    partial void OnSelectedPeriodChanged(TimeRangeOption value)
    {
        HasReport = false;
        Rows.Clear();
    }

    [RelayCommand]
    private async Task GenerateAsync()
    {
        IsBusy = true;
        SetStatus("Analysing readings…", isError: false);

        try
        {
            var toUtc = DateTime.UtcNow;
            _report = await _builder.BuildAsync(toUtc - SelectedPeriod.Span, toUtc);

            Rows.Clear();
            foreach (var row in _report.Rows)
            {
                Rows.Add(new ReportRowItem(
                    row.DeviceName,
                    row.RuleName,
                    row.SafeRange,
                    ReportFormat.Count(row.Readings),
                    $"{ReportFormat.Value(row.Min, row.SensorType)} / {ReportFormat.Value(row.Average, row.SensorType)} / {ReportFormat.Value(row.Max, row.SensorType)}",
                    ReportFormat.Percent(row.InRangePercent),
                    row.Incidents.ToString(),
                    ReportFormat.Duration(row.LongestExcursion),
                    ReportFormat.Status(row.Status),
                    row.Status));
            }

            PeriodText = $"{ReportFormat.LocalTime(_report.FromUtc)}  to  {ReportFormat.LocalTime(_report.ToUtc)}";
            DevicesText = _report.DevicesMonitored.ToString();
            ReadingsText = ReportFormat.Count(_report.TotalReadings);
            IncidentsText = _report.TotalIncidents.ToString();
            IsCompliant = _report.IsFullyCompliant;
            OverallText = IsCompliant ? "Compliant" : "Needs review";

            HasReport = true;
            SetStatus("", isError: false);
        }
        catch (Exception)
        {
            SetStatus("Could not build the report. Is the Service running and the database available?", isError: true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ExportPdfAsync()
    {
        if (_report is not { } report)
        {
            return;
        }

        var path = _files.AskSavePath($"SenseGuard-Compliance-{DateTime.Now:yyyy-MM-dd}.pdf", "PDF document (*.pdf)|*.pdf");
        if (path is null)
        {
            return; // the user cancelled
        }

        IsBusy = true;

        try
        {
            // PDF rendering is CPU work: run it off the UI thread so the window stays responsive.
            await Task.Run(() => PdfReportWriter.Write(report, path));
            SetStatus($"Saved {Path.GetFileName(path)}", isError: false);
            _files.Open(path);
        }
        catch (IOException)
        {
            SetStatus("Could not write the file. If it is open in a PDF reader, close it and try again.", isError: true);
        }
        catch (Exception)
        {
            SetStatus("Could not create the PDF.", isError: true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void SetStatus(string text, bool isError)
    {
        StatusText = text;
        StatusIsError = isError;
    }
}
