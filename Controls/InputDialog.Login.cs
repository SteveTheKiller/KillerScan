using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using KillerScan.Services;

namespace KillerScan.Controls
{
    /// <summary>
    /// The login box: the text prompt with a password under the name. It opens where Windows PCs tell only an administrator
    /// who is logged in. The password leaves it as a SecureString and is never text in KillerScan.
    /// </summary>
    internal partial class InputDialog
    {
        private readonly PasswordBox? _password;

        /// <param name="count">How many PCs need the login.</param>
        /// <param name="refusedBy">The PC that refused the last login, or null the first time.</param>
        /// <param name="name">The name typed last time, to correct or replace.</param>
        internal InputDialog(int count, string? refusedBy, string name) : this(LocaleManager.Loc("Str_Login_Head"), string.Empty,
            LocaleManager.Loc("Str_Ssh_User"), name, LocaleManager.Loc("Str_Login_Ask"), LocaleManager.Loc("Str_Btn_Cancel"))
        {
            Width = 400;
            HeadingText.FontWeight = FontWeights.SemiBold;
            var body = (StackPanel)DetailText.Parent;
            int above = body.Children.IndexOf(DetailText), below = body.Children.IndexOf(NotesLabel);

            // Filled in from the end, so the places above stay right.
            body.Children.Insert(below, Line(Sign(), 22, LocaleManager.Loc("Str_Login_Trust"), 0));
            var promise = Words(LocaleManager.Loc("Str_Login_Promise"));
            promise.Margin = new Thickness(0, 12, 0, 8);
            body.Children.Insert(below, promise);
            _password = new PasswordBox { FontSize = 13 };
            _password.SetResourceReference(BorderBrushProperty, "PrimaryBrush");
            AutomationProperties.SetName(_password, LocaleManager.Loc("Str_Login_Password"));
            body.Children.Insert(below, _password);
            var label = new TextBlock { Text = LocaleManager.Loc("Str_Login_Password"), FontSize = FieldLabel.FontSize, Margin = new Thickness(0, 10, 0, 4) };
            label.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
            label.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
            body.Children.Insert(below, label);

            if (refusedBy != null)
                body.Children.Insert(above, Line(Sign(), 22, string.Format(LocaleManager.Loc("Str_Login_Refused"), refusedBy)
                    + "\n" + LocaleManager.Loc("Str_Login_Stopped"), 10));
            else
            {
                body.Children.Insert(above, Line(Words("•", "PrimaryBrush"), 14, LocaleManager.Loc("Str_Login_Domain"), 10));
                body.Children.Insert(above, Line(Words("•", "PrimaryBrush"), 14,
                    string.Format(LocaleManager.Loc(ScanStatusText.Counted("Str_Login_Need", count)), count), 5));
            }
        }

        /// <summary>The login that was typed. Its caller disposes of it.</summary>
        internal AdminLogin TakeLogin()
        {
            var login = new AdminLogin(Value, _password!.SecurePassword);
            _password.Clear();
            return login;
        }

        /// <summary>After Cancel, so what was typed doesn't stay in memory with the closed box.</summary>
        internal void ClearPassword() => _password?.Clear();

        // With a field empty there is nothing to send, so the cursor goes there instead.
        private bool LoginIsMissing()
        {
            if (_password == null) return false;
            using var typed = _password.SecurePassword;
            Control? empty = Value.Length == 0 ? ValueBox : typed.Length == 0 ? _password : null;
            empty?.Focus();
            return empty != null;
        }

        private static TextBlock Words(string text, string brush = "TextBrush")
        {
            var words = new TextBlock { Text = text, FontSize = 12, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
            words.SetResourceReference(TextBlock.ForegroundProperty, brush);
            return words;
        }

        // As high as the text line beside it, which the larger Killer icon reaches over.
        private static FrameworkElement Sign()
        {
            var sign = Words("\uE7BA", "WarningAmber");
            sign.FontFamily = new FontFamily("Segoe MDL2 Assets");
            sign.Margin = new Thickness(0, 1, 0, 0);
            var icon = new KillerFamily.Controls.CutIcon { Size = 20, Child = sign, HorizontalAlignment = HorizontalAlignment.Left };
            if (MenuGlyph.Outlined) icon.Margin = new Thickness(-2, -2, 0, -2);
            return icon;
        }

        private static Grid Line(FrameworkElement mark, double room, string text, double gap)
        {
            var line = new Grid { Margin = new Thickness(0, 0, 0, gap) };
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(room) });
            line.ColumnDefinitions.Add(new ColumnDefinition());
            mark.VerticalAlignment = VerticalAlignment.Top;
            var words = Words(text);
            Grid.SetColumn(words, 1);
            line.Children.Add(mark);
            line.Children.Add(words);
            return line;
        }
    }
}
