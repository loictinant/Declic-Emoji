using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Media.Imaging;

namespace DeclicEmoji
{
    public sealed class Emoji
    {
        internal Emoji(string[] fields, BitmapSource atlas)
        {
            Text = fields[0];
            Parent = fields[1];
            Group = int.Parse(fields[2], CultureInfo.InvariantCulture);
            Label = fields[5];
            Titles = fields[6];
            Terms = fields[7];
            Common = fields[8];
            this.atlas = atlas;
            x = int.Parse(fields[3], CultureInfo.InvariantCulture);
            y = int.Parse(fields[4], CultureInfo.InvariantCulture);
        }

        internal Emoji(string text, string label, string terms)
        {
            Text = Parent = text;
            Label = label;
            Terms = "|" + string.Join("|", terms.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(Catalog.Normalize)) + "|";
            Titles = "|" + Catalog.Normalize(label) + "|";
            Common = "|";
            Group = -1;
        }
        public bool IsKaomoji { get { return atlas == null; } }

        public string Text { get; private set; }
        public string Label { get; private set; }
        internal string Parent { get; private set; }
        internal int Group { get; private set; }
        internal string Titles { get; private set; }
        internal string Terms { get; private set; }
        internal string Common { get; private set; }
        private readonly BitmapSource atlas;
        private readonly int x, y;
        private BitmapSource image;
        public BitmapSource Image
        {
            get
            {
                if (atlas == null) return null;
                if (image == null)
                {
                    image = new CroppedBitmap(atlas, new Int32Rect(x * 22 + 1, y * 22 + 1, 20, 20));
                    image.Freeze();
                }
                return image;
            }
        }
    }

    internal sealed class Catalog
    {
        internal static readonly string[] Groups = { "Visages et émotions", "Personnes et gestes", "Animaux et nature",
            "Cuisine et boissons", "Voyages et lieux", "Activités", "Objets", "Symboles", "Drapeaux" };
        internal static readonly string[] GroupIcons = { "😀", "👋", "🌿", "🍓", "🚀", "🎨", "💡", "💠", "🏁" };
        internal readonly List<Emoji> Bases = new List<Emoji>();
        internal readonly Dictionary<string, Emoji> ByText = new Dictionary<string, Emoji>(StringComparer.Ordinal);
        internal readonly Dictionary<string, List<Emoji>> Variants = new Dictionary<string, List<Emoji>>(StringComparer.Ordinal);
        private readonly Dictionary<string, Emoji> byGlyph = new Dictionary<string, Emoji>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> synonyms = new Dictionary<string, string>(StringComparer.Ordinal);

        internal Catalog()
        {
            var atlas = new BitmapImage(new Uri("pack://application:,,,/DeclicEmoji;component/Art/Twemoji.png"));
            atlas.Freeze();
            using (var packed = Assembly.GetExecutingAssembly().GetManifestResourceStream("catalog.gz"))
            using (var reader = new StreamReader(new GZipStream(packed, CompressionMode.Decompress), Encoding.UTF8))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    var item = new Emoji(line.Split('\t'), atlas);
                    ByText.Add(item.Text, item);
                    byGlyph[item.Text.Replace("\ufe0f", "")] = item;
                    if (item.Text == item.Parent) Bases.Add(item);
                    else
                    {
                        List<Emoji> list;
                        if (!Variants.TryGetValue(item.Parent, out list)) Variants[item.Parent] = list = new List<Emoji>();
                        list.Add(item);
                    }
                }
            }
            using (var packed = Assembly.GetExecutingAssembly().GetManifestResourceStream("synonyms.txt"))
            using (var reader = new StreamReader(packed, Encoding.UTF8))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    var parts = line.Split(new[] { '\t' }, 2);
                    if (parts.Length == 2) synonyms[parts[0]] = "|" + string.Join("|", parts[1].Split('|').Select(Normalize)) + "|";
                }
            }
        }

        // Strip Latin accents, while keeping meaningful marks in Japanese, Korean and other scripts.
        internal static string Normalize(string text)
        {
            var source = text.Normalize(NormalizationForm.FormKD).ToLowerInvariant()
                .Replace("œ", "oe").Replace("æ", "ae").Replace("ß", "ss").Replace("ł", "l").Replace("đ", "d");
            var result = new StringBuilder(source.Length);
            bool latin = false, space = false;
            foreach (char c in source)
            {
                var category = CharUnicodeInfo.GetUnicodeCategory(c);
                bool mark = category == UnicodeCategory.NonSpacingMark || category == UnicodeCategory.SpacingCombiningMark;
                if (mark && (latin || (c >= '\u064b' && c <= '\u065f'))) continue;
                if (char.IsLetterOrDigit(c) || mark || char.IsSurrogate(c))
                {
                    if (space && result.Length > 0) result.Append(' ');
                    space = false;
                    result.Append(c);
                    if (!mark) latin = (c >= 'a' && c <= 'z') || (c >= '\u00c0' && c <= '\u024f');
                }
                else { space = true; latin = false; }
            }
            return result.ToString().Normalize(NormalizationForm.FormC);
        }

        private static bool Has(string index, string fragment)
        {
            return index.IndexOf(fragment, StringComparison.Ordinal) >= 0;
        }

        private int Score(Emoji item, string phrase, string[] words)
        {
            string exact = "|" + phrase + "|";
            string extra;
            synonyms.TryGetValue(item.Text, out extra);
            if (extra != null && Has(extra, exact)) return 9500;
            if (Has(item.Common, exact)) return 10000;
            if (Has(item.Titles, exact)) return 9000;
            if (Has(item.Terms, exact)) return 8000;
            int score = 0;
            foreach (string word in words)
            {
                string term = "|" + word + "|", start = "|" + word, inner = " " + word;
                if (Has(item.Titles, term) || Has(item.Common, term)) score += 80;
                else if (extra != null && Has(extra, term)) score += 74;
                else if (Has(item.Terms, term)) score += 65;
                else if (Has(item.Titles, start) || Has(item.Titles, inner) || Has(item.Common, start)) score += 45;
                else if (Has(item.Terms, start) || Has(item.Terms, inner)) score += 35;
                else if ((word.Length >= 3 || word.Any(c => c >= '\u3000')) &&
                    (Has(item.Titles, word) || Has(item.Terms, word) || Has(item.Common, word) || (extra != null && Has(extra, word)))) score += 12;
                else return -1;
            }
            return score;
        }

        internal List<Emoji> Search(string input)
        {
            Emoji exact;
            if (byGlyph.TryGetValue(input.Trim().Replace("\ufe0f", ""), out exact)) return new List<Emoji> { exact };
            string phrase = Normalize(input);
            if (phrase.Length == 0) return new List<Emoji>();
            string[] words = phrase.Split(' ');
            var matches = new List<KeyValuePair<Emoji, int>>();
            foreach (var item in Bases)
            {
                int rank = Score(item, phrase, words);
                if (rank >= 0) matches.Add(new KeyValuePair<Emoji, int>(item, rank));
                List<Emoji> family;
                if (!Variants.TryGetValue(item.Text, out family)) continue;
                foreach (var variant in family)
                {
                    // A broad match shows the base once. A specific request such as
                    // "thumbs up dark skin tone" can return the individual variation.
                    if (rank >= 0 && !Has(variant.Titles, "|" + phrase + "|")) continue;
                    int variantRank = Score(variant, phrase, words);
                    if (variantRank >= 0) matches.Add(new KeyValuePair<Emoji, int>(variant, variantRank));
                }
            }
            return matches.OrderByDescending(pair => pair.Value).Select(pair => pair.Key).ToList();
        }
    }
}
