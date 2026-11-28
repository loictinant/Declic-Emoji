using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DeclicEmoji
{
    internal sealed class SettingsWindow : Window
    {
        private readonly Preferences preferences;
        private readonly StartupSetting startup;
        private readonly Func<int, bool> changeHotkey;
        private readonly Action changed;
        private readonly CheckBox startWithWindows;
        private readonly TextBlock startMessage;
        private readonly ComboBox hotkeys;
        private readonly ListBox collections;
        private readonly TextBox collectionName;
        private LoginState startupState;
        private bool updatingStartup, updatingHotkey;

        internal SettingsWindow(Preferences preferences, StartupSetting startup,
            Func<int, bool> changeHotkey, Action changed)
        {
            this.preferences = preferences;
            this.startup = startup;
            this.changeHotkey = changeHotkey;
            this.changed = changed;
            Title = "Déclic Emoji · Paramètres";
            Width = 520; Height = 620; MinWidth = 400; MinHeight = 440;
            Topmost = true; ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(250, 252, 248));
            Foreground = new SolidColorBrush(Color.FromRgb(23, 57, 48));
            FontFamily = new FontFamily("Segoe UI"); FontSize = 13;
            ApplyTheme();
            var stack = new StackPanel { Margin = new Thickness(19, 15, 19, 18) };
            var scroll = new ScrollViewer { Content = stack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            Content = scroll;
            stack.Children.Add(new TextBlock { Text = "Paramètres", FontSize = 22, FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(3, 0, 0, 11) });

            var general = Section("Windows et raccourci", stack);
            startWithWindows = new CheckBox { Content = "Démarrer avec Windows", IsEnabled = false,
                Margin = new Thickness(6, 2, 0, 3), ToolTip = "Activé par défaut à la première installation." };
            general.Children.Add(startWithWindows);
            startMessage = new TextBlock { Text = "Lecture du paramètre Windows…", TextWrapping = TextWrapping.Wrap,
                Foreground = Brushes.DimGray, Margin = new Thickness(6, 0, 0, 12), FontSize = 11 };
            general.Children.Add(startMessage);
            startWithWindows.Click += OnStartupClick;

            general.Children.Add(Label("Raccourci pour ouvrir la palette"));
            hotkeys = Choice(HotkeySetting.Options.Select(option => option.Label).ToArray(), preferences.HotkeyIndex);
            general.Children.Add(hotkeys);
            var shortcutNote = new TextBlock { Text = "Si ce raccourci est déjà utilisé, choisis-en un autre.",
                FontSize = 11, Foreground = Brushes.DimGray, Margin = new Thickness(5, 0, 0, 3) };
            general.Children.Add(shortcutNote);
            hotkeys.SelectionChanged += (s, e) => {
                if (updatingHotkey || hotkeys.SelectedIndex < 0 || hotkeys.SelectedIndex == preferences.HotkeyIndex) return;
                if (changeHotkey(hotkeys.SelectedIndex)) { preferences.HotkeyIndex = hotkeys.SelectedIndex; SaveAndRefresh(); shortcutNote.Text = "Raccourci enregistré."; }
                else
                {
                    shortcutNote.Text = "Raccourci indisponible : l'ancien reste actif.";
                    updatingHotkey = true; hotkeys.SelectedIndex = preferences.HotkeyIndex; updatingHotkey = false;
                }
            };

            var appearance = Section("Apparence et résultats", stack);
            appearance.Children.Add(Label("Teint préféré des emoji"));
            var tones = Choice(new[] { "Par défaut", "Clair", "Moyennement clair", "Moyen", "Moyennement foncé", "Foncé" }, preferences.SkinTone);
            appearance.Children.Add(tones);
            tones.SelectionChanged += (s, e) => { if (tones.SelectedIndex >= 0) { preferences.SkinTone = tones.SelectedIndex; SaveAndRefresh(); } };
            appearance.Children.Add(Label("Thème"));
            var themes = Choice(new[] { "Clair", "Sombre" }, preferences.DarkTheme ? 1 : 0);
            appearance.Children.Add(themes);
            themes.SelectionChanged += (s, e) => { if (themes.SelectedIndex >= 0) { preferences.DarkTheme = themes.SelectedIndex == 1; ApplyTheme(); SaveAndRefresh(); } };
            appearance.Children.Add(Label("Taille de la palette"));
            var sizes = Choice(new[] { "Compacte", "Normale", "Grande" }, preferences.WindowSize);
            appearance.Children.Add(sizes);
            sizes.SelectionChanged += (s, e) => { if (sizes.SelectedIndex >= 0) { preferences.WindowSize = sizes.SelectedIndex; SaveAndRefresh(); } };
            appearance.Children.Add(Label("Emoji par ligne"));
            var columns = Choice(new[] { "5", "7", "9" }, (preferences.Columns - 5) / 2);
            appearance.Children.Add(columns);
            columns.SelectionChanged += (s, e) => { if (columns.SelectedIndex >= 0) { preferences.Columns = 5 + columns.SelectedIndex * 2; SaveAndRefresh(); } };

            var personal = Section("Collections personnelles", stack);
            personal.Children.Add(new TextBlock { Text = "Range tes emoji et kaomoji par usage (amis, travail…).",
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(5, 0, 0, 8) });
            var addLine = new DockPanel { LastChildFill = true, Margin = new Thickness(5, 0, 5, 9) };
            var add = new Button { Content = "Créer", Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(8, 0, 0, 0) };
            DockPanel.SetDock(add, Dock.Right); addLine.Children.Add(add);
            collectionName = new TextBox { MaxLength = 32, MinHeight = 29, ToolTip = "Nom de la nouvelle collection", Foreground = Brushes.Black };
            addLine.Children.Add(collectionName);
            personal.Children.Add(addLine);
            collections = new ListBox { MinHeight = 55, MaxHeight = 115, Margin = new Thickness(5, 0, 5, 7), Foreground = Brushes.Black };
            personal.Children.Add(collections);
            var remove = new Button { Content = "Supprimer la collection choisie", Padding = new Thickness(11, 5, 11, 5),
                HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(5, 0, 0, 4) };
            personal.Children.Add(remove);
            RefreshCollections();
            add.Click += (s, e) => AddCollection();
            collectionName.KeyDown += (s, e) => { if (e.Key == System.Windows.Input.Key.Enter) { AddCollection(); e.Handled = true; } };
            remove.Click += (s, e) => {
                var name = collections.SelectedItem as string;
                if (name == null) return;
                if (MessageBox.Show(this, "Supprimer « " + name + " » et son contenu ?", "Déclic Emoji",
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                preferences.RemoveCollection(name); RefreshCollections(); changed();
            };
            var close = new Button { Content = "Fermer", MinWidth = 100, Padding = new Thickness(13, 7, 13, 7),
                HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 11, 4, 0) };
            close.Click += (s, e) => Close(); stack.Children.Add(close);
            Loaded += (s, e) => ReadStartup();
        }

        private static StackPanel Section(string title, Panel parent)
        {
            var body = new StackPanel { Margin = new Thickness(10, 8, 10, 9) };
            parent.Children.Add(new GroupBox { Header = title, Content = body, Margin = new Thickness(0, 0, 0, 11),
                FontWeight = FontWeights.SemiBold });
            return body;
        }
        private static TextBlock Label(string text)
        { return new TextBlock { Text = text, Margin = new Thickness(5, 4, 0, 4), FontWeight = FontWeights.Normal }; }
        private static ComboBox Choice(string[] choices, int selected)
        {
            var box = new ComboBox { Margin = new Thickness(5, 0, 5, 8), MinHeight = 30, FontWeight = FontWeights.Normal, Foreground = Brushes.Black };
            foreach (string choice in choices) box.Items.Add(choice);
            box.SelectedIndex = selected;
            return box;
        }
        private void SaveAndRefresh() { preferences.Save(); changed(); }
        private void ApplyTheme()
        {
            Background = new SolidColorBrush(preferences.DarkTheme ? Color.FromRgb(26, 40, 33) : Color.FromRgb(250, 252, 248));
            Foreground = new SolidColorBrush(preferences.DarkTheme ? Color.FromRgb(233, 244, 236) : Color.FromRgb(23, 57, 48));
            if (startMessage != null) startMessage.Foreground = new SolidColorBrush(preferences.DarkTheme ?
                Color.FromRgb(180, 203, 187) : Color.FromRgb(105, 116, 108));
        }
        private void RefreshCollections() { collections.ItemsSource = preferences.Collections.Keys.OrderBy(s => s).ToList(); }
        private void AddCollection()
        {
            string name = collectionName.Text.Trim();
            if (preferences.Collections.ContainsKey(name)) { collectionName.SelectAll(); return; }
            if (!preferences.AddCollection(name)) { collectionName.Focus(); return; }
            preferences.Save(); RefreshCollections(); changed(); collectionName.Clear();
        }

        private async void ReadStartup()
        { ShowStartup(await startup.ReadAsync()); }
        private void ShowStartup(LoginState state)
        {
            startupState = state;
            startWithWindows.IsChecked = state == LoginState.On || state == LoginState.PolicyOn;
            startWithWindows.IsEnabled = state == LoginState.On || state == LoginState.Off || state == LoginState.WindowsDisabled;
            startMessage.Text = !string.IsNullOrEmpty(startup.ErrorMessage) ? startup.ErrorMessage :
                state == LoginState.WindowsDisabled ? "Windows a désactivé ce démarrage. Clique pour ouvrir les paramètres Windows." :
                state == LoginState.PolicyOff || state == LoginState.PolicyOn ? "Ce paramètre est géré par Windows ou ton organisation." :
                state == LoginState.Unavailable ? "Réglage indisponible sur cet appareil." :
                "L'icône animée apparaîtra près de l'horloge à la connexion.";
        }
        private async void OnStartupClick(object sender, RoutedEventArgs e)
        {
            if (updatingStartup) return;
            if (startupState == LoginState.WindowsDisabled)
            {
                ShowStartup(startupState);
                if (!ProductLinks.Open("ms-settings:startupapps")) startMessage.Text = "Ouvre Paramètres Windows > Applications > Démarrage.";
                return;
            }
            bool enabled = startWithWindows.IsChecked == true;
            updatingStartup = true; startWithWindows.IsEnabled = false;
            try { ShowStartup(await startup.SetAsync(enabled)); }
            finally { updatingStartup = false; }
        }
    }
}
