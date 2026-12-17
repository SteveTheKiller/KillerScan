// Screen reader support for the terminal on Linux. Avalonia has no text pattern, so the terminal is a read-only
// document whose value is the text on screen, and a polite live region announces it when output changes.
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;

namespace KillerScan.Terminal
{
    internal sealed partial class TerminalControl
    {
        private TerminalAutomationPeer? _automationPeer;
        private Avalonia.Threading.DispatcherTimer? _automationTimer;
        private int _automationVersion = -1;

        protected override AutomationPeer OnCreateAutomationPeer() => _automationPeer ??= new TerminalAutomationPeer(this);

        // Output can change faster than a reader can speak, so changes are gathered for 200 ms.
        private void QueueAutomationUpdate()
        {
            if (_automationPeer == null || _closed) return;
            if (_automationTimer == null)
            {
                _automationTimer = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
                _automationTimer.Tick += (_, _) =>
                {
                    _automationTimer.Stop();
                    if (_closed || _automationVersion == _buf.Version) return;
                    _automationVersion = _buf.Version;
                    _automationPeer.Refresh();
                };
            }
            if (!_automationTimer.IsEnabled) _automationTimer.Start();
        }

        /// <summary>The rows on screen as text, one line each, without trailing blanks.</summary>
        internal string ScreenText()
        {
            int first = Math.Max(0, _buf.ScrollbackCount - _scroll);
            int last = Math.Min(_buf.TotalLines, first + _buf.Rows);
            var lines = new List<string>();
            for (int row = first; row < last; row++) lines.Add(string.Concat(_buf.LineAt(row).Select(cell => cell.Text)).TrimEnd());
            while (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
            return string.Join("\n", lines);
        }
    }

    internal sealed class TerminalAutomationPeer(TerminalControl terminal) : ControlAutomationPeer(terminal), IValueProvider
    {
        private string _value = string.Empty;

        protected override string GetClassNameCore() => "Terminal";
        protected override string? GetNameCore() => terminal.TryFindResource("Str_Workspace_Terminal", out var name) && name is string text ? text : "Terminal";
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Document;
        protected override bool IsControlElementCore() => true;
        protected override bool IsContentElementCore() => true;
        protected override AutomationLiveSetting GetLiveSettingCore() => AutomationLiveSetting.Polite;

        public bool IsReadOnly => true;
        public string? Value => _value = terminal.ScreenText();
        public void SetValue(string? value) => throw new InvalidOperationException("The terminal's text is read-only.");

        internal void Refresh()
        {
            string old = _value, now = terminal.ScreenText();
            if (old == now) return;
            _value = now;
            RaisePropertyChangedEvent(ValuePatternIdentifiers.ValueProperty, old, now);
        }
    }
}
