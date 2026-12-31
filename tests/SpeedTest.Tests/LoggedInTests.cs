using System;
using System.Collections.Generic;
using System.Linq;
using System.Security;
using System.Threading;
using KillerScan.Services;

/// <summary>
/// Asking Windows PCs who is logged in (issue 16), without a network: KillerScan's own account first, a typed login only
/// where that is refused, one PC at a time until a PC takes it, a stop at the first refusal, and nothing held afterwards.
/// </summary>
internal static class LoggedInTests
{
    /// <summary>Stands in for the PCs, and writes down who was asked with which login.</summary>
    private sealed class Pcs(Func<string, string?, LoggedInAnswer> answer) : ILoggedInSource
    {
        internal readonly List<(string Address, string? Login)> Asked = [];
        public LoggedInAnswer Ask(string address, AdminLogin? login, CancellationToken token)
        {
            lock (Asked) Asked.Add((address, login?.Name));
            return answer(address, login?.Name);
        }
        internal string[] With(string? login) => [.. Asked.Where(a => a.Login == login).Select(a => a.Address)];
    }

    private static readonly LoggedInAnswer Refused = new(LoggedInKind.Refused), NoAnswer = new(LoggedInKind.NoAnswer), Nobody = new(LoggedInKind.Nobody);
    private static LoggedInAnswer Named(string name) => new(LoggedInKind.Named, name);
    private static int _checks;

    internal static void Run()
    {
        OwnAccount();
        LoginOnlyWhereRefused();
        StopsAtFirstRefusal();
        AcceptedLoginGoesOn();
        SilentPcProvesNothing();
        HeldLoginGoesToOneFirst();
        CancelLeavesNothing();
        Forgotten();
        ForgottenWhileAsking();
        BrokenSource();
        SilentPcHasALimit();
        StopEndsTheWait();
        HostileName();
        WindowsErrors();
        Console.WriteLine($"PASS: logged-in users, {_checks} checks.");
    }

    // Where KillerScan's own account is enough, nobody is asked for a login.
    private static void OwnAccount()
    {
        var pcs = new Pcs((address, _) => address == "10.0.0.1" ? Named("PC\\sarah") : Nobody);
        var (answers, boxes) = Ask(pcs, ["10.0.0.1", "10.0.0.2"]);
        Check(boxes.Count == 0, "no box when every PC answers");
        Check(answers["10.0.0.1"] == Named("PC\\sarah") && answers["10.0.0.2"] == Nobody, "both answers are reported");
        Check(HeldLogin.Current == null, "no login is held");
    }

    // The login goes to the PCs that refused, and to no other device.
    private static void LoginOnlyWhereRefused()
    {
        var pcs = new Pcs((address, login) => address switch
        {
            "10.0.0.1" => Named("sarah"), "10.0.0.2" => NoAnswer, _ => login == null ? Refused : Named("mike")
        });
        var (answers, boxes) = Ask(pcs, ["10.0.0.1", "10.0.0.2", "10.0.0.3", "10.0.0.4"], "ACME\\admin");
        Check(boxes.SequenceEqual([(2, (string?)null)]), "the box counts the PCs that refused");
        Check(pcs.With("ACME\\admin").OrderBy(a => a).SequenceEqual(["10.0.0.3", "10.0.0.4"]), "the login goes only to the PCs that refused");
        Check(answers["10.0.0.3"] == Named("mike") && answers["10.0.0.4"] == Named("mike"), "the login's answers are reported");
        Check(HeldLogin.Current?.Name == "ACME\\admin", "a login that worked is held for the next time");

        // The next time it is used without a box.
        pcs.Asked.Clear();
        (_, boxes) = Ask(pcs, ["10.0.0.3", "10.0.0.4"]);
        Check(boxes.Count == 0 && pcs.With("ACME\\admin").Length == 2, "the held login is used again without asking");
        HeldLogin.Forget();
    }

    // A wrong password tried on every PC would lock the account.
    private static void StopsAtFirstRefusal()
    {
        var pcs = new Pcs((_, login) => login == "good" ? Nobody : Refused);
        var (_, boxes) = Ask(pcs, ["10.0.0.1", "10.0.0.2", "10.0.0.3"], "typo", "good");
        Check(pcs.With("typo").SequenceEqual(["10.0.0.1"]), "a refused login is tried on one PC only");
        Check(boxes.SequenceEqual([(3, (string?)null), (3, "10.0.0.1")]), "the second box names the PC that refused");
        // The PC that refused goes to the end, so a login for one of the others gets its turn.
        Check(pcs.With("good").First() == "10.0.0.2" && pcs.With("good").Length == 3, "the next login starts with the next PC and goes to all");
        HeldLogin.Forget();
    }

    // Once a PC has taken the login it isn't a typing mistake, so a PC without rights for it doesn't stop the rest.
    private static void AcceptedLoginGoesOn()
    {
        var pcs = new Pcs((address, login) => login == null || address == "10.0.0.2" ? Refused : Named("anna"));
        var (answers, boxes) = Ask(pcs, ["10.0.0.1", "10.0.0.2", "10.0.0.3"], "admin");
        Check(boxes.Count == 1 && answers["10.0.0.2"] == Refused && answers["10.0.0.3"] == Named("anna"), "a later refusal stops nothing");
        HeldLogin.Forget();
    }

    // A PC that doesn't answer says nothing about the login: the next one still decides, alone.
    private static void SilentPcProvesNothing()
    {
        var pcs = new Pcs((address, login) => login == null ? Refused : address == "10.0.0.1" ? NoAnswer : Refused);
        Ask(pcs, ["10.0.0.1", "10.0.0.2", "10.0.0.3"], "typo");
        Check(pcs.With("typo").SequenceEqual(["10.0.0.1", "10.0.0.2"]), "a silent PC is no proof that the login works");
        Check(HeldLogin.Current == null, "a refused login is not held");

        pcs = new Pcs((_, login) => login == null ? Refused : NoAnswer);
        Ask(pcs, ["10.0.0.1", "10.0.0.2"], "admin");
        Check(HeldLogin.Current == null, "a login no PC answered is not held");
    }

    // The password can have changed since the login was held, or the network can be another one. Then it is a wrong login like
    // any other, and it goes to one PC before it goes to all.
    private static void HeldLoginGoesToOneFirst()
    {
        string[] many = [.. Enumerable.Range(1, 40).Select(i => "10.0.2." + i)];
        var login = Login("ACME\\admin");
        HeldLogin.Hold(login);
        var pcs = new Pcs((_, _) => Refused);
        var (_, boxes) = Ask(pcs, many);
        Check(pcs.With("ACME\\admin").Length == 1, $"a held login that is wrong by now goes to one PC, not to {pcs.With("ACME\\admin").Length}");
        Check(boxes.SequenceEqual([(40, (string?)null)]), "then the login is asked for");
        Check(HeldLogin.Current == null && login.IsForgotten, "a held login that is refused is forgotten");

        // A PC that never takes it is no reason to forget it while another one did.
        pcs = new Pcs((address, typed) => typed == null || address == "10.0.0.1" ? Refused : Named("mike"));
        Ask(pcs, ["10.0.0.1", "10.0.0.2"], "typo", "ACME\\admin");
        Check(HeldLogin.Current?.Name == "ACME\\admin", "the login that worked is held");
        pcs.Asked.Clear();
        (var answers, boxes) = Ask(pcs, ["10.0.0.1", "10.0.0.2"]);
        Check(boxes.Count == 0 && HeldLogin.Current != null, "the PC that took it before is asked first");
        Check(answers["10.0.0.1"] == Refused && answers["10.0.0.2"] == Named("mike"), "and the other one stays without access");
        HeldLogin.Forget();

        // Silence isn't a yes here either.
        HeldLogin.Hold(Login("old"));
        pcs = new Pcs((address, typed) => typed == null ? Refused : typed == "new" ? Nobody : address == "10.0.0.1" ? NoAnswer : Refused);
        (_, boxes) = Ask(pcs, ["10.0.0.1", "10.0.0.2", "10.0.0.3"], "new");
        Check(boxes.Count == 1 && pcs.With("old").SequenceEqual(["10.0.0.1", "10.0.0.2"]), "a silent PC is no proof that the held login still works");
        Check(HeldLogin.Current?.Name == "new", "the new login takes its place");
        HeldLogin.Forget();

        // Closing to the tray in the middle of it opens no box.
        HeldLogin.Hold(Login("ACME\\admin"));
        pcs = new Pcs((_, typed) => { if (typed != null) HeldLogin.Forget(); return Refused; });
        (_, boxes) = Ask(pcs, ["10.0.0.1", "10.0.0.2"]);
        Check(boxes.Count == 0 && pcs.With("ACME\\admin").Length == 1, "a login forgotten meanwhile ends the round");
    }

    private static void CancelLeavesNothing()
    {
        var typed = new List<AdminLogin>();
        var pcs = new Pcs((_, _) => Refused);
        var (answers, boxes) = Ask(pcs, ["10.0.0.1", "10.0.0.2"], typed);
        Check(boxes.Count == 1 && answers.Values.All(a => a == Refused) && pcs.Asked.Count == 2, "Cancel asks nobody again");
        Ask(pcs, ["10.0.0.1"], typed, "typo");
        Check(typed.Count == 1 && typed[0].IsForgotten, "a refused login is wiped at once");
    }

    private static void Forgotten()
    {
        var login = Login("ACME\\admin");
        HeldLogin.Hold(login);
        HeldLogin.Forget();
        Check(HeldLogin.Current == null && login.IsForgotten, "Forget drops the login");
        Check(Throws<ObjectDisposedException>(() => _ = login.Password), "a forgotten password can't be read");
        Check(!Convert.ToString(login)!.Contains("admin"), "a login never prints itself");
        var first = Login("one"); HeldLogin.Hold(first); HeldLogin.Hold(Login("two"));
        Check(first.IsForgotten && HeldLogin.Current?.Name == "two", "a new login wipes the one before");
        HeldLogin.Forget();
    }

    // The window closes to the tray while the PCs are being asked: no PC gets the login after that.
    private static void ForgottenWhileAsking()
    {
        int left = 0;
        var pcs = new Pcs((_, login) =>
        {
            if (login == null) return Refused;
            if (Interlocked.Increment(ref left) == 1) return Named("sarah");
            HeldLogin.Forget();
            return Nobody;
        });
        string[] many = [.. Enumerable.Range(1, 200).Select(i => "10.0.1." + i)];
        Ask(pcs, many, "admin");
        Check(pcs.With("admin").Length < 100, "asking stops once the login is forgotten");
        Check(HeldLogin.Current == null, "it stays forgotten");
    }

    // An error from Windows is an answer that didn't come, never an error message that could end up in a crash report.
    private static void BrokenSource()
    {
        var (answers, _) = Ask(new Pcs((_, _) => throw new InvalidOperationException("boom")), ["10.0.0.1"]);
        Check(answers["10.0.0.1"] == NoAnswer, "an unexpected error counts as no answer");
    }

    // A PC can take the connection and then say nothing. It gets its time and no more, the others don't wait for it, and
    // what it says later is dropped.
    private static void SilentPcHasALimit()
    {
        Check(LoggedInUsers.Longest <= TimeSpan.FromSeconds(10), "ten seconds are the most a PC gets");
        using var speaks = new ManualResetEventSlim();
        bool gaveUp = false;
        var limit = TimeSpan.FromMilliseconds(800);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var told = new List<(string Address, LoggedInAnswer Answer, TimeSpan At)>();
        var silent = new Silent("10.0.0.1", speaks, token => gaveUp = token.IsCancellationRequested);
        // More PCs than are asked at once, all behind the silent one.
        string[] all = ["10.0.0.1", .. Enumerable.Range(2, 60).Select(i => "10.0.0." + i)];
        var asking = new LoggedInUsers(silent, limit).Ask(all, (_, _) => null, (address, answer) => { lock (told) told.Add((address, answer, clock.Elapsed)); }, CancellationToken.None);
        bool ended = asking.Wait(TimeSpan.FromSeconds(4));
        var took = clock.Elapsed;
        speaks.Set();
        Check(ended && took < TimeSpan.FromSeconds(2.5), $"a silent PC has a limit, not {took.TotalSeconds:0.0} s");
        Check(told.Single(t => t.Address == "10.0.0.1").Answer == NoAnswer, "past the limit it counts as no answer");
        Check(told.Count(t => t.Answer == Nobody && t.At < limit) == 60, "the others are told without waiting for it");
        Thread.Sleep(300);
        Check(told.Count == all.Length, "what it says later is dropped");
        Check(gaveUp, "the question is told that nobody waits for it anymore");

        // With a typed login the PCs are asked one after another, so a silent one there holds up the next by its limit only.
        using var never = new ManualResetEventSlim();
        var second = new Silent("10.0.0.1", never, _ => { }, login => login == null ? Refused : Named("anna"));
        var answers = new Dictionary<string, LoggedInAnswer>();
        clock.Restart();
        ended = new LoggedInUsers(second, limit).Ask(["10.0.0.1", "10.0.0.2"], (_, _) => Login("admin"), (address, answer) => { lock (answers) answers[address] = answer; }, CancellationToken.None)
            .Wait(TimeSpan.FromSeconds(4));
        never.Set();
        Check(ended && answers["10.0.0.1"] == NoAnswer && answers["10.0.0.2"] == Named("anna"), "with a login, too");
        HeldLogin.Forget();
    }

    // Stop, and the window closing: nothing waits for a PC that is still thinking.
    private static void StopEndsTheWait()
    {
        using var speaks = new ManualResetEventSlim();
        using var stop = new CancellationTokenSource();
        int told = 0;
        var asking = new LoggedInUsers(new Silent("10.0.0.1", speaks, _ => { }), TimeSpan.FromSeconds(30)).Ask(["10.0.0.1"], (_, _) => null, (_, _) => told++, stop.Token);
        Thread.Sleep(200);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        stop.Cancel();
        bool ended = asking.Wait(TimeSpan.FromSeconds(3));
        var took = clock.Elapsed;
        speaks.Set();
        Check(ended && took < TimeSpan.FromSeconds(1), $"Stop ends it at once, not after {took.TotalSeconds:0.0} s");
        Check(told == 0, "a stopped question tells nothing");
    }

    /// <summary>One PC that takes the question and doesn't answer until it is let go. The others say what they are told to.</summary>
    private sealed class Silent(string address, ManualResetEventSlim speaks, Action<CancellationToken> after, Func<string?, LoggedInAnswer>? others = null) : ILoggedInSource
    {
        public LoggedInAnswer Ask(string asked, AdminLogin? login, CancellationToken token)
        {
            if (asked != address || others != null && login == null) return others?.Invoke(login?.Name) ?? Nobody;
            speaks.Wait(TimeSpan.FromSeconds(20));
            after(token);
            return Named("late");
        }
    }

    // The name comes from the other PC, so it is as untrusted as any other text from the network.
    private static void HostileName()
    {
        Check(LoggedInAnswer.From(null) == Nobody && LoggedInAnswer.From("  ") == Nobody, "no name means nobody");
        Check(LoggedInAnswer.From("ACME\\sarah").Short == "sarah", "the list leaves the domain off");
        Check(LoggedInAnswer.From("sarah").Short == "sarah" && LoggedInAnswer.From("ACME\\").Short == "ACME\\", "a name without a domain stays whole");
        Check(LoggedInAnswer.From(new string('x', 5000)).Name.Length <= 255, "a name has a limit");
        Check(LoggedInAnswer.From("a\r\nb\tc").Name == "a b c", "a name stays on one line");
    }

    private static void WindowsErrors()
    {
        Check(WindowsLoggedInSource.Meaning(new UnauthorizedAccessException()) == Refused, "access denied is a refusal");
        foreach (uint refused in new uint[] { 0x80070005, 0x8007052E, 0x80070775, 0x80070533, 0x8007052F })
            Check(WindowsLoggedInSource.Meaning(new System.Runtime.InteropServices.COMException("", unchecked((int)refused))) == Refused, $"0x{refused:X8} is a refusal");
        Check(WindowsLoggedInSource.Meaning(new System.Runtime.InteropServices.COMException("", unchecked((int)0x800706BA))) == NoAnswer, "an unreachable PC is no answer");
        Check(WindowsLoggedInSource.Meaning(new TimeoutException()) == NoAnswer, "a timeout is no answer");
        // This PC, over the real interface: Windows takes no login for itself, so it is asked without one.
        var own = new WindowsLoggedInSource().Ask("127.0.0.1", null, CancellationToken.None);
        Check(own.Kind is LoggedInKind.Named or LoggedInKind.Nobody, $"this PC answers for itself, not {own.Kind}");
    }

    private static (Dictionary<string, LoggedInAnswer> Answers, List<(int, string?)> Boxes) Ask(Pcs pcs, string[] addresses, params string[] logins) =>
        Ask(pcs, addresses, [], logins);

    private static (Dictionary<string, LoggedInAnswer> Answers, List<(int, string?)> Boxes) Ask(Pcs pcs, string[] addresses, List<AdminLogin> typed, params string[] logins)
    {
        var answers = new Dictionary<string, LoggedInAnswer>();
        var boxes = new List<(int, string?)>();
        var turns = new Queue<string>(logins);
        var asking = new LoggedInUsers(pcs).Ask(addresses, (count, refusedBy) =>
        {
            boxes.Add((count, refusedBy));
            if (turns.Count == 0) return null;
            var login = Login(turns.Dequeue());
            typed.Add(login);
            return login;
        }, (address, answer) => { lock (answers) answers[address] = answer; }, CancellationToken.None);
        if (!asking.Wait(TimeSpan.FromSeconds(30))) throw new TimeoutException("Asking didn't end.");
        return (answers, boxes);
    }

    private static AdminLogin Login(string name)
    {
        var password = new SecureString();
        foreach (char letter in "test only") password.AppendChar(letter);
        return new AdminLogin(name, password);
    }

    private static bool Throws<T>(Action act) where T : Exception
    {
        try { act(); return false; } catch (T) { return true; }
    }

    private static void Check(bool ok, string what)
    {
        _checks++;
        if (!ok) throw new InvalidOperationException("Logged-in users: " + what + ".");
    }
}
