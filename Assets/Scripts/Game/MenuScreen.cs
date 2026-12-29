using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Lullbreakers.Engine;

namespace Lullbreakers.Game
{
    /// <summary>Écran titre aux cotes du proto à 390 px : titre en lettres découpées, colonne d'affiches, bulle, bouton de départ.</summary>
    public sealed partial class GameApp
    {
        private struct Face
        {
            public string[] Lines;
            public string Notice;
            public string Genre;
            public string Mechanic;
        }

        private static readonly System.Collections.Generic.Dictionary<string, Face> Faces = new System.Collections.Generic.Dictionary<string, Face>
        {
            ["rasp"] = new Face { Notice = "NOTICE 41-B", Lines = new[] { "QUIET IS SAFETY", "REPORT ALL FEEDBACK" }, Genre = "Grunge", Mechanic = "Quiet cards build Feedback, Go Loud releases it on every enemy." },
            ["keena"] = new Face { Notice = "NOTICE 48-B", Lines = new[] { "CURFEW 21:00", "NO SINGING IN THE STREET" }, Genre = "Gothic", Mechanic = "Discard or Burn a card to set off its Requiem and grow the Choir." },
            ["lathe"] = new Face { Notice = "NOTICE 55-B", Lines = new[] { "PRODUCTIVITY IS FREEDOM", "SHIFT NEVER ENDS" }, Genre = "Industrial", Mechanic = "Cards loop and replay themselves like an engine, each replay adds a strike." },
            ["bodge"] = new Face { Notice = "NOTICE 62-B", Lines = new[] { "REPAIR, DO NOT BUILD", "APPROVED PARTS ONLY" }, Genre = "Punk", Mechanic = "Cheap cards: a small deck you break and rebuild during the run." },
            ["rally"] = new Face { Notice = "NOTICE 69-B", Lines = new[] { "CROWDS ARE A RISK", "DISPERSE NOW" }, Genre = "Hardcore", Mechanic = "Play off the crowd and the pit." },
            ["mend"] = new Face { Notice = "NOTICE 76-B", Lines = new[] { "ONE CITY, ONE VOICE", "CLANS ARE ILLEGAL" }, Genre = "Metalcore", Mechanic = "Chain cards in order, then a breakdown hits for the length of the chain." },
            ["fray"] = new Face { Notice = "NOTICE 83-B", Lines = new[] { "SMILE, YOU ARE SEEN", "KEEP IT TOGETHER" }, Genre = "Emo", Mechanic = "Lost Voice turns into Heartache, and screamed cards spend it to hit hard and win Voice back." },
            ["tarry"] = new Face { Notice = "NOTICE 90-B", Lines = new[] { "SLEEP IS A DUTY", "THE LULL KEEPS YOU SAFE" }, Genre = "Trip-hop", Mechanic = "Cards wait in the Night Sky and fall a turn later, stronger." },
            ["crank"] = new Face { Notice = "NOTICE 97-B", Lines = new[] { "SIRENS PROTECT YOU", "SCRAP IS CITY PROPERTY" }, Genre = "Nu metal", Mechanic = "Sample the enemy's next move, Remix it, play it back at them." },
            ["pager"] = new Face { Notice = "NOTICE 104-B", Lines = new[] { "TUNE TO CITY RADIO", "NO UNLICENSED SIGNALS" }, Genre = "Electronicore", Mechanic = "Plug effects into the Rack: filters weaken enemies, effects boost you." },
            ["silt"] = new Face { Notice = "NOTICE 111-B", Lines = new[] { "KEEP MOVING, CITIZEN", "NO STANDING IN THE TUNNEL" }, Genre = "Doom", Mechanic = "Sludge clings to enemies: at 4 or more, an enemy loses its next action. Heavy cards hit harder per Sludge." },
            ["rudie"] = new Face { Notice = "NOTICE 118-B", Lines = new[] { "MARCH IN STEP, SUNDAY AND ALWAYS", "ONE BAND, ONE PARK" }, Genre = "Ska", Mechanic = "Rudie joins the lineup in a later update." },
            ["knell"] = new Face { Notice = "NOTICE 125-B", Lines = new[] { "TIMBER IS PROGRESS", "DEAD WOOD STAYS DEAD" }, Genre = "Black metal", Mechanic = "Knell joins the lineup in a later update." },
            ["veil"] = new Face { Notice = "NOTICE 132-B", Lines = new[] { "ALL TRANSFERS ARE FINAL", "FOG IS NOT A PERMIT" }, Genre = "Shoegaze", Mechanic = "Veil joins the lineup in a later update." },
        };


        private static readonly System.Collections.Generic.Dictionary<string, string[]> StopLines = new System.Collections.Generic.Dictionary<string, string[]>
        {
            ["rasp"] = new[] { "This is a public announcement. Nah, it's just me.", "Who keeps gluing these up? Get a hobby.", "Fresh glue. They really don't sleep, huh." },
            ["keena"] = new[] { "Oh, love, they papered over me. Like that ever works.", "Another poster telling us to keep quiet. Bless them.", "There you are. I was starting to think I'd died." },
            ["lathe"] = new[] { "Same poster as yesterday. Same lie.", "\"Productivity is freedom.\" Tell that to my wrist.", "Fine. Who's still inside?" },
            ["bodge"] = new[] { "Repair, don't build? I do both. Usually at the same time.", "Approved parts? No, no, listen. Fridge door, shovel. Bass!", "Is that a speaker up there? Can I have it? After, I mean." },
            ["rally"] = new[] { "Crowds are a risk? To who?", "Disperse. I used to shout that. Never again.", "Somebody's under that poster. Help me get it off?" },
            ["mend"] = new[] { "The city says the clans hate each other. I've eaten at every one of their fires.", "Bet you I can get the whole wasteland singing the same song.", "Too young? Say that again. Slower. To my face." },
            ["fray"] = new[] { "Pardon me. I'm kind of a mess. It's sort of my thing.", "I had a breakdown in front of the whole city. Best day of my life, honestly.", "Yeah, I'm being dramatic. Let me have this." },
            ["tarry"] = new[] { "The city snores in B flat. Did you know?", "I'm always a turn early. Sorry.", "Hear that? No? Later." },
            ["crank"] = new[] { "Never been in the city. Heard the parking's terrible.", "Don't touch my tools. Don't look at my tools.", "[grunts] Fine. I'll go. Complaining the whole way." },
            ["pager"] = new[] { "Last pirate on air. My ratings? Illegal.", "The city filters everything. I filter the city. Fair's fair.", "Silence? Sounds like a skill issue." },
            ["silt"] = new[] { "No rush. River's not going anywhere.", "They always come running. I always sit.", "Fish don't bite if you shout." },
            ["rudie"] = new[] { "Stand up straight before you talk to me, young man.", "You came for a lesson? Good, because class starts tonight.", "The stew is on and the horns are polished, so who's late?" },
            ["knell"] = new[] { "The crows told me you'd come.", "I don't remember you, and that's fine.", "Can you hear the roots? They're awake." },
            ["veil"] = new[] { "Okay, love, you're on in five.", "Where's my exit? Oh, there it is, brilliant.", "So I said to the guard, right, I said... anyway, long story." },
        };

        /// <summary>Fichiers de public/voix/slogans, dans l'ordre des deux slogans imprimés de chaque affiche.</summary>
        private static readonly System.Collections.Generic.Dictionary<string, string[]> SloganIds = new System.Collections.Generic.Dictionary<string, string[]>
        {
            ["rasp"] = new[] { "slogan_quiet", "slogan_report" },
            ["keena"] = new[] { "slogan_curfew", "slogan_nosinging" },
            ["lathe"] = new[] { "slogan_productivity", "slogan_shift" },
            ["bodge"] = new[] { "slogan_repair", "slogan_parts" },
            ["rally"] = new[] { "slogan_crowds", "slogan_disperse" },
            ["mend"] = new[] { "slogan_onecity", "slogan_clans" },
            ["fray"] = new[] { "slogan_smile", "slogan_together" },
            ["tarry"] = new[] { "slogan_sleep", "slogan_lull" },
            ["crank"] = new[] { "slogan_sirens", "slogan_scrap" },
            ["pager"] = new[] { "slogan_radio", "slogan_signals" },
            ["silt"] = new[] { "slogan_keepmoving", "slogan_nostanding" },
        };

        private readonly ColumnState _column = new ColumnState();
        private PosterColumn _posters;
        private bool _columnReady;

        private string BubbleLine(string id)
        {
            var lines = StopLines[id];
            return lines[_column.LastLine.TryGetValue(id, out int i) ? i % lines.Length : 1];
        }

        private void OnColumnMove(int index)
        {
            _note = null;
            VoicePlayer.StopMenu();
        }

        private void OnColumnArrive(int index)
        {
            string id = ComingSoon.Posters[index];
            var lines = StopLines[id];
            _column.LastLine.TryGetValue(id, out int last);
            int next = (last + 1 + Random.Range(0, lines.Length - 1)) % lines.Length;
            _column.LastLine[id] = next;
            bool fresh = !_column.Torn.Contains(id);
            if (fresh && SloganIds.TryGetValue(id, out var slogans)) VoicePlayer.Announce(slogans[Random.Range(0, slogans.Length)]);
            VoicePlayer.Reply(id, $"{id}_select_{next + 1:00}", fresh);
            ShowPoster(id);
            _column.PendingReveal = true;
            Render();
        }

        private int ChampionIndex(string id)
        {
            for (int i = 0; i < ComingSoon.Posters.Count; i++) if (ComingSoon.Posters[i] == id) return i;
            return 0;
        }

        private void StepChampion(int delta)
        {
            if (_posters != null) { _posters.Go(delta); return; }
            int n = ComingSoon.Posters.Count;
            ShowPoster(ComingSoon.Posters[(ChampionIndex(ShownPoster) + delta + n) % n]);
            Render();
        }

        private void BuildMenu()
        {
            string shown = ComingSoon.Posters[ChampionIndex(ShownPoster)];
            bool soon = ComingSoon.Has(shown);
            _menuExtra = !ProfileRules.IsUnlocked(_profile, shown) && Guides.Has(shown) ? TryExtra : 0f;
            var root = MenuScroller(_content);
            const float Y = 66f - TopPx;
            var sheet = Sheet(root, "Sheet", 14f, Y, 422f, PageHeight - 66f - 24f, Cream, 0f, true, false, 4f, 5);
            Ink(sheet.gameObject, 1.2f, 0f);
            Ui.Tape(sheet, new Vector2(0.5f, 1f), new Vector2(0f, -4f * K), 70f * K, 16f * K, 2f);
            var band = Sheet(root, "TitleBand", 20f, 97f - TopPx, 411f, 66f, Zine.Tape, -1f, true, true, 3f, 6);
            var title = Ui.Ransom(root, "Lullbreaker", Mathf.RoundToInt(35.2f * K), 309f * K, 3f);
            title.anchorMin = title.anchorMax = new Vector2(0f, 1f);
            title.pivot = new Vector2(0.5f, 0.5f);
            title.anchoredPosition = new Vector2(225f * K, -(129f - TopPx) * K);
            title.localRotation = Quaternion.Euler(0f, 0f, 1f);
            var lead = Txt(root, "Music is banned. Pick who plays anyway: three fights, one track.", 17.6f, Ui.Font, Pal.Ink, TextAnchor.UpperCenter, 30f, 170f - TopPx, 390f, 49f);
            lead.horizontalOverflow = HorizontalWrapMode.Wrap;
            bool saved = !string.IsNullOrEmpty(_store.Load());
            var helpButton = MenuButton(root, "help", "How to play", 166f, 233f - TopPx, 117f, 44f, 14.4f, false, () => OpenHelp(View.Menu));
            BuildBring(root);
            var face = Faces[shown];
            var panel = Fill(root, "Select", 30f, PanelY - TopPx, 390f, 578f, Pal.Accent);
            Ink(panel.gameObject, 3f, 0f);
            BuildPosters(root, shown);
            helpButton.transform.SetAsLastSibling();
            MenuButton(root, "prev", "‹", 36f, 549f - TopPx, ArrowSize, ArrowSize, 30.4f, false, () => StepChampion(-1));
            MenuButton(root, "next", "›", 370f, 549f - TopPx, ArrowSize, ArrowSize, 30.4f, false, () => StepChampion(1));
            var bubble = Sheet(root, "Bubble", 36f, 763f - TopPx, 378f, 92f, Cream, 0f, false, false, 0f, 8);
            Ink(bubble.gameObject, 2.4f, 0f);
            Words(bubble, BubbleLine(shown), 15.2f, 16f, 12f, 346f);
            bool locked = !soon && !ProfileRules.IsUnlocked(_profile, shown);
            var action = soon ? SoonAction(root) : locked
                ? LockedAction(root, shown)
                : MenuButton(root, "start", "", 36f, 863f - TopPx, 378f, 77f, 16f, true, () => { VoicePlayer.Reply(_champion, _champion + "_pick"); BeginRun(_champion); });
            var label = action.GetComponentInChildren<Text>();
            if (!locked && !soon) label.text = $"Play as {Cards.Champions[shown].Name}";
            label.fontSize = Mathf.RoundToInt(16f * K);
            label.alignment = TextAnchor.UpperCenter;
            var rt = label.rectTransform;
            rt.offsetMin = new Vector2(0f, 0f);
            rt.offsetMax = new Vector2(0f, -10f * K);
            var mech = Txt(action.transform, locked ? LockedHint(shown) : face.Mechanic, 12.8f, Ui.Font, Color.white, TextAnchor.UpperCenter, 16f, 36f, 346f, 32f);
            mech.horizontalOverflow = HorizontalWrapMode.Wrap;
            if (_menuExtra > 0f) MenuButton(root, "try-fight", Guides.TryLabel, 36f, 947f - TopPx, 378f, 44f, 14.4f, false, () => StartGuided(shown));
            else if (_note != null) Txt(root, _note, 13f, Ui.Font, Pal.Ink, TextAnchor.MiddleCenter, 30f, 947f - TopPx, 390f, 40f).horizontalOverflow = HorizontalWrapMode.Wrap;
            MenuButton(root, "hub", "Back to the hideout", 30f, 993f + _menuExtra - TopPx, 194f, 44f, 14.4f, false, ToHub);
            if (saved) MenuButton(root, "continue", "Continue run", 230f, 993f + _menuExtra - TopPx, 190f, 44f, 14.4f, true, ContinueRun);
            Txt(root, $"Runs {_store.Runs}   Wins {_store.Wins}", 11f, Ui.Font, Pal.Ink, TextAnchor.MiddleCenter, 30f, 1043f + _menuExtra - TopPx, 390f, 16f);
        }

        /// <summary>Écran Play du proto à 450 px de large (colonne de 390 px) : la page est posée en pixels CSS puis réduite à la largeur du canevas.</summary>
        private const float PageCssWidth = 450f;
        private const float PageScale = 390f / PageCssWidth;
        private const float PageBaseHeight = 1091f;
        /// <summary>Hauteur prise par « Try a fight » sous le bouton d'un champion verrouillé : 44 px et 10 px d'air.</summary>
        private const float TryExtra = 54f;
        private float _menuExtra;
        private float PageHeight => PageBaseHeight + _menuExtra;
        private const float PanelY = 379f;
        private const float ColumnY = 449.5f;
        private const float ArrowSize = 44f;

        private Button LockedAction(Transform root, string id)
        {
            bool can = _profile.Cassettes >= ProfileConstants.ChampionPrice;
            string key = "unlock:" + id;
            string text = !can ? (ProfileRules.TierOfChampion(id) > 0 ? $"Locked: Setlist tier {ProfileRules.TierOfChampion(id)}" : "Locked: dealer only") : _confirm == key ? $"Confirm: spend {ProfileConstants.ChampionPrice} cassettes" : $"Unlock for {ProfileConstants.ChampionPrice} cassettes";
            var b = MenuButton(root, can ? "unlock" : "locked", text, 36f, 863f - TopPx, 378f, 77f, 16f, can, () =>
            {
                if (_confirm == key) Spend(q => ProfileRules.BuyChampion(q, id), null, () => TrackChampionPurchase(id));
                else { _confirm = key; Render(); }
            });
            b.interactable = can;
            return b;
        }

        private string LockedHint(string id) =>
            _profile.Cassettes >= ProfileConstants.ChampionPrice ? "Press again to confirm the purchase." : (ProfileRules.TierOfChampion(id) > 0 ? $"Need {ProfileConstants.ChampionPrice - _profile.Cassettes} more cassettes, or reach tier {ProfileRules.TierOfChampion(id)}." : $"Sold by the dealer only: save {ProfileConstants.ChampionPrice - _profile.Cassettes} more cassettes.");

        /// <summary>La ligne « Bring » : un bouton par bonus de run en réserve, et la vie de réserve qui part avec la run.</summary>
        private void BuildBring(Transform root)
        {
            var p = _profile;
            var sheet = Sheet(root, "Bring", 30f, 291f - TopPx, 390f, 87f, Cream2, 0f, false, false, 0f, 9);
            Ink(sheet.gameObject, 2.4f, 0f);
            var owned = ProfileConstants.BonusKinds.Where(k => p.Bonuses[k] > 0).ToList();
            Txt(sheet, "Bring", 12f, Zine.Marker, Pal.Ink, TextAnchor.MiddleLeft, 12f, 3f, 60f, 16f);
            if (owned.Count == 0) Txt(sheet, "No run bonus in reserve.", 15.2f, Ui.Font, Pal.Ink, TextAnchor.MiddleLeft, 12f, 22f, 366f, 30f);
            float x = 12f;
            foreach (string kind in owned)
            {
                BringItem(sheet, kind, x, _bring.Contains(kind));
                x += BringItemW + 4f;
            }
            bool bonusLife = _bring.Contains(ProfileConstants.ExtraLife) && p.Bonuses[ProfileConstants.ExtraLife] > 0;
            string note = p.Lives > 0 ? (bonusLife ? "One reserve life and one bonus life come with you." : "One reserve life comes with you.")
                : bonusLife ? "No life in reserve, but the bonus life comes with you." : "No life in reserve: the run starts without one.";
            Txt(sheet, note, 11.5f, Ui.Font, Pal.Ink, TextAnchor.MiddleLeft, 12f, 65f, 366f, 18f);
        }

        private const float BringItemW = 118f;
        private const float BringIconSize = 22f;

        /// <summary>Case à cocher du proto (.bring-item) : case, icône de 22 px, nom et quantité ; l'état tient dans le remplissage de la case, pas dans la couleur seule.</summary>
        private void BringItem(Transform sheet, string kind, float x, bool on)
        {
            var item = Box(sheet, "bring:" + kind, x, 19f, BringItemW, 40f);
            var hit = item.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            var button = item.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            button.onClick.AddListener(() => { if (!_bring.Remove(kind)) _bring.Add(kind); Render(); });
            var check = Fill(item, "Check", 0f, 12f, 16f, 16f, Cream);
            Ink(check.gameObject, 1.6f, 0f);
            if (on) Fill(check, "Mark", 3f, 3f, 10f, 10f, Pal.Ink);
            var icon = Box(item, "Icon", 22f, 9f, BringIconSize, BringIconSize);
            var img = icon.gameObject.AddComponent<Image>();
            img.sprite = Art.Icon(BonusIcon(kind));
            img.preserveAspect = true;
            img.raycastTarget = false;
            if (kind == ProfileConstants.ExtraLife)
            {
                var badge = Fill(item, "Plus", 36f, 21f, 14f, 14f, Pal.Ink);
                Txt(badge, "+", 11f, Zine.Marker, Cream, TextAnchor.MiddleCenter, 0f, 0f, 14f, 14f);
            }
            var label = Txt(item, $"{BonusName(kind)} ×{_profile.Bonuses[kind]}", 10.5f, Ui.Font, Pal.Ink, TextAnchor.MiddleLeft, 52f, 0f, 64f, 40f);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        /// <summary>Page du titre plus haute que l'écran (814 px CSS) : le contenu défile sous le bandeau.</summary>
        private RectTransform MenuScroller(Transform parent)
        {
            var view = Ui.Node(parent, "MenuView");
            Ui.Stretch(view);
            view.gameObject.AddComponent<RectMask2D>();
            var content = Ui.Node(view, "Menu");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = new Vector2(0f, (PageHeight - TopPx) * K * PageScale);
            content.anchoredPosition = Vector2.zero;
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = view;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 60f;
            var back = view.gameObject.AddComponent<Image>();
            back.color = new Color(0f, 0f, 0f, 0f);
            var page = Ui.Node(content, "Page");
            page.anchorMin = page.anchorMax = page.pivot = new Vector2(0f, 1f);
            page.sizeDelta = new Vector2(PageCssWidth * K, (PageHeight - TopPx) * K);
            page.anchoredPosition = Vector2.zero;
            page.localScale = new Vector3(PageScale, PageScale, 1f);
            return page;
        }

        private Button MenuButton(Transform root, string name, string text, float x, float y, float w, float h, float px, bool primary, System.Action click)
        {
            var b = Ui.Button(root, name, text, click, primary, 20, h * K);
            var rt = (RectTransform)b.transform;
            rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w * K, h * K);
            rt.anchoredPosition = new Vector2((x + w / 2f) * K, -(y + h / 2f) * K);
            var t = b.GetComponentInChildren<Text>();
            t.font = Ui.Font;
            t.fontStyle = FontStyle.Normal;
            t.fontSize = Mathf.RoundToInt(px * K);
            t.text = text;
            t.color = primary ? Color.white : Pal.Ink;
            return b;
        }

        /// <summary>Mots découpés, un par tuile, qui passent à la ligne : la bulle du proto.</summary>
        private void Words(Transform parent, string text, float px, float lineH, float x0, float maxW)
        {
            float x = x0, y = 10f;
            int n = 0;
            foreach (string word in text.Split(' '))
            {
                float w = word.Length * px * 0.56f + 8f;
                if (x + w > x0 + maxW) { x = x0; y += lineH + 6f; }
                var fill = n % 2 == 0 ? Cream : Pal.Ink;
                var tile = Fill(parent, "Word", x, y, w, lineH + 3f, fill, new[] { -1.5f, 1.2f, 0.8f, -1f }[n % 4]);
                Txt(tile, word, px, Ui.Font, n % 2 == 0 ? Pal.Ink : Cream, TextAnchor.MiddleCenter, 0f, 0f, w, lineH + 3f);
                x += w + 5f;
                n++;
            }
        }

        private void BuildPosters(Transform root, string id)
        {
            int n = ComingSoon.Posters.Count;
            if (!_columnReady)
            {
                _columnReady = true;
                _column.Target = ChampionIndex(id);
                _column.Goal = _column.Target * PosterColumn.FaceAngle;
            }
            var stage = Box(root, "Column", 30f, ColumnY - TopPx, 390f, PosterColumn.FaceH);
            var hit = stage.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            _posters = stage.gameObject.AddComponent<PosterColumn>();
            var faces = new ColumnFace[n];
            for (int i = 0; i < n; i++) faces[i] = BuildFace(stage, ComingSoon.Posters[i]);
            var flash = Ui.Node(stage, "Flash");
            flash.anchorMin = flash.anchorMax = new Vector2(0.5f, 0.5f);
            flash.sizeDelta = new Vector2(310f * K, 310f * K);
            flash.anchoredPosition = Vector2.zero;
            var ink = FlashImage(flash, "Ink", FlashSprite(true), Pal.Ink, 1.08f);
            var white = FlashImage(flash, "White", FlashSprite(false), Color.white, 0.8f);
            _posters.Init(_column, faces, flash, ink, white, K, OnColumnMove, OnColumnArrive, id2 => SelectSfx.Tear(), SelectSfx.Paper);
        }

        private static Image FlashImage(RectTransform parent, string name, Sprite sprite, Color color, float scale)
        {
            var rt = Ui.Node(parent, name);
            Ui.Stretch(rt);
            rt.localScale = new Vector3(scale, scale, 1f);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = new Color(color.r, color.g, color.b, 0f);
            img.raycastTarget = false;
            return img;
        }

        private static Sprite _flashDots, _flashSoft;

        /// <summary>Éclat en trame de demi-teinte : des points qui rétrécissent du centre vers le bord.</summary>
        private static Sprite FlashSprite(bool dots)
        {
            if (dots && _flashDots != null) return _flashDots;
            if (!dots && _flashSoft != null) return _flashSoft;
            const int Size = 128, Cell = 5;
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float r = Mathf.Sqrt((x - Size / 2f) * (x - Size / 2f) + (y - Size / 2f) * (y - Size / 2f)) / (Size / 2f);
                    float fall = Mathf.Clamp01(1f - r);
                    float cx = (x / Cell + 0.5f) * Cell, cy = (y / Cell + 0.5f) * Cell;
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    byte a = dots ? (d < Cell * 0.72f * Mathf.Sqrt(fall) ? (byte)255 : (byte)0) : (byte)(255f * fall * fall);
                    px[y * Size + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px);
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
            if (dots) _flashDots = sprite; else _flashSoft = sprite;
            return sprite;
        }

        private ColumnFace BuildFace(Transform stage, string id)
        {
            const float W = PosterColumn.FaceW, H = PosterColumn.FaceH, F = W / 127f;
            var face = new ColumnFace { Id = id };
            var slot = Ui.Node(stage, "Face:" + id);
            slot.anchorMin = slot.anchorMax = new Vector2(0.5f, 0.5f);
            slot.sizeDelta = new Vector2(W * K, H * K);
            face.Slot = slot;
            Fill(slot, "Border", -1.5f * F, -1.5f * F, W + 3f * F, H + 3f * F, Pal.Ink);
            var flyer = Box(slot, "Flyer", 0f, 0f, W, H);
            var worn = ProfileRules.EquippedOf(_profile, id);
            // La pose portée n'est pas celle imprimée sur l'affiche portée : l'affiche est recomposée, décor puis pose au même cadre (proto : flyerArt).
            bool composed = worn.Pose != worn.Backdrop;
            var flyerImg = flyer.gameObject.AddComponent<Image>();
            flyerImg.sprite = composed ? Art.Backdrop(id, worn.Backdrop) ?? Art.Flyer(id) : Art.Flyer(id, worn.Backdrop);
            flyerImg.color = Color.white;
            flyerImg.raycastTarget = false;
            var flyerPose = composed ? Art.Pose(id, worn.Pose) : null;
            if (flyerPose != null)
            {
                var poseImg = Box(flyer, "FlyerPose", 0f, 0f, W, H).gameObject.AddComponent<Image>();
                poseImg.sprite = flyerPose;
                poseImg.raycastTarget = false;
            }
            var nameBand = Fill(flyer, "FlyerName", 0f, H - 22f * F, W, 22f * F, Pal.Ink);
            Txt(nameBand, Faces[id].Genre.ToUpperInvariant(), 13f * F, Zine.Marker, Cream, TextAnchor.MiddleCenter, 0f, 0f, W, 22f * F);
            face.FlyerName = nameBand.gameObject;
            // Tampon de l'affiche : sur le calque de l'affiche, sous la découpe (.pc-flyer-tag du proto), donc jamais sur le champion.
            var live = Fill(flyer, "Live", 6f * F, 6f * F, 68f * F, 11f * F, Cream, -3f);
            Txt(live, "LIVE / NO PERMIT", 6.35f * F, Ui.Font, Pal.Ink, TextAnchor.MiddleCenter, 0f, 0f, 68f * F, 11f * F);
            face.Left = Half(slot, id, false);
            face.Right = Half(slot, id, true);
            // Découpe : 112 % de la hauteur de l'affiche, calée en bas et centrée, elle dépasse en haut (.pc-cutout du proto).
            // Une pose sans découpe en pied garde le cadre de l'affiche : elle sort de l'affiche sur place (.pc-cutout.is-pose du proto).
            var ownStage = Art.Stage(id, worn.Pose);
            var framePose = ownStage == null ? Art.Pose(id, worn.Pose) : null;
            var cut = framePose != null
                ? Box(slot, "Cutout", 0f, 0f, W, H)
                : Box(slot, "Cutout", -0.1f * W, -0.12f * H, 1.2f * W, 1.12f * H);
            face.Cutout = cut.gameObject.AddComponent<Image>();
            face.Cutout.sprite = framePose ?? Art.Champion(id, worn.Pose);
            face.Cutout.preserveAspect = framePose == null;
            face.Cutout.raycastTarget = false;
            if (ComingSoon.Has(id))
            {
                face.Cutout.color = SoonTint;
                SoonBand(slot, F);
            }
            else if (!ProfileRules.IsUnlocked(_profile, id))
            {
                face.Cutout.color = new Color(0.22f, 0.22f, 0.24f, 1f);
                var lockBand = Fill(slot, "Locked", 14f * F, 6f * F, W - 28f * F, 22f * F, Pal.Ink, -2f);
                Txt(lockBand, "LOCKED", 14f * F, Zine.Marker, Cream, TextAnchor.MiddleCenter, 0f, 0f, W - 28f * F, 22f * F);
            }
            var tagRoot = Box(slot, "Tag", 0f, 0f, W, H);
            face.Tag = tagRoot.gameObject.AddComponent<CanvasGroup>();
            face.Tag.alpha = 0f;
            face.Tag.blocksRaycasts = false;
            var tag = Fill(tagRoot, "NameTag", 2.5f * F, 148f * F, 92f * F, 33f * F, Pal.AccentOf(id), -2f);
            Txt(tag, ComingSoon.NameOf(id).ToUpperInvariant(), 26f * F, Zine.Marker, id == "knell" ? Cream : Pal.Ink, TextAnchor.MiddleCenter, 0f, 0f, 92f * F, 33f * F);
            return face;
        }

        /// <summary>
        /// Moitié de l'affiche de la ville : le papier est le polygone dentelé lui-même (aucun masque de pochoir, qui laissait
        /// un bord carré sur certains appareils) ; le texte est rogné par un rectangle à la hauteur de la déchirure.
        /// </summary>
        private RectTransform Half(Transform slot, string id, bool right)
        {
            const float W = PosterColumn.FaceW, H = PosterColumn.FaceH, SeamX = 0.46f, F = W / 127f;
            var half = Ui.Node(slot, right ? "Right" : "Left");
            half.anchorMin = half.anchorMax = new Vector2(0.5f, 0.5f);
            half.sizeDelta = new Vector2(W * K, H * K);
            half.anchoredPosition = Vector2.zero;
            var shape = half.gameObject.AddComponent<TearGraphic>();
            shape.Right = right;
            shape.color = new Color32(0xB8, 0xB4, 0xAA, 255);
            shape.raycastTarget = false;
            var content = Ui.Node(half, "Content");
            Ui.Stretch(content);
            var clip = content.gameObject.AddComponent<RectMask2D>();
            clip.padding = right ? new Vector4(SeamX * W * K, 0f, 0f, 0f) : new Vector4(0f, 0f, (1f - SeamX) * W * K, 0f);
            var info = Faces[id];
            Txt(content, "OFFICE OF QUIET / " + info.Notice, 5f * F, Ui.Font, Pal.Ink, TextAnchor.MiddleCenter, 3f * F, 7f * F, W - 6f * F, 10f * F);
            Fill(content, "Rule", 5f * F, 19f * F, W - 10f * F, 1.5f * F, Pal.Ink);
            var slogan = Txt(content, (info.Lines[0] + " " + info.Lines[1]).ToUpperInvariant(), 14f * F, Ui.Display, Pal.Ink, TextAnchor.UpperLeft, 8f * F, 40f * F, W - 14f * F, 100f * F);
            slogan.horizontalOverflow = HorizontalWrapMode.Wrap;
            Txt(content, "NOISE IS A CRIME. REPORT IT.", 5f * F, Ui.Font, Pal.Ink, TextAnchor.MiddleCenter, 3f * F, H - 20f * F, W - 6f * F, 10f * F);
            return half;
        }
    }
}
