namespace DeclicEmoji
{
    internal sealed class HotkeySetting
    {
        internal readonly string Label;
        internal readonly uint Modifiers;
        internal readonly uint Key;
        private HotkeySetting(string label, uint modifiers, uint key)
        { Label = label; Modifiers = modifiers | 0x4000; Key = key; }

        internal static readonly HotkeySetting[] Options = {
            new HotkeySetting("Ctrl + Maj + Espace", 2 | 4, 0x20),
            new HotkeySetting("Ctrl + Alt + Espace", 2 | 1, 0x20),
            new HotkeySetting("Ctrl + Maj + E", 2 | 4, 0x45),
            new HotkeySetting("Ctrl + Alt + E", 2 | 1, 0x45),
            new HotkeySetting("Ctrl + Maj + F8", 2 | 4, 0x77),
            new HotkeySetting("Ctrl + Alt + F8", 2 | 1, 0x77)
        };
    }
}
