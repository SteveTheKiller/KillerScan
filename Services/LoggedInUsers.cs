using System.Security;
using System.Text.RegularExpressions;
using System.Threading;

namespace KillerScan.Services
{
    /// <summary>What a PC said when asked who is logged in. Refused covers a wrong login and one without administrator
    /// rights there, because Windows can answer both the same way.</summary>
    internal enum LoggedInKind { Named, Nobody, NoAnswer, Refused }

    internal readonly record struct LoggedInAnswer(LoggedInKind Kind, string Name = "")
    {
        private const int LongestName = 255;

        /// <summary>The answer for the name Windows gave, which comes from another device and is trusted for nothing.</summary>
        internal static LoggedInAnswer From(string? name)
        {
            string clean = Regex.Replace(name ?? string.Empty, @"[\s\p{C}]+", " ").Trim();
            if (clean.Length > LongestName) clean = clean.Substring(0, LongestName);
            return clean.Length == 0 ? new(LoggedInKind.Nobody) : new(LoggedInKind.Named, clean);
        }

        /// <summary>The name without its domain or PC name.</summary>
        internal string Short
        {
            get
            {
                int slash = Name.LastIndexOf('\\');
                return slash >= 0 && slash < Name.Length - 1 ? Name.Substring(slash + 1) : Name;
            }
        }
    }

    /// <summary>
    /// An administrator's name and password, for as long as KillerScan is open. It is only ever in memory: nothing here can
    /// be serialized, and it has no text of its own that a log or a message could pick up.
    /// </summary>
    internal sealed class AdminLogin(string name, SecureString password) : IDisposable
    {
        internal string Name { get; } = name;
        internal SecureString Password => IsForgotten ? throw new ObjectDisposedException(nameof(AdminLogin)) : password;
        internal bool IsForgotten { get; private set; }

        private readonly HashSet<string> _takenBy = [];

        /// <summary>Notes a PC that took the login. False for any other answer: silence proves nothing.</summary>
        internal bool Took(string address, LoggedInAnswer answer)
        {
            if (answer.Kind is not (LoggedInKind.Named or LoggedInKind.Nobody)) return false;
            lock (_takenBy) _takenBy.Add(address);
            return true;
        }
        internal bool WasTakenBy(string address) { lock (_takenBy) return _takenBy.Contains(address); }

        public void Dispose() { IsForgotten = true; password.Dispose(); }
    }

    /// <summary>The one login KillerScan holds on to, once a PC has taken it. Closing the window forgets it, to the tray too.</summary>
    internal static class HeldLogin
    {
        internal static AdminLogin? Current { get; private set; }

        internal static void Hold(AdminLogin login)
        {
            if (ReferenceEquals(Current, login)) return;
            Forget();
            Current = login;
        }

        internal static void Forget()
        {
            var login = Current;
            Current = null;
            login?.Dispose();
        }
    }

    /// <summary>Asks one PC. The app's own is <see cref="WindowsLoggedInSource"/>.</summary>
    internal interface ILoggedInSource
    {
        LoggedInAnswer Ask(string address, AdminLogin? login, CancellationToken token);
    }

    /// <summary>
    /// Asks a list of PCs who is logged in. KillerScan's own account goes first. Where a PC refuses it, a login is asked for
    /// and sent to those PCs alone, one after the other until one of them takes it. The first refusal before that stops, so
    /// a typing mistake can't lock the account. The held login goes the same way every time.
    /// </summary>
    internal sealed class LoggedInUsers(ILoggedInSource source, TimeSpan? longest = null)
    {
        private const int AtOnce = 16;

        /// <summary>How long a PC has for its answer, all in. Windows' own limit starts only after it is connected: a PC that
        /// takes the connection and says nothing kept a question open for over a minute.</summary>
        internal static readonly TimeSpan Longest = TimeSpan.FromSeconds(10);
        private readonly TimeSpan _longest = longest ?? Longest;

        /// <param name="askLogin">Shows the login box: how many PCs need it and which one refused the last login, or null.
        /// Returns null for Cancel.</param>
        /// <param name="report">Called once or more for each address, where Ask was called from.</param>
        internal async Task Ask(IReadOnlyList<string> addresses, Func<int, string?, AdminLogin?> askLogin,
            Action<string, LoggedInAnswer> report, CancellationToken token)
        {
            var refusing = await AskAll(addresses, null, report, token);
            // A held login can be wrong by now: the password was changed, or this is another network. So it goes to one PC first,
            // like a typed one, and to a PC that took it before if there is one, because others can refuse it every time.
            var held = HeldLogin.Current;
            if (held != null) refusing = [.. refusing.OrderBy(address => held.WasTakenBy(address) ? 0 : 1)];

            string? refusedBy = null;
            while (refusing.Count > 0 && !token.IsCancellationRequested)
            {
                if ((held ?? askLogin(refusing.Count, refusedBy)) is not { } login) return;
                refusedBy = null;
                bool works = false;
                try
                {
                    while (refusing.Count > 0 && refusedBy == null && !works)
                    {
                        string address = refusing[0];
                        var answer = await AskOne(address, login, token);
                        if (token.IsCancellationRequested || login.IsForgotten) return;
                        report(address, answer);
                        refusing.RemoveAt(0);
                        if (answer.Kind == LoggedInKind.Refused) { refusing.Add(address); refusedBy = address; }
                        else works = login.Took(address, answer);
                    }
                    if (works) HeldLogin.Hold(login);
                }
                finally { if (!works && login != held) login.Dispose(); }
                if (!works)
                {
                    if (held == null) continue;
                    // No PC answered it, so nothing speaks against it.
                    if (refusedBy == null) return;
                    // Nobody typed it just now, so the box asks without a word about a refusal.
                    HeldLogin.Forget();
                    held = null;
                    refusedBy = null;
                    continue;
                }
                await AskAll(refusing, login, report, token);
                return;
            }
        }

        // The addresses that refused, in the order they were given.
        private async Task<List<string>> AskAll(IReadOnlyList<string> addresses, AdminLogin? login, Action<string, LoggedInAnswer> report, CancellationToken token)
        {
            var refused = new HashSet<string>();
            using var gate = new SemaphoreSlim(AtOnce);
            await Task.WhenAll(addresses.Select(async address =>
            {
                await gate.WaitAsync();
                try
                {
                    if (token.IsCancellationRequested || login?.IsForgotten == true) return;
                    var answer = await AskOne(address, login, token);
                    if (token.IsCancellationRequested || login?.IsForgotten == true) return;
                    if (answer.Kind == LoggedInKind.Refused) lock (refused) refused.Add(address);
                    login?.Took(address, answer);
                    report(address, answer);
                }
                finally { gate.Release(); }
            }));
            return [.. addresses.Where(refused.Contains)];
        }

        // Windows can't be interrupted once it waits for a PC. So the question is left behind when its time is up or somebody
        // stops, and what it says after that is dropped. Its own thread, because a silent PC would hold on to a shared one.
        private async Task<LoggedInAnswer> AskOne(string address, AdminLogin? login, CancellationToken token)
        {
            using var over = CancellationTokenSource.CreateLinkedTokenSource(token);
            var until = over.Token;
            var question = Task.Factory.StartNew(() =>
            {
                try { return source.Ask(address, login, until); }
                // Whatever goes wrong with one PC is that PC not answering.
                catch (Exception) { return new LoggedInAnswer(LoggedInKind.NoAnswer); }
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            var first = await Task.WhenAny(question, Task.Delay(_longest, until));
            over.Cancel();
            return first == question ? await question : new LoggedInAnswer(LoggedInKind.NoAnswer);
        }
    }
}
