using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Media.Imaging;

namespace DeclicEmoji
{
    public partial class Palette : Window
    {
        private const int FavoritePage = -2, RecentPage = -1, KaomojiPage = -3, AppFavoritePage = -4, CollectionBase = 1000;
        private readonly Catalog catalog;
        private readonly Preferences preferences;
        private readonly StartupSetting startup;
        private readonly Func<int, bool> changeHotkey;
        private readonly Func<int, bool> changeRepeatHotkey;
        private readonly Func<bool> shortcutActive;
        private readonly Action arrange;
        private readonly Dictionary<int, Button> buttons = new Dictionary<int, Button>();
        private readonly Dictionary<int, string> collectionPages = new Dictionary<int, string>();
        private readonly DispatcherTimer searchDelay;
        private List<Emoji> visible = new List<Emoji>();
        private Emoji preview;
        private int page;
        private int lastGroupPage;
        private string currentApp;
        internal event Action<Emoji, bool> Picked;
        internal bool OptionsOpen { get; private set; }
        internal bool Pinned { get { return preferences.KeepOpen; } }

        internal Palette(Catalog catalog, Preferences preferences, StartupSetting startup,
            Func<int, bool> changeHotkey, Func<int, bool> changeRepeatHotkey, Func<bool> shortcutActive, Action arrange)
        {
            this.catalog = catalog;
            this.preferences = preferences;
            this.startup = startup;
            this.changeHotkey = changeHotkey;
            this.changeRepeatHotkey = changeRepeatHotkey;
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
            if (!string.IsNullOrEmpty(currentApp)) AddNav(AppFavoritePage, "Favoris · " + currentApp, "★", null);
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
            button.Click += (s, e) => { page = id; if (id >= 0 && id < Catalog.Groups.Length) lastGroupPage = id;
                SearchBox.Clear(); RefreshList(); };
            buttons.Add(id, button);
            Navigation.Children.Add(button);
        }
        internal void Prepare(bool shortcut, string app)
        {
            UpdateApplication(app);
            SearchBox.Clear();
            ShortcutBadge.Visibility = shortcut ? Visibility.Visible : Visibility.Collapsed;
            ShortcutText.Text = HotkeySetting.Options[preferences.HotkeyIndex].Label;
            UpdatePin();
            RefreshList();
        }
        internal void UpdateApplication(string app)
        {
            if (currentApp == app) return;
            currentApp = app; RebuildNavigation(); RefreshList();
        }
        private void UpdatePin()
        {
            PinButton.Content = Pinned ? "◆" : "◇";
            PinButton.ToolTip = Pinned ? "Désépingler la palette" : "Épingler la palette";
            AutomationProperties.SetName(PinButton, (string)PinButton.ToolTip);
        }
        private void OnPin(object sender, RoutedEventArgs e)
        {
            preferences.KeepOpen = !preferences.KeepOpen;
            preferences.Save(); UpdatePin();
            Status.Text = Pinned ? "Palette épinglée : choisis plusieurs emoji." : "Palette désépinglée.";
        }
        private void OnSearchScope(object sender, SelectionChangedEventArgs e) { if (searchDelay != null) RefreshList(); }
        private void OnSettings(object sender, RoutedEventArgs e)
        {
            OptionsOpen = true;
            try
            {
                var settings = new SettingsWindow(preferences, startup, changeHotkey, changeRepeatHotkey, () => {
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
            if (!item.IsKaomoji && item.Text == item.Parent)
            {
                string selected;
                Emoji chosen;
                if (preferences.PreferredVariants.TryGetValue(item.Text, out selected) &&
                    catalog.ByText.TryGetValue(selected, out chosen) && chosen.Parent == item.Text) return chosen;
            }
            if (preferences.SkinTone == 0 || item.IsKaomoji || item.Text != item.Parent) return item;
            List<Emoji> variants;
            if (!catalog.Variants.TryGetValue(item.Text, out variants)) return item;
            string marker = char.ConvertFromUtf32(0x1F3FA + preferences.SkinTone);
            var match = variants.FirstOrDefault(candidate => candidate.Text.Contains(marker) &&
                Enumerable.Range(0x1F3FB, 5).All(point => point == 0x1F3FA + preferences.SkinTone ||
                    !candidate.Text.Contains(char.ConvertFromUtf32(point))));
            return match ?? item;
        }
        private List<Emoji> SearchKaomoji(string input)
        {
            var matches = Kaomoji.Search(input);
            string phrase = Catalog.Normalize(input);
            if (phrase.Length == 0) return matches;
            foreach (var pair in preferences.Keywords)
            {
                Emoji item;
                if (!Kaomoji.ByText.TryGetValue(pair.Key, out item) ||
                    !pair.Value.Any(word => Catalog.Normalize(word).Contains(phrase)) || matches.Contains(item)) continue;
                matches.Insert(0, item);
            }
            return matches;
        }
        private bool SavedMatch(Emoji item, HashSet<string> saved)
        {
            if (saved.Contains(item.Text) || saved.Contains(item.Parent)) return true;
            List<Emoji> family;
            return item.Text == item.Parent && catalog.Variants.TryGetValue(item.Text, out family) &&
                family.Any(variant => saved.Contains(variant.Text));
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
                int scope = SearchScopeBox.SelectedIndex;
                SectionTitle.Text = scope == 1 ? "Recherche · catégorie" : scope == 2 ? "Recherche · favoris" :
                    scope == 3 ? "Recherche · récents" : page == KaomojiPage ? "Recherche kaomoji" : "Résultats";
                if (page == KaomojiPage && scope == 0) visible = SearchKaomoji(SearchBox.Text);
                else if (scope == 2 || scope == 3)
                {
                    var saved = Saved(scope == 2 ?
                        preferences.FavoritesFor(currentApp).Concat(preferences.Favorites) : preferences.Recent);
                    var savedTexts = new HashSet<string>(saved.Select(item => item.Text));
                    var parents = new HashSet<string>(catalog.Search(SearchBox.Text, preferences.Keywords,
                        item => SavedMatch(item, savedTexts)).Select(item => item.Parent));
                    var kaomoji = new HashSet<Emoji>(SearchKaomoji(SearchBox.Text));
                    visible = saved.Where(item => item.IsKaomoji ? kaomoji.Contains(item) : parents.Contains(item.Parent))
                        .Distinct().ToList();
                }
                else
                {
                    visible = catalog.Search(SearchBox.Text, preferences.Keywords,
                        scope == 1 ? new Func<Emoji, bool>(item => item.Group == lastGroupPage) : null)
                        .Select(Preferred).Distinct().ToList();
                    if (scope == 0) visible.AddRange(SearchKaomoji(SearchBox.Text).Where(item => !visible.Contains(item)));
                }
                if (scope == 0 && !string.IsNullOrEmpty(currentApp))
                {
                    var appFavorites = new HashSet<string>(preferences.FavoritesFor(currentApp));
                    visible = visible.OrderByDescending(item => appFavorites.Contains(item.Text) || appFavorites.Contains(item.Parent)).ToList();
                }
            }
            else if (page == FavoritePage) { SectionTitle.Text = "Favoris"; visible = Saved(preferences.Favorites); }
            else if (page == AppFavoritePage) { SectionTitle.Text = "Favoris · " + currentApp; visible = Saved(preferences.FavoritesFor(currentApp)); }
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
                (page == KaomojiPage && (!searching || SearchScopeBox.SelectedIndex == 0) ? " kaomoji" : " choix");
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
            Status.Text = item == null ? "Recherche multilingue hors ligne" : item.IsKaomoji ?
                "Kaomoji · clic pour choisir" : "Unicode Emoji " + (item.UnicodeVersion ?? "?") + " · affichage selon Windows";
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
            if (!string.IsNullOrEmpty(currentApp))
            {
                bool starred = preferences.FavoritesFor(currentApp).Contains(item.Text);
                menu.Items.Add(ActionItem((starred ? "Retirer des favoris · " : "Ajouter aux favoris · ") + currentApp, () => {
                    bool added = preferences.ToggleAppFavorite(currentApp, item.Text);
                    if (page == AppFavoritePage && string.IsNullOrWhiteSpace(SearchBox.Text)) RefreshList();
                    Status.Text = added ? "Ajouté aux favoris de " + currentApp : "Retiré des favoris de " + currentApp;
                }));
            }
            menu.Items.Add(ActionItem("Copier dans le presse-papiers", () => Picked?.Invoke(item, true)));
            if (!item.IsKaomoji) menu.Items.Add(ActionItem("Copier comme image", () => CopyImage(item)));
            menu.Items.Add(ActionItem("Ajouter un mot-clé personnel", () => PromptKeyword(item)));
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
                string selected;
                preferences.PreferredVariants.TryGetValue(item.Parent, out selected);
                var preferred = new MenuItem { Header = "Teint favori pour cet emoji" };
                preferred.Items.Add(ActionItem((selected == null ? "✓ " : "") + "Utiliser le réglage global", () => {
                    preferences.SetPreferredVariant(item.Parent, null); RefreshList();
                }));
                preferred.Items.Add(ActionItem((selected == standard.Text ? "✓ " : "") + "Teinte par défaut", () => {
                    preferences.SetPreferredVariant(item.Parent, standard.Text); RefreshList();
                }, standard));
                foreach (var variant in family)
                {
                    var choice = variant;
                    preferred.Items.Add(ActionItem((selected == choice.Text ? "✓ " : "") + choice.Label, () => {
                        preferences.SetPreferredVariant(item.Parent, choice.Text); RefreshList();
                    }, choice));
                }
                menu.Items.Add(preferred);
            }
        }
        private void CopyImage(Emoji item)
        {
            try
            {
                var image = new TransformedBitmap(item.Image, new ScaleTransform(4, 4));
                image.Freeze();
                var png = new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(image));
                using (var stream = new MemoryStream())
                {
                    png.Save(stream);
                    var data = new DataObject();
                    data.SetImage(image);
                    data.SetData("PNG", new MemoryStream(stream.ToArray()));
                    Clipboard.SetDataObject(data, true);
                }
                Status.Text = "Image Twemoji copiée.";
            }
            catch (ExternalException) { Error("Presse-papiers occupé. Réessaie."); }
        }
        private void PromptKeyword(Emoji item)
        {
            OptionsOpen = true;
            try
            {
                var input = new TextBox { MaxLength = 64, MinHeight = 29, Margin = new Thickness(0, 7, 0, 7) };
                var message = new TextBlock { Text = "Associe un mot ou une expression à " + item.Text + ".", TextWrapping = TextWrapping.Wrap };
                var add = new Button { Content = "Ajouter", MinWidth = 90, Padding = new Thickness(10, 5, 10, 5),
                    HorizontalAlignment = HorizontalAlignment.Right };
                var body = new StackPanel { Margin = new Thickness(16) };
                body.Children.Add(message); body.Children.Add(input); body.Children.Add(add);
                var dialog = new Window { Title = "Mot-clé personnel", Owner = this, Content = body, Width = 340, Height = 160,
                    ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    ShowInTaskbar = false, Topmost = true };
                add.Click += (s, e) => {
                    if (preferences.AddKeyword(item.Text, input.Text)) { dialog.DialogResult = true; RefreshList(); }
                    else message.Text = "Saisis un nouveau mot-clé (64 caractères maximum).";
                };
                input.KeyDown += (s, e) => { if (e.Key == Key.Enter) { add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); e.Handled = true; } };
                dialog.Loaded += (s, e) => input.Focus();
                dialog.ShowDialog();
            }
            finally { OptionsOpen = false; }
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
        private static Button ButtonFor(DependencyObject parent, Emoji item)
        {
            if (parent == null) return null;
            var button = parent as Button;
            if (button != null && ReferenceEquals(button.DataContext, item)) return button;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var match = ButtonFor(VisualTreeHelper.GetChild(parent, i), item);
                if (match != null) return match;
            }
            return null;
        }
        private void FocusResult(int index)
        {
            if (index < 0 || index >= visible.Count) return;
            int columns = (int)Tag;
            int row = index / columns;
            var rows = Rows.ItemsSource as List<List<Emoji>>;
            if (rows == null || row >= rows.Count) return;
            Rows.ScrollIntoView(rows[row]); Rows.UpdateLayout();
            ButtonFor(Rows.ItemContainerGenerator.ContainerFromIndex(row), visible[index])?.Focus();
        }
        private void OnPaletteKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { Hide(); e.Handled = true; }
            else if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
            { SearchBox.Focus(); SearchBox.SelectAll(); e.Handled = true; }
            else if (e.Key == Key.Tab && (Keyboard.Modifiers & ModifierKeys.Control) != 0)
            {
                var pages = Navigation.Children.OfType<Button>().ToList();
                int current = pages.FindIndex(button => buttons.ContainsKey(page) && ReferenceEquals(button, buttons[page]));
                int direction = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? -1 : 1;
                int next = (current + direction + pages.Count) % pages.Count;
                page = buttons.First(pair => ReferenceEquals(pair.Value, pages[next])).Key;
                if (page >= 0 && page < Catalog.Groups.Length) lastGroupPage = page;
                SearchBox.Clear(); RefreshList(); pages[next].Focus(); e.Handled = true;
            }
            else if (SearchBox.IsKeyboardFocused && (e.Key == Key.Down || e.Key == Key.Enter))
            {
                RefreshList();
                if (visible.Count > 0)
                {
                    if (e.Key == Key.Enter) Picked?.Invoke(visible[0], false);
                    else FocusResult(0);
                }
                e.Handled = true;
            }
            else
            {
                var focused = Keyboard.FocusedElement as Button;
                var item = focused?.DataContext as Emoji;
                if (item == null) return;
                int index = visible.IndexOf(item);
                if (index < 0) return;
                int next = index;
                int columns = (int)Tag;
                if (e.Key == Key.Left) next--;
                else if (e.Key == Key.Right) next++;
                else if (e.Key == Key.Up) next -= columns;
                else if (e.Key == Key.Down) next += columns;
                else if (e.Key == Key.Home) next = 0;
                else if (e.Key == Key.End) next = visible.Count - 1;
                else if (e.Key == Key.F4 || (e.Key == Key.F10 && (Keyboard.Modifiers & ModifierKeys.Shift) != 0))
                {
                    BuildOptions(item, focused.ContextMenu);
                    focused.ContextMenu.PlacementTarget = focused;
                    focused.ContextMenu.IsOpen = true;
                    e.Handled = true; return;
                }
                else return;
                if (next < 0) SearchBox.Focus();
                else FocusResult(Math.Min(next, visible.Count - 1));
                e.Handled = true;
            }
        }
    }
}
