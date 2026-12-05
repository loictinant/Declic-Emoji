using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace DeclicEmoji
{
    internal sealed class Preferences
    {
        private readonly string file;
        internal readonly List<string> Favorites = new List<string>();
        internal readonly List<string> Recent = new List<string>();
        internal readonly Dictionary<string, List<string>> Collections = new Dictionary<string, List<string>>(StringComparer.CurrentCultureIgnoreCase);
        internal readonly Dictionary<string, List<string>> Keywords = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        internal readonly Dictionary<string, List<string>> AppFavorites = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        internal readonly Dictionary<string, string> PreferredVariants = new Dictionary<string, string>(StringComparer.Ordinal);
        internal bool Welcomed { get; set; }
        internal bool StartupInitialized { get; set; }
        internal int SkinTone { get; set; }
        internal int HotkeyIndex { get; set; }
        internal int RepeatHotkeyIndex { get; set; }
        internal int WindowSize { get; set; } = 1;
        internal int Columns { get; set; } = 7;
        internal bool DarkTheme { get; set; }
        internal bool PreserveClipboard { get; set; } = true;
        internal bool KeepOpen { get; set; }

        internal Preferences(string file)
        {
            this.file = file;
            try
            {
                if (!File.Exists(file)) return;
                foreach (string line in File.ReadLines(file, Encoding.UTF8))
                {
                    if (line == "welcome") Welcomed = true;
                    else if (line == "startup-initialized") StartupInitialized = true;
                    else if (line.StartsWith("F\t", StringComparison.Ordinal)) AddDistinct(Favorites, line.Substring(2));
                    else if (line.StartsWith("R\t", StringComparison.Ordinal) && Recent.Count < 36) AddDistinct(Recent, line.Substring(2));
                    else if (line.StartsWith("P\t", StringComparison.Ordinal)) ReadOption(line.Substring(2));
                    else if (line.StartsWith("G\t", StringComparison.Ordinal)) AddCollection(line.Substring(2));
                    else if (line.StartsWith("M\t", StringComparison.Ordinal))
                    {
                        var parts = line.Substring(2).Split(new[] { '\t' }, 2);
                        if (parts.Length == 2 && AddCollection(parts[0])) AddDistinct(Collections[parts[0]], parts[1]);
                    }
                    else if (line.StartsWith("K\t", StringComparison.Ordinal))
                    {
                        var parts = line.Substring(2).Split(new[] { '\t' }, 2);
                        if (parts.Length == 2) AddKeyword(parts[0], parts[1], false);
                    }
                    else if (line.StartsWith("A\t", StringComparison.Ordinal))
                    {
                        var parts = line.Substring(2).Split(new[] { '\t' }, 2);
                        if (parts.Length == 2 && ValidApp(parts[0])) AddDistinct(AppList(parts[0]), parts[1]);
                    }
                    else if (line.StartsWith("V\t", StringComparison.Ordinal))
                    {
                        var parts = line.Substring(2).Split(new[] { '\t' }, 2);
                        if (parts.Length == 2 && parts[0].Length <= 40 && parts[1].Length <= 40)
                            PreferredVariants[parts[0]] = parts[1];
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private void ReadOption(string option)
        {
            var parts = option.Split(new[] { '\t' }, 2);
            int value;
            if (parts.Length != 2 || !int.TryParse(parts[1], out value)) return;
            switch (parts[0])
            {
                case "tone": if (value >= 0 && value <= 5) SkinTone = value; break;
                case "hotkey": if (value >= 0 && value < HotkeySetting.Options.Length) HotkeyIndex = value; break;
                case "repeat-hotkey": if (value >= 0 && value <= HotkeySetting.Options.Length) RepeatHotkeyIndex = value; break;
                case "size": if (value >= 0 && value <= 2) WindowSize = value; break;
                case "columns": if (value == 5 || value == 7 || value == 9) Columns = value; break;
                case "dark": DarkTheme = value == 1; break;
                case "preserve-clipboard": PreserveClipboard = value == 1; break;
                case "keep-open": KeepOpen = value == 1; break;
            }
        }

        internal bool AddCollection(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            name = name.Trim();
            if (name.Length > 32 || name.IndexOfAny(new[] { '\t', '\r', '\n' }) >= 0) return false;
            if (!Collections.ContainsKey(name)) Collections.Add(name, new List<string>());
            return true;
        }

        internal void RemoveCollection(string name) { Collections.Remove(name); Save(); }

        internal bool ToggleCollection(string name, string glyph)
        {
            List<string> values;
            if (!Collections.TryGetValue(name, out values)) return false;
            bool added = !values.Remove(glyph);
            if (added) AddDistinct(values, glyph);
            Save();
            return added;
        }

        private static void AddDistinct(List<string> list, string item)
        {
            if (item.Length > 0 && item.Length <= 40 && !list.Contains(item)) list.Add(item);
        }

        internal void Used(string emoji)
        {
            Recent.Remove(emoji);
            Recent.Insert(0, emoji);
            if (Recent.Count > 36) Recent.RemoveRange(36, Recent.Count - 36);
            Save();
        }

        internal bool ToggleFavorite(string emoji)
        {
            bool add = !Favorites.Remove(emoji);
            if (add) Favorites.Insert(0, emoji);
            Save();
            return add;
        }

        private static bool ValidApp(string app)
        { return !string.IsNullOrWhiteSpace(app) && app.Length <= 80 && app.IndexOfAny(new[] { '\t', '\r', '\n' }) < 0; }
        private List<string> AppList(string app)
        {
            List<string> values;
            if (!AppFavorites.TryGetValue(app, out values)) AppFavorites[app] = values = new List<string>();
            return values;
        }
        internal IEnumerable<string> FavoritesFor(string app)
        {
            List<string> values;
            return ValidApp(app) && AppFavorites.TryGetValue(app, out values) ? values : Enumerable.Empty<string>();
        }
        internal bool ToggleAppFavorite(string app, string emoji)
        {
            if (!ValidApp(app)) return false;
            var values = AppList(app);
            bool added = !values.Remove(emoji);
            if (added) values.Insert(0, emoji);
            Save(); return added;
        }
        internal bool AddKeyword(string emoji, string keyword, bool save = true)
        {
            keyword = (keyword ?? "").Trim();
            if (string.IsNullOrWhiteSpace(emoji) || emoji.Length > 40 || keyword.Length == 0 || keyword.Length > 64 ||
                keyword.IndexOfAny(new[] { '\t', '\r', '\n' }) >= 0) return false;
            List<string> values;
            if (!Keywords.TryGetValue(emoji, out values)) Keywords[emoji] = values = new List<string>();
            if (values.Any(value => string.Equals(value, keyword, StringComparison.CurrentCultureIgnoreCase))) return false;
            values.Add(keyword);
            if (save) Save();
            return true;
        }
        internal void RemoveKeyword(string emoji, string keyword)
        {
            List<string> values;
            if (!Keywords.TryGetValue(emoji, out values)) return;
            values.Remove(keyword);
            if (values.Count == 0) Keywords.Remove(emoji);
            Save();
        }
        internal void SetPreferredVariant(string parent, string variant)
        {
            if (variant == null) PreferredVariants.Remove(parent);
            else PreferredVariants[parent] = variant;
            Save();
        }

        internal void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                string temporary = file + ".tmp";
                var lines = Favorites.Select(e => "F\t" + e).Concat(Recent.Select(e => "R\t" + e)).ToList();
                lines.Add("P\ttone\t" + SkinTone);
                lines.Add("P\thotkey\t" + HotkeyIndex);
                lines.Add("P\trepeat-hotkey\t" + RepeatHotkeyIndex);
                lines.Add("P\tsize\t" + WindowSize);
                lines.Add("P\tcolumns\t" + Columns);
                lines.Add("P\tdark\t" + (DarkTheme ? 1 : 0));
                lines.Add("P\tpreserve-clipboard\t" + (PreserveClipboard ? 1 : 0));
                lines.Add("P\tkeep-open\t" + (KeepOpen ? 1 : 0));
                foreach (var group in Collections)
                {
                    lines.Add("G\t" + group.Key);
                    lines.AddRange(group.Value.Select(e => "M\t" + group.Key + "\t" + e));
                }
                foreach (var pair in Keywords) lines.AddRange(pair.Value.Select(value => "K\t" + pair.Key + "\t" + value));
                foreach (var pair in AppFavorites) lines.AddRange(pair.Value.Select(value => "A\t" + pair.Key + "\t" + value));
                foreach (var pair in PreferredVariants) lines.Add("V\t" + pair.Key + "\t" + pair.Value);
                if (Welcomed) lines.Add("welcome");
                if (StartupInitialized) lines.Add("startup-initialized");
                File.WriteAllLines(temporary, lines, new UTF8Encoding(false));
                if (File.Exists(file)) File.Replace(temporary, file, null);
                else File.Move(temporary, file);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
