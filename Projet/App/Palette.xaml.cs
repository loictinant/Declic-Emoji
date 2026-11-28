using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace DeclicEmoji
{
    public partial class Palette : Window
    {
        private const int FavoritePage = -2, RecentPage = -1, KaomojiPage = -3, CollectionBase = 1000;
        private readonly Catalog catalog;
        private readonly Preferences preferences;
        private readonly StartupSetting startup;
        private readonly Func<int, bool> changeHotkey;
        private readonly Func<bool> shortcutActive;
        private readonly Action arrange;
        private readonly Dictionary<int, Button> buttons = new Dictionary<int, Button>();
        private readonly Dictionary<int, string> collectionPages = new Dictionary<int, string>();
        private readonly DispatcherTimer searchDelay;
        private List<Emoji> visible = new List<Emoji>();
        private Emoji preview;
        private int page;
        internal event Action<Emoji, bool> Picked;
        internal bool OptionsOpen { get; private set; }

        internal Palette(Catalog catalog, Preferences preferences, StartupSetting startup,
            Func<int, bool> changeHotkey, Func<bool> shortcutActive, Action arrange)
        {
            this.catalog = catalog;
            this.preferences = preferences;
            this.startup = startup;
            this.changeHotkey = changeHotkey;
            this.shortcutActive = shortcutActive;
            this.arrange = arrange;
            InitializeComponent();
            StoreButton.Visibility = ProductLinks.ShowStore(startup.OfficialPackage) ? Visibility.Visible : Visibility.Collapsed;
            searchDelay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(65) };
            searchDelay.Tick += (s, e) => { searchDelay.Stop(); RefreshList(); };
            RebuildNavigation();
            SearchBox.ToolTip = "Français, anglais, espagnol, allemand, italien, portugais, néerlandais, polonais, russe, ukrainien, arabe, japonais, coréen et chinois simplifié.";
            ApplyAppearance();
            RefreshList();
        }

        private void RebuildNavigation()
        {
            buttons.Clear(); collectionPages.Clear(); Navigation.Children.Clear();
            AddNav(FavoritePage, "Favoris", "★", null);
            AddNav(RecentPage, "Récents", "◷", null);
            AddNav(KaomojiPage, "Kaomoji", "ッ", null);
            int id = CollectionBase;
            foreach (string name in preferences.Collections.Keys.OrderBy(s => s))
            { collectionPages[id] = name; AddNav(id++, name, "▣", null); }
            var separator = new Border { Height = 1, Margin = new Thickness(9, 5, 9, 5) };
            separator.SetResourceReference(Border.BackgroundProperty, "LineBrush");
            Navigation.Children.Add(separator);
            for (int i = 0; i < Catalog.Groups.Length; i++)
                AddNav(i, Catalog.Groups[i], null, catalog.ByText[Catalog.GroupIcons[i]]);
            if (!buttons.ContainsKey(page)) page = 0;
        }

        private void AddNav(int id, string title, string symbol, Emoji emoji)
        {
            var body = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (emoji != null) body.Children.Add(new Image { Source = emoji.Image, Width = 17, Height = 17 });
            else
            {
                var icon = new TextBlock { Text = symbol, Width = 17, FontSize = 17,
                    TextAlignment = TextAlignment.Center, FontFamily = new FontFamily("Segoe UI Symbol") };
                icon.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
                body.Children.Add(icon);
            }
            body.Children.Add(new TextBlock { Text = title, FontSize = 12, Margin = new Thickness(9, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center });
            var button = new Button { Style = (Style)FindResource("NavButton"), Content = body };
            AutomationProperties.SetName(button, title);
            button.Click += (s, e) => { page = id; SearchBox.Clear(); RefreshList(); };
            buttons.Add(id, button);
            Navigation.Children.Add(button);
        }
        internal void Prepare(bool shortcut)
        {
            SearchBox.Clear();
            ShortcutBadge.Visibility = shortcut ? Visibility.Visible : Visibility.Collapsed;
            ShortcutText.Text = HotkeySetting.Options[preferences.HotkeyIndex].Label;
            RefreshList();
        }
        private void OnSettings(object sender, RoutedEventArgs e)
        {
            OptionsOpen = true;
            try
            {
                var settings = new SettingsWindow(preferences, startup, changeHotkey, () => {
                    RebuildNavigation(); ApplyAppearance(); RefreshList();
                    ShortcutBadge.Visibility = shortcutActive() ? Visibility.Visible : Visibility.Collapsed;
                    ShortcutText.Text = HotkeySetting.Options[preferences.HotkeyIndex].Label;
                    arrange();
                }) { Owner = this };
                settings.ShowDialog();
            }
            finally { OptionsOpen = false; SearchBox.Focus(); }
        }

        private static void SetColor(ResourceDictionary resources, string key, string color)
        {
            resources[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        }
        private void ApplyAppearance()
        {
            var dark = preferences.DarkTheme;
            SetColor(Resources, "TextBrush", dark ? "#E9F4EC" : "#1C3330");
            SetColor(Resources, "SurfaceBrush", dark ? "#192722" : "#FFFEFA");
            SetColor(Resources, "SideBrush", dark ? "#22362D" : "#F0F4EB");
            SetColor(Resources, "FooterBrush", dark ? "#23342C" : "#F6F8F0");
            SetColor(Resources, "InputBrush", dark ? "#2A3F36" : "#FFFFFF");
            SetColor(Resources, "MutedBrush", dark ? "#B4CBBB" : "#536A60");
            SetColor(Resources, "LineBrush", dark ? "#496357" : "#DDE6DB");
            SetColor(Resources, "HoverBrush", dark ? "#365848" : "#E0EEE4");
            SetColor(Resources, "PressedBrush", dark ? "#4C745C" : "#C5DECE");
            SetColor(Resources, "SelectedBrush", dark ? "#426850" : "#D0E4D3");
            SetColor(Resources, "StarBrush", dark ? "#F5D376" : "#826008");
        }
        private void OnLink(object sender, RoutedEventArgs e)
        {
            string address;
            switch ((string)((Button)sender).Tag)
            {
                case "site": address = ProductLinks.Website; break;
                case "github": address = ProductLinks.GitHub; break;
                case "don": address = ProductLinks.Donation; break;
                case "store": address = ProductLinks.Store; break;
                default: return;
            }
            if (!ProductLinks.Open(address)) Error("Windows n’a pas pu ouvrir ce lien.");
        }
        private List<Emoji> Saved(IEnumerable<string> values)
        {
            return values.Select(key => {
                Emoji item;
                return catalog.ByText.TryGetValue(key, out item) ? item :
                    Kaomoji.ByText.TryGetValue(key, out item) ? item : null;
            }).Where(item => item != null).ToList();
        }

        private Emoji Preferred(Emoji item)
        {
            if (preferences.SkinTone == 0 || item.IsKaomoji || item.Text != item.Parent) return item;
            List<Emoji> variants;
            if (!catalog.Variants.TryGetValue(item.Text, out variants)) return item;
            string marker = char.ConvertFromUtf32(0x1F3FA + preferences.SkinTone);
            var match = variants.FirstOrDefault(candidate => candidate.Text.Contains(marker) &&
                Enumerable.Range(0x1F3FB, 5).All(point => point == 0x1F3FA + preferences.SkinTone ||
                    !candidate.Text.Contains(char.ConvertFromUtf32(point))));
            return match ?? item;
        }
        private void RefreshList()
        {
            if (searchDelay == null) return;
            searchDelay.Stop();
            bool searching = !string.IsNullOrWhiteSpace(SearchBox.Text);
            foreach (var pair in buttons)
            {
                bool selected = !searching && pair.Key == page;
                pair.Value.Background = selected ? (Brush)FindResource("SelectedBrush") : Brushes.Transparent;
                pair.Value.FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal;
            }
            SearchHint.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            ClearButton.Visibility = SearchBox.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (searching)
            {
                SectionTitle.Text = page == KaomojiPage ? "Recherche kaomoji" : "Résultats";
                visible = page == KaomojiPage ? Kaomoji.Search(SearchBox.Text) :
                    catalog.Search(SearchBox.Text).Select(Preferred).Distinct().ToList();
            }
            else if (page == FavoritePage) { SectionTitle.Text = "Favoris"; visible = Saved(preferences.Favorites); }
            else if (page == RecentPage) { SectionTitle.Text = "Récents"; visible = Saved(preferences.Recent); }
            else if (page == KaomojiPage) { SectionTitle.Text = "Kaomoji"; visible = Kaomoji.Items.Distinct().ToList(); }
            else if (collectionPages.ContainsKey(page))
            {
                SectionTitle.Text = collectionPages[page];
                visible = Saved(preferences.Collections[collectionPages[page]]);
            }
            else { SectionTitle.Text = Catalog.Groups[page]; visible = catalog.Bases.Where(item => item.Group == page).Select(Preferred).ToList(); }
            int columns = visible.Any(item => item.IsKaomoji) || page == KaomojiPage ?
                Math.Max(2, preferences.Columns - 4) : preferences.Columns;
            Tag = columns;
            ResultCount.Text = visible.Count.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("fr-FR")) +
                (page == KaomojiPage ? " kaomoji" : " choix");
            var rows = new List<List<Emoji>>();
            for (int i = 0; i < visible.Count; i += columns) rows.Add(visible.GetRange(i, Math.Min(columns, visible.Count - i)));
            Rows.ItemsSource = rows;
            if (rows.Count > 0) Rows.ScrollIntoView(rows[0]);
            EmptyMessage.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            EmptyMessage.Text = searching ? "Aucun emoji trouvé.\nEssaie un autre mot ou une autre langue." :
                page == FavoritePage ? "Tes favoris apparaîtront ici.\nFais un clic droit pour les ajouter." :
                page == KaomojiPage ? "Aucun kaomoji trouvé pour cette recherche." :
                page >= CollectionBase ? "Cette collection est vide.\nAjoute des choix depuis Options." :
                "Les choix que tu utilises apparaîtront ici.";
            Preview(rows.Count > 0 ? visible[0] : null);
        }
        private void Preview(Emoji item)
        {
            preview = item;
            PreviewImage.Source = item == null ? null : item.Image;
            PreviewImage.Visibility = item == null || item.IsKaomoji ? Visibility.Collapsed : Visibility.Visible;
            PreviewKaomoji.Visibility = item != null && item.IsKaomoji ? Visibility.Visible : Visibility.Collapsed;
            PreviewKaomoji.Text = item == null ? "" : item.Text;
            PreviewLabel.Text = item == null ? "Déclic Emoji" : item.Label;
            Status.Text = item == null ? "Recherche multilingue hors ligne" : "Clic pour choisir · Clic droit pour les favoris";
            StarButton.Visibility = OptionsButton.Visibility = item == null ? Visibility.Collapsed : Visibility.Visible;
            if (item == null) return;
            bool starred = preferences.Favorites.Contains(item.Text);
            StarButton.Content = starred ? "★" : "☆";
            string label = starred ? "Retirer des favoris" : "Ajouter aux favoris";
            StarButton.ToolTip = label;
            AutomationProperties.SetName(StarButton, label);
        }
        private void Favorite(Emoji item)
        {
            bool added = preferences.ToggleFavorite(item.Text);
            if (page == FavoritePage && string.IsNullOrWhiteSpace(SearchBox.Text)) RefreshList();
            else Preview(item);
            Status.Text = added ? "Ajouté aux favoris" : "Retiré des favoris";
        }
        internal void Error(string message) { Status.Text = message; }
        private void OnStar(object sender, RoutedEventArgs e) { if (preview != null) Favorite(preview); }
        private void OnFavoriteClick(object sender, MouseButtonEventArgs e)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) return;
            e.Handled = true;
            Favorite((Emoji)((Button)sender).DataContext);
        }
        private void OnHover(object sender, MouseEventArgs e) { Preview((Emoji)((Button)sender).DataContext); }
        private void OnCellFocus(object sender, KeyboardFocusChangedEventArgs e) { Preview((Emoji)((Button)sender).DataContext); }
        private void OnEmojiClick(object sender, RoutedEventArgs e) { Picked?.Invoke((Emoji)((Button)sender).DataContext, false); }
        private void OnHide(object sender, RoutedEventArgs e) { Hide(); }
        private void OnClear(object sender, RoutedEventArgs e) { SearchBox.Clear(); SearchBox.Focus(); }
        private void OnSearch(object sender, TextChangedEventArgs e)
        {
            if (searchDelay == null) return;
            searchDelay.Stop(); searchDelay.Start();
        }
        private static MenuItem ActionItem(string label, Action action, Emoji emoji = null)
        {
            var item = new MenuItem { Header = label };
            if (emoji != null) item.Icon = new Image { Source = emoji.Image, Width = 18, Height = 18 };
            item.Click += (s, e) => { e.Handled = true; action(); };
            return item;
        }
        private void OnOptions(object sender, ContextMenuEventArgs e)
        {
            var button = (Button)sender;
            var item = button == OptionsButton ? preview : (Emoji)button.DataContext;
            if (item == null) { e.Handled = true; return; }
            BuildOptions(item, button.ContextMenu);
        }
        private void OnOptionsClick(object sender, RoutedEventArgs e)
        {
            if (preview == null) return;
            var menu = OptionsButton.ContextMenu;
            BuildOptions(preview, menu);
            menu.PlacementTarget = OptionsButton;
            menu.IsOpen = true;
        }
        private void BuildOptions(Emoji item, ContextMenu menu)
        {
            Preview(item);
            menu.Items.Clear();
            OptionsOpen = true;
            menu.Closed -= OnOptionsClosed;
            menu.Closed += OnOptionsClosed;
            menu.Items.Add(ActionItem(preferences.Favorites.Contains(item.Text) ? "Retirer des favoris" : "Ajouter aux favoris", () => Favorite(item)));
            menu.Items.Add(ActionItem("Copier dans le presse-papiers", () => Picked?.Invoke(item, true)));
            if (preferences.Collections.Count > 0)
            {
                var groups = new MenuItem { Header = "Collections personnelles" };
                foreach (var name in preferences.Collections.Keys.OrderBy(n => n))
                {
                    string groupName = name;
                    bool has = preferences.Collections[name].Contains(item.Text);
                    groups.Items.Add(ActionItem((has ? "Retirer de " : "Ajouter à ") + groupName, () => {
                        bool added = preferences.ToggleCollection(groupName, item.Text);
                        if (collectionPages.ContainsKey(page) && collectionPages[page] == groupName) RefreshList();
                        Status.Text = added ? "Ajouté à " + groupName : "Retiré de " + groupName;
                    }));
                }
                menu.Items.Add(groups);
            }
            List<Emoji> family;
            if (!item.IsKaomoji && catalog.Variants.TryGetValue(item.Parent, out family))
            {
                var variants = new MenuItem { Header = "Variantes de teint" };
                var standard = catalog.ByText[item.Parent];
                variants.Items.Add(ActionItem("Teinte par défaut", () => Picked?.Invoke(standard, false), standard));
                foreach (var variant in family) variants.Items.Add(ActionItem(variant.Label, () => Picked?.Invoke(variant, false), variant));
                menu.Items.Add(variants);
            }
        }
        private void OnOptionsClosed(object sender, RoutedEventArgs e) { OptionsOpen = false; }
        private static T FirstChild<T>(DependencyObject parent) where T : DependencyObject
        {
            if (parent == null) return null;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                var result = child as T ?? FirstChild<T>(child);
                if (result != null) return result;
            }
            return null;
        }
        private void OnPaletteKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { Hide(); e.Handled = true; }
            else if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
            { SearchBox.Focus(); SearchBox.SelectAll(); e.Handled = true; }
            else if (SearchBox.IsKeyboardFocused && (e.Key == Key.Down || e.Key == Key.Enter))
            {
                RefreshList();
                if (visible.Count > 0)
                {
                    if (e.Key == Key.Enter) Picked?.Invoke(visible[0], false);
                    else { Rows.UpdateLayout(); FirstChild<Button>(Rows.ItemContainerGenerator.ContainerFromIndex(0))?.Focus(); }
                }
                e.Handled = true;
            }
        }
    }
}
