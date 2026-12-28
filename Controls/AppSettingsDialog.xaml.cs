using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using KillerScan.Services;

namespace KillerScan.Controls
{
    /// <summary>The App Settings window. It only holds the boxes; Shell/AppSettings.cs binds each one
    /// to the value it shows and handles its clicks, so a change takes effect the moment it is made
    /// and Close simply closes.</summary>
    internal partial class AppSettingsDialog : Window
    {
        private string Loc(string key) => TryFindResource(key) as string ?? key;
        private bool _leaving;

        internal AppSettingsDialog()
        {
            InitializeComponent();
            Title = "KillerScan - " + Loc("Str_Settings_Title");
            var frames = BitmapDecoder.Create(new Uri("pack://application:,,,/Resources/ks-icon.ico"),
                BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames;
            TitleIcon.Source = frames[0];
            TaskbarIdentity.Track(this);
            Loaded += (_, _) =>
            {
                Anim.FadeIn(RootBorder);
                ShowShortcutsBox.Focus();
            };
            Closing += (_, e) => { if (!e.Cancel && Anim.FadeOutAndClose(this, ref _leaving)) e.Cancel = true; };
            // Ctrl+, opens this window, so pressing it again closes it, the way Escape does.
            PreviewKeyDown += (_, e) =>
            {
                if (e.Key == Key.OemComma && Keyboard.Modifiers == ModifierKeys.Control)
                {
                    e.Handled = true;
                    Close();
                }
            };
        }

        /// <summary>Shows it at the app's size, which it takes from the window it opens over.</summary>
        public new bool? ShowDialog()
        {
            KillerFamily.Windowing.DialogScale.Apply(this);
            return base.ShowDialog();
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();

        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            try { DragMove(); }
            catch (System.InvalidOperationException) { }   // the button was already up
        }
    }
}
