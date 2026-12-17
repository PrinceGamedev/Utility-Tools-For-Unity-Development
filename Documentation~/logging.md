# ULog — logging by system

ULog logs by **system** (Spawn, Network, UI…), each with its own on/off switch and colour. Everyday logs compile out of
release builds, arguments included, so they cost nothing in a shipped game.

## Logging

```csharp
using UtilityTools.Logging;

public static class Systems
{
    public static readonly LogChannel Spawn   = new LogChannel("Spawn", "#2ecc71");
    public static readonly LogChannel Network = new LogChannel("Network");   // colour generated from the name
}

Systems.Spawn.Info("Spawned enemies", this, ("count", 3), ("wave", 2));   // `this` = context object
Systems.Network.Warning("Ping high", ("ms", 240));
Systems.Spawn.Error("Prefab missing");
Systems.Spawn.Exception(e, this);
Systems.Spawn.Info(() => ExpensiveDump());   // lazy: only built when Spawn is on
Systems.Spawn.Assert(wave > 0, "Wave must be positive");
Systems.Spawn.InfoOnce("Only the first time this line runs");
ULog.Info("Quick log without a system");
```

Fields (`("count", 3)`) show as columns in the [AI Console](ai-console/window.md) and as `f` in `session.jsonl`.

## Tags — defined once, used anywhere

```csharp
public static class Tags   // keep all tags in one static class
{
    public static readonly LogTag UI             = new LogTag("UI", "#4FC3F7");
    public static readonly LogTag GAEvents       = new LogTag("GAEvents", "#F2C14E");
    public static readonly LogTag ProfilePicture = new LogTag("ProfilePicture", "#B388FF");
}

Debug.Log($"{Tags.GAEvents}{Tags.ProfilePicture} Uploaded");          // → "[GAEvents][ProfilePicture] Uploaded"
Systems.Spawn.Tagged(Tags.UI, Tags.GAEvents).Info("Boss bar shown");  // → [Spawn][UI][GAEvents]
ULog.Tagged(Tags.UI).Warning("Tap ignored");
```

- The colour lives with the tag, so it is the same in the AI Console, its tags bar and Unity's Console.
- The AI Console finds your static class of `LogTag`s by itself and lists those tags before any log uses them.
- Names match without case (`[ui]` is `UI`).
- Project Settings → Utility Tools → AI Console → *Tags* lists every tag and where it's defined.

## What stays in builds

| | Editor | Development build | Release build |
|---|---|---|---|
| Verbose / Info / Warning / Assert / *Once | ✔ per-system switches | ✔ per-system switches | **Removed by the compiler**, arguments included |
| Error / Exception | ✔ always | ✔ always | ✔ kept (crash reports still work) |

Change it in Project Settings → AI Console → *Release builds*, or with Scripting Define Symbols:

| Define | Effect in release builds |
|--------|--------------------------|
| `UTILITYTOOLS_LOGS` | Keep Verbose / Info / Warning / Assert |
| `UTILITYTOOLS_STRIP_ERRORS` | ULog errors and exceptions become no-ops |
| `UTILITYTOOLS_SILENCE_UNITY_LOGS` | Filter plain `Debug.Log` / `LogWarning` (third-party code); errors still pass |

## Logs in builds

Project Settings → Utility Tools → AI Console → *Logs in builds* has a **Development** and a **Release** column. Turn on
**Filter logs by tag** for a build type and tick the tags it keeps:

```
                         Development   Release
Filter logs by tag           ✔            ✔
GA                           ✔            ✔
Notifications                ✔
UI                           ✔
Logs without a tag           ✔                 ← plain Debug.Log lines, mostly third-party SDKs
Errors and exceptions        ✔            ✔    ← kept whatever their tags
```

- A log's tags are its ULog system, its `Tagged(...)` tags and the leading `[Tag]` prefixes of a plain `Debug.Log`
  (`"[UI][GA] Opened"` → UI, GA). A log is kept when **any** of its tags is ticked.
- The list offers your `LogTag`s, your systems and every tag seen in this session.
- The build stores the choice; the player drops every other log before Unity writes it, so there is no output and no
  stack trace. The Editor always shows every log.
- The build log says what was kept: `[UtilityTools] Release build keeps these logs: GA + errors.`
- From code (an in-game debug menu, say): `LogFilter.Configure(new[] { "UI" })`, `LogFilter.Clear()`.

The filter stops the output, not the call: the message is still built. To remove a log from the build completely, use
ULog `Verbose` / `Info` / `Warning`, which the compiler removes from release builds.

## Turning systems on and off

- **Project Settings:** on/off, minimum level and colour per system. Team settings, saved in `ProjectSettings/` and
  committed.
- **"Only for me":** per-person overrides, saved in `UserSettings/`. Also available from the system chips in the window.
- **In code:** `Systems.Spawn.Enabled = false`, `ULog.MinLevel = LogLevel.Warning`.

Errors are always logged, even from a switched-off system.

## Extending it

- `ULog.Logged += record => …` adds your own outputs (crash reporter, in-game overlay, a file in dev builds).
- `ULog.Formatter` changes how a line looks.

Double-clicking a ULog line in Unity's Console opens *your* code, not the logger (Unity 2022.2+).

Import **Logging Demo** from **Package Manager → Utility Tools → Samples** to try every feature.
