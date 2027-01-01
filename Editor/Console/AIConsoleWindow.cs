#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.ShortcutManagement;
using UnityEditor.UIElements;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.UIElements;
using UtilityTools.Logging;
using Object = UnityEngine.Object;

namespace UtilityTools.AIConsole
{
    /// <summary>
    /// The AI Console window: a full replacement for Unity's Console with search, systems, colours,
    /// sorting, timeline, exception chains and source preview. Shares #ids with the AI bridge files.
    /// </summary>
    public sealed class AIConsoleWindow : EditorWindow, IHasCustomMenu
    {
        private const string StyleSheetGuid = "12b2590b7261538641fa0f87e5fda5b3";
        private const string SettingsPath = "Project/Utility Tools/AI Console";
        private const int TimelineBuckets = 60;

        private const string SearchHelp =
            "Search (all terms must match):\n" +
            "  word  \"exact phrase\"  -exclude\n" +
            "  type:error|warning|log|exception|assert|compile|marker\n" +
            "  sys:Network  -sys:Audio   #812  id:812   fp:<fingerprint>\n" +
            "  file:Spawner.cs   /regex/\n" +
            "Ctrl/Cmd+F focuses search · Esc clears it.";

        [MenuItem("Tools/Utility Tools/AI Console", false, 0)]
        [MenuItem("Window/Utility Tools/AI Console")]
        public static void Open()
        {
            var window = GetWindow<AIConsoleWindow>();
            window.minSize = new Vector2(420, 240);
            window.Show();
        }

        /// <summary>Opens the window on an entry (AI command <c>show</c>).</summary>
        internal static void Reveal(ConsoleEntry e)
        {
            var window = GetWindow<AIConsoleWindow>();
            window.Show();
            if (window._list == null) EditorApplication.delayCall += () => window.SelectEntry(e);
            else window.SelectEntry(e);
        }

        /// <summary>Brings the window forward for an AI request (AI command <c>ask</c>); the card shows it.</summary>
        internal static void ShowAsk(string text)
        {
            var window = GetWindow<AIConsoleWindow>();
            window.Show();
            window._dirty = true;
            window.ShowNotification(new GUIContent("Your AI agent needs you"), 2.5);
        }

        [Shortcut("Utility Tools/AI Console", KeyCode.C, ShortcutModifiers.Action | ShortcutModifiers.Shift | ShortcutModifiers.Alt)]
        private static void OpenViaShortcut() => Open();

        // ---------- State ----------
        private readonly List<ConsoleEntry> _rows = new List<ConsoleEntry>();
        private readonly HashSet<string> _systemFilter = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _systemCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _systemErrors = new Dictionary<string, int>(StringComparer.Ordinal);
        private SearchQuery _query = new SearchQuery("");
        private bool _dirty = true;
        private int _selectedId = -1;
        // Caches of what the UI currently shows. [NonSerialized]: Unity carries private fields of an
        // EditorWindow across script reloads, but the UI is rebuilt from scratch — a stale signature would
        // make it skip drawing (e.g. an empty tags bar after a compile).
        [NonSerialized] private int _detailsId = -1;
        [NonSerialized] private int _detailsCount = -1;
        [NonSerialized] private string _systemsSignature = "";

        // New logs don't rebuild the whole view: rows, tag counts and the timeline are brought up to date
        // with only what arrived since the last refresh, a few times a second, and not while hidden.
        private const double StreamInterval = 0.2, FullRebuildInterval = 0.5, ChipCountInterval = 0.5, TimelineInterval = 1.0;
        [NonSerialized] private bool _storeDirty, _chipCountsStale, _timelineStale;
        [NonSerialized] private bool _visible = true;
        [NonSerialized] private double _lastStoreRefresh, _lastFullRebuild, _lastChipCounts, _lastTimeline;
        [NonSerialized] private int _builtFirstId = -1, _builtLastId = -1, _builtCompileSig;
        [NonSerialized] private int _titleErrors = -1;

        // ---------- UI ----------
        private ToolbarSearchField _search;
        private ToolbarToggle _logToggle, _warnToggle, _errorToggle;
        private VisualElement _banner;
        private VisualElement _agentCard;
        private QueuePanel _queue;
        [NonSerialized] private double _lastQueue;
        private Label _agentTitle, _agentText;
        private TextField _agentNote;
        private Button _agentPrimary, _agentSecondary, _agentTertiary;
        [NonSerialized] private bool _agentSetupNeeded;
        [NonSerialized] private bool _agentAsking;
        private Label _bannerTitle, _bannerText;
        private VisualElement _systems;
        private VisualElement _timeline;
        private readonly VisualElement[] _timelineCols = new VisualElement[TimelineBuckets];
        private readonly long[] _timelineStart = new long[TimelineBuckets];
        private ListView _list;
        private ScrollView _details;
        private Label _statusLeft, _statusAi, _statusAgents;
        private Label _emptyList;

        // Layout: body = list host | splitter | details pane (column or row depending on dock).
        private VisualElement _body, _listHost, _splitter, _detailsPane, _searchRow, _systemsChips;
        private Toolbar _toolbar;
        private VisualElement _searchSlot; // toolbar spacer; search sits right after it
        private Label _detailsArrow, _systemsArrow, _timelineArrow;
        private Button _dockButton;
        private VisualElement _timelineBars;
        private bool _sideDock, _narrow, _tiny;

        private const float NarrowWidth = 640f, TinyWidth = 460f, SideDockMinWidth = 900f;

        private static Texture2D s_ErrorIcon, s_WarnIcon, s_InfoIcon, s_WindowIcon;
        internal const string MonoFontPath = "Fonts/RobotoMono/RobotoMono-Regular.ttf";
        private static FontDefinition s_MonoFont;
        private static bool s_MonoFontLoaded, s_HasMonoFont;
        private static readonly Dictionary<string, Color> s_Colors = new Dictionary<string, Color>();

        private static ConsoleUserSettings User => ConsoleUserSettings.instance;

        private float RowHeight =>
            RowHeights[Mathf.Clamp(User.textSize, 0, RowHeights.Length - 1)] + (User.density == RowDensity.Comfortable ? 8f : 0f);

        // ---------- Lifecycle ----------
        private void CreateGUI()
        {
            LoadAssets();
            var root = rootVisualElement;
            root.AddToClassList("aic-root");
            root.AddToClassList(EditorGUIUtility.isProSkin ? "aic--dark" : "aic--light");

            var sheet = LoadStyleSheet();
            if (sheet != null) root.styleSheets.Add(sheet);

            _query = new SearchQuery(User.search);
            _systemFilter.Clear();
            foreach (var t in User.tagFilter) _systemFilter.Add(t);
            titleContent = new GUIContent("AI Console", s_WindowIcon);

            root.Add(BuildToolbar());

            // Main row: side bar | content column (search row, banner, systems, timeline, body).
            var main = new VisualElement();
            main.AddToClassList("aic-main");
            root.Add(main);
            main.Add(BuildRail());

            var content = new VisualElement();
            content.AddToClassList("aic-content");
            main.Add(content);

            // Very narrow windows move the search field here (see ApplyResponsive).
            _searchRow = new VisualElement();
            _searchRow.AddToClassList("aic-search-row");
            content.Add(_searchRow);

            content.Add(BuildBanner());
            content.Add(BuildAgentCard());
            content.Add(_queue = new QueuePanel());
            UpdateQueue();
            content.Add(BuildSystems());
            content.Add(BuildTimeline());

            _body = new VisualElement();
            _body.AddToClassList("aic-body");
            content.Add(_body);

            _listHost = new VisualElement();
            _listHost.AddToClassList("aic-list-host");
            _listHost.Add(BuildList());
            _listHost.Add(_emptyList);
            _body.Add(_listHost);

            _splitter = new VisualElement { tooltip = "Drag to resize · double-click to hide details" };
            _splitter.AddToClassList("aic-splitter");
            _splitter.AddManipulator(new SplitterDragger(this));
            _splitter.RegisterCallback<MouseDownEvent>(e =>
            {
                if (e.clickCount == 2) SetDetailsOpen(!User.detailsOpen);
            });
            _body.Add(_splitter);
            _body.Add(BuildDetailsPane());

            root.Add(BuildStatusBar());
            root.RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
            root.RegisterCallback<GeometryChangedEvent>(_ => ApplyResponsive());

            ConsoleStore.Changed += OnStoreChanged;
            ConsoleStore.Cleared += MarkDirty;
            ConsoleProjectSettings.Changed += MarkDirty;
            AICommands.Changed += MarkDirty;
            AgentBoardService.Changed += MarkDirty;
            AgentSetup.Changed += OnAgentFilesChanged;
            OnAgentFilesChanged();
            root.schedule.Execute(Tick).Every(100);

            ApplyTextSize();
            ShowDetails(null);
            Rebuild();
        }

        private void OnDisable()
        {
            ConsoleStore.Changed -= OnStoreChanged;
            ConsoleStore.Cleared -= MarkDirty;
            ConsoleProjectSettings.Changed -= MarkDirty;
            AICommands.Changed -= MarkDirty;
            AgentBoardService.Changed -= MarkDirty;
            AgentSetup.Changed -= OnAgentFilesChanged;
        }

        /// <summary>The view changed (filter, sort, settings…): rebuild on the next tick.</summary>
        private void MarkDirty() => _dirty = true;

        /// <summary>Logs arrived or the store changed: refreshed on a later tick, cheaply when possible.</summary>
        private void OnStoreChanged() => _storeDirty = true;

        private void OnBecameVisible() => _visible = true;

        private void OnBecameInvisible() => _visible = false;

        private void Tick()
        {
            if (_dirty)
            {
                Rebuild();
                return;
            }

            if (!_visible) return; // catch up when the tab is shown again
            double now = EditorApplication.timeSinceStartup;
            if (now - _lastQueue >= QueueInterval) UpdateQueue();

            if (_storeDirty && now - _lastStoreRefresh >= StreamInterval)
            {
                if (TryAppendNew())
                {
                    _storeDirty = false;
                    _lastStoreRefresh = now;
                }
                else if (now - _lastFullRebuild >= FullRebuildInterval)
                {
                    Rebuild();
                }
            }

            if (_chipCountsStale && now - _lastChipCounts >= ChipCountInterval) UpdateChipCounts();
            if (_timelineStale && now - _lastTimeline >= TimelineInterval) UpdateTimeline();
        }

        private const double QueueInterval = 1.0;

        private void UpdateQueue()
        {
            _lastQueue = EditorApplication.timeSinceStartup;
            bool on = User.showQueue && AIBridge.Enabled;
            _queue.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (on) _queue.Refresh();
        }

        private static void LoadAssets()
        {
            if (s_ErrorIcon == null) s_ErrorIcon = EditorGUIUtility.FindTexture("console.erroricon.sml");
            if (s_WarnIcon == null) s_WarnIcon = EditorGUIUtility.FindTexture("console.warnicon.sml");
            if (s_InfoIcon == null) s_InfoIcon = EditorGUIUtility.FindTexture("console.infoicon.sml");
            if (s_WindowIcon == null) s_WindowIcon = EditorGUIUtility.FindTexture("UnityEditor.ConsoleWindow");

            if (!s_MonoFontLoaded)
            {
                s_MonoFontLoaded = true;
                // The Editor's own font. One created here would outlive every domain reload, with its texture and material.
                var font = EditorGUIUtility.Load(MonoFontPath) as Font;
                if (font != null)
                {
                    s_MonoFont = FontDefinition.FromFont(font);
                    s_HasMonoFont = true;
                }
            }
        }

        private static StyleSheet LoadStyleSheet()
        {
            string path = AssetDatabase.GUIDToAssetPath(StyleSheetGuid);
            var sheet = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<StyleSheet>(path);
            if (sheet != null) return sheet;

            // Fallback for copies whose .meta GUIDs were regenerated.
            foreach (var guid in AssetDatabase.FindAssets("AIConsole t:StyleSheet"))
            {
                path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith("/Console/AIConsole.uss", StringComparison.Ordinal))
                    return AssetDatabase.LoadAssetAtPath<StyleSheet>(path);
            }

            return null;
        }

        // ---------- Toolbar ----------
        private VisualElement BuildToolbar()
        {
            var bar = _toolbar = new Toolbar();
            bar.AddToClassList("aic-toolbar");

            var clear = new ToolbarButton(() => ConsoleCapture.ClearAll("cleared by user"))
                {
                    text = "Clear",
                    tooltip = "Clear logs and compile warnings (compile errors stay until fixed, like Unity).\n" +
                              "AI files keep the history."
                };
            clear.AddToClassList("aic-toolbar__fixed");
            bar.Add(clear);

            var collapse = MakeToggle("Collapse", User.collapse, "Group repeats of the same log (shows ×count)", SetCollapse);
            collapse.AddToClassList("aic-toolbar__fixed");
            bar.Add(collapse);
            _collapseToggle = collapse;

            // Everything else (follow, pause, sort, panels, display, AI) lives in the side bar.
            var spacer = _searchSlot = new VisualElement();
            spacer.AddToClassList("aic-toolbar__spacer");
            bar.Add(spacer);

            _search = new ToolbarSearchField { tooltip = SearchHelp };
            _search.AddToClassList("aic-search");
            _search.SetValueWithoutNotify(User.search);
            _search.RegisterValueChangedCallback(e =>
            {
                User.search = e.newValue;
                _query = new SearchQuery(e.newValue);
                MarkDirty();
                SaveUser();
            });
            bar.Add(_search);

            _logToggle = MakeTypeToggle(s_InfoIcon, User.showLog, "Show logs", v => User.showLog = v);
            _warnToggle = MakeTypeToggle(s_WarnIcon, User.showWarning, "Show warnings", v => User.showWarning = v);
            _errorToggle = MakeTypeToggle(s_ErrorIcon, User.showError, "Show errors, exceptions and compile errors", v => User.showError = v);
            bar.Add(_logToggle);
            bar.Add(_warnToggle);
            bar.Add(_errorToggle);
            return bar;
        }

        private static ToolbarToggle MakeToggle(string text, bool value, string tooltip, Action<bool> onChange)
        {
            var t = new ToolbarToggle { text = text, tooltip = tooltip };
            t.SetValueWithoutNotify(value);
            t.RegisterValueChangedCallback(e => onChange(e.newValue));
            return t;
        }

        private ToolbarToggle MakeTypeToggle(Texture2D icon, bool value, string tooltip, Action<bool> set)
        {
            var t = new ToolbarToggle { tooltip = tooltip, text = "0" };
            t.AddToClassList("aic-type-toggle");
            if (icon != null)
            {
                var img = new Image { image = icon };
                img.AddToClassList("aic-type-toggle__icon");
                t.Insert(0, img);
            }

            t.SetValueWithoutNotify(value);
            t.RegisterValueChangedCallback(e =>
            {
                set(e.newValue);
                SaveUser();
                MarkDirty();
            });
            return t;
        }

        private ToolbarToggle _collapseToggle;

        private void SetCollapse(bool v)
        {
            User.collapse = v;
            _collapseToggle?.SetValueWithoutNotify(v);
            SaveUser();
            MarkDirty();
        }

        private void SetFollow(bool v)
        {
            User.follow = v;
            SaveUser();
            if (v) ScrollToNewest();
        }

        private void SetErrorPause(bool v)
        {
            User.pauseOnError = v;
            SaveUser();
        }

        // ---------- Side bar ----------
        // Slim icon strip (like Rider / VS Code): one click per option, no dropdowns. Toggles show an
        // accent state; Sort and Dock cycle (Shift+click = back); tooltips name the current state.
        // The chevron hides the strip; state is remembered per user.
        private VisualElement _rail;
        private Label _railToggle;

        private static readonly string[] SortModes = { "time", "newest", "severity", "count", "system", "message" };

        /// <summary>A side-strip button whose icon, label, tooltip and lit state are recomputed on every refresh.</summary>
        private sealed class RailItem
        {
            public VisualElement Root;
            public Image Icon;
            public Label Fallback, Name, Badge;
            public Func<bool> IsOn;
            public Func<string> IconName, Label, Tip, BadgeText;
        }

        private readonly List<RailItem> _railItemsList = new List<RailItem>();
        private VisualElement _railGroups;
        private Image _railToggleIcon;

        private VisualElement BuildRail()
        {
            _rail = new VisualElement();
            _rail.AddToClassList("aic-rail");

            // Header chevron: icons + names <-> icons only. When hidden, the whole thin strip restores it.
            _railToggle = new Label();
            _railToggle.AddToClassList("aic-rail__toggle");
            _railToggleIcon = new Image();
            _railToggleIcon.AddToClassList("aic-rail__toggle-icon");
            _railToggle.Add(_railToggleIcon);
            _railToggle.AddManipulator(new Clickable(() =>
                SetRailMode(User.railMode == RailMode.Expanded ? RailMode.Compact : RailMode.Expanded)));
            _rail.Add(_railToggle);

            _railGroups = new VisualElement();
            _railGroups.AddToClassList("aic-rail__groups");
            _rail.Add(_railGroups);

            // View
            RailToggle("Profiler.LastFrame|Animation.LastKey|scrolldown|forward", "Follow",
                () => "Follow — keep the newest log in view", () => User.follow, () => SetFollow(!User.follow));
            RailToggle("PauseButton", "Error Pause", () => "Error Pause — pause Play Mode on the first error",
                () => User.pauseOnError, () => SetErrorPause(!User.pauseOnError));
            RailToggle("TreeEditor.Trash", "Clear on Play", () => "Clear on Play — clear the console when entering Play Mode",
                () => User.clearOnPlay, () =>
                {
                    User.clearOnPlay = !User.clearOnPlay;
                    SaveUser();
                });
            RailSeparator();

            // Order (cycles; Shift+click goes back)
            RailCycle(() => "AlphabeticalSorting", () => "Sort: " + SortLabel(User.sortMode),
                () => $"Sort: {SortLabel(User.sortMode)}\nClick for next · Shift+click for previous",
                () => SortLabel(User.sortMode).Substring(0, 1),
                back => SetSort(Cycle(SortModes, User.sortMode, back)));
            RailSeparator();

            // Panels
            RailToggle("Profiler.UIDetails|align_horizontally_right|UnityEditor.InspectorWindow", "Details",
                () => "Details pane", () => User.detailsOpen, () => SetDetailsOpen(!User.detailsOpen));
            RailToggle("FilterByType", "Tags", () => "Tags bar — filter by one or more tags, edit tag colours",
                () => User.systemsOpen, () =>
                {
                    User.systemsOpen = !User.systemsOpen;
                    SaveUser();
                    _systemsSignature = "";
                    MarkDirty();
                });
            RailToggle("d_Profiler.NetworkOperations|Profiler.NetworkOperations", "Who Is Next", () => "Who is using Unity: who works now, who is next, how the last tests ended",
                () => User.showQueue, () =>
                {
                    User.showQueue = !User.showQueue;
                    SaveUser();
                    UpdateQueue();
                });
            RailToggle("UnityEditor.ProfilerWindow", "Timeline", () => "Timeline", () => User.showTimeline, () =>
            {
                User.showTimeline = !User.showTimeline;
                SaveUser();
                MarkDirty();
            });
            RailCycle(() => User.detailsDock == DetailsDock.Bottom ? "align_vertically_bottom"
                    : User.detailsDock == DetailsDock.Right ? "align_horizontally_right" : "GridLayoutGroup Icon",
                () => "Dock: " + User.detailsDock,
                () => $"Dock details: {User.detailsDock}" +
                      (User.detailsDock == DetailsDock.Auto ? " (right on wide windows, bottom otherwise)" : "") +
                      "\nClick for next · Shift+click for previous",
                () => null,
                back =>
                {
                    var docks = new[] { DetailsDock.Auto, DetailsDock.Bottom, DetailsDock.Right };
                    int i = Array.IndexOf(docks, User.detailsDock);
                    SetDock(docks[(i + (back ? docks.Length - 1 : 1)) % docks.Length]);
                });
            RailSeparator();

            // Display
            RailAction("Toolbar Minus|ol_minus", () => "Smaller Text",
                () => "Smaller text (Ctrl/Cmd + minus)", () => SetTextSize(User.textSize - 1));
            RailAction("Toolbar Plus|ol_plus", () => "Larger Text  " + TextSizePx + "px",
                () => $"Larger text (Ctrl/Cmd + =) · now {TextSizePx}px · Ctrl/Cmd + 0 resets",
                () => SetTextSize(User.textSize + 1));
            RailToggle("VerticalLayoutGroup Icon", "Roomy Rows", () => "Roomy rows", () => User.density == RowDensity.Comfortable,
                () => SetDensity(User.density == RowDensity.Compact ? RowDensity.Comfortable : RowDensity.Compact));
            RailToggle("UnityEditor.DebugInspectorWindow", "Engine Frames",
                () => "Engine frames — show Unity / System frames in stack traces", () => User.showEngineFrames, () =>
                {
                    User.showEngineFrames = !User.showEngineFrames;
                    SaveUser();
                    RefreshDetails(true);
                });
            RailSeparator();

            // AI
            RailAction("SaveAs|TextAsset Icon|UnityEditor.ConsoleWindow", () => "Copy Issues",
                () => "Copy issues for AI — the errors.md digest, ready to paste",
                () => EditorGUIUtility.systemCopyBuffer = IssuesDigest());
            RailAction("FolderOpened Icon", () => "AI Folder", () => "Open the AI files folder (Logs/AIConsole)", AIBridge.Reveal);

            // Bottom-pinned
            var spacer = new VisualElement();
            spacer.AddToClassList("aic-rail__spacer");
            _railGroups.Add(spacer);
            RailAction("Settings", () => "Settings", () => "Settings — Project Settings → Utility Tools → AI Console",
                () => SettingsService.OpenProjectSettings(SettingsPath));
            RailAction("_Help", () => "About " + UtilityToolsInfo.PackageVersion,
                () => $"About — Utility Tools {UtilityToolsInfo.PackageVersion}, feature versions",
                () => SettingsService.OpenProjectSettings("Project/Utility Tools"));
            RailAction("tab_prev|scrollleft", () => "Hide Strip", () => "Hide the side strip (click the thin edge to bring it back)",
                () => SetRailMode(RailMode.Hidden));

            // Hidden mode: the strip is a thin edge; clicking anywhere on it brings it back.
            _rail.RegisterCallback<ClickEvent>(e =>
            {
                if (User.railMode != RailMode.Hidden) return;
                SetRailMode(RailMode.Expanded);
                e.StopPropagation();
            });

            UpdateRail();
            return _rail;
        }

        private void SetRailMode(RailMode mode)
        {
            User.railMode = mode;
            SaveUser();
            UpdateRail();
        }

        private static string Cycle(string[] values, string current, bool back)
        {
            int i = Array.IndexOf(values, current);
            if (i < 0) i = 0;
            return values[(i + (back ? values.Length - 1 : 1)) % values.Length];
        }

        private void RailSeparator()
        {
            var s = new VisualElement();
            s.AddToClassList("aic-rail__sep");
            _railGroups.Add(s);
        }

        private void RailToggle(string icon, string label, Func<string> tip, Func<bool> isOn, Action onClick) =>
            AddRailItem(() => icon, () => label, tip, isOn, null, _ => onClick());

        private void RailCycle(Func<string> icon, Func<string> label, Func<string> tip, Func<string> badge, Action<bool> onClick) =>
            AddRailItem(icon, label, tip, null, badge, onClick);

        private void RailAction(string icon, Func<string> label, Func<string> tip, Action onClick) =>
            AddRailItem(() => icon, label, tip, null, null, _ => onClick());

        private void AddRailItem(Func<string> icon, Func<string> label, Func<string> tip, Func<bool> isOn,
            Func<string> badge, Action<bool> onClick)
        {
            var item = new RailItem
            {
                Root = new VisualElement(), IconName = icon, Label = label, Tip = tip, IsOn = isOn, BadgeText = badge
            };
            item.Root.AddToClassList("aic-rail__btn");

            // Accent marker on the strip's outer edge, shown only when the option is on.
            var marker = new VisualElement { pickingMode = PickingMode.Ignore };
            marker.AddToClassList("aic-rail__marker");
            item.Root.Add(marker);

            var iconBox = new VisualElement();
            iconBox.AddToClassList("aic-rail__iconbox");
            item.Root.Add(iconBox);

            item.Icon = new Image();
            item.Icon.AddToClassList("aic-rail__icon");
            iconBox.Add(item.Icon);

            string text = label();
            item.Fallback = new Label(text.Length > 2 ? text.Substring(0, 2) : text);
            item.Fallback.AddToClassList("aic-rail__fallback");
            iconBox.Add(item.Fallback);

            item.Badge = new Label();
            item.Badge.AddToClassList("aic-rail__badge");
            iconBox.Add(item.Badge);

            // Shown in Expanded mode only (see USS).
            item.Name = new Label(text);
            item.Name.AddToClassList("aic-rail__name");
            item.Root.Add(item.Name);

            item.Root.RegisterCallback<ClickEvent>(e =>
            {
                onClick(e.shiftKey);
                UpdateRail();
                e.StopPropagation();
            });

            _railItemsList.Add(item);
            _railGroups.Add(item.Root);
        }

        private static readonly Dictionary<string, Texture2D> s_IconCache = new Dictionary<string, Texture2D>();

        /// <summary>
        /// Editor icon for the current skin ("d_" variant in dark). <paramref name="names"/> may list
        /// fallbacks separated by '|' — not every built-in icon is reachable through FindTexture.
        /// Returns null when none load (the button then shows its text fallback).
        /// </summary>
        private static Texture2D EditorIcon(string names)
        {
            if (string.IsNullOrEmpty(names)) return null;
            if (s_IconCache.TryGetValue(names, out var cached)) return cached;

            Texture2D tex = null;
            foreach (var name in names.Split('|'))
            {
                string dark = "d_" + name;
                tex = EditorGUIUtility.isProSkin
                    ? EditorGUIUtility.FindTexture(dark) ?? EditorGUIUtility.FindTexture(name)
                    : EditorGUIUtility.FindTexture(name) ?? EditorGUIUtility.FindTexture(dark);
                if (tex != null) break;
            }

            s_IconCache[names] = tex;
            return tex;
        }

        private void UpdateRail()
        {
            if (_rail == null) return;
            var mode = User.railMode;
            _rail.EnableInClassList("aic-rail--expanded", mode == RailMode.Expanded);
            _rail.EnableInClassList("aic-rail--compact", mode == RailMode.Compact);
            _rail.EnableInClassList("aic-rail--hidden", mode == RailMode.Hidden);

            bool expanded = mode == RailMode.Expanded;
            _railToggleIcon.image = EditorIcon(expanded ? "tab_prev" : "tab_next");
            _railToggle.text = _railToggleIcon.image == null ? (expanded ? "‹" : "›") : "";
            _railToggle.tooltip = mode == RailMode.Hidden ? "Show the side strip"
                : expanded ? "Icons only" : "Show names";
            _rail.tooltip = mode == RailMode.Hidden ? "Show the side strip" : null;

            foreach (var item in _railItemsList)
            {
                var tex = EditorIcon(item.IconName());
                item.Icon.image = tex;
                item.Icon.EnableInClassList("aic-hidden", tex == null);
                item.Fallback.EnableInClassList("aic-hidden", tex != null);
                item.Name.text = item.Label();
                item.Root.tooltip = item.Tip();
                item.Root.EnableInClassList("aic-rail__btn--on", item.IsOn != null && item.IsOn());

                string badge = item.BadgeText?.Invoke();
                item.Badge.text = badge ?? "";
                item.Badge.EnableInClassList("aic-hidden", string.IsNullOrEmpty(badge) || expanded);
            }
        }

        /// <summary>Only the counts on the side strip (cheap; runs as logs stream in).</summary>
        private void UpdateRailBadges()
        {
            if (_rail == null) return;
            bool expanded = User.railMode == RailMode.Expanded;
            foreach (var item in _railItemsList)
            {
                if (item.BadgeText == null) continue;
                string badge = item.BadgeText();
                item.Badge.text = badge ?? "";
                item.Badge.EnableInClassList("aic-hidden", string.IsNullOrEmpty(badge) || expanded);
            }
        }

        // ---------- Text size ----------
        // Six steps; each maps to a root class (aic--fs-N) whose USS variables size text, rows, chips and the strip.
        private static readonly int[] TextSizes = { 11, 12, 13, 14, 16, 18 };
        private static readonly float[] RowHeights = { 22, 24, 26, 28, 32, 36 };
        private const int DefaultTextSize = 2;

        private int TextSizePx => TextSizes[Mathf.Clamp(User.textSize, 0, TextSizes.Length - 1)];

        private void SetTextSize(int step)
        {
            User.textSize = Mathf.Clamp(step, 0, TextSizes.Length - 1);
            SaveUser();
            ApplyTextSize();
        }

        private void ApplyTextSize()
        {
            var root = rootVisualElement;
            for (int i = 0; i < TextSizes.Length; i++) root.EnableInClassList("aic--fs-" + i, i == User.textSize);
            if (_list != null)
            {
                _tagColumnWidth = TagColumnWidth();
                _list.fixedItemHeight = RowHeight;
                _list.RefreshItems();
            }

            RefreshDetails(true);
            UpdateRail();
        }

        private static DropdownMenuAction.Status Check(bool on) =>
            on ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal;

        public void AddItemsToMenu(GenericMenu menu)
        {
            menu.AddItem(new GUIContent("Open AI Files Folder"), false, AIBridge.Reveal);
            menu.AddItem(new GUIContent("Copy Issues for AI"), false, () => EditorGUIUtility.systemCopyBuffer = IssuesDigest());
            menu.AddItem(new GUIContent("AI Console Settings…"), false, () => SettingsService.OpenProjectSettings(SettingsPath));
        }

        private static string IssuesDigest()
        {
            var s = ConsoleProjectSettings.instance;
            return AIFormat.IssuesDigest(Mathf.Max(1, s.aiTopGroups), Mathf.Clamp(s.aiUserFrames, 1, 10));
        }

        private static string SortLabel(string mode)
        {
            switch (mode)
            {
                case "newest": return "Newest first";
                case "severity": return "Severity";
                case "count": return "Count";
                case "system": return "System";
                case "message": return "Message";
                default: return "Time";
            }
        }

        private void SetSort(string mode)
        {
            User.sortMode = mode;
            SaveUser();
            MarkDirty();
        }

        private void SetDensity(RowDensity density)
        {
            User.density = density;
            SaveUser();
            _list.fixedItemHeight = RowHeight;
            _list.RefreshItems();
        }

        private static void SaveUser() => User.SaveQuiet();

        // ---------- Banner ----------
        private VisualElement BuildBanner()
        {
            _banner = new VisualElement();
            _banner.AddToClassList("aic-banner");
            _bannerTitle = new Label();
            _bannerTitle.AddToClassList("aic-banner__title");
            _bannerText = new Label();
            _bannerText.AddToClassList("aic-banner__text");
            _banner.Add(_bannerTitle);
            _banner.Add(_bannerText);
            _banner.AddManipulator(new Clickable(() =>
            {
                foreach (var c in ConsoleStore.CompileIssues)
                {
                    if (c.kind != EntryKind.CompileError) continue;
                    SelectEntry(c);
                    return;
                }
            }));
            _banner.style.display = DisplayStyle.None;
            return _banner;
        }

        private void UpdateBanner()
        {
            int compileErrors = ConsoleStore.CompileErrorCount;
            bool compiling = ConsoleStore.Compile == ConsoleStore.CompileState.Compiling;
            _banner.EnableInClassList("aic-banner--busy", compiling);
            _banner.EnableInClassList("aic-banner--error", !compiling && compileErrors > 0);

            if (compiling)
            {
                _bannerTitle.text = "Compiling scripts…";
                _bannerText.text = "";
            }
            else if (compileErrors > 0)
            {
                _bannerTitle.text = compileErrors == 1 ? "1 compile error" : compileErrors + " compile errors";
                foreach (var c in ConsoleStore.CompileIssues)
                {
                    if (c.kind != EntryKind.CompileError) continue;
                    _bannerText.text = c.FirstLine;
                    break;
                }
            }

            _banner.style.display = compiling || compileErrors > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // ---------- AI agent card: requests from the agent, first-run setup ----------
        private VisualElement BuildAgentCard()
        {
            _agentCard = new VisualElement();
            _agentCard.AddToClassList("aic-agent");

            var head = new VisualElement();
            head.AddToClassList("aic-agent__head");
            var badge = new Label("AI");
            badge.AddToClassList("aic-agent__badge");
            _agentTitle = new Label();
            _agentTitle.AddToClassList("aic-agent__title");
            head.Add(badge);
            head.Add(_agentTitle);
            _agentCard.Add(head);

            _agentText = new Label { enableRichText = false };
            _agentText.AddToClassList("aic-agent__text");
            _agentCard.Add(_agentText);

            var actions = new VisualElement();
            actions.AddToClassList("aic-agent__actions");
            _agentNote = new TextField { tooltip = "Optional note for the agent, e.g. what you saw. Enter = Done." };
            _agentNote.AddToClassList("aic-agent__note");
#if UNITY_2023_1_OR_NEWER
            _agentNote.textEdition.placeholder = "Note for the agent (optional)";
            _agentNote.textEdition.hidePlaceholderOnFocus = true;
#endif
            _agentNote.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode != KeyCode.Return && e.keyCode != KeyCode.KeypadEnter) return;
                AnswerAsk(true);
                e.StopPropagation();
            });
            _agentPrimary = new Button(() => OnAgentAction(0));
            _agentPrimary.AddToClassList("aic-agent__primary");
            _agentSecondary = new Button(() => OnAgentAction(1));
            _agentTertiary = new Button(() => OnAgentAction(2));
            _agentTertiary.AddToClassList("aic-agent__quiet");
            actions.Add(_agentNote);
            actions.Add(_agentPrimary);
            actions.Add(_agentSecondary);
            actions.Add(_agentTertiary);
            _agentCard.Add(actions);

            _agentCard.style.display = DisplayStyle.None;
            return _agentCard;
        }

        private void OnAgentFilesChanged()
        {
            _agentSetupNeeded = AIBridge.Enabled && !User.agentSetupDismissed && !AgentSetup.AnyInstalled();
            _dirty = true;
        }

        private void UpdateAgentCard()
        {
            if (_agentCard == null) return;

            if (AICommands.TryGetPendingAsk(out var ask))
            {
                if (!_agentAsking) _agentNote.SetValueWithoutNotify("");
                _agentAsking = true;
                _agentCard.AddToClassList("aic-agent--ask");
                _agentTitle.text = "Your AI agent asks";
                _agentText.text = ask.Text;
                _agentNote.style.display = DisplayStyle.Flex;
                _agentPrimary.text = "Done";
                _agentPrimary.tooltip = "Tell the agent you did it. Logs written since the request are reported with your answer.";
                _agentSecondary.text = "Can't do it";
                _agentSecondary.tooltip = "Tell the agent you could not do it (add a note why).";
                _agentTertiary.style.display = DisplayStyle.None;
                _agentCard.style.display = DisplayStyle.Flex;
                return;
            }

            _agentAsking = false;
            _agentCard.RemoveFromClassList("aic-agent--ask");
            if (_agentSetupNeeded)
            {
                _agentTitle.text = "Let AI agents use this console";
                _agentText.text =
                    "Adds a short section to " + string.Join(" and ", AgentSetup.DefaultTargetPaths()) +
                    " so AI agents (Claude Code, Codex, Cursor…) read Unity's errors and compile state, and can compile, " +
                    "enter Play Mode or ask you for help, without being told each time. Only text between Utility Tools markers is changed.";
                _agentNote.style.display = DisplayStyle.None;
                _agentPrimary.text = "Set up";
                _agentPrimary.tooltip = "Write the section now. Project Settings › Utility Tools › AI Console lists every agent file.";
                _agentSecondary.text = "Settings…";
                _agentSecondary.tooltip = "Choose agent files in Project Settings.";
                _agentTertiary.text = "Not now";
                _agentTertiary.tooltip = "Hide this. Set up later from Project Settings › Utility Tools › AI Console.";
                _agentTertiary.style.display = DisplayStyle.Flex;
                _agentCard.style.display = DisplayStyle.Flex;
                return;
            }

            _agentCard.style.display = DisplayStyle.None;
        }

        private void OnAgentAction(int button)
        {
            if (_agentAsking)
            {
                if (button == 0) AnswerAsk(true);
                else if (button == 1) AnswerAsk(false);
                return;
            }

            switch (button)
            {
                case 0:
                    var written = AgentSetup.InstallDefault();
                    if (written.Count > 0) ShowNotification(new GUIContent("AI section added to " + string.Join(", ", written)), 3);
                    break;
                case 1:
                    SettingsService.OpenProjectSettings(ConsoleSettingsProvider.SettingsPath);
                    break;
                case 2:
                    User.agentSetupDismissed = true;
                    SaveUser();
                    break;
            }

            OnAgentFilesChanged();
        }

        private void AnswerAsk(bool done)
        {
            AICommands.Answer(done, _agentNote.value);
            _agentNote.SetValueWithoutNotify("");
            _dirty = true;
        }

        // ---------- Tags bar ----------
        // Every log can carry several tags (its ULog system + [UI][Boss] prefixes + Tagged(...)).
        // Tags and their colours are defined in code (LogTag); chips filter by one or more tags (Any / All).
        private VisualElement _tagsRow;
        private Label _tagsTitle, _matchAny, _matchAll, _tagsClear;

        private VisualElement BuildSystems()
        {
            _systems = new VisualElement();
            _systems.AddToClassList("aic-tags");

            _tagsRow = new VisualElement();
            _tagsRow.AddToClassList("aic-systems");
            _systems.Add(_tagsRow);

            _systemsArrow = MakeArrow("Show or hide the tags bar", () =>
            {
                User.systemsOpen = !User.systemsOpen;
                SaveUser();
                _systemsSignature = "";
                MarkDirty();
            });
            _tagsRow.Add(_systemsArrow);

            _tagsTitle = new Label("TAGS");
            _tagsTitle.AddToClassList("aic-tags__title");
            _tagsRow.Add(_tagsTitle);

            _systemsChips = new VisualElement();
            _systemsChips.AddToClassList("aic-systems__chips");
            _tagsRow.Add(_systemsChips);

            var controls = new VisualElement();
            controls.AddToClassList("aic-tags__controls");
            _tagsRow.Add(controls);

            // Any / All segmented switch: how several selected tags combine.
            var seg = new VisualElement { tooltip = "With several tags selected: show logs that have ANY of them, or ALL of them" };
            seg.AddToClassList("aic-seg");
            _matchAny = SegButton(seg, "Any", () => SetMatchAll(false));
            _matchAll = SegButton(seg, "All", () => SetMatchAll(true));
            controls.Add(seg);

            _tagsClear = new Label("Clear") { tooltip = "Show all tags again" };
            _tagsClear.AddToClassList("aic-link");
            _tagsClear.AddManipulator(new Clickable(() =>
            {
                _systemFilter.Clear();
                SaveTagFilter();
            }));
            controls.Add(_tagsClear);
            return _systems;
        }

        private static Label SegButton(VisualElement parent, string text, Action onClick)
        {
            var b = new Label(text);
            b.AddToClassList("aic-seg__btn");
            b.AddManipulator(new Clickable(onClick));
            parent.Add(b);
            return b;
        }

        private void SetMatchAll(bool all)
        {
            User.tagMatchAll = all;
            SaveUser();
            _systemsSignature = "";
            MarkDirty();
        }

        private void SaveTagFilter()
        {
            User.tagFilter = new List<string>(_systemFilter);
            SaveUser();
            _systemsSignature = "";
            MarkDirty();
        }

        /// <summary>Clickable ▾/▸ label used as the header of collapsible panels.</summary>
        private static Label MakeArrow(string tooltip, Action onClick)
        {
            var arrow = new Label("▾") { tooltip = tooltip };
            arrow.AddToClassList("aic-arrow");
            arrow.AddManipulator(new Clickable(onClick));
            return arrow;
        }

        /// <summary>Tags with logs, tags defined in code (even unused), switched-off systems, selected tags.</summary>
        private List<string> TagNames()
        {
            var names = new List<string>(_systemCounts.Keys);
            var seen = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
            foreach (var t in LogTag.All)
                if (seen.Add(t.Name)) names.Add(t.Name);
            foreach (var ch in LogChannel.All)
                if (ch != ULog.Default && !ch.Enabled && seen.Add(ch.Name)) names.Add(ch.Name);
            foreach (var t in _systemFilter)
                if (seen.Add(t)) names.Add(t); // keep selected chips visible even with no logs yet
            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names;
        }

        private void UpdateSystems()
        {
            var names = TagNames();

            // Rebuild chips only when names, colours, switches or selection changed. Counts change with every
            // log; they are updated in place (UpdateChipCounts) — rebuilding ~40 chips on each log made Unity
            // lay the window out again and again.
            var sig = new System.Text.StringBuilder();
            foreach (var n in names)
                sig.Append(n).Append(_systemFilter.Contains(n) ? '*' : '-')
                    .Append(IsChannelOff(n) ? 'x' : 'o').Append(ChannelConfig.ColorFor(n)).Append('|');

            sig.Append(User.systemsOpen).Append(User.tagMatchAll);
            string signature = sig.ToString();
            _systems.style.display = DisplayStyle.Flex;
            if (signature == _systemsSignature)
            {
                UpdateChipCounts();
                return;
            }

            _systemsSignature = signature;

            bool open = User.systemsOpen;
            _systems.EnableInClassList("aic-panel--collapsed", !open);
            _systemsArrow.text = open ? "▾" : $"▸  Tags ({names.Count}" +
                                         (_systemFilter.Count > 0 ? $", {_systemFilter.Count} selected)" : ")");
            _tagsTitle.EnableInClassList("aic-hidden", !open);

            bool several = _systemFilter.Count > 1;
            _matchAny.parent.EnableInClassList("aic-hidden", !open || !several);
            _matchAny.EnableInClassList("aic-seg__btn--on", !User.tagMatchAll);
            _matchAll.EnableInClassList("aic-seg__btn--on", User.tagMatchAll);
            _tagsClear.EnableInClassList("aic-hidden", !open || _systemFilter.Count == 0);

            _systemsChips.Clear();
            _chipViews.Clear();
            if (!open) return;
            if (names.Count == 0)
            {
                var hint = new Label("No tags yet. Define them once in code — public static readonly LogTag UI = new LogTag(\"UI\", \"#4FC3F7\"); — " +
                                     "and log with $\"{Tags.UI} Opened\" or Log.Tagged(Tags.UI).Info(…).");
                hint.AddToClassList("aic-tags__hint");
                _systemsChips.Add(hint);
                return;
            }

            foreach (var n in names) _systemsChips.Add(MakeChip(n));
            UpdateChipCounts();
        }

        /// <summary>A chip in the tags bar; its counts change in place.</summary>
        private sealed class ChipView
        {
            public VisualElement Root;
            public Label Count, Errors;
            public string TipHead, TipTail;
            public int ShownCount = -1, ShownErrors = -1;
        }

        private readonly Dictionary<string, ChipView> _chipViews = new Dictionary<string, ChipView>(StringComparer.Ordinal);

        /// <summary>Writes the current log and error counts into the chips (only those that changed).</summary>
        private void UpdateChipCounts()
        {
            _chipCountsStale = false;
            _lastChipCounts = EditorApplication.timeSinceStartup;
            foreach (var kv in _chipViews)
            {
                var v = kv.Value;
                _systemCounts.TryGetValue(kv.Key, out int count);
                _systemErrors.TryGetValue(kv.Key, out int errors);
                if (count == v.ShownCount && errors == v.ShownErrors) continue;
                v.ShownCount = count;
                v.ShownErrors = errors;

                v.Count.text = count.ToString(CultureInfo.InvariantCulture);
                v.Errors.text = errors.ToString(CultureInfo.InvariantCulture);
                v.Errors.EnableInClassList("aic-hidden", errors == 0);
                v.Root.EnableInClassList("aic-tagchip--empty", count == 0);
                v.Root.tooltip = v.TipHead + $"\n{count} log(s)" + (errors > 0 ? $", {errors} error(s)" : "") + v.TipTail;
            }
        }

        /// <summary>A tag chip in the same style as the tags on log rows: the tag's colour, click to filter.</summary>
        private VisualElement MakeChip(string tag)
        {
            bool off = IsChannelOff(tag);
            bool selected = _systemFilter.Contains(tag);
            var color = ParseColor(ChannelConfig.ColorFor(tag));

            var view = new ChipView
            {
                TipHead = off ? tag + " is switched off (only errors are logged)"
                    : selected ? "Click to remove " + tag + " from the filter"
                    : "Click to show " + tag + " logs (click more tags to combine)",
                TipTail = LogTagDiscovery.Declarations.TryGetValue(tag, out var decl) ? "\nDefined in code: " + decl : ""
            };
            var chip = new VisualElement();
            view.Root = chip;
            _chipViews[tag] = view;
            chip.AddToClassList("aic-tagchip");
            chip.EnableInClassList("aic-tagchip--selected", selected);
            chip.EnableInClassList("aic-tagchip--dim", !selected && _systemFilter.Count > 0);
            chip.EnableInClassList("aic-tagchip--off", off);

            Color text = selected ? ReadableOn(color) : color;
            chip.style.backgroundColor = selected ? color : new Color(color.r, color.g, color.b, 0.16f);
            if (selected)
                chip.style.borderTopColor = chip.style.borderBottomColor = chip.style.borderLeftColor =
                    chip.style.borderRightColor = color;

            var label = new Label(tag);
            label.AddToClassList("aic-tagchip__label");
            label.style.color = text;
            chip.Add(label);

            view.Count = new Label();
            view.Count.AddToClassList("aic-tagchip__count");
            view.Count.style.color = new Color(text.r, text.g, text.b, 0.7f);
            chip.Add(view.Count);

            view.Errors = new Label();
            view.Errors.AddToClassList("aic-tagchip__errors");
            chip.Add(view.Errors);

            chip.AddManipulator(new Clickable(() =>
            {
                if (!_systemFilter.Remove(tag)) _systemFilter.Add(tag);
                SaveTagFilter();
            }));
            chip.AddManipulator(new ContextualMenuManipulator(evt =>
            {
                evt.menu.AppendAction("Show only " + tag, _ =>
                {
                    _systemFilter.Clear();
                    _systemFilter.Add(tag);
                    SaveTagFilter();
                });
                evt.menu.AppendAction("Show all tags", _ =>
                {
                    _systemFilter.Clear();
                    SaveTagFilter();
                });
                if (IsChannel(tag))
                {
                    evt.menu.AppendSeparator();
                    var mode = User.GetOverride(tag);
                    evt.menu.AppendAction("Mute for me", _ => SetOverride(tag, ChannelOverride.Off), _ => Check(mode == ChannelOverride.Off));
                    evt.menu.AppendAction("Force on for me", _ => SetOverride(tag, ChannelOverride.On), _ => Check(mode == ChannelOverride.On));
                    evt.menu.AppendAction("Use project setting", _ => SetOverride(tag, ChannelOverride.Default), _ => Check(mode == ChannelOverride.Default));
                }
            }));
            return chip;
        }

        /// <summary>Dark or white text, whichever reads better on <paramref name="background"/>.</summary>
        private static Color ReadableOn(Color background)
        {
            float luminance = 0.2126f * background.r + 0.7152f * background.g + 0.0722f * background.b;
            return luminance > 0.55f ? new Color(0.06f, 0.07f, 0.09f) : Color.white;
        }

        private static bool IsChannel(string name)
        {
            foreach (var ch in LogChannel.All)
                if (ch != ULog.Default && ch.Name == name) return true;
            return false;
        }

        private void SetOverride(string system, ChannelOverride mode)
        {
            User.SetOverride(system, mode);
            User.SaveAndNotify();
            _systemsSignature = "";
            MarkDirty();
        }

        private static bool IsChannelOff(string system)
        {
            foreach (var ch in LogChannel.All)
                if (ch.Name == system) return !ch.Enabled;
            return false;
        }

        // ---------- Timeline ----------
        private VisualElement BuildTimeline()
        {
            _timeline = new VisualElement();
            _timeline.AddToClassList("aic-timeline");

            _timelineArrow = MakeArrow("Show or hide the timeline", () =>
            {
                User.showTimeline = !User.showTimeline;
                SaveUser();
                MarkDirty();
            });
            _timeline.Add(_timelineArrow);

            _timelineBars = new VisualElement();
            _timelineBars.AddToClassList("aic-timeline__bars");
            _timeline.Add(_timelineBars);

            for (int i = 0; i < TimelineBuckets; i++)
            {
                int bucket = i;
                var col = new VisualElement();
                col.AddToClassList("aic-timeline__col");
                foreach (var kind in new[] { "error", "warning", "log" })
                {
                    var bar = new VisualElement();
                    bar.AddToClassList("aic-timeline__bar");
                    bar.AddToClassList("aic-timeline__bar--" + kind);
                    col.Add(bar);
                }

                col.AddManipulator(new Clickable(() => JumpToBucket(bucket)));
                _timelineCols[i] = col;
                _timelineBars.Add(col);
            }

            return _timeline;
        }

        private long _timelineFrom, _timelineStep;

        // Last values written per bucket: bars and tooltips are only touched when their numbers change.
        [NonSerialized] private readonly int[] _timelineShown = new int[TimelineBuckets * 3];
        [NonSerialized] private long _timelineShownFrom = -1, _timelineShownStep = -1;

        private void UpdateTimeline()
        {
            _timelineStale = false;
            _lastTimeline = EditorApplication.timeSinceStartup;
            var entries = ConsoleStore.Entries;
            int logs = 0;
            foreach (var e in entries)
                if (e.kind != EntryKind.Marker && ++logs > 1) break;

            // Only worth showing once there are real logs to plot (markers alone draw nothing).
            bool open = User.showTimeline;
            _timeline.style.display = logs > 1 ? DisplayStyle.Flex : DisplayStyle.None;
            _timeline.EnableInClassList("aic-panel--collapsed", !open);
            _timelineArrow.text = open ? "▾" : "▸  Timeline";
            if (!open || logs <= 1) return;

            long from = entries[0].ticks, to = entries[entries.Count - 1].ticks;
            long span = Math.Max(to - from, TimeSpan.FromSeconds(10).Ticks);
            long step = span / TimelineBuckets + 1;
            _timelineFrom = from;
            _timelineStep = step;

            var err = new int[TimelineBuckets];
            var warn = new int[TimelineBuckets];
            var log = new int[TimelineBuckets];
            foreach (var e in entries)
            {
                if (e.kind == EntryKind.Marker) continue;
                int b = (int)Math.Min(TimelineBuckets - 1, (e.ticks - from) / step);
                if (e.IsError) err[b]++;
                else if (e.IsWarning) warn[b]++;
                else log[b]++;
            }

            int max = 1;
            for (int i = 0; i < TimelineBuckets; i++) max = Math.Max(max, err[i] + warn[i] + log[i]);

            // Bar heights scale with the busiest bucket: when it changes, every bar is redrawn.
            bool all = from != _timelineShownFrom || step != _timelineShownStep || max != _timelineShownMax;
            _timelineShownFrom = from;
            _timelineShownStep = step;
            _timelineShownMax = max;

            for (int i = 0; i < TimelineBuckets; i++)
            {
                int k = i * 3;
                if (!all && _timelineShown[k] == err[i] && _timelineShown[k + 1] == warn[i] && _timelineShown[k + 2] == log[i])
                    continue;
                _timelineShown[k] = err[i];
                _timelineShown[k + 1] = warn[i];
                _timelineShown[k + 2] = log[i];

                var col = _timelineCols[i];
                SetBar(col[0], err[i], max);
                SetBar(col[1], warn[i], max);
                SetBar(col[2], log[i], max);
                _timelineStart[i] = from + step * i;
                var start = new DateTime(_timelineStart[i], DateTimeKind.Utc).ToLocalTime();
                col.tooltip = $"{start:HH:mm:ss}  ·  {err[i]} errors, {warn[i]} warnings, {log[i]} logs";
            }
        }

        [NonSerialized] private int _timelineShownMax = -1;

        private static void SetBar(VisualElement bar, int count, int max)
        {
            // sqrt keeps a single error visible next to thousands of logs
            float h = count == 0 ? 0f : Mathf.Max(2f, 20f * Mathf.Sqrt(count / (float)max));
            bar.style.height = h;
        }

        private void JumpToBucket(int bucket)
        {
            long from = _timelineFrom + _timelineStep * bucket, to = from + _timelineStep;
            ConsoleEntry best = null;
            foreach (var e in _rows)
            {
                if (e.ticks < from || e.ticks >= to) continue;
                if (best == null || (e.IsError && !best.IsError) || (e.IsError == best.IsError && e.id < best.id)) best = e;
            }

            if (best != null) SelectEntry(best);
        }

        // ---------- List ----------
        private sealed class RowView
        {
            public VisualElement Root, Strip, Tags, RuleLeft, RuleRight;
            public Image Icon;
            public Label Time, System, Message, Fields, Location, Badge, Id, MoreTags;
            public Label[] TagChips; // System + 2 more tag chips; the rest is "+n"
            public ConsoleEntry Entry;
        }

        private const int MaxRowTags = 3;

        // Chip font size per text size step (matches --aic-fs-sm in the USS).
        private static readonly int[] ChipFontSizes = { 10, 11, 12, 12, 14, 15 };
        [NonSerialized] private float _tagColumnWidth;

        /// <summary>
        /// Width of the tag column: wide enough for the widest tag set among the rows shown (up to
        /// <see cref="MaxRowTags"/> chips and "+n"), capped so the message keeps most of the row.
        /// </summary>
        private float TagColumnWidth()
        {
            float max = 0;
            foreach (var e in _rows)
                if (e.kind != EntryKind.Marker)
                    max = Mathf.Max(max, RowTagsWidth(e));
            return max;
        }

        /// <summary>Width the tag chips of one row need, capped so the message keeps most of the row.</summary>
        private float RowTagsWidth(ConsoleEntry e)
        {
            if (e.system == null && e.TagCount == 0) return 0;
            float font = ChipFontSizes[Mathf.Clamp(User.textSize, 0, ChipFontSizes.Length - 1)];
            float charW = font * 0.66f;
            const float chip = 12f + 4f; // padding + gap
            float w = 0;
            int shown = 0, total = 0;
            foreach (var t in e.AllTags)
            {
                total++;
                if (shown >= MaxRowTags) continue;
                shown++;
                w += t.Length * charW + chip;
            }

            if (total > shown) w += 3 * charW + 6;
            return w <= 0 ? 0 : Mathf.Ceil(Mathf.Min(w, 300f * font / 12f));
        }

        private VisualElement BuildList()
        {
            _list = new ListView(_rows, RowHeight, MakeRow, BindRow)
            {
                selectionType = SelectionType.Single,
                showAlternatingRowBackgrounds = AlternatingRowBackground.None
            };
            _list.AddToClassList("aic-list");
#if UNITY_2022_2_OR_NEWER
            _list.selectionChanged += OnSelectionChanged;
            _list.itemsChosen += OnItemsChosen;
#else
            _list.onSelectionChange += OnSelectionChanged;
            _list.onItemsChosen += OnItemsChosen;
#endif
            // Overlay shown when nothing matches. It lives in the list host: ListView doesn't accept children.
            _emptyList = new Label("No logs match.\nClear the search or enable more types / systems.");
            _emptyList.AddToClassList("aic-empty");
            _emptyList.AddToClassList("aic-empty--overlay");
            _emptyList.pickingMode = PickingMode.Ignore;
            return _list;
        }

        private VisualElement MakeRow()
        {
            var v = new RowView { Root = new VisualElement() };
            v.Root.AddToClassList("aic-row");
            v.Root.userData = v;

            v.Strip = Add<VisualElement>(v.Root, "aic-row__strip");
            v.Icon = Add<Image>(v.Root, "aic-row__icon");
            v.Time = Add<Label>(v.Root, "aic-row__time");
            // Fixed-width tag column (width set per rebuild) so every message starts at the same x.
            v.Tags = Add<VisualElement>(v.Root, "aic-row__tags");
            v.System = Add<Label>(v.Tags, "aic-row__system");
            v.TagChips = new Label[MaxRowTags];
            v.TagChips[0] = v.System;
            for (int i = 1; i < MaxRowTags; i++) v.TagChips[i] = Add<Label>(v.Tags, "aic-row__system");
            v.MoreTags = Add<Label>(v.Tags, "aic-row__more");
            v.RuleLeft = Add<VisualElement>(v.Root, "aic-row__rule");
            v.Message = Add<Label>(v.Root, "aic-row__msg");
            v.RuleRight = Add<VisualElement>(v.Root, "aic-row__rule");
            v.Fields = Add<Label>(v.Root, "aic-row__fields");
            v.Location = Add<Label>(v.Root, "aic-row__loc"); // compile messages: "File.cs:12" on the right
            v.Badge = Add<Label>(v.Root, "aic-row__badge");
            v.Id = Add<Label>(v.Root, "aic-row__id");
            v.Message.enableRichText = false;
            v.Fields.enableRichText = false;
            if (s_HasMonoFont)
            {
                v.Time.style.unityFontDefinition = s_MonoFont;
                v.Id.style.unityFontDefinition = s_MonoFont;
            }

            v.Root.AddManipulator(new ContextualMenuManipulator(evt => FillRowMenu(evt.menu, v.Entry)));
            return v.Root;
        }

        private static T Add<T>(VisualElement parent, string cls) where T : VisualElement, new()
        {
            var el = new T();
            el.AddToClassList(cls);
            parent.Add(el);
            return el;
        }

        private void BindRow(VisualElement element, int index)
        {
            var v = (RowView)element.userData;
            var e = _rows[index];
            v.Entry = e;

            bool marker = e.kind == EntryKind.Marker;
            v.Root.EnableInClassList("aic-row--error", e.IsError);
            v.Root.EnableInClassList("aic-row--warning", e.IsWarning);
            v.Root.EnableInClassList("aic-row--marker", marker);
            v.Root.EnableInClassList("aic-row--pinned", e.IsCompile);

            v.Tags.EnableInClassList("aic-hidden", marker || _tagColumnWidth <= 0);
            v.Tags.style.width = _tagColumnWidth;
            v.RuleLeft.EnableInClassList("aic-hidden", !marker);
            v.RuleRight.EnableInClassList("aic-hidden", !marker);
            v.Icon.EnableInClassList("aic-hidden", marker);
            v.Icon.image = e.IsError ? s_ErrorIcon : e.IsWarning ? s_WarnIcon : s_InfoIcon;

            string firstTag = null;
            foreach (var t in e.AllTags) { firstTag = t; break; }
            Color stripColor = firstTag != null ? ParseColor(TagColor(e, firstTag))
                : e.IsError ? ParseColor("#ff5f5a") : e.IsWarning ? ParseColor("#f2c14e") : Color.clear;
            v.Strip.style.backgroundColor = marker ? Color.clear : stripColor;

            v.Time.text = new DateTime(e.ticks, DateTimeKind.Utc).ToLocalTime().ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);

            // Tag chips: up to MaxRowTags, then "+n".
            int shown = 0, total = 0;
            if (!marker)
            {
                foreach (var t in e.AllTags)
                {
                    total++;
                    if (shown >= MaxRowTags) continue;
                    var chip = v.TagChips[shown++];
                    var c = ParseColor(TagColor(e, t));
                    chip.text = t;
                    chip.style.color = c;
                    chip.style.backgroundColor = new Color(c.r, c.g, c.b, 0.16f);
                }
            }

            for (int i = 0; i < MaxRowTags; i++) v.TagChips[i].EnableInClassList("aic-hidden", i >= shown);
            v.MoreTags.text = "+" + (total - shown).ToString(CultureInfo.InvariantCulture);
            v.MoreTags.EnableInClassList("aic-hidden", total <= shown);
            bool located = e.IsCompile && e.file != null;
            if (located)
            {
                // Message without its long path prefix; "GA_Menu.cs:33" on the right (full path in the tooltip).
                v.Location.text = Path.GetFileName(e.file) + ":" + e.line.ToString(CultureInfo.InvariantCulture);
                v.Location.tooltip = $"{e.file}:{e.line}:{e.column}";
                v.Message.text = AIFormat.CompilerText(e);
            }
            else
            {
                v.Message.text = e.FirstLine;
            }

            v.Location.EnableInClassList("aic-hidden", !located);

            if (e.FieldCount > 0 && !marker)
            {
                var parts = new string[e.FieldCount];
                for (int i = 0; i < parts.Length; i++) parts[i] = e.fieldKeys[i] + "=" + e.fieldValues[i];
                v.Fields.text = string.Join("  ", parts);
            }

            // Visibility via classes (not inline styles) so the responsive USS rules can still hide them.
            v.Fields.EnableInClassList("aic-hidden", e.FieldCount == 0 || marker);

            int count = User.collapse ? ConsoleStore.GroupOf(e)?.Count ?? 1 : 1;
            v.Badge.text = "×" + count.ToString(CultureInfo.InvariantCulture);
            v.Badge.EnableInClassList("aic-hidden", count <= 1);

            v.Id.text = marker ? "" : "#" + e.id.ToString(CultureInfo.InvariantCulture);
        }

        // ---------- Rebuild ----------
        private void Rebuild()
        {
            _dirty = false;
            if (_list == null) return;

            var u = User;
            _rows.Clear();
            _systemCounts.Clear();
            _systemErrors.Clear();

            // Count every tag of every entry (system + extra tags) for the tag bar.
            var entries = ConsoleStore.Entries;
            foreach (var e in entries) CountTags(e);

            // Compile issues are current state: pinned on top.
            foreach (var c in ConsoleStore.CompileIssues)
                if (Visible(c, u)) _rows.Add(c);
            int pinned = _rows.Count;

            if (u.collapse)
            {
                // One row per fingerprint, represented by its latest occurrence.
                foreach (var g in ConsoleStore.Groups.Values)
                    if (Visible(g.Latest, u)) _rows.Add(g.Latest);
            }
            else
            {
                foreach (var e in ConsoleStore.Entries)
                {
                    if (e.kind == EntryKind.Marker && (_systemFilter.Count > 0 || !_query.IsEmpty)) continue;
                    if (Visible(e, u)) _rows.Add(e);
                }
            }

            SortRows(pinned, u.sortMode);

            _tagColumnWidth = TagColumnWidth();
            _list.fixedItemHeight = RowHeight;
            _list.RefreshItems();
            _emptyList.style.display = _rows.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;

            RestoreSelection();
            if (u.follow) ScrollToNewest();

            _logToggle.text = Count(ConsoleStore.LogCount);
            _warnToggle.text = Count(ConsoleStore.WarningCount + CompileCount(EntryKind.CompileWarning));
            _errorToggle.text = Count(ConsoleStore.ErrorCount + ConsoleStore.CompileErrorCount);

            UpdateBanner();
            UpdateAgentCard();
            UpdateSystems();
            UpdateTimeline();
            UpdateStatus();
            UpdateRail();
            RefreshDetails(false);

            // What this view now shows, so the next logs can be appended instead of rebuilt.
            _builtFirstId = entries.Count > 0 ? entries[0].id : -1;
            _builtLastId = entries.Count > 0 ? entries[entries.Count - 1].id : -1;
            _builtCompileSig = CompileSignature();
            _storeDirty = false;
            _lastFullRebuild = _lastStoreRefresh = EditorApplication.timeSinceStartup;
        }

        private void CountTags(ConsoleEntry e)
        {
            if (e.system == null && e.TagCount == 0) return;
            foreach (var tag in e.AllTags)
            {
                _systemCounts.TryGetValue(tag, out int c);
                _systemCounts[tag] = c + 1;
                if (!e.IsError) continue;
                _systemErrors.TryGetValue(tag, out int er);
                _systemErrors[tag] = er + 1;
            }
        }

        /// <summary>Changes when compile issues or the compile state change (both force a full rebuild).</summary>
        private static int CompileSignature()
        {
            unchecked
            {
                int sig = (int)ConsoleStore.Compile * 7919 + ConsoleStore.CompileIssues.Count;
                foreach (var c in ConsoleStore.CompileIssues) sig = sig * 31 + c.id;
                return sig;
            }
        }

        /// <summary>
        /// Adds the logs that arrived since the last refresh to the rows, tag counts and status, without
        /// walking the whole session. False when the view needs a full rebuild instead (cleared or trimmed
        /// store, compile change, collapsed or non-time sort).
        /// </summary>
        private bool TryAppendNew()
        {
            if (_list == null) return false;
            var u = User;
            if (u.collapse || (u.sortMode != "time" && !string.IsNullOrEmpty(u.sortMode))) return false;
            if (CompileSignature() != _builtCompileSig) return false;

            var entries = ConsoleStore.Entries;
            if (entries.Count == 0 || entries[0].id != _builtFirstId) return false;

            int start = FirstIndexAfter(entries, _builtLastId);
            if (start >= entries.Count) return true; // nothing new

            bool rowsAdded = false, tagsChanged = false;
            float width = _tagColumnWidth;
            for (int i = start; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e.system != null || e.TagCount > 0)
                {
                    CountTags(e);
                    tagsChanged = true;
                }

                if (e.kind == EntryKind.Marker && (_systemFilter.Count > 0 || !_query.IsEmpty)) continue;
                if (!Visible(e, u)) continue;
                _rows.Add(e);
                rowsAdded = true;
                if (e.kind != EntryKind.Marker) width = Mathf.Max(width, RowTagsWidth(e));
            }

            _builtLastId = entries[entries.Count - 1].id;

            if (rowsAdded)
            {
                _tagColumnWidth = width;
                _list.RefreshItems();
                _emptyList.style.display = DisplayStyle.None;
                if (u.follow) ScrollToNewest();
            }

            _logToggle.text = Count(ConsoleStore.LogCount);
            _warnToggle.text = Count(ConsoleStore.WarningCount + CompileCount(EntryKind.CompileWarning));
            _errorToggle.text = Count(ConsoleStore.ErrorCount + ConsoleStore.CompileErrorCount);

            if (tagsChanged)
            {
                // A tag never seen before changes the chips themselves; otherwise only their counts.
                foreach (var name in _systemCounts.Keys)
                {
                    if (_chipViews.ContainsKey(name)) continue;
                    UpdateSystems();
                    break;
                }

                _chipCountsStale = true;
            }

            _timelineStale = true;
            UpdateStatus();
            UpdateRailBadges();
            RefreshDetails(false);
            return true;
        }

        /// <summary>Index of the first entry whose id is greater than <paramref name="id"/> (ids increase).</summary>
        private static int FirstIndexAfter(IReadOnlyList<ConsoleEntry> entries, int id)
        {
            int lo = 0, hi = entries.Count;
            while (lo < hi)
            {
                int mid = (lo + hi) >> 1;
                if (entries[mid].id <= id) lo = mid + 1;
                else hi = mid;
            }

            return lo;
        }

        private bool Visible(ConsoleEntry e, ConsoleUserSettings u)
        {
            if (e.kind == EntryKind.Marker) return _query.Matches(e);
            if (e.IsError) { if (!u.showError) return false; }
            else if (e.IsWarning) { if (!u.showWarning) return false; }
            else if (!u.showLog) return false;

            if (_systemFilter.Count > 0 && !MatchesTagFilter(e, u.tagMatchAll)) return false;
            return _query.Matches(e);
        }

        /// <summary>Colour for one of an entry's tags (the channel's own colour for its system).</summary>
        private static string TagColor(ConsoleEntry e, string tag) =>
            tag == e.system && e.color != null && ConsoleProjectSettings.instance.FindTag(tag) == null
                ? e.color
                : ChannelConfig.ColorFor(tag);

        /// <summary>Any: the log has at least one selected tag. All: it has every selected tag.</summary>
        private bool MatchesTagFilter(ConsoleEntry e, bool all)
        {
            foreach (var tag in _systemFilter)
            {
                bool has = e.HasTag(tag);
                if (all && !has) return false;
                if (!all && has) return true;
            }

            return all;
        }

        private void SortRows(int start, string mode)
        {
            int count = _rows.Count - start;
            if (count < 2) return;

            Comparison<ConsoleEntry> cmp;
            switch (mode)
            {
                case "newest": cmp = (a, b) => b.id.CompareTo(a.id); break;
                case "severity":
                    cmp = (a, b) =>
                    {
                        int s = Severity(b).CompareTo(Severity(a));
                        return s != 0 ? s : b.id.CompareTo(a.id);
                    };
                    break;
                case "count":
                    cmp = (a, b) =>
                    {
                        int s = (ConsoleStore.GroupOf(b)?.Count ?? 1).CompareTo(ConsoleStore.GroupOf(a)?.Count ?? 1);
                        return s != 0 ? s : b.id.CompareTo(a.id);
                    };
                    break;
                case "system":
                    cmp = (a, b) =>
                    {
                        int s = string.Compare(a.system ?? "￿", b.system ?? "￿", StringComparison.OrdinalIgnoreCase);
                        return s != 0 ? s : a.id.CompareTo(b.id);
                    };
                    break;
                case "message":
                    cmp = (a, b) =>
                    {
                        int s = string.Compare(a.message, b.message, StringComparison.OrdinalIgnoreCase);
                        return s != 0 ? s : a.id.CompareTo(b.id);
                    };
                    break;
                default: cmp = (a, b) => a.id.CompareTo(b.id); break;
            }

            _rows.Sort(start, count, Comparer<ConsoleEntry>.Create(cmp));
        }

        private static int Severity(ConsoleEntry e) => e.IsError ? 3 : e.IsWarning ? 2 : e.kind == EntryKind.Marker ? 0 : 1;

        private static int CompileCount(EntryKind kind)
        {
            int n = 0;
            foreach (var c in ConsoleStore.CompileIssues)
                if (c.kind == kind) n++;
            return n;
        }

        private static string Count(int n) => n > 999 ? "999+" : n.ToString(CultureInfo.InvariantCulture);

        private void ScrollToNewest()
        {
            if (_rows.Count == 0) return;
            // Don't yank the view away from a row the user is reading.
            int sel = _list.selectedIndex;
            bool newestAtTop = User.sortMode == "newest";
            if (sel >= 0 && sel != (newestAtTop ? 0 : _rows.Count - 1)) return;
            _list.ScrollToItem(newestAtTop ? 0 : _rows.Count - 1);
        }

        private void RestoreSelection()
        {
            if (_selectedId < 0) return;
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i].id != _selectedId) continue;
                _list.SetSelectionWithoutNotify(new[] { i });
                return;
            }

            _list.ClearSelection();
        }

        private void SelectEntry(ConsoleEntry e)
        {
            int index = _rows.IndexOf(e);
            if (index < 0)
            {
                // Filtered out: clear filters that hide it, then retry.
                _systemFilter.Clear();
                User.tagFilter.Clear();
                SaveUser();
                _search.value = "";
                Rebuild();
                index = _rows.IndexOf(e);
            }

            _selectedId = e.id;
            if (index >= 0)
            {
                _list.SetSelection(index);
                _list.ScrollToItem(index);
            }

            ShowDetails(e);
        }

        private void OnSelectionChanged(IEnumerable<object> items)
        {
            ConsoleEntry e = null;
            foreach (var o in items) { e = o as ConsoleEntry; break; }
            _selectedId = e?.id ?? -1;
            ShowDetails(e);
        }

        private void OnItemsChosen(IEnumerable<object> items)
        {
            foreach (var o in items)
            {
                if (o is ConsoleEntry e) OpenBestSource(e);
                return;
            }
        }

        // ---------- Layout: details pane, docking, responsive ----------
        private VisualElement BuildDetailsPane()
        {
            _detailsPane = new VisualElement();
            _detailsPane.AddToClassList("aic-details-pane");

            var header = new VisualElement();
            header.AddToClassList("aic-details-header");

            _detailsArrow = MakeArrow("Show or hide details (or double-click the divider)",
                () => SetDetailsOpen(!User.detailsOpen));
            header.Add(_detailsArrow);

            var title = new Label("DETAILS");
            title.AddToClassList("aic-pane-title");
            title.AddManipulator(new Clickable(() => SetDetailsOpen(!User.detailsOpen)));
            header.Add(title);

            var spacer = new VisualElement();
            spacer.style.flexGrow = 1;
            header.Add(spacer);

            _dockButton = new Button(CycleDock) { tooltip = "Dock details: Auto → Bottom → Right" };
            _dockButton.AddToClassList("aic-dock-button");
            header.Add(_dockButton);

            _detailsPane.Add(header);

            _details = new ScrollView(ScrollViewMode.Vertical);
            _details.AddToClassList("aic-details");
            _detailsPane.Add(_details);
            return _detailsPane;
        }

        private void SetDetailsOpen(bool open)
        {
            User.detailsOpen = open;
            SaveUser();
            ApplyResponsive();
        }

        private void SetDock(DetailsDock dock)
        {
            User.detailsDock = dock;
            SaveUser();
            ApplyResponsive();
        }

        private void CycleDock()
        {
            User.detailsDock = User.detailsDock == DetailsDock.Auto ? DetailsDock.Bottom
                : User.detailsDock == DetailsDock.Bottom ? DetailsDock.Right : DetailsDock.Auto;
            SaveUser();
            ApplyResponsive();
        }

        /// <summary>Re-applies breakpoints, dock side and pane sizes. Runs on every window resize.</summary>
        private void ApplyResponsive()
        {
            if (_body == null) return;
            var root = rootVisualElement;
            float w = root.resolvedStyle.width, h = root.resolvedStyle.height;
            if (float.IsNaN(w) || w <= 0) return;

            _narrow = w < NarrowWidth;
            _tiny = w < TinyWidth;
            root.EnableInClassList("aic--narrow", _narrow);
            root.EnableInClassList("aic--tiny", _tiny);

            // Search gets its own row when the toolbar is too tight.
            if (_tiny && _search.parent != _searchRow) _searchRow.Add(_search);
            else if (!_tiny && _search.parent == _searchRow) _toolbar.Insert(_toolbar.IndexOf(_searchSlot) + 1, _search);
            _searchRow.style.display = _tiny ? DisplayStyle.Flex : DisplayStyle.None;

            bool side = User.detailsDock == DetailsDock.Right ||
                        (User.detailsDock == DetailsDock.Auto && w >= SideDockMinWidth && w > h * 1.2f);
            _sideDock = side;
            _body.EnableInClassList("aic-body--side", side);
            _splitter.EnableInClassList("aic-splitter--h", side);
            _splitter.EnableInClassList("aic-splitter--v", !side);

            bool open = User.detailsOpen;
            _detailsPane.EnableInClassList("aic-details-pane--collapsed", !open);
            _detailsArrow.text = open ? "▾" : side ? "◂" : "▴";
            _splitter.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;

            if (side)
            {
                _detailsPane.style.height = StyleKeyword.Auto;
                _detailsPane.style.width = open ? Mathf.Clamp(User.detailWidth, 220f, Mathf.Max(220f, w - 240f)) : 30f;
            }
            else
            {
                _detailsPane.style.width = StyleKeyword.Auto;
                float headerOnly = 22f;
                _detailsPane.style.height = open ? Mathf.Clamp(User.detailHeight, 80f, Mathf.Max(80f, h - 160f)) : headerOnly;
            }

            _dockButton.text = User.detailsDock == DetailsDock.Auto ? (side ? "Auto ▸" : "Auto ▾")
                : User.detailsDock == DetailsDock.Right ? "Right" : "Bottom";
            UpdateRail();
        }

        // ---------- Status bar ----------
        private VisualElement BuildStatusBar()
        {
            var bar = new VisualElement();
            bar.AddToClassList("aic-statusbar");
            _statusLeft = new Label();
            _statusLeft.AddToClassList("aic-statusbar__left");
            bar.Add(_statusLeft);

            // Who is working on what: hover for the list, click for one line per agent and the board file.
            _statusAgents = new Label();
            _statusAgents.AddToClassList("aic-statusbar__ai");
            _statusAgents.AddToClassList("aic-statusbar__ai--on");
            _statusAgents.AddManipulator(new ContextualMenuManipulator(evt =>
            {
                var live = AgentBoardService.Live();
                var now = System.DateTime.UtcNow;
                foreach (var a in AgentBoard.Active(AgentBoardService.State, now, live.Keys))
                    evt.menu.AppendAction(AgentLine(a, live, now).Replace("/", "\\"), _ => { }, DropdownMenuAction.Status.Disabled);
                evt.menu.AppendSeparator();
                evt.menu.AppendAction("Open agents board (" + AgentBoardService.BoardFile + ")",
                    _ => EditorUtility.OpenWithDefaultApp(System.IO.Path.Combine(AIBridge.FullFolder, AgentBoardService.BoardFile)));
            }) { activators = { new ManipulatorActivationFilter { button = MouseButton.LeftMouse } } });
            _statusAgents.style.display = DisplayStyle.None;
            bar.Add(_statusAgents);

            _statusAi = new Label
            {
                tooltip = $"AI bridge files. Click for options.\nAI Console {UtilityToolsInfo.Features.AIConsole} · " +
                          $"Utility Tools {UtilityToolsInfo.PackageVersion}"
            };
            _statusAi.AddToClassList("aic-statusbar__ai");
            _statusAi.AddManipulator(new ContextualMenuManipulator(evt =>
            {
                evt.menu.AppendAction("Open AI Files Folder", _ => AIBridge.Reveal());
                evt.menu.AppendAction("Copy status line", _ => EditorGUIUtility.systemCopyBuffer = AIFormat.Status(true));
                evt.menu.AppendAction("Copy Issues for AI", _ => EditorGUIUtility.systemCopyBuffer = IssuesDigest());
                evt.menu.AppendSeparator();
                evt.menu.AppendAction("Write AI files", _ =>
                {
                    var s = ConsoleProjectSettings.instance;
                    s.aiFilesEnabled = !s.aiFilesEnabled;
                    s.SaveAndNotify();
                }, _ => Check(AIBridge.Enabled));
                evt.menu.AppendAction("Settings…", _ => SettingsService.OpenProjectSettings(SettingsPath));
            }) { activators = { new ManipulatorActivationFilter { button = MouseButton.LeftMouse } } });
            bar.Add(_statusAi);
            return bar;
        }

        private void UpdateStatus()
        {
            int total = ConsoleStore.Entries.Count;
            _statusLeft.text = string.Format(CultureInfo.InvariantCulture, "{0:N0} shown · {1:N0} in session · last #{2}",
                _rows.Count, total, ConsoleStore.LastId);

            bool on = AIBridge.Enabled;
            _statusAi.EnableInClassList("aic-statusbar__ai--on", on);
            _statusAi.text = on
                ? $"● AI files  {AIBridge.Folder}" + (AIBridge.LastWriteUtc == default ? "" : $"  · {AIBridge.LastWriteUtc.ToLocalTime():HH:mm:ss}")
                : "○ AI files off";

            UpdateAgentsStatus();

            // A new title repaints the dock area's tab strip: only when the count changes.
            int errors = ConsoleStore.ErrorCount + ConsoleStore.CompileErrorCount;
            if (errors == _titleErrors) return;
            _titleErrors = errors;
            titleContent = new GUIContent(errors > 0 ? $"AI Console ({errors})" : "AI Console", s_WindowIcon,
                errors > 0 ? errors + " errors" : "AI Console");
        }

        private static string AgentLine(BoardAgent a, BoardLive live, System.DateTime now) =>
            a.name + " — " + AgentBoard.StateOf(a, live, now) + (string.IsNullOrEmpty(a.task) ? "" : " — " + a.task) +
            AgentBoard.KeysText(live.Keys, a.name, " — holds ");

        private void UpdateAgentsStatus()
        {
            if (_statusAgents == null) return;
            var live = AgentBoardService.Live();
            var now = System.DateTime.UtcNow;
            var active = AIBridge.Enabled ? AgentBoard.Active(AgentBoardService.State, now, live.Keys) : new System.Collections.Generic.List<BoardAgent>();
            _statusAgents.style.display = active.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (active.Count == 0) return;
            _statusAgents.text = active.Count == 1 ? "● 1 agent" : $"● {active.Count} agents";
            var lines = new System.Text.StringBuilder();
            foreach (var a in active) lines.Append(AgentLine(a, live, now)).Append('\n');
            _statusAgents.tooltip = lines + "\nClick for the list and the board file.";
        }

        // ---------- Details ----------
        // Layout, top to bottom: meta line (kind · code · #id · time · mode/scene · frame), the message as a
        // title (+ the rest of a multi-line message), tags, action buttons, then cards: location, fields,
        // context, stack trace, source. Everything lives in _detailsBody so it gets the pane padding.
        private VisualElement _detailsBody;

        private void RefreshDetails(bool force)
        {
            if (_selectedId < 0) return;
            var e = ConsoleStore.FindById(_selectedId);
            if (e == null) return;
            var group = ConsoleStore.GroupOf(e);
            int count = group?.Count ?? 1;
            if (!force && e.id == _detailsId && count != _detailsCount && _detailsRepeats != null)
            {
                // A repeat of the selected log: update its "×n" only. Rebuilding the pane re-reads the
                // source file and the stack, which made a frequently repeated selection costly.
                _detailsCount = count;
                SetRepeats(group);
                return;
            }

            if (force || e.id != _detailsId || count != _detailsCount) ShowDetails(e);
        }

        [NonSerialized] private Label _detailsRepeats;

        private void SetRepeats(EntryGroup group)
        {
            _detailsRepeats.text = "×" + group.Count.ToString(CultureInfo.InvariantCulture);
            _detailsRepeats.tooltip = $"Logged {group.Count} times (first #{group.FirstId})";
        }

        private void ShowDetails(ConsoleEntry e)
        {
            if (_details == null) return;
            _details.Clear();
            _detailsBody = new VisualElement();
            _detailsBody.AddToClassList("aic-d-body");
            _details.Add(_detailsBody);
            _detailsId = e?.id ?? -1;

            if (e == null)
            {
                var empty = new Label("Select a log to see its message, fields, context, stack and source.\n" +
                                      "Double-click a row to open its code · right-click for more.");
                empty.AddToClassList("aic-empty");
                empty.style.marginTop = 20;
                _detailsBody.Add(empty);
                return;
            }

            var group = ConsoleStore.GroupOf(e);
            _detailsCount = group?.Count ?? 1;
            _detailsRepeats = null;

            // Meta line
            var meta = new VisualElement();
            meta.AddToClassList("aic-d-meta-row");
            var kind = new Label(KindTitle(e));
            kind.AddToClassList("aic-d-kind");
            kind.AddToClassList(e.IsError ? "aic-d-kind--error" : e.IsWarning ? "aic-d-kind--warning" :
                e.kind == EntryKind.Marker ? "aic-d-kind--marker" : "aic-d-kind--log");
            meta.Add(kind);

            string code = e.IsCompile ? StackTraceParser.CompilerCode(e.message) : null;
            if (code != null)
            {
                var codeChip = new Label(code) { tooltip = "Compiler message code — click to look it up" };
                codeChip.AddToClassList("aic-d-code");
                string url = "https://learn.microsoft.com/dotnet/csharp/misc/" + code.ToLowerInvariant();
                codeChip.AddManipulator(new Clickable(() => Application.OpenURL(url)));
                meta.Add(codeChip);
            }

            var local = new DateTime(e.ticks, DateTimeKind.Utc).ToLocalTime();
            var parts = new List<string> { "#" + e.id };
            parts.Add(local.Date == DateTime.Today
                ? local.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)
                : local.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture));
            if (!e.IsCompile && e.kind != EntryKind.Marker)
                parts.Add((e.play ? "Play" : "Edit") + (string.IsNullOrEmpty(e.scene) ? "" : " · " + e.scene));
            if (e.frame >= 0) parts.Add("frame " + e.frame);
            if (e.thread != 0 && ULog.MainThreadId > 0 && e.thread != ULog.MainThreadId) parts.Add("thread " + e.thread);
            var metaText = new Label(string.Join("   ·   ", parts))
            {
                tooltip = local.ToString("dddd yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture)
            };
            metaText.AddToClassList("aic-d-meta");
            meta.Add(metaText);

            if (group != null && group.Count > 1)
            {
                _detailsRepeats = new Label();
                _detailsRepeats.AddToClassList("aic-row__badge");
                SetRepeats(group);
                meta.Add(_detailsRepeats);
            }

            _detailsBody.Add(meta);

            // Message: first line as the title, the rest below. Both selectable.
            SplitMessage(e, out string title, out string rest);
            var titleField = new TextField { multiline = true, isReadOnly = true, value = title };
            titleField.AddToClassList("aic-d-title");
            titleField.EnableInClassList("aic-d-title--error", e.IsError);
            _detailsBody.Add(titleField);
            if (rest.Length > 0)
            {
                var restField = new TextField { multiline = true, isReadOnly = true, value = rest };
                restField.AddToClassList("aic-d-text");
                _detailsBody.Add(restField);
            }

            // Tags
            bool anyTag = false;
            var tags = new VisualElement();
            tags.AddToClassList("aic-d-tags");
            foreach (var tag in e.AllTags)
            {
                anyTag = true;
                string t = tag;
                var chip = new Label(t) { tooltip = "Click to show only " + t + " logs" };
                chip.AddToClassList("aic-row__system");
                var c = ParseColor(TagColor(e, t));
                chip.style.color = c;
                chip.style.backgroundColor = new Color(c.r, c.g, c.b, 0.16f);
                chip.AddManipulator(new Clickable(() =>
                {
                    _systemFilter.Clear();
                    _systemFilter.Add(t);
                    SaveTagFilter();
                }));
                tags.Add(chip);
            }

            if (anyTag) _detailsBody.Add(tags);

            // Actions, right under the message so they never scroll away.
            var actions = new VisualElement();
            actions.AddToClassList("aic-d-actions");
            if (TryGetSourceLocation(e, out string srcFile, out int srcLine))
            {
                var open = DetailButton("Open " + Path.GetFileName(srcFile) + ":" + srcLine, "Open in the code editor", () => OpenBestSource(e));
                open.AddToClassList("aic-d-btn--primary");
                actions.Add(open);
            }

            if (e.contextId != 0) actions.Add(DetailButton("Select object", "Select the object that logged this", () => PingContext(e)));
            actions.Add(DetailButton("Copy", "Copy as plain text", () => EditorGUIUtility.systemCopyBuffer = PlainText(e)));
            actions.Add(DetailButton("Copy for AI", "Copy a compact Markdown summary for an AI chat", () => EditorGUIUtility.systemCopyBuffer = AIFormat.EntryMarkdown(e)));
            actions.Add(DetailButton("JSON", "Copy the session.jsonl line", () => EditorGUIUtility.systemCopyBuffer = AIFormat.JsonLine(e)));
            if (e.fingerprint != null)
                actions.Add(DetailButton("Similar", "Show every log of this kind (same fingerprint)", () => _search.value = "fp:" + e.fingerprint));
            _detailsBody.Add(actions);

            if (e.IsCompile && e.file != null)
            {
                var card = Card("Location");
                var loc = new VisualElement { tooltip = "Click to open" };
                loc.AddToClassList("aic-d-location");
                var fileName = new Label($"{Path.GetFileName(e.file)}:{e.line}:{e.column}");
                fileName.AddToClassList("aic-d-location__file");
                var dir = new Label(Path.GetDirectoryName(e.file)?.Replace('\\', '/') + "/");
                dir.AddToClassList("aic-d-location__dir");
                loc.Add(fileName);
                loc.Add(dir);
                loc.AddManipulator(new Clickable(() => OpenSource(e.file, e.line)));
                card.Add(loc);
            }

            if (e.FieldCount > 0)
            {
                var card = Card("Fields");
                for (int i = 0; i < e.FieldCount; i++) card.Add(Kv(e.fieldKeys[i], e.fieldValues[i]));
            }

            if (!string.IsNullOrEmpty(e.context))
            {
                var card = Card("Context");
                var ctx = Kv("Object", e.context);
                if (e.contextId != 0)
                {
                    ctx.tooltip = "Click to select it";
                    ctx.AddToClassList("aic-d-kv--link");
                    ctx.AddManipulator(new Clickable(() => PingContext(e)));
                }

                card.Add(ctx);
            }

            var frames = e.Frames;
            if (frames.Count > 0) AddFrames(frames);

            if (srcFile != null) AddSourcePreview(srcFile, srcLine);
        }

        /// <summary>"Compile warning", "Exception", … for the kind badge.</summary>
        private static string KindTitle(ConsoleEntry e)
        {
            switch (e.kind)
            {
                case EntryKind.CompileError: return "Compile error";
                case EntryKind.CompileWarning: return "Compile warning";
                case EntryKind.Exception: return "Exception";
                case EntryKind.Assert: return "Assert";
                case EntryKind.Error: return "Error";
                case EntryKind.Warning: return "Warning";
                case EntryKind.Marker: return "Marker";
                default: return "Log";
            }
        }

        /// <summary>
        /// Title and body of a message. Compiler messages drop the "path(line,col): warning CS0162:" prefix
        /// (location and code are shown on their own).
        /// </summary>
        private static void SplitMessage(ConsoleEntry e, out string title, out string rest)
        {
            string m = (e.IsCompile ? AIFormat.CompilerText(e) : e.message) ?? "";
            if (e.IsCompile)
            {
                int colon = m.IndexOf(": ", StringComparison.Ordinal);
                if (colon > 0 && StackTraceParser.CompilerCode(m.Substring(0, colon + 1)) != null) m = m.Substring(colon + 2);
            }

            m = m.Replace("\r\n", "\n").TrimEnd('\n');
            int nl = m.IndexOf('\n');
            title = nl < 0 ? m : m.Substring(0, nl);
            rest = nl < 0 ? "" : m.Substring(nl + 1).Trim('\n');
        }

        private static Button DetailButton(string text, string tooltip, Action onClick)
        {
            var b = new Button(onClick) { text = text, tooltip = tooltip };
            b.AddToClassList("aic-d-btn");
            return b;
        }

        /// <summary>A titled section; returns the element to add rows to.</summary>
        private VisualElement Card(string title)
        {
            var card = new VisualElement();
            card.AddToClassList("aic-d-card");
            var l = new Label(title.ToUpperInvariant());
            l.AddToClassList("aic-d-section");
            card.Add(l);
            _detailsBody.Add(card);
            return card;
        }

        private static VisualElement Kv(string key, string value)
        {
            var row = new VisualElement();
            row.AddToClassList("aic-d-kv");
            var k = new Label(key);
            k.AddToClassList("aic-d-kv__key");
            var v = new Label(value) { enableRichText = false };
            v.AddToClassList("aic-d-kv__value");
            row.Add(k);
            row.Add(v);
            return row;
        }

        private void AddFrames(List<StackFrameInfo> frames)
        {
            bool chain = false;
            foreach (var f in frames) chain |= f.IsSeparator;
            var card = Card(chain ? "Exception chain" : "Stack trace");

            bool showEngine = User.showEngineFrames;
            int hidden = 0;
            for (int i = 0; i < frames.Count; i++)
            {
                var f = frames[i];
                if (!f.IsUser && !f.IsSeparator && !showEngine)
                {
                    hidden++;
                    bool nextVisible = i + 1 >= frames.Count || frames[i + 1].IsUser || frames[i + 1].IsSeparator;
                    if (nextVisible) { card.Add(EngineToggle(hidden)); hidden = 0; }
                    continue;
                }

                card.Add(FrameRow(f));
            }
        }

        private Label EngineToggle(int count)
        {
            var t = new Label($"▸ {count} engine frame{(count == 1 ? "" : "s")}") { tooltip = "Show Unity / package frames" };
            t.AddToClassList("aic-frame-toggle");
            t.AddManipulator(new Clickable(() =>
            {
                User.showEngineFrames = true;
                SaveUser();
                RefreshDetails(true);
            }));
            return t;
        }

        private VisualElement FrameRow(StackFrameInfo f)
        {
            var row = new VisualElement();
            row.AddToClassList("aic-frame");
            row.AddToClassList(f.IsSeparator ? "aic-frame--separator" : f.IsUser ? "aic-frame--user" : "aic-frame--engine");

            var method = new Label(f.IsSeparator ? f.Method : StackTraceParser.ShortMethod(f.Method))
            {
                enableRichText = false,
                tooltip = f.IsSeparator ? null : f.Method
            };
            method.AddToClassList("aic-frame__method");
            row.Add(method);

            if (!string.IsNullOrEmpty(f.File))
            {
                var file = new Label($"{Path.GetFileName(f.File)}:{f.Line}") { tooltip = $"{f.File}:{f.Line}\nClick to open in the code editor" };
                file.AddToClassList("aic-frame__file");
                row.Add(file);
                string path = f.File;
                int line = f.Line;
                row.AddManipulator(new Clickable(() => OpenSource(path, line)));
            }

            return row;
        }

        private static bool TryGetSourceLocation(ConsoleEntry e, out string file, out int line)
        {
            if (e.IsCompile && !string.IsNullOrEmpty(e.file))
            {
                file = e.file;
                line = e.line;
                return true;
            }

            if (StackTraceParser.TryGetFirstUserFrame(e.Frames, out var f))
            {
                file = f.File;
                line = f.Line;
                return true;
            }

            file = null;
            line = 0;
            return false;
        }

        private void AddSourcePreview(string file, int line)
        {
            var lines = SourceCache.Get(file);
            if (lines == null || line <= 0 || line > lines.Length) return;

            var card = Card("Source");
            var box = new VisualElement { tooltip = "Click to open " + file + ":" + line };
            box.AddToClassList("aic-source");
            box.AddManipulator(new Clickable(() => OpenSource(file, line)));

            var head = new VisualElement();
            head.AddToClassList("aic-source__head");
            var name = new Label(Path.GetFileName(file));
            name.AddToClassList("aic-source__name");
            var at = new Label("line " + line.ToString(CultureInfo.InvariantCulture));
            at.AddToClassList("aic-source__at");
            head.Add(name);
            head.Add(at);
            box.Add(head);

            // Drop the common indentation so the code starts at the left edge of the box.
            int from = Math.Max(1, line - 3), to = Math.Min(lines.Length, line + 3);
            int indent = int.MaxValue;
            for (int n = from; n <= to; n++)
            {
                string s = lines[n - 1].Replace("\t", "    ");
                if (s.Trim().Length == 0) continue;
                indent = Math.Min(indent, s.Length - s.TrimStart().Length);
            }

            if (indent == int.MaxValue) indent = 0;
            for (int n = from; n <= to; n++)
            {
                var row = new VisualElement();
                row.AddToClassList("aic-source__line");
                row.EnableInClassList("aic-source__line--hit", n == line);

                string text = lines[n - 1].Replace("\t", "    ");
                text = text.Length >= indent ? text.Substring(indent) : text.TrimStart();
                var no = new Label(n.ToString(CultureInfo.InvariantCulture));
                no.AddToClassList("aic-source__no");
                var code = new Label(text) { enableRichText = false };
                code.AddToClassList("aic-source__code");
                if (s_HasMonoFont)
                {
                    no.style.unityFontDefinition = s_MonoFont;
                    code.style.unityFontDefinition = s_MonoFont;
                }

                row.Add(no);
                row.Add(code);
                box.Add(row);
            }

            card.Add(box);
        }

        // ---------- Row menu & actions ----------
        private void FillRowMenu(DropdownMenu menu, ConsoleEntry e)
        {
            if (e == null) return;
            if (TryGetSourceLocation(e, out _, out _)) menu.AppendAction("Open Source", _ => OpenBestSource(e));
            if (e.contextId != 0) menu.AppendAction("Select Context Object", _ => PingContext(e));
            menu.AppendSeparator();
            menu.AppendAction("Copy", _ => EditorGUIUtility.systemCopyBuffer = PlainText(e));
            menu.AppendAction("Copy for AI", _ => EditorGUIUtility.systemCopyBuffer = AIFormat.EntryMarkdown(e));
            menu.AppendAction("Copy JSON", _ => EditorGUIUtility.systemCopyBuffer = AIFormat.JsonLine(e));
            menu.AppendAction("Copy #id", _ => EditorGUIUtility.systemCopyBuffer = "#" + e.id);
            menu.AppendSeparator();
            if (e.fingerprint != null) menu.AppendAction("Show Similar", _ => _search.value = "fp:" + e.fingerprint);
            foreach (var tag in e.AllTags)
            {
                string t = tag;
                menu.AppendAction("Filter by Tag/" + t, _ =>
                {
                    _systemFilter.Add(t);
                    SaveTagFilter();
                });
                menu.AppendAction("Show Only Tag/" + t, _ =>
                {
                    _systemFilter.Clear();
                    _systemFilter.Add(t);
                    SaveTagFilter();
                });
            }

            if (e.system != null && IsChannel(e.system))
                menu.AppendAction("Mute " + e.system + " for Me", _ => SetOverride(e.system, ChannelOverride.Off));
        }

        private static string PlainText(ConsoleEntry e)
        {
            string text = e.message ?? "";
            if (e.IsCompile) return text;
            return string.IsNullOrEmpty(e.stackTrace) ? text : text + "\n" + e.stackTrace.TrimEnd();
        }

        private static void PingContext(ConsoleEntry e)
        {
            var obj = EditorUtility.InstanceIDToObject(e.contextId);
            if (obj == null)
            {
                Debug.LogWarning($"[UtilityTools] The context object of #{e.id} no longer exists.");
                return;
            }

            EditorGUIUtility.PingObject(obj);
            Selection.activeObject = obj;
        }

        private static void OpenBestSource(ConsoleEntry e)
        {
            if (TryGetSourceLocation(e, out string file, out int line)) OpenSource(file, line);
        }

        internal static void OpenSource(string file, int line)
        {
            if (string.IsNullOrEmpty(file)) return;
            var asset = AssetDatabase.LoadAssetAtPath<Object>(file);
            if (asset != null && AssetDatabase.OpenAsset(asset, Math.Max(1, line))) return;

            string full = SourceCache.ResolvePath(file);
            if (full != null) InternalEditorUtility.OpenFileAtLineExternal(full, Math.Max(1, line));
        }

        // ---------- Keyboard ----------
        private void OnKeyDown(KeyDownEvent evt)
        {
            // Text size: Ctrl/Cmd + = / + (larger), - (smaller), 0 (reset).
            if (evt.actionKey && (evt.keyCode == KeyCode.Equals || evt.keyCode == KeyCode.KeypadPlus || evt.keyCode == KeyCode.Plus))
            {
                SetTextSize(User.textSize + 1);
                evt.StopPropagation();
                return;
            }

            if (evt.actionKey && (evt.keyCode == KeyCode.Minus || evt.keyCode == KeyCode.KeypadMinus))
            {
                SetTextSize(User.textSize - 1);
                evt.StopPropagation();
                return;
            }

            if (evt.actionKey && (evt.keyCode == KeyCode.Alpha0 || evt.keyCode == KeyCode.Keypad0))
            {
                SetTextSize(DefaultTextSize);
                evt.StopPropagation();
                return;
            }

            if (evt.actionKey && evt.keyCode == KeyCode.F)
            {
                _search.Focus();
                evt.StopPropagation();
                return;
            }

            if (evt.keyCode == KeyCode.Escape && !string.IsNullOrEmpty(_search.value))
            {
                _search.value = "";
                evt.StopPropagation();
                return;
            }

            if (evt.actionKey && evt.keyCode == KeyCode.C && _list.selectedItem is ConsoleEntry e &&
                _list.panel?.focusController?.focusedElement is VisualElement focused &&
                (focused == _list || _list.Contains(focused)))
            {
                EditorGUIUtility.systemCopyBuffer = evt.shiftKey ? AIFormat.EntryMarkdown(e) : PlainText(e);
                evt.StopPropagation();
            }
        }

        // ---------- Helpers ----------
        private static Color ParseColor(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return Color.clear;
            if (!s_Colors.TryGetValue(hex, out var c))
            {
                if (!ColorUtility.TryParseHtmlString(hex, out c)) c = Color.gray;
                s_Colors[hex] = c;
            }

            return c;
        }

        /// <summary>Drag handle between the list and the details pane.</summary>
        private sealed class SplitterDragger : PointerManipulator
        {
            private readonly AIConsoleWindow _window;
            private float _startY, _startHeight;
            private bool _active;

            public SplitterDragger(AIConsoleWindow window)
            {
                _window = window;
                activators.Add(new ManipulatorActivationFilter { button = MouseButton.LeftMouse });
            }

            protected override void RegisterCallbacksOnTarget()
            {
                target.RegisterCallback<PointerDownEvent>(OnDown);
                target.RegisterCallback<PointerMoveEvent>(OnMove);
                target.RegisterCallback<PointerUpEvent>(OnUp);
            }

            protected override void UnregisterCallbacksFromTarget()
            {
                target.UnregisterCallback<PointerDownEvent>(OnDown);
                target.UnregisterCallback<PointerMoveEvent>(OnMove);
                target.UnregisterCallback<PointerUpEvent>(OnUp);
            }

            private void OnDown(PointerDownEvent e)
            {
                if (!CanStartManipulation(e)) return;
                _startY = _window._sideDock ? e.position.x : e.position.y;
                var pane = _window._detailsPane.resolvedStyle;
                _startHeight = _window._sideDock ? pane.width : pane.height;
                _active = true;
                target.CapturePointer(e.pointerId);
                e.StopPropagation();
            }

            private void OnMove(PointerMoveEvent e)
            {
                if (!_active || !target.HasPointerCapture(e.pointerId)) return;
                var root = _window.rootVisualElement.resolvedStyle;
                if (_window._sideDock)
                {
                    // Details on the right: dragging left makes them wider.
                    float max = Mathf.Max(220f, root.width - 240f);
                    _window._detailsPane.style.width = Mathf.Clamp(_startHeight - (e.position.x - _startY), 220f, max);
                }
                else
                {
                    float max = Mathf.Max(80f, root.height - 160f);
                    _window._detailsPane.style.height = Mathf.Clamp(_startHeight - (e.position.y - _startY), 80f, max);
                }

                e.StopPropagation();
            }

            private void OnUp(PointerUpEvent e)
            {
                if (!_active || !CanStopManipulation(e)) return;
                _active = false;
                target.ReleasePointer(e.pointerId);
                if (_window._sideDock) User.detailWidth = _window._detailsPane.resolvedStyle.width;
                else User.detailHeight = _window._detailsPane.resolvedStyle.height;
                SaveUser();
                e.StopPropagation();
            }
        }
    }

    /// <summary>Reads source files for the preview (cached by modification time).</summary>
    internal static class SourceCache
    {
        private static readonly Dictionary<string, (DateTime stamp, string[] lines)> s_Cache =
            new Dictionary<string, (DateTime, string[])>();

        public static string[] Get(string file)
        {
            string full = ResolvePath(file);
            if (full == null) return null;
            try
            {
                var stamp = File.GetLastWriteTimeUtc(full);
                if (s_Cache.TryGetValue(full, out var hit) && hit.stamp == stamp) return hit.lines;
                if (new FileInfo(full).Length > 2 * 1024 * 1024) return null;
                var lines = File.ReadAllLines(full);
                s_Cache[full] = (stamp, lines);
                return lines;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Physical path for "Assets/…", "Packages/…" (incl. PackageCache) or absolute paths.</summary>
        public static string ResolvePath(string file)
        {
            if (string.IsNullOrEmpty(file)) return null;
            if (File.Exists(file)) return Path.GetFullPath(file);

            if (file.StartsWith("Packages/", StringComparison.Ordinal))
            {
                var info = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(file);
                if (info != null)
                {
                    string rest = file.Substring(info.assetPath.Length).TrimStart('/');
                    string full = Path.Combine(info.resolvedPath, rest);
                    if (File.Exists(full)) return full;
                }
            }

            return null;
        }
    }
}
#endif
