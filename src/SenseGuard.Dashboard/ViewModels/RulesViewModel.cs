using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SenseGuard.Core.Models;
using SenseGuard.Core.Mqtt;
using SenseGuard.Dashboard.Services;
using SenseGuard.Data;

namespace SenseGuard.Dashboard.ViewModels;

/// <summary>
/// The Rules screen: edit safe ranges and durations. Saving writes to the database,
/// then tells the Service over MQTT to reload, so changes apply instantly, without a restart.
/// </summary>
public partial class RulesViewModel : ObservableObject
{
    private readonly RuleRepository _repository;
    private readonly LiveDataService _liveData;
    private bool _isLoading;

    public RulesViewModel(RuleRepository repository, LiveDataService liveData)
    {
        _repository = repository;
        _liveData = liveData;
        StatusText = "";
        _ = LoadAsync();
    }

    public ObservableCollection<RuleItemViewModel> Rules { get; } = new();

    [ObservableProperty]
    public partial bool HasChanges { get; set; }

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial string StatusText { get; set; }

    [ObservableProperty]
    public partial bool StatusIsError { get; set; }

    /// <summary>Loads the rules from the database. Also used by "Discard changes".</summary>
    [RelayCommand]
    private async Task LoadAsync()
    {
        _isLoading = true;
        Rules.Clear();

        try
        {
            foreach (var rule in await _repository.GetAllAsync())
            {
                Rules.Add(Track(new RuleItemViewModel(rule)));
            }

            SetStatus("", isError: false);
        }
        catch (Exception)
        {
            SetStatus("Could not read the rules. Is the Service running?", isError: true);
        }
        finally
        {
            _isLoading = false;
            HasChanges = false;
        }
    }

    [RelayCommand]
    private void AddRule()
    {
        var item = Track(new RuleItemViewModel(new ThresholdRule
        {
            Name = "New rule",
            DeviceId = "*",
            SensorType = "temperature",
            Max = 30,
            DurationSeconds = 60
        }));

        Rules.Add(item);
        HasChanges = true;
    }

    [RelayCommand]
    private void DeleteRule(RuleItemViewModel item)
    {
        Rules.Remove(item);
        HasChanges = true;
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        // 1. Validate every row (each invalid row shows its own message).
        var rules = new List<ThresholdRule>();
        var allValid = true;

        foreach (var item in Rules)
        {
            if (item.TryBuild(out var rule))
            {
                rules.Add(rule);
            }
            else
            {
                allValid = false;
            }
        }

        if (!allValid)
        {
            SetStatus("Some rules need fixing. See the messages under them.", isError: true);
            return;
        }

        // The rule name identifies its incidents, so two rules may never share a name.
        var duplicate = rules
            .GroupBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1);

        if (duplicate is not null)
        {
            SetStatus($"Two rules are named \"{duplicate.Key}\". Every rule needs a unique name.", isError: true);
            return;
        }

        IsBusy = true;

        try
        {
            // 2. Save: the database is the single source of truth.
            await _repository.ReplaceAllAsync(rules);
        }
        catch (Exception)
        {
            SetStatus("Could not save the rules to the database.", isError: true);
            IsBusy = false;
            return;
        }

        // 3. Notify the Service, which reloads the rules from the database.
        string message;
        bool isError;
        try
        {
            await _liveData.PublishAsync(MqttTopics.RulesChanged, "{}");
            message = $"Saved at {DateTime.Now:HH:mm:ss}. The Service applied the new rules instantly.";
            isError = false;
        }
        catch (Exception)
        {
            message = "Saved, but the Service could not be notified (broker offline). It will use the new rules after its next restart.";
            isError = true;
        }

        // 4. Reload, so newly added rules get their database Ids.
        await LoadAsync();
        SetStatus(message, isError);
        IsBusy = false;
    }

    private RuleItemViewModel Track(RuleItemViewModel item)
    {
        item.Edited += () =>
        {
            if (!_isLoading)
            {
                HasChanges = true;
            }
        };
        return item;
    }

    private void SetStatus(string text, bool isError)
    {
        StatusText = text;
        StatusIsError = isError;
    }
}
