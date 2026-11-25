using System;
using System.Threading.Tasks;
using KillerScan.Services;

// Device text copied to the clipboard cannot carry a pasted command or a spreadsheet formula.
internal static class ClipboardTextTests
{
    public static Task Run()
    {
        Require(ReportExport.ClipboardText("host\r\nrm -rf ~\u001b[2J\u0085\u009b\u007f") == "hostrm -rf ~[2J",
            "C0, DEL and C1 controls are stripped from a copied value.");
        Require(ReportExport.ClipboardText("printer.local") == "printer.local", "Plain text copies unchanged.");
        Require(ReportExport.ClipboardText(null) == "", "A missing value copies as empty text.");

        string details = ReportExport.ClipboardDetails("192.0.2.10", "=HYPERLINK(\"x\")\t\n", "aa:bb", "+Vendor", "Printer", "-");
        Require(details == "192.0.2.10\t'=HYPERLINK(\"x\")\taa:bb\t'+Vendor\tPrinter\t-",
            "Tab-joined details strip controls inside fields and keep formulas inert: " + details);

        Console.WriteLine("PASS: clipboard copies of device text strip controls and keep formulas inert.");
        return Task.CompletedTask;
    }

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
