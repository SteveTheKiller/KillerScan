using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using KillerScan.Engine;
using KillerScan.Services;

/// <summary>The report's Bruised: one theme with its colors, and a choice saved in a reader's browser as Blood, Greed or
/// Cyanotic still shows that color. The report's own script runs here against a small page.</summary>
internal static class ReportBruisedTests
{
    // Just enough of a page for the report's theme and accent buttons.
    private const string Page = """
        function Node(){this.style={props:{},setProperty:function(n,v){this.props[n]=v},removeProperty:function(n){delete this.props[n]}};this.children=[];this.data={};this.className='';}
        Node.prototype.appendChild=function(c){this.children[this.children.length]=c};
        Node.prototype.setAttribute=function(n,v){this.data[n]=v};
        Node.prototype.getAttribute=function(n){return this.data[n]};
        if(!Array.prototype.forEach)Array.prototype.forEach=function(f){for(var i=0;i<this.length;i++)f(this[i],i)};
        var nodes={},writes=0;
        var document={documentElement:new Node(),createElement:function(){return new Node()},getElementById:function(id){return nodes[id]||(nodes[id]=new Node())}};
        var localStorage={data:{},getItem:function(k){return this.data.hasOwnProperty(k)?this.data[k]:null},setItem:function(k,v){writes++;this.data[k]=String(v)}};
        function open(){document.documentElement=new Node();nodes={};writes=0;REPORT();}
        function dot(list,name,key){var k=nodes[list].children;for(var i=0;i<k.length;i++)if(k[i].data[key]===name)return k[i];return null}
        function theme(name){dot('themesw',name,'data-t').onclick()}
        function accent(name){var k=nodes['accentsw'].children;for(var i=0;i<k.length;i++)if(k[i].title===name){k[i].onclick();return}throw new Error('no '+name)}
        function shown(){return document.documentElement.className+(nodes['accentrow'].style.display==='none'?'':'+accents')}
        function say(t){WScript.Echo(t)}
        """;

    internal static void Run()
    {
        // (what, the report's own theme, what the browser has saved, what the reader does, what shows then, what is saved then)
        Check("an export in Bruised green opens in green", "bruised-green", "", "", "theme-bruised-green+accents", "");
        foreach (var (old, color) in new[] { ("blood", "red"), ("greed", "green"), ("cyanotic", "blue") })
        {
            Check($"/theme {old} opens in {color}", old, "", "", $"theme-bruised-{color}+accents", "");
            Check($"a reader's saved {old} shows {color} and stays saved", "dark", $"ksTheme={old}", "", $"theme-bruised-{color}+accents", $"ksTheme={old}");
            Check($"a reader with {old} who goes to Mourning and back has {color} again", "dark", $"ksTheme={old}", "theme('mourning');open();theme('bruised');open()", $"theme-bruised-{color}+accents", $"ksBruised={color} ksMourning=purple ksTheme=bruised");
        }
        Check("/theme bruised opens in red", "bruised", "", "", "theme-bruised-red+accents", "");
        Check("another color of Bruised is kept, apart from the other themes' accent", "dark", "ksTheme=greed ksAccent=#50AEE8", "accent('Blue');open()", "theme-bruised-blue+accents", "ksAccent=#50AEE8 ksBruised=blue ksTheme=bruised");
        Check("Dark keeps its own accent", "greed", "ksAccent=#50AEE8", "theme('dark')", "theme-dark+accents", "ksAccent=#50AEE8 ksBruised=green ksTheme=dark");
        Check("/theme sepulchre opens in teal", "sepulchre", "", "", "theme-sepulchre-teal+accents", "");
        Check("a reader's saved Sepulchre stays teal", "dark", "ksTheme=sepulchre ksBruised=blue", "", "theme-sepulchre-teal+accents", "ksBruised=blue ksTheme=sepulchre");
        Check("an export in Sepulchre blue opens in blue", "sepulchre-blue", "", "", "theme-sepulchre-blue+accents", "");
        Check("Bruised and Sepulchre keep a color each", "bruised-green", "", "theme('sepulchre');accent('Purple');open();theme('bruised');open();theme('sepulchre');open()", "theme-sepulchre-purple+accents", "ksBruised=green ksSepulchre=purple ksTheme=sepulchre");

        Check("/theme mourning opens in purple", "mourning", "", "", "theme-mourning-purple+accents", "");
        Check("a reader's saved Mourning opens in purple", "dark", "ksTheme=mourning ksSepulchre=blue", "", "theme-mourning-purple+accents", "ksSepulchre=blue ksTheme=mourning");
        Check("Mourning keeps its own color", "mourning-green", "", "accent('Yellow');open();theme('sepulchre');open();theme('mourning');open()", "theme-mourning-yellow+accents", "ksMourning=yellow ksSepulchre=teal ksTheme=mourning");

        // Malaise and Ectoplasm are Delirium's teal and purple, and a reader who saved one still has it.
        Check("/theme delirium opens in red", "delirium", "", "", "theme-delirium-red+accents", "");
        Check("a reader's saved Delirium stays red", "dark", "ksTheme=delirium ksBruised=blue", "", "theme-delirium-red+accents", "ksBruised=blue ksTheme=delirium");
        foreach (var (old, color) in new[] { ("malaise", "teal"), ("ectoplasm", "purple") })
        {
            Check($"/theme {old} opens in {color}", old, "", "", $"theme-delirium-{color}+accents", "");
            Check($"a reader's saved {old} shows {color} and stays saved", "dark", $"ksTheme={old}", "", $"theme-delirium-{color}+accents", $"ksTheme={old}");
            Check($"a reader with {old} who goes to Mourning and back has {color} again", "dark", $"ksTheme={old}", "theme('mourning');open();theme('delirium');open()", $"theme-delirium-{color}+accents", $"ksDelirium={color} ksMourning=purple ksTheme=delirium");
        }

        // The command line names a color as the report does.
        foreach (var (name, opens) in new[] { ("delirium", "delirium-red"), ("delirium-blue", "delirium-blue"), ("malaise", "delirium-teal"), ("Ectoplasm", "delirium-purple"),("mourning", "mourning-purple"), ("mourning-teal", "mourning-teal"), ("bruised", "bruised-red"), ("Bruised-Green", "bruised-green"), ("cyanotic", "bruised-blue"), ("sepulchre", "sepulchre-teal"), ("sepulchre-yellow", "sepulchre-yellow") })
            if (Cli(name) is var (code, page) && (code != 0 || !page.Contains($" class='theme-{opens}'"))) throw new InvalidOperationException($"/theme {name} opens in {opens} (exit code {code}).");
        foreach (string name in new[] { "dark-blue", "bruised-pink", "bruised-", "exposure-red", "-red" })
            if (Cli(name).Code != 2) throw new InvalidOperationException($"/theme {name} is refused.");

        string html = Html("dark");
        foreach (string old in new[] { "blood", "greed", "cyanotic", "malaise", "ectoplasm" })
            if (html.Contains($"html.theme-{old}{{") || html.Contains($"['{old}',")) throw new InvalidOperationException($"{old} is no theme of its own in the report.");
        // The whole report changes with the color, so each has a palette of its own.
        foreach (string theme in new[] { "bruised", "mourning", "delirium", "sepulchre" })
        {
            var palettes = new List<string>();
            foreach (Accent accent in Enum.GetValues(typeof(Accent)))
            {
                string key = theme + "-" + accent.ToString().ToLowerInvariant(), start = "html.theme-" + key + "{";
                string line = html.Split('\n').FirstOrDefault(l => l.StartsWith(start, StringComparison.Ordinal)) ?? throw new InvalidOperationException($"{theme} has no palette in {accent}.");
                palettes.Add(line.Substring(line.IndexOf("--bg:", StringComparison.Ordinal), 60));
                if (!html.Contains($"'{key}':[")) throw new InvalidOperationException($"{theme} has no logo in {accent}.");
            }
            if (palettes.Distinct().Count() != 8) throw new InvalidOperationException($"Each color of {theme} has its own palette.");
        }
        Console.WriteLine("PASS: the report's themes with colors of their own.");
    }

    private static (int Code, string Page) Cli(string theme)
    {
        string path = Path.Combine(Path.GetTempPath(), "KillerScan-ReportTheme-" + Guid.NewGuid().ToString("N") + ".html");
        try
        {
            string exe = Path.Combine(AppContext.BaseDirectory, "KillerScan.exe");
            using var process = Process.Start(new ProcessStartInfo(exe, $"scan /demo /html /quiet /theme {theme} /export \"{path}\"")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true })!;
            process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return (process.ExitCode, File.Exists(path) ? File.ReadAllText(path) : "");
        }
        finally { File.Delete(path); }
    }

    private static string Html(string theme) => ReportExport.BuildHtml([new NetworkDevice { IpAddress = "192.0.2.10" }], "192.0.2.0/24", theme);

    private static void Check(string what, string theme, string saved, string act, string shows, string keeps)
    {
        string html = Html(theme);
        int from = html.IndexOf("var THEMES=", StringComparison.Ordinal), to = html.IndexOf("var tbl=", StringComparison.Ordinal);
        string script = Page + "\r\nfunction REPORT(){\r\n" + html.Substring(from, to - from) + "\r\n}\r\n"
            + string.Concat(saved.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(s => $"localStorage.data['{s.Split('=')[0]}']='{s.Split('=')[1]}';\r\n"))
            + "open();" + act + ";var keys=[];for(var k in localStorage.data)keys.push(k+'='+localStorage.data[k]);keys.sort();say(shown()+'|'+keys.join(' '));";
        string path = Path.Combine(Path.GetTempPath(), "KillerScan-ReportBruised-" + Guid.NewGuid().ToString("N") + ".js");
        File.WriteAllText(path, script);
        try
        {
            using var process = Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cscript.exe"), "//nologo //E:jscript \"" + path + "\"")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true })!;
            string found = process.StandardOutput.ReadToEnd().Trim(), error = process.StandardError.ReadToEnd().Trim();
            process.WaitForExit();
            if (found != shows + "|" + keeps) throw new InvalidOperationException($"Report, {what}: expected {shows}|{keeps}, got {found} {error}");
        }
        finally { File.Delete(path); }
    }
}
