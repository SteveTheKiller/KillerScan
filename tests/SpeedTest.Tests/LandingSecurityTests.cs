using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

// The landing site runs no inline script, its CSP refuses inline script, and the analytics
// loader is pinned with SRI.
internal static class LandingSecurityTests
{
    public static Task Run()
    {
        string site = Path.Combine(TestRepository.Find().FullName, "scan-landing");
        foreach (string page in Directory.GetFiles(site, "*.html"))
        {
            string html = File.ReadAllText(page);
            foreach (Match script in Regex.Matches(html, "<script\\b[^>]*>", RegexOptions.IgnoreCase))
            {
                Require(script.Value.Contains(" src="), Path.GetFileName(page) + " has an inline script: " + script.Value);
                if (script.Value.Contains("koya.thekiller.net"))
                    Require(script.Value.Contains("integrity=\"sha384-") && script.Value.Contains("crossorigin=\"anonymous\""),
                        Path.GetFileName(page) + " loads analytics without SRI.");
            }
            Require(!Regex.IsMatch(html, "\\son[a-z]+\\s*=", RegexOptions.IgnoreCase), Path.GetFileName(page) + " has an inline event handler.");
        }
        string headers = File.ReadAllText(Path.Combine(site, "_headers"));
        string scriptSrc = Regex.Match(headers, "script-src[^;]*").Value;
        Require(scriptSrc.Length > 0 && !scriptSrc.Contains("'unsafe-inline'"), "The CSP still allows inline script: " + scriptSrc);

        Console.WriteLine("PASS: the landing site runs no inline script and pins its analytics loader.");
        return Task.CompletedTask;
    }

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
