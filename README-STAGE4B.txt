SenseGuard - Stage 4B: PDF compliance report

Extract this zip INTO your SenseGuard folder (the one containing SenseGuard.slnx).
When Windows asks, choose "Replace the files in the destination".

New files:
  src/SenseGuard.Data/ComplianceReport.cs
  src/SenseGuard.Data/ComplianceReportBuilder.cs
  src/SenseGuard.Dashboard/Services/ReportFormat.cs
  src/SenseGuard.Dashboard/Services/FileDialogService.cs
  src/SenseGuard.Dashboard/Services/PdfReportWriter.cs
  src/SenseGuard.Dashboard/ViewModels/ReportsViewModel.cs
  src/SenseGuard.Dashboard/Views/ReportsView.xaml (+ .xaml.cs)

Replaced files:
  src/SenseGuard.Dashboard/ViewModels/ShellViewModel.cs   ("History" becomes "Reports")
  src/SenseGuard.Dashboard/MainWindow.xaml
  src/SenseGuard.Dashboard/App.xaml.cs

Then run once, inside the SenseGuard folder:
  dotnet add src\SenseGuard.Dashboard package QuestPDF
