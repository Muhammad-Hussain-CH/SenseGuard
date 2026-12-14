SenseGuard - Stage 5: unit tests + GitHub Actions CI

1) First create the test project (inside the SenseGuard folder):
   dotnet new xunit -n SenseGuard.Tests -o tests\SenseGuard.Tests -f net10.0
   dotnet sln add tests\SenseGuard.Tests
   dotnet add tests\SenseGuard.Tests reference src\SenseGuard.Core src\SenseGuard.Data src\SenseGuard.Service
   del tests\SenseGuard.Tests\UnitTest1.cs

2) Then extract this zip INTO the SenseGuard folder. It adds:
   tests/SenseGuard.Tests/AlertEngineTests.cs
   tests/SenseGuard.Tests/ThresholdRuleTests.cs
   tests/SenseGuard.Tests/SensorReadingParserTests.cs
   tests/SenseGuard.Tests/ComplianceReportBuilderTests.cs
   .github/workflows/ci.yml   (the folder name starts with a dot)
