using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DeclicEmoji
{
    internal static class SelfTest
    {
        private static void Check(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); }

        internal static void Run()
        {
            var catalog = new Catalog();
            Check(catalog.ByText.Count == 3944, "Le catalogue doit contenir 3 944 choix.");
            Check(catalog.ByText.Values.All(item => !string.IsNullOrEmpty(item.UnicodeVersion)),
                "Chaque emoji doit avoir une version Unicode.");
            Check(catalog.Search("papilon").Any(item => item.Text == "🦋"),
                "La recherche tolérante doit retrouver papillon.");
            Check(catalog.Search("papilon", null, item => item.Group == 2).Any(item => item.Text == "🦋"),
                "La recherche tolérante doit respecter le filtre de catégorie.");
            Check(!catalog.Search("papilon", null, item => item.Group == 0).Any(item => item.Text == "🦋"),
                "Le filtre ne doit pas montrer un emoji hors catégorie.");
            var aliases = new Dictionary<string, List<string>> { ["🐱"] = new List<string> { "ronronpon" } };
            Check(catalog.Search("ronronpon", aliases).Any(item => item.Text == "🐱"),
                "Un mot-clé personnel doit retrouver son emoji.");

            var uiPreferences = new Preferences(Path.Combine(Path.GetTempPath(),
                "DeclicEmoji-ui-" + Guid.NewGuid().ToString("N") + ".txt"));
            var startup = new StartupSetting(uiPreferences, "", "", false);
            var palette = new Palette(catalog, uiPreferences, startup, index => true, index => true, () => true, () => { });
            palette.Prepare(true, "notepad");
            Check(palette.SearchBox != null, "La palette ne s'initialise pas.");
            palette.Close();
            var settings = new SettingsWindow(uiPreferences, startup, index => true, index => true, () => { });
            settings.Close();

            string directory = Path.Combine(Path.GetTempPath(), "DeclicEmojiSelfTest-" + Guid.NewGuid().ToString("N"));
            string path = Path.Combine(directory, "preferences.txt");
            try
            {
                var preferences = new Preferences(path) { PreserveClipboard = false, KeepOpen = true };
                Check(preferences.AddKeyword("🐱", "ronronpon"), "Ajout du mot-clé impossible.");
                Check(preferences.ToggleAppFavorite("notepad", "🦋"), "Ajout du favori par application impossible.");
                preferences.SetPreferredVariant("👍", "👍🏿");
                preferences.Used("🦋");
                var restored = new Preferences(path);
                Check(restored.Keywords["🐱"].Contains("ronronpon"), "Mot-clé perdu.");
                Check(restored.FavoritesFor("notepad").Contains("🦋"), "Favori par application perdu.");
                Check(restored.PreferredVariants["👍"] == "👍🏿", "Teint favori perdu.");
                Check(restored.Recent[0] == "🦋" && !restored.PreserveClipboard && restored.KeepOpen,
                    "Les préférences n'ont pas été conservées.");
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
                if (Directory.Exists(directory)) Directory.Delete(directory);
            }
        }
    }
}
