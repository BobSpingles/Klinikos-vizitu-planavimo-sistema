using ClinicScheduler.Core.Abstractions;
using ClinicScheduler.Core.Models;

namespace ClinicScheduler.Core.Services;

public sealed record SettingsResult(bool Success, ClinicSettings? Settings, string? Error);

/// <summary>Reads and changes the settings of ONE clinic (the id is fixed in the constructor).</summary>
public sealed class ClinicSettingsService
{
    private readonly int _clinicId;
    private readonly IClinicDataStore _store;

    public ClinicSettingsService(int clinicId, IClinicDataStore store)
    {
        _clinicId = clinicId;
        _store = store;
    }

    public ClinicSettings Get() => _store.GetSettings(_clinicId);

    public SettingsResult UpdateMaxDaysAhead(int maxDaysAhead)
    {
        if (maxDaysAhead < ClinicSettings.MinAllowedMaxDaysAhead || maxDaysAhead > ClinicSettings.MaxAllowedMaxDaysAhead)
        {
            return new SettingsResult(false, null, Messages.InvalidMaxDays);
        }

        var updated = new ClinicSettings(_clinicId, maxDaysAhead);
        _store.SaveSettings(updated);
        return new SettingsResult(true, updated, null);
    }
}
