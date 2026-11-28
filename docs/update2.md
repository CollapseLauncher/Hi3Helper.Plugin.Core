# Update2: Discord Rich Presence

The `v0.1-update2` extension lets your plugin supply a Discord application ID, icon assets, and tooltips. Override `GetCurrentDiscordPresenceInfoCore` in your `SharedStaticV1Ext<T>` class:

```csharp
using Hi3Helper.Plugin.Core;
using Hi3Helper.Plugin.Core.DiscordPresence;

public partial class MyPluginExports
{
    protected override bool GetCurrentDiscordPresenceInfoCore(
        DiscordPresenceExtension.DiscordPresenceContext context,
        out ulong                                       presenceId,
        out string?                                     largeIconUrl,
        out string?                                     largeIconTooltip,
        out string?                                     smallIconUrl,
        out string?                                     smallIconTooltip)
    {
        presenceId       = 1234567890123456789UL; // Replace with your Discord application ID.
        largeIconUrl     = "my_game_logo";
        largeIconTooltip = "My Awesome Game";
        smallIconUrl     = null;
        smallIconTooltip = null;
        return true;
    }
}
```

Replace the example application ID and icon name with values from your Discord application. Large and small icons can use configured asset names or supported external URLs; optional icon values may be null.

Return `true` when your plugin supplies presence data, or `false` when it does not support the feature. Core handles the native payload marshalling for this hook.

> [!NOTE]
> Do not gate this override on `context.IsFeatureAvailable`. The context passed into the plugin does not yet contain the presence data you are providing. It also does not expose the selected preset as a public property.

> [!WARNING]
> The current ABI proxy returns unavailable before invoking this override because it checks its initially-null output pointer. Verify the Core implementation you ship when enabling presence support.

---

## Implementation example

The Wuthering Waves plugin's [Exports.DiscordPresence.cs](https://github.com/CollapseLauncher/Hi3Helper.Plugin.Wuwa/blob/main/Hi3Helper.Plugin.Wuwa/Exports.DiscordPresence.cs) keeps its Discord application ID and large-icon URL in constants and supplies them from this override. See the [plugin example walkthrough](plugin-example-wuwa.md#5-discord-rich-presence).

---

[All extensions](extensions.md) · [Update1](update1.md) · [Update3](update3.md)
