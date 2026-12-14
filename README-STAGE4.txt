SenseGuard - Stage 4A: Rules editor with live reload

Extract this zip INTO your SenseGuard folder (the one containing SenseGuard.slnx).
When Windows asks, choose "Replace the files in the destination".

New files:
  src/SenseGuard.Dashboard/Themes/Forms.xaml
  src/SenseGuard.Dashboard/ViewModels/RuleItemViewModel.cs
  src/SenseGuard.Dashboard/ViewModels/RulesViewModel.cs
  src/SenseGuard.Dashboard/Views/RulesView.xaml (+ .xaml.cs)

Replaced files:
  src/SenseGuard.Core/Mqtt/MqttTopics.cs
  src/SenseGuard.Data/RuleRepository.cs
  src/SenseGuard.Service/Alerts/AlertEngine.cs
  src/SenseGuard.Service/MqttListenerWorker.cs
  src/SenseGuard.Service/Program.cs
  src/SenseGuard.Dashboard/Services/LiveDataService.cs
  src/SenseGuard.Dashboard/ViewModels/ShellViewModel.cs
  src/SenseGuard.Dashboard/MainWindow.xaml
  src/SenseGuard.Dashboard/App.xaml (+ App.xaml.cs)

No new packages and no database migration are needed.
