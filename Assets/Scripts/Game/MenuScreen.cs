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
            public string Bubble;
            public string Mechanic;
        }

        private static readonly System.Collections.Generic.Dictionary<string, Face> Faces = new System.Collections.Generic.Dictionary<string, Face>
        {
            ["rasp"] = new Face { Notice = "NOTICE 41-B", Lines = new[] { "QUIET IS SAFETY", "REPORT ALL FEEDBACK" }, Bubble = "Who keeps gluing these up? Get a hobby.", Mechanic = "Quiet cards build Feedback, Go Loud releases it on every enemy." },
            ["keena"] = new Face { Notice = "NOTICE 48-B", Lines = new[] { "CURFEW 21:00", "NO SINGING IN THE STREET" }, Bubble = "Another poster telling us to keep quiet. Bless them.", Mechanic = "Discard or Burn a card to set off its Requiem and grow the Choir." },
            ["lathe"] = new Face { Notice = "NOTICE 55-B", Lines = new[] { "PRODUCTIVITY IS FREEDOM", "SHIFT NEVER ENDS" }, Bubble = "Same poster as yesterday. Same lie.", Mechanic = "Cards loop and replay themselves like an engine, each replay adds a strike." },
            ["bodge"] = new Face { Notice = "NOTICE 62-B", Lines = new[] { "REPAIR, DO NOT BUILD", "APPROVED PARTS ONLY" }, Bubble = "Repair, don't build? I do both. Usually at the same time.", Mechanic = "Cheap cards: a small deck you break and rebuild during the run." },
            ["rally"] = new Face { Notice = "NOTICE 69-B", Lines = new[] { "CROWDS ARE A RISK", "DISPERSE NOW" }, Bubble = "Crowds are a risk? To who?", Mechanic = "Play off the crowd and the pit." },
            ["mend"] = new Face { Notice = "NOTICE 76-B", Lines = new[] { "ONE CITY, ONE VOICE", "CLANS ARE ILLEGAL" }, Bubble = "Bet you I can get the whole wasteland singing the same song.", Mechanic = "Chain cards in order, then a breakdown hits for the length of the chain." },
        };

        private int ChampionIndex(string id)
        {
            for (int i = 0; i < GameText.Champions.Count; i++) if (GameText.Champions[i].Id == id) return i;
            return 0;
        }

        private void StepChampion(int delta)
        {
            int n = GameText.Champions.Count;
            _champion = GameText.Champions[(ChampionIndex(_champion) + delta + n) % n].Id;
            Render();
        }

        private void BuildMenu()
        {
            var root = MenuScroller(_content);
            const float Y = 66f - TopPx;
            var sheet = Sheet(root, "Sheet", 14f, Y, 362f, PageHeight - 66f - 25f, Cream, 0f, true, false, 4f, 5);
            Ink(sheet.gameObject, 1.2f, 0f);
            Ui.Tape(sheet, new Vector2(0.5f, 1f), new Vector2(0f, -4f * K), 70f * K, 16f * K, 2f);
            var band = Sheet(root, "TitleBand", 20f, 97f - TopPx, 351f, 66f, Zine.Tape, -1f, true, true, 3f, 6);
            var title = Ui.Ransom(root, "Lullbreaker", Mathf.RoundToInt(35.2f * K), 309f * K, 3f);
            title.anchorMin = title.anchorMax = new Vector2(0f, 1f);
            title.pivot = new Vector2(0.5f, 0.5f);
            title.anchoredPosition = new Vector2(195f * K, -(129f - TopPx) * K);
            title.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            title.localRotation = Quaternion.Euler(0f, 0f, 1f);
            var lead = Txt(root, "Music is banned. Pick who plays anyway: three fights, one track.", 17.6f, Ui.Font, Pal.Ink, TextAnchor.UpperCenter, 30f, 170f - TopPx, 330f, 49f);
            lead.horizontalOverflow = HorizontalWrapMode.Wrap;
            bool saved = !string.IsNullOrEmpty(_store.Load());
            var helpButton = MenuButton(root, "help", "How to play", saved ? 30f : 136f, 233f - TopPx, 117f, 44f, 14.4f, false, () => { _view = View.Help; Render(); });
            if (saved) MenuButton(root, "continue", "Continue run", 160f, 233f - TopPx, 200f, 44f, 14.4f, true, ContinueRun);
            var info = GameText.Champions[ChampionIndex(_champion)];
            var face = Faces[info.Id];
            var panel = Fill(root, "Select", 30f, 277f - TopPx, 330f, 468f, Pal.Accent);
            Ink(panel.gameObject, 2.4f, 0f);
            BuildPosters(root, info.Id);
            helpButton.transform.SetAsLastSibling();
            var arrowL = MenuButton(root, "prev", "‹", 36f, 393f - TopPx, 44f, 44f, 30.4f, false, () => StepChampion(-1));
            var arrowR = MenuButton(root, "next", "›", 310f, 393f - TopPx, 44f, 44f, 30.4f, false, () => StepChampion(1));
            var bubble = Sheet(root, "Bubble", 36f, 552f - TopPx, 318f, 92f, Cream, 0f, false, false, 0f, 8);
            Ink(bubble.gameObject, 2.4f, 0f);
            Words(bubble, face.Bubble, 15.2f, 16f, 8f, 286f);
            var action = MenuButton(root, "start", "", 36f, 652f - TopPx, 318f, 77f, 16f, true, () => StartRun(_champion));
            var label = action.GetComponentInChildren<Text>();
            label.text = $"Play as {Cards.Champions[info.Id].Name}";
            label.fontSize = Mathf.RoundToInt(16f * K);
            label.alignment = TextAnchor.UpperCenter;
            var rt = label.rectTransform;
            rt.offsetMin = new Vector2(0f, 0f);
            rt.offsetMax = new Vector2(0f, -10f * K);
            var mech = Txt(action.transform, face.Mechanic, 12.8f, Ui.Font, Color.white, TextAnchor.UpperCenter, 17f, 36f, 285f, 32f);
            mech.horizontalOverflow = HorizontalWrapMode.Wrap;
            Txt(root, $"Runs {_store.Runs}   Wins {_store.Wins}", 11f, Ui.Font, Concrete, TextAnchor.MiddleCenter, 30f, 740f - TopPx, 330f, 16f);
        }

        private const float PageHeight = 814f;

        /// <summary>Page du titre plus haute que l'écran (814 px CSS) : le contenu défile sous le bandeau.</summary>
        private static RectTransform MenuScroller(Transform parent)
        {
            var view = Ui.Node(parent, "MenuView");
            Ui.Stretch(view);
            view.gameObject.AddComponent<RectMask2D>();
            var content = Ui.Node(view, "Menu");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = new Vector2(0f, (PageHeight - TopPx) * K);
            content.anchoredPosition = Vector2.zero;
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = view;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 60f;
            var back = view.gameObject.AddComponent<Image>();
            back.color = new Color(0f, 0f, 0f, 0f);
            return content;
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
            int n = GameText.Champions.Count;
            int i = ChampionIndex(id);
            Poster(root, GameText.Champions[(i + n - 1) % n].Id, 53f, 330f - TopPx, 63f, 180f, -2f, 11);
            Poster(root, GameText.Champions[(i + 1) % n].Id, 275f, 330f - TopPx, 63f, 180f, 2f, 12);
            var stage = Art.Champion(id);
            var pic = Box(root, "Cutout", 139f, 336f - TopPx, 112f, 169f);
            var img = pic.gameObject.AddComponent<Image>();
            img.sprite = stage;
            img.preserveAspect = true;
            img.raycastTarget = false;
            var live = Fill(root, "Live", 150f, 324f - TopPx, 90f, 14f, Cream);
            Txt(live, "LIVE / NO PERMIT", 7.5f, Ui.Font, Pal.Ink, TextAnchor.MiddleCenter, 0f, 0f, 90f, 14f);
            var tag = Fill(root, "NameTag", 134f, 475f - TopPx, 123f, 33f, Pal.Ink, -2f);
            Txt(tag, Cards.Champions[id].Name.ToUpperInvariant(), 26f, Zine.Marker, Pal.Accent, TextAnchor.MiddleCenter, 0f, 0f, 123f, 33f);
        }

        private void Poster(Transform root, string id, float x, float y, float w, float h, float rot, int seed)
        {
            var face = Faces[id];
            var paper = Sheet(root, "Poster:" + id, x, y, w, h, new Color32(0xB8, 0xB4, 0xAA, 255), rot, true, true, 2f, seed);
            Txt(paper, "OFFICE OF QUIET / " + face.Notice, 4.5f, Ui.Font, Pal.Ink, TextAnchor.MiddleCenter, 3f, 6f, w - 6f, 10f);
            Fill(paper, "Rule", 4f, 18f, w - 8f, 1.5f, Pal.Ink);
            var slogan = Txt(paper, face.Lines[0] + ".\n" + face.Lines[1], 11f, Ui.Display, Pal.Ink, TextAnchor.UpperLeft, 5f, 40f, w - 8f, 90f);
            slogan.horizontalOverflow = HorizontalWrapMode.Wrap;
            slogan.text = (face.Lines[0] + " " + face.Lines[1]).ToUpperInvariant();
            Txt(paper, "NOISE IS A CRIME. REPORT IT.", 4.5f, Ui.Font, Pal.Ink, TextAnchor.MiddleCenter, 3f, h - 18f, w - 6f, 10f);
        }
    }
}
