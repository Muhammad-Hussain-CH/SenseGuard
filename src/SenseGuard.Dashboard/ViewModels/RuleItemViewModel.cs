using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using SenseGuard.Core.Models;

namespace SenseGuard.Dashboard.ViewModels;

/// <summary>
/// One editable row in the Rules screen. Numbers are edited as text, so the user can type freely
/// (or leave Min/Max empty), and are checked only when saving.
/// </summary>
public partial class RuleItemViewModel : ObservableObject
{
    public RuleItemViewModel(ThresholdRule rule)
    {
        Id = rule.Id;
        Name = rule.Name;
        DeviceId = rule.DeviceId;
        SensorType = rule.SensorType;
        MinText = Format(rule.Min);
        MaxText = Format(rule.Max);
        DurationText = rule.DurationSeconds.ToString(CultureInfo.InvariantCulture);
        IsEnabled = rule.IsEnabled;
    }

    /// <summary>Raised when the user edits any field (used to enable the Save button).</summary>
    public event Action? Edited;

    /// <summary>0 for a rule that is not saved yet.</summary>
    public int Id { get; }

    [ObservableProperty]
    public partial string Name { get; set; }

    [ObservableProperty]
    public partial string DeviceId { get; set; }

    [ObservableProperty]
    public partial string SensorType { get; set; }

    [ObservableProperty]
    public partial string MinText { get; set; }

    [ObservableProperty]
    public partial string MaxText { get; set; }

    [ObservableProperty]
    public partial string DurationText { get; set; }

    [ObservableProperty]
    public partial bool IsEnabled { get; set; }

    /// <summary>Validation message shown under the row; null when the row is valid.</summary>
    [ObservableProperty]
    public partial string? Error { get; set; }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);

        if (e.PropertyName != nameof(Error))
        {
            Error = null; // the user is fixing the row: hide the old message
            Edited?.Invoke();
        }
    }

    /// <summary>Validates the row and builds the rule. On failure, sets Error and returns false.</summary>
    public bool TryBuild([NotNullWhen(true)] out ThresholdRule? rule)
    {
        rule = null;

        if (string.IsNullOrWhiteSpace(Name))
        {
            return Fail("Give the rule a name.");
        }

        if (Name.Contains('|'))
        {
            return Fail("The name cannot contain the | character.");
        }

        if (string.IsNullOrWhiteSpace(DeviceId))
        {
            return Fail("Enter a device key, or * for all devices.");
        }

        if (string.IsNullOrWhiteSpace(SensorType))
        {
            return Fail("Enter a sensor type, e.g. temperature or humidity.");
        }

        if (!TryParseOptional(MinText, out var min))
        {
            return Fail("Min must be a number (e.g. 2 or -18.5), or empty.");
        }

        if (!TryParseOptional(MaxText, out var max))
        {
            return Fail("Max must be a number (e.g. 8 or 30), or empty.");
        }

        if (min is null && max is null)
        {
            return Fail("Set at least a Min or a Max.");
        }

        if (min is not null && max is not null && min >= max)
        {
            return Fail("Min must be lower than Max.");
        }

        if (!int.TryParse(DurationText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var duration)
            || duration < 0 || duration > 86_400)
        {
            return Fail("Duration must be a whole number of seconds between 0 and 86400.");
        }

        rule = new ThresholdRule
        {
            Id = Id,
            Name = Name.Trim(),
            DeviceId = DeviceId.Trim(),
            SensorType = SensorType.Trim().ToLowerInvariant(),
            Min = min,
            Max = max,
            DurationSeconds = duration,
            IsEnabled = IsEnabled
        };
        return true;
    }

    private bool Fail(string message)
    {
        Error = message;
        return false;
    }

    private static bool TryParseOptional(string text, out double? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        if (double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
        {
            value = parsed;
            return true;
        }

        return false;
    }

    private static string Format(double? value) =>
        value?.ToString("0.##", CultureInfo.InvariantCulture) ?? "";
}
