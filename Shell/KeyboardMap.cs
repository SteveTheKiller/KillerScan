using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using KillerScan.Controls;

namespace KillerScan.Shell
{
    // The list and keyboard map share ShortcutRows. Parse each gesture into its modifier
    // layer and physical key so both views show the same bindings.
    public partial class MainWindow
    {
        private enum KbLayer { Base, Ctrl, CtrlShift, Shift, CtrlAlt, AltShift }

        // The layer shown, the one picked with a button, and the one the held modifier keys ask for.
        private KbLayer _kbLayer = KbLayer.Base, _kbPicked = KbLayer.Base, _kbHeld = KbLayer.Base;
        // Whether the keys on the board are cut from paper. 98SE and a contrast theme have the plain ones.
        private bool _kbHooked, _kbCut;
        private TextBlock? _kbLine;
        private readonly Dictionary<string, (KeyCap Cap, TextBlock? Act, Rectangle? Bar)> _kbKeys = [];
        private readonly Dictionary<KbLayer, ToggleButton> _kbLayerBtns = [];

        private static readonly (KbLayer Layer, string Caption)[] KbLayerTabs =
        [
            (KbLayer.Base, "BASE"), (KbLayer.Ctrl, "CTRL"), (KbLayer.CtrlShift, "CTRL+SHIFT"),
            (KbLayer.Shift, "SHIFT"), (KbLayer.CtrlAlt, "CTRL+ALT"), (KbLayer.AltShift, "ALT+SHIFT"),
        ];

        // Light both physical modifier keys for the active layer.
        private static readonly Dictionary<KbLayer, string[]> KbLayerMods = new()
        {
            [KbLayer.Base] = [],
            [KbLayer.Ctrl] = ["Ctrl", "RCtrl"],
            [KbLayer.CtrlShift] = ["Ctrl", "RCtrl", "Shift", "RShift"],
            [KbLayer.Shift] = ["Shift", "RShift"],
            [KbLayer.CtrlAlt] = ["Ctrl", "RCtrl", "Alt", "RAlt"],
            [KbLayer.AltShift] = ["Alt", "RAlt", "Shift", "RShift"],
        };

        // The physical keyboard, the family's (KillerUI ShortcutsOverlay, KsBoard).
        private static readonly (string Id, string Cap, double Width)[][] KeyboardRows =
        [
            [("Esc", "Esc", 1), ("", "", .8), ("F1", "F1", 1), ("F2", "F2", 1), ("F3", "F3", 1),
             ("F4", "F4", 1), ("", "", .6), ("F5", "F5", 1), ("F6", "F6", 1), ("F7", "F7", 1),
             ("F8", "F8", 1), ("", "", .6), ("F9", "F9", 1), ("F10", "F10", 1), ("F11", "F11", 1), ("F12", "F12", 1)],
            [("Grave", "`", 1), ("D1", "1", 1), ("D2", "2", 1), ("D3", "3", 1), ("D4", "4", 1),
             ("D5", "5", 1), ("D6", "6", 1), ("D7", "7", 1), ("D8", "8", 1), ("D9", "9", 1),
             ("D0", "0", 1), ("Minus", "-", 1), ("Equals", "=", 1), ("Back", "Back", 2),
             ("", "", .6), ("Ins", "Ins", 1), ("Home", "Home", 1), ("PgUp", "PgUp", 1)],
            [("Tab", "Tab", 1.5), ("Q", "Q", 1), ("W", "W", 1), ("E", "E", 1), ("R", "R", 1),
             ("T", "T", 1), ("Y", "Y", 1), ("U", "U", 1), ("I", "I", 1), ("O", "O", 1),
             ("P", "P", 1), ("LBr", "[", 1), ("RBr", "]", 1), ("BSl", "\\", 1.5),
             ("", "", .6), ("Delete", "Del", 1), ("End", "End", 1), ("PgDn", "PgDn", 1)],
            [("Caps", "Caps", 1.8), ("A", "A", 1), ("S", "S", 1), ("D", "D", 1), ("F", "F", 1),
             ("G", "G", 1), ("H", "H", 1), ("J", "J", 1), ("K", "K", 1), ("L", "L", 1),
             ("Semi", ";", 1), ("Quote", "'", 1), ("Enter", "Enter", 2.2)],
            [("Shift", "Shift", 2.3), ("Z", "Z", 1), ("X", "X", 1), ("C", "C", 1), ("V", "V", 1),
             ("B", "B", 1), ("N", "N", 1), ("M", "M", 1), ("Comma", ",", 1), ("Period", ".", 1),
             ("Slash", "/", 1), ("RShift", "Shift", 2.7),
             ("", "", 1.6), ("Up", "↑", 1)],
            [("Ctrl", "Ctrl", 1.5), ("Win", "Win", 1.2), ("Alt", "Alt", 1.5), ("Space", "", 6.8),
             ("RAlt", "Alt", 1.5), ("Menu", "Menu", 1), ("RCtrl", "Ctrl", 1.5),
             ("", "", 0.6), ("Left", "←", 1), ("Down", "↓", 1), ("Right", "→", 1)]
        ];

        private const double KeyboardUnit = 42;

        // Bindings grouped by layer then key id, parsed once from ShortcutRows (Shortcuts.cs).
        //
        // Built on first use rather than in a field initializer. ShortcutRows is a static field in
        // the other half of this partial class, and the order initializers run across the files of
        // one partial class is undefined: this ran first and read ShortcutRows as null.
        private static Dictionary<KbLayer, Dictionary<string, List<(string Keys, string Desc, string Cat)>>>? _kbMap;

        private static Dictionary<KbLayer, Dictionary<string, List<(string Keys, string Desc, string Cat)>>> KbMap
            => _kbMap ??= BuildKbMap();

        private static Dictionary<KbLayer, Dictionary<string, List<(string Keys, string Desc, string Cat)>>> BuildKbMap()
        {
            var map = new Dictionary<KbLayer, Dictionary<string, List<(string, string, string)>>>
            {
                [KbLayer.Base] = [], [KbLayer.Ctrl] = [], [KbLayer.CtrlShift] = [],
                [KbLayer.Shift] = [], [KbLayer.CtrlAlt] = [], [KbLayer.AltShift] = [],
            };
            foreach (var (keys, desc, cat) in ShortcutRows)
            {
                if (!TryParseGesture(keys, out var layer, out var id)) continue;
                if (!map[layer].TryGetValue(id, out var list)) map[layer][id] = list = [];
                list.Add((keys, desc, cat));
            }
            return map;
        }

        // Splits a gesture like "Ctrl + Shift + C" into the layer its modifiers select and the
        // physical key id KeyboardRows uses for the trailing token.
        private static bool TryParseGesture(string gesture, out KbLayer layer, out string id)
        {
            layer = KbLayer.Base;
            id = "";
            string keyToken, modsPart;
            // "+" and "-" are themselves gesture keys, so they cannot be found via LastIndexOf('+')
            // the way every other trailing key can.
            if (gesture.EndsWith(" +", System.StringComparison.Ordinal)) { keyToken = "+"; modsPart = gesture[..^2]; }
            else if (gesture.EndsWith(" -", System.StringComparison.Ordinal)) { keyToken = "-"; modsPart = gesture[..^2]; }
            else
            {
                int lastPlus = gesture.LastIndexOf('+');
                keyToken = (lastPlus >= 0 ? gesture[(lastPlus + 1)..] : gesture).Trim();
                modsPart = lastPlus >= 0 ? gesture[..lastPlus] : "";
            }
            bool ctrl = false, shift = false, alt = false;
            // Trimmed by hand: StringSplitOptions.TrimEntries arrived in .NET 5 and this targets
            // net48, where the overload exists but that flag does not.
            foreach (var raw in modsPart.Split(['+'], System.StringSplitOptions.RemoveEmptyEntries))
            {
                switch (raw.Trim())
                {
                    case "Ctrl": ctrl = true; break;
                    case "Shift": shift = true; break;
                    case "Alt": alt = true; break;
                    default: return false;
                }
            }
            if (ctrl && shift && !alt) layer = KbLayer.CtrlShift;
            else if (ctrl && !shift && !alt) layer = KbLayer.Ctrl;
            else if (shift && !ctrl && !alt) layer = KbLayer.Shift;
            else if (ctrl && alt && !shift) layer = KbLayer.CtrlAlt;
            else if (alt && shift && !ctrl) layer = KbLayer.AltShift;
            else if (!ctrl && !shift && !alt) layer = KbLayer.Base;
            else return false;
            id = KeyIdFor(keyToken);
            return id.Length > 0;
        }

        private static string KeyIdFor(string key) => key switch
        {
            "+" => "Equals",
            "-" => "Minus",
            "Esc" => "Esc",
            "Enter" => "Enter",
            "Tab" => "Tab",
            "Menu" => "Menu",
            "Delete" => "Delete",
            "Up" or "Down" or "Left" or "Right" => key,
            "\\" => "BSl",
            "," => "Comma",
            _ when key.Length == 1 && char.IsDigit(key[0]) => "D" + key,
            _ when key.Length == 1 => key.ToUpperInvariant(),
            _ when key.StartsWith("F", System.StringComparison.Ordinal) => key,
            _ => "",
        };

        /// <summary>Builds the layer tabs and the board. Called once; SetKbLayer repaints it
        /// afterwards, same split KillerNotes uses.</summary>
        private void BuildKeyboardMap(KbLayer picked = KbLayer.Base)
        {
            _kbCut = PaperKey.Cut(this);
            double unit = _kbCut ? PaperKey.Unit : KeyboardUnit;
            ShortcutMapRows.Children.Clear();
            _kbKeys.Clear();
            _kbLayerBtns.Clear();

            // Independent of Window_PreviewKeyDown/Up in Shortcuts.cs on purpose - this is an
            // extra subscriber, not a change to the existing key handling.
            if (!_kbHooked)
            {
                _kbHooked = true;
                PreviewKeyDown += (_, e) => KbSyncLayerFromModifiers(e.Key);
                PreviewKeyUp += (_, _) => KbSyncLayerFromModifiers();
            }

            var tabRow = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            foreach (var (layer, caption) in KbLayerTabs)
            {
                var b = new ToggleButton
                {
                    Content = layer == KbLayer.Base ? Loc("Str_KS_Base") : caption,
                    FontSize = 11,
                    Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 8, 0),
                };
                // The kit's gray button that stays on or off, with 98SE's raised and sunken edge.
                b.SetResourceReference(StyleProperty, "SurfaceToggle");
                var l = layer;
                b.Click += (_, _2) => { _kbPicked = l; SetKbLayer(l); };
                _kbLayerBtns[layer] = b;
                tabRow.Children.Add(b);
            }
            var hint = new TextBlock
            {
                Text = Loc("Str_KS_HoldHint"), FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0),
            };
            hint.SetResourceReference(TextBlock.ForegroundProperty, "DimTextBrush");
            tabRow.Children.Add(hint);
            ShortcutMapRows.Children.Add(tabRow);
            if (_kbCut)
            {
                // Which color stands for what. The plain keys have it in the list alone.
                var groups = PaperKey.Groups(this, ShortcutGroups.Select(g => (Loc(g.TitleKey), "KsCat" + g.Cat)));
                groups.Margin = new Thickness(0, 0, 0, 6);
                ShortcutMapRows.Children.Add(groups);
            }

            foreach (var row in KeyboardRows)
            {
                var panel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
                // A keyboard has its Esc on the left in every language.
                if (_kbCut) panel.FlowDirection = FlowDirection.LeftToRight;
                foreach (var (id, cap, width) in row)
                {
                    if (id.Length == 0)
                    {
                        panel.Children.Add(new Border { Width = unit * width });
                        continue;
                    }
                    panel.Children.Add(_kbCut ? BuildPaperKey(id, cap, width) : BuildKeyboardKey(id, cap, width));
                }
                ShortcutMapRows.Children.Add(panel);
            }
            // What the key under the pointer or with the focus does, at a size a cap has no room for (KillerUI
            // ShortcutsOverlay). As wide as the board, so a long one is trimmed instead of shrinking all of it.
            _kbLine = new TextBlock
            {
                FontFamily = new FontFamily("Consolas"), FontSize = 12.5, Height = 18, Margin = new Thickness(0, 4, 0, 0),
                Width = KeyboardRows.Max(row => row.Sum(key => key.Width)) * unit,
                TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
            };
            _kbLine.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
            ShortcutMapRows.Children.Add(_kbLine);
            ShortcutsTitle.Text = Loc("Str_Shortcuts_Title");
            _kbHeld = KbLayer.Base;
            _kbPicked = picked;
            SetKbLayer(picked);
        }

        /// <summary>The place of a key cut from paper. It holds the focus and the words, and SetKbLayer puts the key itself in it,
        /// another one for each layer, so the focus stays where it is while Ctrl, Shift or Alt is held.</summary>
        private KeyCap BuildPaperKey(string id, string cap, double width)
        {
            var place = new KeyCap { Cap = cap, Units = width, Place = _kbKeys.Count + 1, Margin = new Thickness(0, 0, PaperKey.Gap, 0) };
#if NET48 || WINDOWS
            // The key measures its words in this mode before it's in the window, whose own is wider. It's also the one for a board
            // that a small window shrinks, as in AppScale.cs.
            TextOptions.SetTextFormattingMode(place, TextFormattingMode.Ideal);
#endif
            Listen(place);
            _kbKeys[id] = (place, null, null);
            return place;
        }

        /// <summary>The key that belongs in this place now. A name too long to read on it leaves the stroke in its group's color,
        /// and the line under the board says it in full.</summary>
        private PaperKey CutKey(KeyCap place, (string Keys, string Desc, string Cat)? does, bool held)
        {
            PaperKey Make(string? words) => PaperKey.Key(this, place.Cap, place.Units, place.Place, words, does is { } one ? "KsCat" + one.Cat : null, held);
            var key = Make(does is { } action ? KeyWords(action.Keys, action.Desc) : null);
            if (does != null && key.WordSize < SmallestKeyWords) key = Make(" ");
            key.Margin = new Thickness(0);
            return key;
        }

        // The smallest words on a key, in the size the board has before a small window shrinks it.
        private const double SmallestKeyWords = 9;

        /// <summary>The text a key has on the map, where the row's own is a sentence or belongs to a page. A kind of file behind
        /// the name goes into the text. build/shortcut-catalog.py reads this table too, for the website's keyboard.</summary>
        private static readonly Dictionary<string, string> KeyTexts = new()
        {
            ["F8"] = "Str_View_Topology", ["Ctrl + T"] = "Str_View_Devices", ["Ctrl + Shift + T"] = "Str_Workspace_Terminal",
            ["F5"] = "Str_Btn_Scan", ["Esc"] = "Str_Btn_Cancel", ["Ctrl + R"] = "Str_Ctx_RescanOne", ["Ctrl + F"] = "Str_Lbl_Subnet",
            ["Ctrl + Shift + F"] = "Str_Key_Filter", ["Ctrl + A"] = "Str_Ctx_SelectAll", ["Enter"] = "Str_Card_Browser",
            ["F3"] = "Str_Card_Diagnose", ["Ctrl + P"] = "Str_Ctx_Ping", ["Ctrl + D"] = "Str_Ctx_Rdp", ["Ctrl + S"] = "Str_Ctx_Ssh",
            ["Ctrl + Shift + S"] = "Str_Ctx_SshAs", ["Ctrl + C"] = "Str_Key_CopyIp", ["Ctrl + Shift + C"] = "Str_Key_CopyMac",
            ["Ctrl + Alt + C"] = "Str_Key_CopyHost", ["F2"] = "Str_Card_Rename", ["Ctrl + Alt + N"] = "Str_Key_ClearName",
            ["Ctrl + Alt + T"] = "Str_Key_ClearType", ["Ctrl + Shift + B"] = "Str_Key_Approve", ["Ctrl + Shift + Y"] = "Str_Ctx_Copy",
            ["Ctrl + Shift + H"] = "Str_History_ViewChanges", ["Delete"] = "Str_Card_Remove", ["Ctrl + Shift + V"] = "Str_Ctx_Paste",
            ["Ctrl + Shift + A"] = "Str_Ctx_SelectAll", ["Ctrl + Shift + L"] = "Str_Card_Clear", ["Ctrl + G"] = "Str_Topology_Order",
            ["Ctrl + 3"] = "IP",   // the same in every language, so it's in no language file
            ["Ctrl + E"] = "Str_Key_Export CSV", ["Ctrl + Shift + E"] = "Str_Key_Export HTML", ["Ctrl + Shift + X"] = "Str_Key_Export TXT",
            ["Ctrl + Shift + G"] = "Str_Key_Export PNG", ["Ctrl + Shift + J"] = "Str_Key_Export JPG", ["Ctrl + Alt + H"] = "Str_Key_Export SVG",
            ["Shift + F10"] = "Str_Key_Menu", ["Menu"] = "Str_Key_Menu", ["F1"] = "Str_Key_Shortcuts", ["F12"] = "Str_Key_About",
            ["Alt + Shift + +"] = "Str_Key_IconsLarger", ["Alt + Shift + -"] = "Str_Key_IconsSmaller", ["Alt + Shift + 0"] = "Str_Card_Reset",
            ["Ctrl + Shift + +"] = "Str_Key_ZoomIn", ["Ctrl + Shift + -"] = "Str_Key_ZoomOut", ["Ctrl + Shift + 0"] = "Str_Card_Reset",
            // By the side you see in every language, so ShortcutDescription's exchange from right to left isn't for these.
            ["Alt + Shift + Left"] = "Str_Key_SidebarLeft", ["Alt + Shift + Right"] = "Str_Key_SidebarRight",
        };

        /// <summary>What a key does in the few words it has room for. A text too long for a key has a short one beside it in the
        /// language files, under the same name with _Key behind it.</summary>
        private string KeyWords(string keys, string desc)
        {
            string[] text = (KeyTexts.TryGetValue(keys, out string? other) ? other : desc).Split(' ');
            return (TryFindResource(text[0] + "_Key") as string ?? Loc(text[0])).Replace("{0}", text[text.Length - 1]).TrimEnd('.', '…', ' ');
        }

        /// <summary>A blank keycap; SetKbLayer fills in the caption, color and dim state for the
        /// active layer. Colored by category, same as before layers existed - the point of the
        /// category colors is that a key's color says what kind of thing it does before the
        /// caption is even read.</summary>
        private KeyCap BuildKeyboardKey(string id, string cap, double width)
        {
            var capText = new TextBlock
            {
                Text = cap,
                FontSize = 10,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 4, 0, 0)
            };
            capText.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");

            var actionText = new TextBlock
            {
                FontSize = 7.5,
                TextTrimming = TextTrimming.CharacterEllipsis,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(2, 0, 2, 5),
                Visibility = Visibility.Collapsed,
            };
            var bar = new Rectangle
            {
                Height = 3,
                Margin = new Thickness(3, 0, 3, 0),
                VerticalAlignment = VerticalAlignment.Bottom,
                Visibility = Visibility.Collapsed,
            };

            var grid = new Grid();
            grid.Children.Add(capText);
            grid.Children.Add(actionText);
            grid.Children.Add(bar);
            var key = new KeyCap
            {
                Width = KeyboardUnit * width - 4,
                Height = 40,
                Margin = new Thickness(0, 0, 4, 0),
                BorderThickness = new Thickness(1),
                Child = grid
            };
            key.SetResourceReference(Border.CornerRadiusProperty, "KeyCapCornerRadius");
            // KeyCapBrush, not SurfaceBrush directly: the cap tracks SurfaceBrush on every theme
            // that does not declare it, but 98SE paints its caps white so the map does not read
            // as a slab of button-face gray. Same key in KillerNotes and KillerShell.
            key.SetResourceReference(Border.BackgroundProperty, "KeyCapBrush");
            key.SetResourceReference(Border.BorderBrushProperty, "CardBorderBrush");

            Listen(key);
            _kbKeys[id] = (key, actionText, bar);
            return key;
        }

        // The line under the board follows the pointer and the focus.
        private void Listen(KeyCap key)
        {
#if NET48 || WINDOWS
            // A border gets Windows' black dots for a focus frame, which a dark theme swallows.
            key.FocusVisualStyle = KillerFamily.Accessibility.AccessibleControls.FocusStyleFor(key);
#endif
            key.MouseEnter += (_, _) => ShowKbLine(key);
            key.MouseLeave += (_, _) => ShowKbLine(null);
            key.GotKeyboardFocus += (_, _) => ShowKbLine(key);
            key.LostKeyboardFocus += (_, _) => { key.Focusable = key.Says.Length > 0; ShowKbLine(null); };
        }

        /// <summary>Says under the board what this key does, or nothing.</summary>
        private void ShowKbLine(KeyCap? key) { if (_kbLine != null) _kbLine.Text = key?.Says ?? ""; }

        /// <summary>A key on the board. A plain Border has no automation peer, so a screen reader would never find it.</summary>
        private sealed class KeyCap : Border
        {
            /// <summary>The key's shortcuts on the layer shown and what they do. Empty while it has none.</summary>
            internal string Says = "";
            /// <summary>For a key cut from paper: what is printed on it, its width, its number on the board, and what it shows now.</summary>
            internal string Cap = "", Shows = "?";
            internal double Units;
            internal int Place;
#if NET48 || WINDOWS
            protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() => new Peer(this);

            // The key in it would be read a second time.
            private sealed class Peer(KeyCap key) : System.Windows.Automation.Peers.FrameworkElementAutomationPeer(key)
            {
                protected override List<System.Windows.Automation.Peers.AutomationPeer>? GetChildrenCore() => null;
            }
#else
            protected override Avalonia.Automation.Peers.AutomationPeer OnCreateAutomationPeer() => new Peer(this);

            // The key in it would be read a second time.
            private sealed class Peer(KeyCap key) : Avalonia.Automation.Peers.ControlAutomationPeer(key)
            {
                protected override IReadOnlyList<Avalonia.Automation.Peers.AutomationPeer>? GetChildrenCore() => null;
            }
#endif
        }

        /// <summary>Repaints every key for the layer that is now active: bound keys get their
        /// category color, caption and tooltip; everything else dims. Also updates which layer
        /// tab and which modifier keycaps read as active.</summary>
        private void SetKbLayer(KbLayer layer)
        {
            _kbLayer = layer;
            var map = KbMap[layer];
            foreach (var kv in _kbKeys)
            {
                var (cap, act, bar) = kv.Value;
                bool lit = map.TryGetValue(kv.Key, out var actions);
                cap.Says = lit ? string.Join("   ", actions!.ConvertAll(a => $"{a.Keys}  {ShortcutDescription(a.Keys, a.Desc)}")) : "";
                // A color says which group a key is in, and so do the words, for whoever can't tell the colors apart. The key has the
                // color of what it does first, and the keys themselves are said once.
                if (lit && _kbCut)
                {
                    var does = actions!.ConvertAll(a => ShortcutDescription(a.Keys, a.Desc));
                    does[0] += " (" + Loc(ShortcutGroups.First(g => g.Cat == actions[0].Cat).TitleKey) + ")";
                    cap.Says = actions[0].Keys + "  " + string.Join("   ", does);
                }
                System.Windows.Automation.AutomationProperties.SetName(cap, cap.Says);
                // Tab stops on the lit keys. One that goes dark under the focus keeps it until the focus moves on, or it
                // would be lost to the window each time Shift is held for Shift+Tab.
                cap.Focusable = lit || cap.IsKeyboardFocused;
                if (cap.IsKeyboardFocused || cap.IsMouseOver) ShowKbLine(cap);
                if (act == null || bar == null)
                {
                    bool held = System.Array.IndexOf(KbLayerMods[layer], kv.Key) >= 0;
                    string shows = lit ? cap.Says : held ? "held" : "";
                    if (cap.Shows != shows) cap.Child = CutKey(cap, lit ? actions![0] : null, held);
                    cap.Shows = shows;
                    continue;
                }
                if (lit)
                {
                    string categoryBrush = "KsCat" + actions![0].Cat;
                    cap.SetResourceReference(Border.BorderBrushProperty, categoryBrush);
                    act.SetResourceReference(TextBlock.ForegroundProperty, categoryBrush);
                    act.Text = ShortcutDescription(actions[0].Keys, actions[0].Desc);
                    act.Visibility = Visibility.Visible;
                    bar.SetResourceReference(Shape.FillProperty, categoryBrush);
                    bar.Visibility = Visibility.Visible;
                    cap.ToolTip = string.Join(System.Environment.NewLine,
                        actions.ConvertAll(a => $"{a.Keys}  {ShortcutDescription(a.Keys, a.Desc)}"));
                }
                else
                {
                    cap.SetResourceReference(Border.BorderBrushProperty, "CardBorderBrush");
                    act.Visibility = Visibility.Collapsed;
                    bar.Visibility = Visibility.Collapsed;
                    cap.ToolTip = null;
                }
            }
            // Modifier caps that define the layer glow accent, matching KillerNotes.
            string[] allMods = ["Ctrl", "RCtrl", "Shift", "RShift", "Alt", "RAlt"];
            foreach (var m in allMods)
                if (!_kbCut && _kbKeys.TryGetValue(m, out var vis))
                    vis.Cap.SetResourceReference(Border.BorderBrushProperty,
                        System.Array.IndexOf(KbLayerMods[layer], m) >= 0 ? "PrimaryBrush" : "CardBorderBrush");
            foreach (var kv in _kbLayerBtns) kv.Value.IsChecked = kv.Key == layer;
        }

        /// <summary>Maps the live modifier state to a layer while the map shows, so holding a
        /// real Ctrl/Shift/Alt previews that layer - called from the extra Preview handlers
        /// this file wires in BuildKeyboardMap. Letting go brings back the layer picked with a button,
        /// and so does Tab, which walks that layer's keys, backward with Shift.</summary>
        private void KbSyncLayerFromModifiers(Key pressed = Key.None)
        {
            if (!ShortcutMapHost.IsVisible) return;   // stays Visible inside a closed overlay
            if (pressed == Key.Tab) { if (_kbLayer != _kbPicked) SetKbLayer(_kbPicked); return; }
            var m = PressedModifiers;
            var held = m.HasFlag(ModifierKeys.Control) && m.HasFlag(ModifierKeys.Shift) ? KbLayer.CtrlShift
                      : m.HasFlag(ModifierKeys.Control) && m.HasFlag(ModifierKeys.Alt) ? KbLayer.CtrlAlt
                      : m.HasFlag(ModifierKeys.Control) ? KbLayer.Ctrl
                      : m.HasFlag(ModifierKeys.Alt) && m.HasFlag(ModifierKeys.Shift) ? KbLayer.AltShift
                      : m.HasFlag(ModifierKeys.Shift) ? KbLayer.Shift
                      : KbLayer.Base;
            if (held == _kbHeld) return;
            _kbHeld = held;
            var layer = held == KbLayer.Base ? _kbPicked : held;
            if (layer != _kbLayer) SetKbLayer(layer);
        }
    }
}
