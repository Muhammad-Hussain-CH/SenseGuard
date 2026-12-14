SenseGuard - Stage 3 files (device detail page + interactive chart)

Extract this zip INTO your SenseGuard folder (the one containing SenseGuard.slnx).
When Windows asks, choose "Replace the files in the destination".

New files:
  src/SenseGuard.Core/Models/SensorUnits.cs
  src/SenseGuard.Core/Models/ThresholdRule.cs
  src/SenseGuard.Data/RuleRepository.cs
  src/SenseGuard.Data/ReadingHistoryReader.cs
  src/SenseGuard.Service/Alerts/RuleStore.cs
  src/SenseGuard.Dashboard/Services/NavigationService.cs
  src/SenseGuard.Dashboard/ViewModels/DeviceDetailViewModel.cs
  src/SenseGuard.Dashboard/Views/DeviceDetailView.xaml (+ .xaml.cs)

Replaced files:
  src/SenseGuard.Data/SenseGuardDbContext.cs
  src/SenseGuard.Data/AlertHistoryReader.cs
  src/SenseGuard.Service/Alerts/AlertSettings.cs
  src/SenseGuard.Service/Alerts/AlertEngine.cs
  src/SenseGuard.Service/Program.cs
  src/SenseGuard.Dashboard/ViewModels/OverviewViewModel.cs
  src/SenseGuard.Dashboard/ViewModels/ShellViewModel.cs
  src/SenseGuard.Dashboard/Views/OverviewView.xaml
  src/SenseGuard.Dashboard/MainWindow.xaml (+ .xaml.cs)
  src/SenseGuard.Dashboard/App.xaml.cs

After extracting, run in Command Prompt (inside the SenseGuard folder):
  dotnet add src\SenseGuard.Dashboard package LiveChartsCore.SkiaSharpView.WPF
  dotnet ef migrations add AddAlertRules --project src\SenseGuard.Data
