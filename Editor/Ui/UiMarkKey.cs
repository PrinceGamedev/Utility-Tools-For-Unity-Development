using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.ShortcutManagement;
using UnityEngine;
using UnityEngine.LowLevel;

namespace UtilityTools.Ui
{
    /// <summary>For UiMarks: one key (F8, changed in Edit > Shortcuts) takes a picture while the person plays, without touching the focus,
    /// the pause or the window. In Play Mode the Game view keeps the keys for the game, so there the key is read inside the game's loop.</summary>
    [InitializeOnLoad]
    internal static class UiMarkKey
    {
        private const string Id = "Utility Tools/UI Marks: Take a Picture";

        private static KeyCode _key;
        private static ShortcutModifiers _with;
        private static bool _asked, _byGame;
        private static double _until;

        static UiMarkKey()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode) Listen();
                else if (state == PlayModeStateChange.ExitingPlayMode) StopListening();
            };
            if (EditorApplication.isPlaying) EditorApplication.delayCall += Listen;            // scripts were compiled while playing
        }

        /// <summary>The key as the person knows it, or "" when it was taken away.</summary>
        public static string Name => Binding().ToString();

        // A clutch, not a plain shortcut: a plain one is called again and again while the key is held, this one once when it goes down.
        [ClutchShortcut(Id, KeyCode.F8)]
        private static void Pressed(ShortcutArguments arguments)
        {
            if (arguments.stage == ShortcutStage.Begin) Ask(false);
        }

        private static ShortcutBinding Binding()
        {
            try { return ShortcutManager.instance.GetShortcutBinding(Id); }
            catch (ArgumentException) { return ShortcutBinding.empty; }                        // the list of shortcuts is not built yet
        }

        // ------------------------------------------------------------ the key inside the game

        private static void Listen()
        {
            StopListening();
            if (!EditorApplication.isPlaying) return;
            ReadKey();
            ShortcutManager.instance.shortcutBindingChanged += KeyChanged;
            ShortcutManager.instance.activeProfileChanged += ProfileChanged;

            PlayerLoopSystem loop = PlayerLoop.GetCurrentPlayerLoop();
            List<PlayerLoopSystem> systems = (loop.subSystemList ?? Array.Empty<PlayerLoopSystem>()).ToList();
            int update = systems.FindIndex(s => s.type == typeof(UnityEngine.PlayerLoop.Update));   // after the input was read, before it is cleared
            systems.Insert(Mathf.Max(0, update), new PlayerLoopSystem { type = typeof(UiMarkKey), updateDelegate = Poll });
            loop.subSystemList = systems.ToArray();
            PlayerLoop.SetPlayerLoop(loop);
        }

        private static void StopListening()
        {
            ShortcutManager.instance.shortcutBindingChanged -= KeyChanged;
            ShortcutManager.instance.activeProfileChanged -= ProfileChanged;
            PlayerLoopSystem loop = PlayerLoop.GetCurrentPlayerLoop();
            if (loop.subSystemList == null || !Listening(loop)) return;
            loop.subSystemList = loop.subSystemList.Where(s => s.type != typeof(UiMarkKey)).ToArray();
            PlayerLoop.SetPlayerLoop(loop);
        }

        private static bool Listening(PlayerLoopSystem loop) => loop.subSystemList != null && loop.subSystemList.Any(s => s.type == typeof(UiMarkKey));

        /// <summary>For the tests: is the key read inside the game now?</summary>
        public static bool IsListening => Listening(PlayerLoop.GetCurrentPlayerLoop());

        private static void KeyChanged(ShortcutBindingChangedEventArgs change) { if (change.shortcutId == Id) ReadKey(); }
        private static void ProfileChanged(ActiveProfileChangedEventArgs change) => ReadKey();

        private static void ReadKey()
        {
            KeyCombination[] keys = Binding().keyCombinationSequence.ToArray();
            _key = keys.Length == 1 ? keys[0].keyCode : KeyCode.None;
            _with = keys.Length == 1 ? keys[0].modifiers : ShortcutModifiers.None;
        }

        // Runs in every frame of the game: one check, unless the key goes down.
        private static void Poll()
        {
            if (_key == KeyCode.None || !Down(_key)) return;
            bool mac = Application.platform == RuntimePlatform.OSXEditor;
            bool control = Held(KeyCode.LeftControl) || Held(KeyCode.RightControl), command = Held(KeyCode.LeftCommand) || Held(KeyCode.RightCommand);
            if (Held(KeyCode.LeftShift) || Held(KeyCode.RightShift) ? !Wants(ShortcutModifiers.Shift) : Wants(ShortcutModifiers.Shift)) return;
            if (Held(KeyCode.LeftAlt) || Held(KeyCode.RightAlt) ? !Wants(ShortcutModifiers.Alt) : Wants(ShortcutModifiers.Alt)) return;
            if ((mac ? command : control) != Wants(ShortcutModifiers.Action)) return;
            if (mac && control != Wants(ShortcutModifiers.Control)) return;
            Ask(true);
        }

#if ENABLE_LEGACY_INPUT_MANAGER
        internal static bool Down(KeyCode key) => Input.GetKeyDown(key);
        private static bool Held(KeyCode key) => Input.GetKey(key);
#elif UTILITYTOOLS_INPUTSYSTEM
        internal static bool Down(KeyCode key) => Of(key)?.wasPressedThisFrame ?? false;
        private static bool Held(KeyCode key) => Of(key)?.isPressed ?? false;

        private static UnityEngine.InputSystem.Controls.KeyControl Of(KeyCode key)
        {
            string name = key.ToString().Replace("Control", "Ctrl").Replace("Command", "Meta").Replace("Alpha", "Digit").Replace("Keypad", "Numpad");
            var keys = UnityEngine.InputSystem.Keyboard.current;
            return keys != null && Enum.TryParse(name, out UnityEngine.InputSystem.Key found) && found != UnityEngine.InputSystem.Key.None ? keys[found] : null;
        }
#else
        internal static bool Down(KeyCode key) => false;
        private static bool Held(KeyCode key) => false;
#endif

        private static bool Wants(ShortcutModifiers modifier) => (_with & modifier) != 0;

        // ------------------------------------------------------------ the picture

        /// <summary>For the tests: all that follows a press. A real press can't be made from code.</summary>
        public static void PressForTest() => Ask(true);

        // Both ways can see the same press. The second one comes at most a few frames after the first, and is not a new press.
        private static void Ask(bool byGame)
        {
            if (_asked || byGame != _byGame && EditorApplication.timeSinceStartup < _until) return;
            _asked = true;
            _byGame = byGame;
            EditorApplication.delayCall += Take;                                               // not inside the game's loop
        }

        private static void Take()
        {
            try
            {
                UiMarksWindow window = UiMarksWindow.Current;
                UiMarkStore store = window != null ? window.OwnStore : UiMarkStore.Load();
                UiMarkPicture taken = store.TakePicture(out string problem, true);
                EditorWindow game = UiMarkCapture.GameWindow();
                if (game != null)
                {
                    game.ShowNotification(new GUIContent(taken == null ? problem : $"Picture {store.Pictures.Count} saved"), 1.0);     // over the Game view, not in it
                    game.Repaint();
                }
                else Debug.LogWarning("UI Marks: " + problem);
                if (window != null && taken != null) window.TakenByKey(taken);
            }
            finally
            {
                _asked = false;
                _until = EditorApplication.timeSinceStartup + 0.4;
            }
        }
    }
}
