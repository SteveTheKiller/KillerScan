using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using System.Xml.Linq;

/// <summary>
/// A message written in paragraphs is shown in paragraphs. Each language is loaded out of the built app, because XAML
/// turns a line break into a space, &amp;#10; too, unless the text says xml:space="preserve".
/// </summary>
internal static class TextBreakTests
{
    internal static void Run()
    {
        Exception? failure = null;
        int checkedTexts = 0;
        var lost = new List<string>();
        var thread = new Thread(() =>
        {
            Application? app = null;
            try
            {
                app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
                foreach (string file in Directory.GetFiles(Path.Combine(TestRepository.Find().FullName, "Strings"), "*.xaml"))
                {
                    string name = Path.GetFileName(file);
                    var loaded = new ResourceDictionary { Source = new Uri("pack://application:,,,/KillerScan;component/Strings/" + name) };
                    foreach (var text in XDocument.Load(file, LoadOptions.PreserveWhitespace).Descendants())
                    {
                        string? key = (string?)text.Attribute(x + "Key");
                        if (key == null || Breaks(text.Value) == 0) continue;
                        checkedTexts++;
                        if (loaded[key] is not string shown || Breaks(shown) != Breaks(text.Value)) lost.Add(name + ": " + key);
                    }
                }
            }
            catch (Exception ex) { failure = ex; }
            finally
            {
                app?.Shutdown();
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        if (!thread.Join(TimeSpan.FromSeconds(60))) throw new TimeoutException("Loading every language timed out.");
        if (failure != null) throw failure;
        if (checkedTexts == 0) throw new InvalidOperationException("No text with a line break was found, so nothing was checked.");
        if (lost.Count > 0) throw new InvalidOperationException($"{lost.Count} of {checkedTexts} texts lose their line breaks:\n" + string.Join("\n", lost));
        Console.WriteLine($"PASS: all {checkedTexts} texts with line breaks keep them once the app has loaded their language.");
    }

    private static int Breaks(string text) => text.Trim().Count(letter => letter == '\n');
}
