# Update6: Game Settings Pages

The `v0.1-update6` extension lets a plugin describe a native game settings page without taking a dependency on WinUI. Collapse renders the page using its own controls and styling. The supported entry kinds are toggle, text, number, slider, and choice.

Override the three game-settings methods on your `SharedStaticV1Ext<T>` implementation:

```csharp
using Hi3Helper.Plugin.Core.Management.PresetConfig;
using Hi3Helper.Plugin.Core.UI.Settings;
using System;
using System.Globalization;
using System.Runtime.CompilerServices;

public partial class MyPluginExports
{
    private sealed class PendingSettings
    {
        public bool   Fullscreen = true;
        public double Volume     = 80;
        public string Language   = "en";
    }

    private readonly ConditionalWeakTable<IPluginPresetConfig, PendingSettings> _settings = new();

    protected override GameSettingsPage? GetGameSettingsPageCore(IPluginPresetConfig presetConfig)
    {
        PendingSettings state = _settings.GetOrCreateValue(presetConfig);
        return new([
            new GameSettingsSection("Display", [
                GameSettingEntry.Toggle("fullscreen", "Fullscreen", state.Fullscreen),
                GameSettingEntry.Slider("volume", "Volume", state.Volume, 0, 100, 1),
                GameSettingEntry.Choice("language", "Language", state.Language, [
                    new GameSettingChoice("en", "English"),
                    new GameSettingChoice("ja", "Japanese")
                ])
            ])
        ]) { Title = "Game settings" };
    }

    protected override void SetGameSettingValueCore(IPluginPresetConfig presetConfig,
                                                    string              key,
                                                    string              value)
    {
        PendingSettings state = _settings.GetOrCreateValue(presetConfig);
        switch (key)
        {
            case "fullscreen":
                state.Fullscreen = bool.Parse(value);
                break;
            case "volume":
                double volume = double.Parse(value, CultureInfo.InvariantCulture);
                if (!double.IsFinite(volume) || volume < 0 || volume > 100)
                    throw new ArgumentOutOfRangeException(nameof(value));
                state.Volume = volume;
                break;
            case "language":
                if (value is not ("en" or "ja"))
                    throw new ArgumentException("Unsupported language.", nameof(value));
                state.Language = value;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(key));
        }
    }

    protected override void ApplyGameSettingsCore(IPluginPresetConfig presetConfig)
    {
        PendingSettings state = _settings.GetOrCreateValue(presetConfig);
        // Persist this preset's state to the game's configuration here.
        // This demonstration only maintains pending values in memory.
    }
}
```

Each entry must have a key unique within the page. Collapse sends booleans and numbers as invariant strings. `SetGameSettingValueCore` should update pending plugin state; persist that state in `ApplyGameSettingsCore`. Throwing from either callback returns the error to the launcher and displays it on the page.

The page is optional per preset: return `null` from `GetGameSettingsPageCore` when the selected preset has no game settings.

### Contract and validation

The types in `Hi3Helper.Plugin.Core.UI.Settings` describe a page (`GameSettingsPage`), its sections (`GameSettingsSection`), entries (`GameSettingEntry`), and choice values (`GameSettingChoice`). `GameSettingKind` selects the control. Text entries support a placeholder; number and slider entries support minimum, maximum, and step; choice entries provide stored values and display titles.

Plugins must validate keys, numeric bounds, and choice values before persisting them. The contract describes controls; it does not implement game-specific validation or configuration storage. Keep pending state specific to the selected preset.

### Export registration

`SharedStaticV1Ext<T>` registers `GetGameSettingsPage`, `SetGameSettingValue`, and `ApplyGameSettings` automatically. Core serializes the page and marshals callback errors for you; your overrides work with the managed settings types.

> [!NOTE]
> The example keeps pending values in memory. Implement the game's configuration storage in `ApplyGameSettingsCore`, and load the current values when constructing a page. Keep each preset's pending state separate.

---

## Validation

Test all five control kinds, absent pages, unknown keys, invalid booleans, non-finite or out-of-range numbers, invalid choices, multiple presets, persistence failure, and cleanup of plugin-owned resources. Run the repository harness's `NoWait GameSettingsContract` mode for the contract checks; see [validation](testing.md#use-the-repository-harness).

[All extensions](extensions.md) · [Update5](update5.md) · [Update7](update7.md)
