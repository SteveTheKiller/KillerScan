using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using KillerFamily.Controls;
using KillerScan.Services;

namespace KillerScan.Controls
{
    /// <summary>
    /// Who is logged in on each Windows PC: the tile in Scan's card, the column, and the login box where a PC tells only an
    /// administrator. Windows only. The names are people's, so they stay beside the devices in memory and never in them:
    /// a saved scan, a report, an export and the clipboard are made from the devices and can't contain one.
    /// </summary>
    public partial class ScanWorkspace
    {
        private const string UserColumnKey = "ColUser";
        private LoggedInColumn _userColumn = null!;
        private readonly ConditionalWeakTable<NetworkDevice, StrongBox<LoggedInAnswer>> _loggedIn = new();

        /// <summary>Who asks the PCs. Tests and demo mode have their own.</summary>
        internal ILoggedInSource LoggedInSource { get; set; } = new WindowsLoggedInSource();

        partial void AddUserColumn()
        {
            if (DemoMode) LoggedInSource = new DemoLoggedInSource();
            _userColumn = new LoggedInColumn(this)
            {
                Header = Loc("Str_Col_User"), Width = DataGridLength.Auto, MinWidth = 104, Visibility = Visibility.Collapsed,
                CellStyle = (Style)FindResource("DarkDataGridCell"), SortMemberPath = UserColumnKey
            };
            ResultsGrid.Columns.Insert(ResultsGrid.Columns.IndexOf(ColHost) + 1, _userColumn);
            ResultsGrid.Sorting += SortByUser;
            _active.Devices.CollectionChanged += KeepAnswers;
            ScanStarting += StopAsking;
        }

        partial void MapUserColumn(Dictionary<string, DataGridColumn> map) => map[UserColumnKey] = _userColumn;

        partial void NameUserColumn() => _userColumn.Header = Loc("Str_Col_User");

        partial void AddUserTile(List<CardTile> tiles)
        {
            // Not in "Scan without saving": that is for networks you don't know, and asking sends a login to devices there.
            if (_location.IsTemporary) return;
            bool asking = _askCts != null;
            tiles.Insert(1, new CardTile(char.ConvertFromUtf32(asking ? 0xE71A : 0xE77B), Loc(asking ? "Str_Btn_Stop" : "Str_Login_Users"), null,
                () => _ = AskWhoIsLoggedIn(), false, asking || !IsScanning && WindowsPcs().Count > 0) { Id = "LoggedInUsers", Icon = asking ? null : "people" });
        }

        private List<NetworkDevice> WindowsPcs() =>
            [.. ActiveDevices.Where(d => d.DeviceType.StartsWith("Windows", StringComparison.Ordinal)).OrderBy(d => d.IpSortKey)];

        internal LoggedInAnswer? AnswerOf(NetworkDevice device) => _loggedIn.TryGetValue(device, out var box) ? box.Value : null;

        /// <summary>Asks every Windows PC in the list, or stops asking.</summary>
        internal async Task AskWhoIsLoggedIn()
        {
            if (_askCts != null) { StopAsking(); return; }
            var pcs = WindowsPcs();
            if (_disposed || IsScanning || _location.IsTemporary || pcs.Count == 0) return;
            var names = pcs.ToDictionary(d => d.IpAddress, d => d.Hostname.Length > 0 ? d.Hostname : d.IpAddress);
            string typed = string.Empty;
            var told = new HashSet<string>();
            using var cts = new CancellationTokenSource();
            _askCts = cts;
            _statusBeforeAsking = Status;
            UpdateDeepScanButton();
            SayAsking(0, pcs.Count);
            _userColumn.Visibility = Visibility.Visible;
            try
            {
                await new LoggedInUsers(LoggedInSource).Ask([.. names.Keys], (count, refusedBy) =>
                {
                    if (_disposed) return null;
                    var box = new InputDialog(count, refusedBy == null ? null : names[refusedBy], typed) { Owner = Window.GetWindow(this) };
                    box.ShowDialog();
                    if (!box.Confirmed || cts.IsCancellationRequested) { box.ClearPassword(); return null; }
                    typed = box.Value;
                    return box.TakeLogin();
                }, (address, answer) =>
                {
                    if (_disposed) return;
                    // The device may have been scanned again since, which made it a new one.
                    if (ActiveDevices.FirstOrDefault(d => d.IpAddress == address) is { } device) Note(device, answer);
                    if (told.Add(address)) SayAsking(told.Count, pcs.Count);
                }, cts.Token);
            }
            finally
            {
                // Stop already tidied up, and by now a new round may be under way.
                if (_askCts == cts)
                {
                    _askCts = null;
                    int found = pcs.Count(pc => ActiveDevices.FirstOrDefault(d => d.IpAddress == pc.IpAddress) is { } device
                        && AnswerOf(device)?.Kind == LoggedInKind.Named);
                    // A rescan started meanwhile has its own things to say.
                    if (!IsScanning) StatusText.Text = string.Format(Loc("Str_Login_Done"), found, pcs.Count);
                    EndAsking();
                }
            }
        }

        private string _statusBeforeAsking = string.Empty, _askingStatus = string.Empty;

        private void SayAsking(int told, int all)
        {
            if (!IsScanning) StatusText.Text = _askingStatus = string.Format(Loc("Str_Login_Asking"), told, all);
        }

        // A PC that is being asked right now can take a while to give up. Nothing waits for it, and what it says is dropped.
        private void StopAsking()
        {
            if (_askCts is not { } asking) return;
            _askCts = null;
            asking.Cancel();
            if (_disposed) return;
            if (Status == _askingStatus) StatusText.Text = _statusBeforeAsking;
            EndAsking();
        }

        private void EndAsking()
        {
            ShowUserColumn();
            if (_filteredView is ListCollectionView { CustomSort: UserOrder } sorted) sorted.Refresh();
            UpdateDeepScanButton();
        }

        partial void ForgetLogin()
        {
            StopAsking();
            HeldLogin.Forget();
        }

        private void Note(NetworkDevice device, LoggedInAnswer answer)
        {
            _loggedIn.Remove(device);
            _loggedIn.Add(device, new StrongBox<LoggedInAnswer>(answer));
            if (_userColumn.GetCellContent(device) is TextBlock cell) Fill(cell, device);
        }

        // A device scanned again keeps its answer. A new scan has none, and the column goes until the next time.
        private void KeepAnswers(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (e is { Action: NotifyCollectionChangedAction.Replace, OldItems: [NetworkDevice old], NewItems: [NetworkDevice fresh] }
                && old.IpAddress == fresh.IpAddress && AnswerOf(old) is { } answer) Note(fresh, answer);
            else if (e.Action == NotifyCollectionChangedAction.Reset) ShowUserColumn();
        }

        partial void LookForAnswers(ref bool any) => any = HasAnswers;
        private bool HasAnswers => ActiveDevices.Any(d => AnswerOf(d) != null);
        private void ShowUserColumn() { if (!HasAnswers) _userColumn.Visibility = Visibility.Collapsed; }

        private void Fill(TextBlock cell, NetworkDevice? device)
        {
            var answer = device == null ? null : AnswerOf(device);
            (string text, string? why) = answer switch
            {
                null => (string.Empty, null),
                { Kind: LoggedInKind.Named } named => (named.Short, named.Short == named.Name ? null : named.Name),
                { Kind: LoggedInKind.Nobody } => (Loc("Str_Login_Nobody"), Loc("Str_Login_NobodyWhy")),
                { Kind: LoggedInKind.Refused } => (Loc("Str_Login_NoAccess"), Loc("Str_Login_NoAccessWhy")),
                _ => (Loc("Str_Login_NoAnswer"), Loc("Str_Login_NoAnswerWhy"))
            };
            cell.Text = text;
            cell.ToolTip = why;
            AutomationProperties.SetHelpText(cell, why ?? string.Empty);
            if (answer is { Kind: not LoggedInKind.Named })
            {
                cell.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
                cell.ClearValue(FlowDirectionProperty);
            }
            else
            {
                cell.ClearValue(TextBlock.ForegroundProperty);
                // Names read left to right in every language, like the host names beside them.
                cell.FlowDirection = FlowDirection.LeftToRight;
            }
        }

        private void SortByUser(object sender, DataGridSortingEventArgs e)
        {
            if (e.Column != _userColumn || _filteredView is not ListCollectionView view) return;
            e.Handled = true;
            bool down = _userColumn.SortDirection == ListSortDirection.Ascending;
            foreach (var column in ResultsGrid.Columns) column.SortDirection = null;
            _userColumn.SortDirection = down ? ListSortDirection.Descending : ListSortDirection.Ascending;
            view.CustomSort = new UserOrder(this, down);
        }

        /// <summary>Names first, from A to Z or back, then the PCs without one, then every other device by its address.</summary>
        private sealed class UserOrder(ScanWorkspace owner, bool down) : System.Collections.IComparer
        {
            public int Compare(object? x, object? y)
            {
                if (x is not NetworkDevice a || y is not NetworkDevice b) return 0;
                LoggedInAnswer? first = owner.AnswerOf(a), second = owner.AnswerOf(b);
                int order = Rank(first).CompareTo(Rank(second));
                if (order == 0 && first is { Kind: LoggedInKind.Named } one && second is { Kind: LoggedInKind.Named } two)
                {
                    order = string.Compare(one.Short, two.Short, StringComparison.CurrentCultureIgnoreCase);
                    if (down) order = -order;
                }
                return order != 0 ? order : a.IpSortKey.CompareTo(b.IpSortKey);
            }
            private static int Rank(LoggedInAnswer? answer) => answer == null ? 4 : (int)answer.Value.Kind;
        }

        /// <summary>The "Logged in" column. Its cells are filled from the answers, because the devices don't have them.</summary>
        private sealed class LoggedInColumn(ScanWorkspace owner) : DataGridColumn
        {
            protected override FrameworkElement GenerateElement(DataGridCell cell, object dataItem)
            {
                var text = new TextBlock
                {
                    Style = DataGridTextColumn.DefaultElementStyle, TextTrimming = TextTrimming.CharacterEllipsis,
                    HorizontalAlignment = HorizontalAlignment.Left
                };
                text.DataContextChanged += (_, _) => owner.Fill(text, text.DataContext as NetworkDevice);
                owner.Fill(text, dataItem as NetworkDevice);
                return text;
            }
            protected override FrameworkElement GenerateEditingElement(DataGridCell cell, object dataItem) => GenerateElement(cell, dataItem);
        }

        /// <summary>Made-up people for demo mode, whose PCs don't exist.</summary>
        private sealed class DemoLoggedInSource : ILoggedInSource
        {
            private static readonly string[] People = ["sarah", "mike", "", "anna.k", "frontdesk", "tom"];
            public LoggedInAnswer Ask(string address, AdminLogin? login, CancellationToken token) =>
                LoggedInAnswer.From(People[Math.Abs(address.Sum(letter => letter)) % People.Length]);
        }
    }
}
