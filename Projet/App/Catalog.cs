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
        public string UnicodeVersion { get; internal set; }
        internal string Parent { get; private set; }
        internal int Group { get; private set; }
        internal string Titles { get; private set; }
        internal string Terms { get; private set; }
        internal string Common { get; private set; }
        internal string[] FuzzyTerms { get; set; }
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
            foreach (var item in Bases)
            {
                string extra;
                synonyms.TryGetValue(item.Text, out extra);
                item.FuzzyTerms = (item.Titles + item.Terms + item.Common + extra)
                    .Split(new[] { '|', ' ' }, StringSplitOptions.RemoveEmptyEntries).Distinct().ToArray();
            }
            using (var packed = Assembly.GetExecutingAssembly().GetManifestResourceStream("versions.txt"))
            using (var reader = new StreamReader(new GZipStream(packed, CompressionMode.Decompress), Encoding.UTF8))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    var fields = line.Split(new[] { '\t' }, 2);
                    Emoji item;
                    if (fields.Length == 2 && ByText.TryGetValue(fields[0], out item)) item.UnicodeVersion = fields[1];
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

        private int Score(Emoji item, string phrase, string[] words, IDictionary<string, List<string>> custom)
        {
            string exact = "|" + phrase + "|";
            string extra;
            synonyms.TryGetValue(item.Text, out extra);
            List<string> aliases;
            string personal = custom != null && custom.TryGetValue(item.Text, out aliases) ?
                "|" + string.Join("|", aliases.Select(Normalize)) + "|" : null;
            if (personal != null && Has(personal, exact)) return 11000;
            if (extra != null && Has(extra, exact)) return 9500;
            if (Has(item.Common, exact)) return 10000;
            if (Has(item.Titles, exact)) return 9000;
            if (Has(item.Terms, exact)) return 8000;
            int score = 0;
            foreach (string word in words)
            {
                string term = "|" + word + "|", start = "|" + word, inner = " " + word;
                if (Has(item.Titles, term) || Has(item.Common, term)) score += 80;
                else if (personal != null && Has(personal, term)) score += 78;
                else if (extra != null && Has(extra, term)) score += 74;
                else if (Has(item.Terms, term)) score += 65;
                else if (Has(item.Titles, start) || Has(item.Titles, inner) || Has(item.Common, start)) score += 45;
                else if (Has(item.Terms, start) || Has(item.Terms, inner)) score += 35;
                else if ((word.Length >= 3 || word.Any(c => c >= '\u3000')) &&
                    (Has(item.Titles, word) || Has(item.Terms, word) || Has(item.Common, word) ||
                     (extra != null && Has(extra, word)) || (personal != null && Has(personal, word)))) score += 12;
                else return -1;
            }
            return score;
        }

        private static int Distance(string left, string right, int limit)
        {
            if (Math.Abs(left.Length - right.Length) > limit) return limit + 1;
            var previous = Enumerable.Range(0, right.Length + 1).ToArray();
            var current = new int[right.Length + 1];
            for (int i = 1; i <= left.Length; i++)
            {
                current[0] = i;
                int best = current[0];
                for (int j = 1; j <= right.Length; j++)
                {
                    current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1),
                        previous[j - 1] + (left[i - 1] == right[j - 1] ? 0 : 1));
                    best = Math.Min(best, current[j]);
                }
                if (best > limit) return limit + 1;
                var swap = previous; previous = current; current = swap;
            }
            return previous[right.Length];
        }
        private int FuzzyScore(Emoji item, string[] words, IDictionary<string, List<string>> custom)
        {
            List<string> aliases;
            string[] personal = custom != null && custom.TryGetValue(item.Text, out aliases) ?
                string.Join("|", aliases.Select(Normalize)).Split(new[] { '|', ' ' }, StringSplitOptions.RemoveEmptyEntries) :
                new string[0];
            int score = 0;
            foreach (string word in words)
            {
                if (word.Length < 4) return -1;
                int limit = word.Length >= 7 ? 2 : 1;
                int best = limit + 1;
                foreach (string term in item.FuzzyTerms.Concat(personal))
                {
                    if (Math.Abs(word.Length - term.Length) > limit) continue;
                    best = Math.Min(best, Distance(word, term, limit));
                    if (best == 0) break;
                }
                if (best > limit) return -1;
                score += 10 - best * 3;
            }
            return score;
        }
        internal List<Emoji> Search(string input, IDictionary<string, List<string>> custom = null,
            Func<Emoji, bool> include = null)
        {
            Emoji exact;
            if (byGlyph.TryGetValue(input.Trim().Replace("\ufe0f", ""), out exact))
                return include == null || include(exact) ? new List<Emoji> { exact } : new List<Emoji>();
            string phrase = Normalize(input);
            if (phrase.Length == 0) return new List<Emoji>();
            string[] words = phrase.Split(' ');
            var matches = new List<KeyValuePair<Emoji, int>>();
            foreach (var item in Bases)
            {
                List<Emoji> family;
                Variants.TryGetValue(item.Text, out family);
                if (include != null && !include(item) && (family == null || !family.Any(include))) continue;
                int rank = Score(item, phrase, words, custom);
                if (rank >= 0) matches.Add(new KeyValuePair<Emoji, int>(item, rank));
                if (family == null) continue;
                foreach (var variant in family)
                {
                    if (include != null && !include(variant)) continue;
                    // A broad match shows the base once. A specific request such as
                    // "thumbs up dark skin tone" can return the individual variation.
                    List<string> variantAliases;
                    bool personalMatch = custom != null && custom.TryGetValue(variant.Text, out variantAliases) &&
                        variantAliases.Any(alias => Normalize(alias) == phrase);
                    if (rank >= 0 && !Has(variant.Titles, "|" + phrase + "|") && !personalMatch) continue;
                    int variantRank = Score(variant, phrase, words, custom);
                    if (variantRank >= 0) matches.Add(new KeyValuePair<Emoji, int>(variant, variantRank));
                }
            }
            if (matches.Count > 0) return matches.OrderByDescending(pair => pair.Value).Select(pair => pair.Key).ToList();
            if (phrase.Length > 40 || words.Length > 3) return new List<Emoji>();
            return Bases.Where(item => include == null || include(item)).Select(item =>
                new KeyValuePair<Emoji, int>(item, FuzzyScore(item, words, custom)))
                .Where(pair => pair.Value >= 0).OrderByDescending(pair => pair.Value).Take(50)
                .Select(pair => pair.Key).ToList();
        }
    }
}
