using System;
using System.Windows;
using System.Windows.Threading;

namespace KillerScan.Controls
{
    internal static class StartupFade
    {
        internal static void In(UIElement content)
        {
            content.Opacity = 1;
            if (!Anim.Enabled) return;

            Anim.FadeIn(content);
            // Finish on the dispatcher even if the composition animation never advances.
            // The main window must not remain invisible in a restricted desktop.
            var finish = new DispatcherTimer(DispatcherPriority.Normal, content.Dispatcher)
            {
                Interval = Anim.Length(Anim.FadeMs + 100).TimeSpan
            };
            finish.Tick += Complete;
            finish.Start();

            void Complete(object? sender, EventArgs e)
            {
                finish.Stop();
                finish.Tick -= Complete;
                content.BeginAnimation(UIElement.OpacityProperty, null);
                content.Opacity = 1;
            }
        }
    }
}
