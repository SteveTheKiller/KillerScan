using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace KillerFamily.Theming
{
    /// <summary>
    /// A pane with colors of its own. A theme can have light windows with dark words and dark panes with white words. Its color says
    /// PaneColors True and names the pane's values in Themes/Panes, and ThemeManager works out the rest of them as it does for a window.
    /// What neither names is as in the theme's own file.
    /// <para>Everything inside a pane finds the pane's colors under the names it uses anyway. The kit knows a pane by the brush under its
    /// ink (<c>ThemeMotif.BaseBrush</c>), and an open tab by its face. Mark any other element that stands on PaneBrush with On="Pane".
    /// One that is forgotten is light with dark words, as the window is.</para>
    /// <para>Words in it that have no color of their own have the pane's TextBrush.</para>
    /// <para>A menu, a tooltip or a card that opens from a pane is the window's paper again: On="Window". The kit's menus and tooltips
    /// have that. In a theme that has no PaneColors, and in a Windows contrast theme, neither does anything.</para>
    /// Only what looks a color up from its own element follows. Code that asks Application.Current gets the window's, and code without an
    /// element asks <see cref="Find"/>.
    /// </summary>
    public static class PaneColors
    {
        public static readonly DependencyProperty OnProperty = DependencyProperty.RegisterAttached("On", typeof(string), typeof(PaneColors), new PropertyMetadata(null, OnChanged));
        public static string? GetOn(DependencyObject element) => (string?)element.GetValue(OnProperty);
        public static void SetOn(DependencyObject element, string? value) => element.SetValue(OnProperty, value);

        /// <summary>A pane's color, for code that draws in one and has no element there to ask. Null where the theme has no such key.</summary>
        public static object? Find(string key)
        {
            if (Application.Current is not { } app) return null;
            return app.TryFindResource("PaneResources") is ResourceDictionary pane && pane.Contains(key) ? pane[key] : app.TryFindResource(key);
        }

        // What the kit found out by itself. On, where an element has it, goes first.
        private static readonly DependencyProperty FoundProperty = DependencyProperty.RegisterAttached("Found", typeof(bool), typeof(PaneColors), new PropertyMetadata(false, OnChanged));

        /// <summary>Gives the element a pane's colors, or takes them away, unless it says itself what it is.</summary>
        internal static void Follow(DependencyObject element, bool pane) => element.SetValue(FoundProperty, pane);

        /// <summary>Whether that is a brush of a pane. A sidebar is the window, and a terminal is a pane.</summary>
        internal static bool IsPane(string? brush) => brush is not null
            && (brush is "TerminalBackgroundBrush" or "EditorBackgroundBrush" || brush.EndsWith("PaneBrush", StringComparison.Ordinal) && !brush.StartsWith("Side", StringComparison.Ordinal));

        // The set of colors the element has now. It is bound to the theme's, so a new theme brings the next one.
        private static readonly DependencyProperty SetProperty = DependencyProperty.RegisterAttached("Set", typeof(ResourceDictionary), typeof(PaneColors), new PropertyMetadata(null, SetChanged));

        private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not FrameworkElement element) return;
            string? on = GetOn(element) ?? (element.GetValue(FoundProperty) is true ? "Pane" : null);
            if (on == "Pane") element.SetResourceReference(SetProperty, "PaneResources");
            else if (on == "Window") element.SetResourceReference(SetProperty, "WindowResources");
            else element.ClearValue(SetProperty);
        }

        // Whether the color that the words in the element inherit was set here.
        private static readonly DependencyProperty HandsDownProperty = DependencyProperty.RegisterAttached("HandsDown", typeof(bool), typeof(PaneColors), new PropertyMetadata(false));

#if !(NET48 || WINDOWS)
        // In Avalonia a dictionary has one owner, and a second element with the same one is an error. So each has its own copy.
        private static readonly DependencyProperty CopyProperty = DependencyProperty.RegisterAttached("Copy", typeof(ResourceDictionary), typeof(PaneColors), new PropertyMetadata(null));

        private static ResourceDictionary? Copy(ResourceDictionary? set)
        {
            if (set is null) return null;
            var copy = new ResourceDictionary();
            foreach (object key in set.Keys) copy[key] = set[key];
            return copy;
        }
#endif

        private static void SetChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var merged = ((FrameworkElement)d).Resources.MergedDictionaries;
            var now = e.NewValue is ResourceDictionary { Count: > 0 } set ? set : null;
#if NET48 || WINDOWS
            int at = e.OldValue is ResourceDictionary old ? merged.IndexOf(old) : -1;
#else
            int at = d.GetValue(CopyProperty) is ResourceDictionary old ? merged.IndexOf(old) : -1;
            d.SetValue(CopyProperty, now = Copy(now));
#endif
            if (now is null) { if (at >= 0) merged.RemoveAt(at); }
            else if (at >= 0) merged[at] = now;
            else merged.Add(now);
            // A control has its words' color from its own style.
            if (d is Control) return;
            bool has = e.NewValue is ResourceDictionary { Count: > 0 };
            if (has && d.ReadLocalValue(TextElement.ForegroundProperty) == DependencyProperty.UnsetValue)
            {
                d.SetValue(HandsDownProperty, true);
                ((FrameworkElement)d).SetResourceReference(TextElement.ForegroundProperty, "TextBrush");
            }
            else if (!has && d.GetValue(HandsDownProperty) is true)
            {
                d.ClearValue(HandsDownProperty);
                d.ClearValue(TextElement.ForegroundProperty);
            }
        }
    }
}
