using System;
using System.Collections.Generic;
using System.Linq;

namespace DeclicEmoji
{
    internal static class Kaomoji
    {
        internal static readonly List<Emoji> Items = new List<Emoji> {
            new Emoji("(＾▽＾)", "Joie · happy · alegría · alegría", "joie bonheur heureux happy smile feliz alegria 笑顔 嬉しい 행복"),
            new Emoji("(◕‿◕)", "Sourire · smile", "sourire sourire mignon happy smile cute lindo kawaii"),
            new Emoji("(｡◕‿◕｡)", "Sourire doux · cute", "mignon adorable sourire cute kawaii"),
            new Emoji("(✿◠‿◠)", "Bonne humeur · happy", "heureux sourire happy flower flor fleur"),
            new Emoji("(≧▽≦)", "Très heureux · excited", "joie heureux rire excited laugh feliz"),
            new Emoji("(ﾉ◕ヮ◕)ﾉ*:･ﾟ✧", "Célébration · celebration", "fete celebration bravo félicitations party tada"),
            new Emoji("ヽ(•‿•)ノ", "Danse · dance", "danse danser fete dance party baila"),
            new Emoji("(ﾉ´ヮ`)ﾉ*: ･ﾟ", "Confettis · confetti", "fete confettis célébration party congratulations"),
            new Emoji("(๑˃ᴗ˂)ﻭ", "Réussite · victory", "bravo victoire réussite yes victory sucesso"),
            new Emoji("٩(◕‿◕｡)۶", "Enthousiaste · excited", "enthousiaste heureux joie excited happy"),
            new Emoji("(づ｡◕‿‿◕｡)づ", "Câlin · hug", "calin câlin hug abrazo cuddle liebes"),
            new Emoji("(っ´▽`)っ", "Câlin tendre · hug", "calin câlin amour hug liebe abrazo"),
            new Emoji("( ˘ ³˘)♥", "Bisou · kiss", "bisou baiser kiss beso amour love"),
            new Emoji("(｡♥‿♥｡)", "Amoureux · love", "amoureux amour love love eyes corazon cœur"),
            new Emoji("(ღ˘⌣˘ღ)", "Tendresse · love", "amour tendresse coeur love heart"),
            new Emoji("(｡•́︿•̀｡)", "Triste · sad", "triste chagrin sad triste traurig triste"),
            new Emoji("(╥﹏╥)", "Larmes · crying", "pleurer larmes triste crying tears llorar"),
            new Emoji("(ಥ_ಥ)", "Pleure · crying", "pleure larmes tristesse crying"),
            new Emoji("(っ- ‸ - ς)", "Déçu · disappointed", "decu déçu triste disappointed upset"),
            new Emoji("(ノಠ益ಠ)ノ彡┻━┻", "Colère · angry", "colere colère enervé angry rage furious"),
            new Emoji("(╬ಠ益ಠ)", "Énervé · furious", "colere colère angry furious enojo"),
            new Emoji("(¬_¬)", "Sceptique · skeptical", "doute sceptique suspect skeptical meh"),
            new Emoji("(・_・;)", "Gêné · embarrassed", "gene gêne embarras embarrassé awkward"),
            new Emoji("(⊙_⊙)", "Surpris · surprised", "surprise étonné surpris shocked surprised"),
            new Emoji("(☉_☉)", "Choqué · shocked", "choque choqué stupeur shocked wow"),
            new Emoji("(ᵕ—ᴗ—)", "Soulagé · relieved", "soulage soulagé paisible calme relieved"),
            new Emoji("(￣ー￣)", "Confiant · confident", "confiance fier confident smug"),
            new Emoji("(¬‿¬)", "Malicieux · mischievous", "malin malicieux sarcastique mischievous"),
            new Emoji("(๑•̀ㅂ•́)و✧", "Motivé · motivated", "motivation courage travail motivated lets go"),
            new Emoji("(－‸ლ)", "Facepalm", "facepalm desespoir désespoir honte embarrassed"),
            new Emoji("(╯°□°)╯︵ ┻━┻", "Renverser la table · table flip", "colere colère table flip rage"),
            new Emoji("┬─┬ノ( º _ ºノ)", "Remettre la table · table unflip", "calme reparer réparer table unflip"),
            new Emoji("¯\\_(ツ)_/¯", "Hausser les épaules · shrug", "bof épaules hausser shrug dont know"),
            new Emoji("(☞ﾟヮﾟ)☞", "Regarde ici · pointing", "point doigt ici regarde pointing"),
            new Emoji("☜(ﾟヮﾟ☜)", "Regarde là · pointing", "point là doigt regarde pointing"),
            new Emoji("(ง'̀-'́)ง", "Combat · fight", "combat bagarre bataille fight ready"),
            new Emoji("(•_•) ( •_•)>⌐■-■ (⌐■_■)", "Cool · sunglasses", "cool lunettes soleil sunglasses swag"),
            new Emoji("(=^･ω･^=)", "Chat · cat", "chat félin cat gato katze 猫 고양이"),
            new Emoji("/ᐠ｡ꞈ｡ᐟ\\", "Chaton · kitten", "chat chaton cat kitten gato"),
            new Emoji("ʕ•ᴥ•ʔ", "Ours · bear", "ours ourson bear oso bjorn"),
            new Emoji("U・ᴥ・U", "Chien · dog", "chien chiot dog perro hund"),
            new Emoji("(•ө•)♡", "Oiseau · bird", "oiseau bird pájaro love"),
            new Emoji("( ͡° ͜ʖ ͡°)", "Clin d'œil · wink", "clin oeil œil wink drôle funny"),
            new Emoji("(☞ ͡° ͜ʖ ͡°)☞", "Complice · wink", "complice blague clin œil joke wink"),
            new Emoji("(｡•̀ᴗ-)✧", "Clin d'œil · wink", "clin oeil œil wink sourire"),
            new Emoji("(￣▽￣)ノ", "Bonjour · hello", "salut bonjour coucou hello hola hallo こんにちは"),
            new Emoji("( ^_^)／", "Au revoir · bye", "aurevoir au revoir salut bye goodbye adios"),
            new Emoji("m(_ _)m", "Merci · thanks", "merci pardon respect excuse thanks thank you gracias danke"),
            new Emoji("(◞‸◟)", "Désolé · sorry", "désolé pardon sorry excuse perdon"),
            new Emoji("(⌒‿⌒)", "Bienvenue · welcome", "bienvenue welcome 欢迎 欢迎"),
            new Emoji("( ˘ω˘ )", "Sommeil · sleeping", "dormir sommeil dormir dormir sleep ngủ"),
            new Emoji("(－ω－) zzZ", "Endormi · sleeping", "sommeil dormir endormi sleep ngủ"),
            new Emoji("(๑´ڡ`๑)", "Délicieux · yummy", "délicieux manger nourriture yummy food buenísimo"),
            new Emoji("(っ˘ڡ˘ς)", "Bon appétit · food", "manger appétit nourriture yummy food"),
            new Emoji("( ͜。 ͡ʖ ͜。)", "Blague · joke", "blague joke humour humor drôle"),
            new Emoji("(╹◡╹)", "Content · pleased", "content joyeux heureux pleased happy"),
            new Emoji("(⌐■_■)", "Lunettes · sunglasses", "lunettes cool soleil sunglasses"),
            new Emoji("(•̀ᴗ•́)و ̑̑", "Courage · you can do it", "courage motivation travail you can do it 힘내"),
            new Emoji("(๑•́ ₃ •̀๑)", "Bouddé · sulking", "boude bouddé contrarié sulking"),
            new Emoji("(•̀⤙•́ )", "Fâché · angry", "fâché colère angry upset"),
            new Emoji("(っ◔◡◔)っ ♥", "Avec amour · with love", "amour coeur avec amour love heart"),
            new Emoji("(人◕ω◕)", "S'il te plaît · please", "sil te plait s'il te plaît please por favor"),
            new Emoji("(ﾉﾟ0ﾟ)ﾉ~", "Appel · calling", "appeler hé salut calling hello"),
            new Emoji("(╯︵╰,)", "Déception · disappointment", "triste déception disappointed sad"),
            new Emoji("(ﾉ◕ヮ◕)ﾉ*:･ﾟ✧", "Magie · magic", "magie etoiles étoiles magic sparkles"),
        };

        internal static readonly Dictionary<string, Emoji> ByText = Items.GroupBy(e => e.Text).ToDictionary(e => e.Key, e => e.First(), StringComparer.Ordinal);

        internal static List<Emoji> Search(string query)
        {
            string phrase = Catalog.Normalize(query);
            if (phrase.Length == 0) return new List<Emoji>();
            return Items.Where(e => e.Text == query.Trim() || phrase.Split(' ').All(w => e.Terms.Contains(w) || Catalog.Normalize(e.Label).Contains(w)))
                .Distinct().ToList();
        }
    }
}
