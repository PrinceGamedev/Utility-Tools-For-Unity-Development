# The `[Button]` attribute

Mark any method on a `MonoBehaviour` or `ScriptableObject` with `[Button]` to get a clickable button in its Inspector.

```csharp
using UtilityTools;

public class Demo : MonoBehaviour
{
    [Button]                                   // label = method name
    void DoThing() { }

    [Button("Reset Score", ButtonAttribute.Mode.PlayModeOnly)]
    void ResetScore() { }

    [Button("Rebuild", position: ButtonAttribute.Position.Top, tooltip: "Rebuilds the grid")]
    void Rebuild() { }

    [Button("Wipe Save", color: "#c0392b", confirm: true,
            confirmMessage: "Delete the local save file?")]
    void WipeSave() { }

    // Parameters get an auto-generated editor (primitives, enums, Unity math types,
    // Color/Curve/Gradient/LayerMask, Object refs, arrays, Lists, and [Serializable] classes).
    [Button("Spawn")]
    void Spawn(int count, GameObject prefab, List<Vector3> points) { }

    // Coroutines: StartCoroutine in Play Mode; in Edit Mode an editor pump advances them once per
    // tick (nested IEnumerators and WaitForSecondsRealtime / WaitUntil work, WaitForSeconds doesn't wait).
    [Button("Animate")]
    IEnumerator Animate() { yield return null; }

    // Return values are shown under the button.
    [Button("Count Cells")]
    int CountCells() => 42;
}
```

## Options

All optional; named arguments are recommended.

| Parameter | Type | Purpose |
|-----------|------|---------|
| `label` | `string` | Button text (defaults to the method name) |
| `mode` | `Mode` | `Always` / `EditModeOnly` / `PlayModeOnly` |
| `position` | `Position` | `Top` or `Bottom` of the Inspector (default `Bottom`) |
| `tooltip` | `string` | Hover tooltip |
| `color` | `string` | Hex tint, e.g. `"#c0392b"` or `"e74c3c"` |
| `confirm` | `bool` | Show a confirmation dialog before running |
| `confirmMessage` | `string` | Custom confirmation text |

## How it behaves

- Buttons appear in declaration order, base-class buttons first. Private methods on base classes are included; static
  methods are supported.
- `[Button]` is `AllowMultiple`, so a method can appear in more than one group.
- **Multi-selection:** buttons run on every selected object (static methods run once), using the parameter values shown
  in the Inspector.
- **Parameters** you never expand run with their defaults (the C# default value if declared). Values are cached per
  object for the editor session and pruned when objects are destroyed.
- Calls are wrapped in `Undo` and `SetDirty`.
- The Inspector is built with UI Toolkit, so UI Toolkit-only property drawers keep working.

## Conflicts with other inspector packages

This registers a fallback editor for every MonoBehaviour and ScriptableObject. Your own `[CustomEditor]`s for specific
types still win. If another package (Odin, NaughtyAttributes, …) does the same thing, add
`UTILITYTOOLS_DISABLE_BUTTON_EDITOR` to **Player → Scripting Define Symbols** to turn this one off.

Import **Button Demo** from **Package Manager → Utility Tools → Samples** for a working example.
