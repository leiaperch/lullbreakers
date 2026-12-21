using System.Collections.Generic;
using UnityEngine;
using Lullbreakers.Engine;

namespace Lullbreakers.Game
{
    /// <summary>
    /// Illustrations du prototype, chargées depuis Resources/Art et gardées en cache. Un nom inconnu rend null :
    /// l'interface se passe alors d'image au lieu de planter.
    /// </summary>
    public static class Art
    {
        private const string Root = "Art/";
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        /// <summary>Illustration d'une carte pour un champion : certaines cartes communes sont redessinées par champion.</summary>
        private static readonly Dictionary<string, Dictionary<string, string>> ChampionCards = new Dictionary<string, Dictionary<string, string>>
        {
            ["keena"] = Variants("keena"),
            ["lathe"] = Variants("lathe"),
            ["bodge"] = Variants("bodge"),
            ["rally"] = Variants("rally"),
            ["fray"] = Variants("fray"),
            ["tarry"] = Variants("tarry"),
            ["crank"] = Variants("crank"),
            ["pager"] = Variants("pager"),
            ["silt"] = Variants("silt"),
        };

        private static Dictionary<string, string> Variants(string champion) => new Dictionary<string, string>
        {
            ["hit"] = champion + "_hit",
            ["cover"] = champion + "_cover",
        };

        public static string CardFile(string id, string champion)
        {
            if (champion != null && ChampionCards.TryGetValue(champion, out var table) && table.TryGetValue(id, out string file)) return file;
            return id;
        }

        public static Sprite Card(string id, string champion = null)
        {
            var sprite = Load("cards/" + CardFile(id, champion));
            if (sprite == null && Cards.ById.TryGetValue(id, out var def)) sprite = Portrait(def.Image);
            return sprite;
        }

        /// <summary>Portrait d'un ennemi ou d'un allié, par son nom de fichier (`EnemyView.Image`).</summary>
        public static Sprite Portrait(string image) => string.IsNullOrEmpty(image) ? null : Load(image.StartsWith("stories/") ? image : "enemies/" + image);

        /// <summary>Planche de BD d'une scène d'histoire (1 ou 2).</summary>
        public static Sprite Video(string name) => Load("video/" + name);
        public static Sprite Scene(string champion, int number) => Load($"stories/{champion}_scene{number}");

        public static Sprite StoryCard(string champion) => Load("storycards/" + champion);

        public static Sprite AltFlyer(string champion) => Load("flyers/" + champion + "_alt");

        /// <summary>Dos de cartes d'un champion, 268 x 400 ; null pour le dos d'origine.</summary>
        public static Sprite Back(string champion) => string.IsNullOrEmpty(champion) || champion == Equipment.Default ? null : Load("backs/" + champion);

        private static Sprite _stripes;

        /// <summary>Dos de carte par défaut : rayures d'encre en diagonale sur le papier.</summary>
        public static Sprite Stripes()
        {
            if (_stripes != null) return _stripes;
            const int size = 32, band = 8;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    texture.SetPixel(x, y, (x + y) / band % 2 == 0 ? Pal.Ink : Pal.Paper2);
            texture.Apply(false, true);
            _stripes = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
            return _stripes;
        }

        private static Sprite _darkStripes, _halftone;

        /// <summary>Égal au `referencePixelsPerUnit` du Canvas (100) : une tuile fait alors sa taille en pixels, sans quoi `Image.Type.Tiled` l'agrandit.</summary>
        private const float TiledPpu = 100f;

        /// <summary>Dos de carte d'origine du proto : fines rayures sombres à 45 degrés, à poser en `Image.Type.Tiled`.</summary>
        public static Sprite DarkStripes()
        {
            if (_darkStripes != null) return _darkStripes;
            const int size = 24, band = 12;
            var dark = new Color32(0x12, 0x12, 0x17, 255);
            var light = new Color32(0x30, 0x30, 0x3A, 255);
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    texture.SetPixel(x, y, (x + y) % size < band ? dark : light);
            texture.Apply(false, true);
            _darkStripes = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), TiledPpu, 0, SpriteMeshType.FullRect);
            return _darkStripes;
        }

        /// <summary>Trame de points noirs à 26 % d'opacité en pointe (16 % dans le proto, avant adoucissement), pas de 14 unités (le radial-gradient de 5 px des flyers du proto), à poser en `Image.Type.Tiled`.</summary>
        public static Sprite Halftone()
        {
            if (_halftone != null) return _halftone;
            const int size = 14;
            const float radius = 3.2f;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - size / 2f + 0.5f) * (x - size / 2f + 0.5f) + (y - size / 2f + 0.5f) * (y - size / 2f + 0.5f));
                    texture.SetPixel(x, y, new Color(0f, 0f, 0f, 0.26f * Mathf.Clamp01(radius + 0.5f - d)));
                }
            texture.Apply(false, true);
            _halftone = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), TiledPpu, 0, SpriteMeshType.FullRect);
            return _halftone;
        }

        private static string Suffix(string variant) => variant == Equipment.Alt ? "_alt" : variant == Equipment.Alt2 ? "_alt2" : "";

        /// <summary>Décor d'une variante (default, alt, alt2), sans personnage : la pose se pose dessus.</summary>
        public static Sprite Backdrop(string champion, string variant) => Load("flyers/" + champion + Suffix(variant) + "_bg");

        /// <summary>Décor de l'affiche portée (proto : wornBackdropPath).</summary>
        public static Sprite Backdrop(Profile profile, string champion) => Backdrop(champion, ProfileRules.EquippedOf(profile, champion).Backdrop);

        /// <summary>Pose détourée d'une variante, au cadre de son décor ; celle d'origine est la pose du flyer.</summary>
        public static Sprite Pose(string champion, string variant) => Load("poses/" + champion + (variant == Equipment.Default ? "_flyer" : Suffix(variant)));

        /// <summary>Pose de l'affiche portée (proto : wornPosePath).</summary>
        public static Sprite Pose(Profile profile, string champion) => Pose(champion, ProfileRules.EquippedOf(profile, champion).Pose);

        public static Sprite Champion(string id) => Load("champions/" + id);

        /// <summary>Découpe en pied propre à une pose (proto : stageUrl) : `champions/<id>_alt` ou `_alt2` ; null tant que le fichier manque.</summary>
        public static Sprite Stage(string id, string pose) => pose == Equipment.Default ? Champion(id) : Load("champions/" + id + Suffix(pose));

        /// <summary>Découpe en pied de la pose, ou celle d'origine tant que la pose n'a pas la sienne.</summary>
        public static Sprite Champion(string id, string pose) => Stage(id, pose) ?? Champion(id);

        /// <summary>Affiche de concert d'une variante, ou celle d'origine si la variante manque.</summary>
        public static Sprite Flyer(string id, string variant) => (variant == Equipment.Default ? null : Load("flyers/" + id + Suffix(variant))) ?? Flyer(id);

        /// <summary>Affiche de concert d'un champion (face de la colonne du titre).</summary>
        public static Sprite Flyer(string id) => Load("flyers/" + id);

        /// <summary>Chemins à charger avant l'écran titre : champions, affiches et cases de la BD.</summary>
        public static System.Collections.Generic.IEnumerable<string> WarmupPaths()
        {
            foreach (string id in Cards.Champions.Keys)
            {
                yield return Root + "champions/" + id;
                yield return Root + "flyers/" + id;
            }
            for (int i = 1; i <= IntroPanels; i++) yield return Root + "intro/" + i.ToString("00");
        }

        public const int IntroPanels = 9;

        /// <summary>Case n (1 à 9) de la BD d'intro.</summary>
        public static Sprite Intro(int panel) => Load("intro/" + panel.ToString("00"));

        /// <summary>Caisse de matériel d'une pile : "closed" (pioche), "open" (défausse), "burnt" (brûlées).</summary>
        /// <summary>Décor et objets de la planque : fond, porte, affiches, setlist, caisse.</summary>
        public static Sprite Planque(string name) => Load("planque/" + name);

        /// <summary>Icône de la famille zine : ad, cassette, champion, gold, life, rare, tier.</summary>
        public static Sprite Icon(string name) => Load("icons/" + name);

        /// <summary>Jeton rond d'un champion, pour les listes.</summary>
        public static Sprite Token(string champion) => Load("icons/champions/" + champion);

        public static Sprite Case(string kind) => Load("ui/case_" + kind);

        private static readonly string[] DistrictFiles = { "faubourg", "usines", "coeur" };

        private static string DoorKind(StepType type)
        {
            switch (type)
            {
                case StepType.Elite: return "elite";
                case StepType.Campfire: return "feu";
                case StepType.Fence: return "boutique";
                case StepType.Event: return "evenement";
                default: return "combat";
            }
        }

        /// <summary>Hock, le receleur, qui ouvre son manteau (proto : art/hock_stage).</summary>
        public static Sprite Hock() => Load("places/hock");

        /// <summary>Hock au comptoir : wait, buy, broke ou tear (proto : art/hock_wait|buy|broke|tear).</summary>
        public static Sprite Hock(string pose) => Load("places/hock_" + pose);

        /// <summary>Décor d'écran sans personnage, 768x1376 (proto : art/campfire_bg, art/hock_bg).</summary>
        public static Sprite Scene(string name) => Load("places/" + name + "_bg");

        private const int ShadeSteps = 64;
        private const float ShadeFrom = 0.55f, ShadeAlpha = 0.55f;
        private static Sprite _shade;

        /// <summary>Dégradé vertical transparent jusqu'à 55 % de la hauteur puis noir à 55 % d'opacité en bas (proto : .screen-backdrop::after).</summary>
        public static Sprite BottomShade()
        {
            if (_shade != null) return _shade;
            var tex = new Texture2D(1, ShadeSteps, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < ShadeSteps; y++)
            {
                float fromTop = 1f - (y + 0.5f) / ShadeSteps;
                float t = Mathf.Clamp01((fromTop - ShadeFrom) / (1f - ShadeFrom));
                tex.SetPixel(0, y, new Color(13f / 255f, 13f / 255f, 13f / 255f, t * ShadeAlpha));
            }
            tex.Apply();
            _shade = Sprite.Create(tex, new Rect(0, 0, 1, ShadeSteps), new Vector2(0.5f, 0.5f), 100f);
            _shade.hideFlags = HideFlags.HideAndDontSave;
            return _shade;
        }

        /// <summary>Fond de la halte n (1 : sortie des Outskirts, 2 : sortie des Works).</summary>
        public static Sprite Halt(int number) => Load("places/halte_" + Mathf.Clamp(number, 1, 2));

        /// <summary>Icône d'une porte (combat, elite, feu, boutique, evenement), 128 px à fond transparent.</summary>
        public static Sprite DoorIcon(StepType type) => Load("icons/doors/" + (type == StepType.Boss ? "boss" : DoorKind(type)));

        /// <summary>Icône du boss : le mégaphone couronné.</summary>
        public static Sprite BossIcon() => Load("icons/doors/boss");

        public static Sprite Door(int district, StepType type) => Place(district, DoorKind(type));

        public static Sprite Background(int district) => Place(district, "fond");

        private static Sprite Place(int district, string kind) =>
            Load($"places/{DistrictFiles[Mathf.Clamp(district, 0, DistrictFiles.Length - 1)]}-{kind}");

        private static Sprite Load(string path)
        {
            if (Cache.TryGetValue(path, out var cached) && cached != null) return cached;
            var sprite = Resources.Load<Sprite>(Root + path);
            Cache[path] = sprite;
            return sprite;
        }
    }
}
