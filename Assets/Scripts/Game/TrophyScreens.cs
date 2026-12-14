using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Lullbreakers.Engine;

namespace Lullbreakers.Game
{
    /// <summary>
    /// Le mur des trophées : un carrousel d'affiches clouées de travers sur un mur de béton, un champion à la fois, ses cinq trophées scotchés dessus,
    /// les flyers Story, Challenge et Second challenge, et le tiroir d'équipement (proto : ui/trophyWall.js, trophyParts.js, trophyPreview.js).
    /// </summary>
    public sealed partial class GameApp
    {
        private const float PosterW = 640f;
        private const float PosterH = 955f;
        private const float StageH = 1100f;
        private const float PosterLift = 45f;
        private const float TrophyAreaShare = 0.56f;
        private const float PosterBorder = 11f;
        private const float NeighbourScale = 0.9f;
        private const float ArrowW = 136f;
        private const float ArrowH = 126f;
        private const float WallDotSize = 74f;
        private const float ThumbW = 100f;
        private const float ThumbH = 150f;
        private const int TrophySlots = 5;
                private const string OverlayPreview = "preview";
        private const string ReasonChallengeFirst = "Beat the challenge first";
        private const string ReasonStoryFirst = "Finish the story first";
        private const string ReasonRunFirst = "Win a run first";
        private const string NoAttempt = "No attempt";
        private static readonly string[] Variants = { Equipment.Default, Equipment.Alt, Equipment.Alt2 };

        /// <summary>Inclinaison de chaque affiche en degrés (trophyNav.js, TILTS), dans l'ordre des champions.</summary>
        private static readonly float[] Tilts = { -2.2f, 1.6f, -1.2f, 2.6f, -2.8f, 1.3f, -1.8f, 2.1f, -2.5f, 1.5f };

        private static readonly Color Dim = new Color(0.3f, 0.3f, 0.32f, 1f);
        private static readonly Color WallTint = new Color(0.42f, 0.42f, 0.42f, 1f);
        private static readonly Color SheetPaper = new Color32(0xD8, 0xD4, 0xC8, 255);
        private static readonly Color PoseTile = new Color32(0x26, 0x26, 0x2A, 255);
        private static readonly Color Shadow75 = new Color(0f, 0f, 0f, 0.75f);

        private string _previewSlot;
        private string _previewValue;
        private string _trophy;
        private int _trophyEnter;
        private bool _trophyDrawer;
        private float _trophyScroll;

        private static Color OnAccentOf(string id)
        {
            var c = Pal.AccentOf(id);
            return 0.299f * c.r + 0.587f * c.g + 0.114f * c.b > 0.4f ? Pal.Ink : Color.white;
        }

        private static float TiltOf(string id)
        {
            for (int i = 0; i < GameText.Champions.Count; i++)
                if (GameText.Champions[i].Id == id) return Tilts[i % Tilts.Length];
            return 0f;
        }

        /// <summary>Trophées gagnés sur cinq : l'affiche alternative et la carte d'histoire (histoire), le dos de cartes (défi), le fond et la pose du second défi.</summary>
        private static int WonCount(Profile p, string id) =>
            (ProfileRules.OwnsPoster(p, id) ? 2 : 0) + (ProfileRules.OwnsBack(p, id) ? 1 : 0) + (ProfileRules.OwnsPoster2(p, id) ? 2 : 0);

        private static void Accent(Button b, string id) => ((Graphic)b.targetGraphic).color = Pal.AccentOf(id);

        /// <summary>Le décor d'une affiche avec sa pose détourée par-dessus, au même cadre ; avec `border`, un cadre d'encre et une ombre portée autour.</summary>
        private static RectTransform PosterStack(Transform parent, Sprite backdrop, Sprite pose, float w, float h, Color tint, string name, string poseName = "PosterStage", float border = 0f)
        {
            var root = Ui.Node(parent, name);
            Ui.Size(root, w, h);
            Transform layers = root;
            if (border > 0f)
            {
                var frame = root.gameObject.AddComponent<Image>();
                frame.color = Pal.Ink;
                frame.raycastTarget = false;
                var drop = root.gameObject.AddComponent<Shadow>();
                drop.effectColor = Shadow75;
                drop.effectDistance = new Vector2(0f, -32f);
                var inner = Ui.Node(root, "Inner");
                Ui.Stretch(inner);
                inner.offsetMin = new Vector2(border, border);
                inner.offsetMax = new Vector2(-border, -border);
                layers = inner;
            }
            foreach (var layer in new[] { (backdrop, name + "Backdrop"), (pose, poseName) })
            {
                var pic = Ui.Picture(layers, layer.Item1, w, h, layer.Item2);
                pic.preserveAspect = false;
                pic.color = tint;
                Ui.Stretch((RectTransform)pic.transform);
            }
            return root;
        }

        private string StartTrophy() =>
            _trophy != null && Cards.Champions.ContainsKey(_trophy) ? _trophy : Cards.Champions.ContainsKey(_champion ?? "") ? _champion : "rasp";

        /// <summary>Montre le champion `step` rangs plus loin (en boucle) ; l'affiche arrive du côté d'où l'on vient.</summary>
        private void StepTrophy(int step)
        {
            var ids = GameText.Champions;
            int at = ids.ToList().FindIndex(c => c.Id == StartTrophy());
            JumpTrophy(ids[((at + step) % ids.Count + ids.Count) % ids.Count].Id, step);
        }

        private void JumpTrophy(string id, int step)
        {
            _trophy = id;
            _trophyEnter = step;
            _confirm = null;
            _note = null;
            Render();
        }

        private void ToggleDrawer()
        {
            _trophyDrawer = !_trophyDrawer;
            Render();
        }

        private void BuildTrophies()
        {
            string id = StartTrophy();
            _trophy = id;
            int enter = _trophyEnter;
            _trophyEnter = 0;
            var p = _profile;
            bool open = ProfileRules.IsUnlocked(p, id);
            var room = Ui.Column(_content, "TrophyRoom", 10, 0);
            Ui.Stretch(room);
            Ui.Cover(room, Art.Planque("trophy_wall"), WallTint);
            TrophyTop(room);
            var page = Ui.Scroll(room, "Page", true, 14);
            var scroll = page.GetComponentInParent<ScrollRect>();
            Ui.Size(scroll, flexH: 1f);
            var memory = scroll.gameObject.AddComponent<ScrollMemory>();
            memory.Scroll = scroll;
            memory.Saved = _trophyScroll;
            memory.Remember = y => _trophyScroll = y;
            TrophyStageView(page, p, id, open, enter);
            TrophyDots(page, id);
            var flyers = Ui.Column(page, "Flyers", 16, 24);
            Story(flyers, p, id);
            Challenge(flyers, p, id);
            Challenge2(flyers, p, id);
            if (open) Drawer(page, p, id);
            if (_note != null) NoteBar(page);
        }

        private void NoteBar(Transform parent)
        {
            var bar = Ui.Panel(parent, "Note", Pal.Ink, null, 0f, 12);
            Ui.Label(bar, _note, Ui.Small, Pal.Paper, TextAnchor.MiddleCenter);
        }

        private void TrophyTop(Transform room)
        {
            var top = Ui.Row(room, "Top", 14, 18);
            Ui.Size(top, h: 150f);
            top.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            var back = Ui.Button(top, "hub", "Back to the hideout", ToHub, size: Ui.Small, height: 110f);
            Ui.Size(back, w: 0f, flexW: 1f);
            Ui.Ransom(top, "Trophies", 46, 460f);
        }

        // ---- la scène : voisines, affiche, flèches ----------------------------------

        private void TrophyStageView(Transform page, Profile p, string id, bool open, int enter)
        {
            var stage = Ui.Node(page, "Stage");
            Ui.Size(stage, h: StageH);
            var view = stage.gameObject.AddComponent<TrophyStage>();
            view.Step = StepTrophy;
            view.Active = () => _overlayKind == null;
            var hit = stage.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var ids = GameText.Champions;
            int at = ids.ToList().FindIndex(c => c.Id == id);
            string before = ids[(at + ids.Count - 1) % ids.Count].Id, after = ids[(at + 1) % ids.Count].Id;
            float reach = Mathf.Max(PosterW, 540f - PosterW * 0.3f);
            Neighbour(stage, p, before, -1, reach);
            Neighbour(stage, p, after, 1, reach);
            var flip = MainPoster(stage, p, id, open, enter);
            StageArrow(stage, "previous", true, before);
            StageArrow(stage, "next", false, after);
            var caption = Ui.Node(stage, "BackNameBox");
            caption.anchorMin = caption.anchorMax = new Vector2(0.5f, 0f);
            caption.pivot = new Vector2(0.5f, 0f);
            caption.anchoredPosition = new Vector2(0f, 14f);
            var box = caption.gameObject.AddComponent<Image>();
            box.color = Pal.Ink;
            box.raycastTarget = false;
            var fit = caption.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var line = caption.gameObject.AddComponent<HorizontalLayoutGroup>();
            line.padding = new RectOffset(18, 18, 8, 8);
            line.childControlWidth = line.childControlHeight = true;
            flip.Caption = Ui.Label(caption, "", Ui.Small, Pal.Paper, TextAnchor.MiddleCenter, FontStyle.Bold);
            flip.Caption.horizontalOverflow = HorizontalWrapMode.Overflow;
            flip.Caption.name = "BackName";
            flip.CaptionBox = caption.gameObject;
            flip.Hide();
        }

        /// <summary>L'affiche voisine : décor et pose assombris, bord intérieur déchiré, un appui montre ce champion.</summary>
        private void Neighbour(Transform stage, Profile p, string id, int side, float reach)
        {
            var slot = Ui.Node(stage, "neighbour-" + (side < 0 ? "previous" : "next"));
            slot.anchorMin = slot.anchorMax = slot.pivot = new Vector2(0.5f, 0.5f);
            slot.sizeDelta = new Vector2(PosterW, PosterH);
            slot.anchoredPosition = new Vector2(side * reach, PosterLift);
            slot.localScale = Vector3.one * NeighbourScale;
            slot.localRotation = Quaternion.Euler(0f, 0f, -TiltOf(id));
            var clip = slot.gameObject.AddComponent<TornEdgeGraphic>();
            clip.TornOnLeft = side > 0;
            clip.raycastTarget = true;
            slot.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var tint = new Color(0.6f, 0.6f, 0.6f, 1f);
            var art = PosterStack(slot, Art.Backdrop(p, id), Art.Pose(p, id), PosterW, PosterH, tint, "Neighbour", "NeighbourPose", 8f);
            Ui.Stretch(art);
            art.GetComponent<Shadow>().enabled = false;
            var button = slot.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            int step = side;
            button.onClick.AddListener(() => StepTrophy(step));
        }

        private PosterFlip MainPoster(Transform stage, Profile p, string id, bool open, int enter)
        {
            var slot = Ui.Node(stage, "PosterSlot");
            slot.anchorMin = slot.anchorMax = slot.pivot = new Vector2(0.5f, 0.5f);
            slot.sizeDelta = new Vector2(PosterW, PosterH);
            slot.anchoredPosition = new Vector2(0f, PosterLift);
            slot.localRotation = Quaternion.Euler(0f, 0f, -TiltOf(id));
            if (enter != 0 && !Motion.Reduced) slot.gameObject.AddComponent<PosterSlideIn>().Begin(enter, PosterW);
            var poster = Ui.Node(slot, "Poster");
            Ui.Stretch(poster);
            var tint = open ? Color.white : Dim;
            var front = PosterStack(poster, Art.Backdrop(p, id), Art.Pose(p, id), PosterW, PosterH, tint, "PosterFront", "PosterStage", PosterBorder);
            Ui.Stretch(front);
            PosterPlate(front, p, id);
            if (!open) LockedMarks(front, p, id);
            Trophies(front, p, id);
            var back = Ui.Node(poster, "PosterBack");
            Ui.Stretch(back);
            var worn = ProfileRules.EquippedOf(p, id).Back;
            var art = Art.Back(worn);
            var frame = back.gameObject.AddComponent<Image>();
            frame.color = Pal.Ink;
            back.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0f, -32f);
            back.GetComponent<Shadow>().effectColor = Shadow75;
            var face = Ui.Picture(back, art ?? Art.DarkStripes(), PosterW, PosterH, "PosterBackArt");
            if (art == null) face.type = Image.Type.Tiled;
            Ui.Stretch((RectTransform)face.transform);
            ((RectTransform)face.transform).offsetMin = new Vector2(PosterBorder, PosterBorder);
            ((RectTransform)face.transform).offsetMax = new Vector2(-PosterBorder, -PosterBorder);
            face.preserveAspect = false;
            var button = poster.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            frame.raycastTarget = true;
            var flip = poster.gameObject.AddComponent<PosterFlip>();
            flip.Setup(front.gameObject, back.gameObject, worn == Equipment.Default ? "Default" : Cards.Champions[worn].Name);
            button.onClick.AddListener(flip.Toggle);
            PosterTape(slot, 0.08f, 32f);
            PosterTape(slot, 0.92f, -28f);
            return flip;
        }

        private static void PosterTape(RectTransform slot, float x, float angle) =>
            Ui.Tape(slot, new Vector2(x, 1f), new Vector2(0f, 4f), PosterW * 0.26f, 54f, angle);

        /// <summary>Plaque du nom, déchirée en haut et en bas, une barre d'accent à gauche, le décompte à côté du nom.</summary>
        private static void PosterPlate(RectTransform front, Profile p, string id)
        {
            var plate = Ui.Row(front, "Plate", 18, 16);
            var paper = plate.gameObject.AddComponent<PaperGraphic>();
            paper.color = Pal.Ink;
            paper.raycastTarget = false;
            paper.Configure(true, true, 6f, 20f, 7);
            plate.anchorMin = new Vector2(0f, 1f);
            plate.anchorMax = new Vector2(1f, 1f);
            plate.pivot = new Vector2(0.5f, 1f);
            plate.offsetMin = new Vector2(-PosterW * 0.05f, -PosterH * 0.04f - 120f);
            plate.offsetMax = new Vector2(-PosterW * 0.12f, -PosterH * 0.04f);
            plate.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            Ui.Block(plate, "AccentBar", Pal.AccentOf(id), 26f, 96f);
            var name = Ui.Label(plate, Cards.Champions[id].Name, 56, Pal.Paper, TextAnchor.MiddleLeft, FontStyle.Bold);
            name.horizontalOverflow = HorizontalWrapMode.Overflow;
            var count = Ui.Label(plate, $"{WonCount(p, id)}/{TrophySlots}", 40, Pal.Paper, TextAnchor.LowerLeft, FontStyle.Bold);
            count.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        /// <summary>Champion pas encore à toi : bandeau LOCKED en travers et, dessous, ce qu'il faut faire.</summary>
        private static void LockedMarks(RectTransform front, Profile p, string id)
        {
            var ribbon = Ui.Node(front, "Ribbon");
            ribbon.gameObject.AddComponent<Image>().color = Pal.Ink;
            ribbon.anchorMin = new Vector2(-0.08f, 0.58f);
            ribbon.anchorMax = new Vector2(1.08f, 0.58f);
            ribbon.pivot = new Vector2(0.5f, 1f);
            ribbon.sizeDelta = new Vector2(0f, 96f);
            ribbon.localRotation = Quaternion.Euler(0f, 0f, 10f);
            var word = Ui.Label(ribbon, "LOCKED", 70, Pal.Paper, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Stretch(word.rectTransform);
            var line = Ui.Node(front, "LockedLine");
            line.gameObject.AddComponent<Image>().color = Pal.Ink;
            line.anchorMin = new Vector2(0.06f, 0.46f);
            line.anchorMax = new Vector2(0.94f, 0.46f);
            line.pivot = new Vector2(0.5f, 1f);
            line.sizeDelta = new Vector2(0f, 96f);
            var why = Ui.Label(line, $"Unlock {Cards.Champions[id].Name} first", Ui.Small, Pal.Paper, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Stretch(why.rectTransform);
        }

        // ---- les cinq trophées scotchés sur l'affiche ---------------------------------

        private const float TrophyWidth = 0.21f;

        private sealed class TrophySlot
        {
            public string Key, How;
            public float Left, Bottom, Width, Aspect, Tilt;
            public bool FromRight, Earned;
            public Sprite Art;
        }

        private static void Trophies(RectTransform front, Profile p, string id)
        {
            var area = Ui.Node(front, "Trophies");
            area.anchorMin = new Vector2(0f, 0f);
            area.anchorMax = new Vector2(1f, 0f);
            area.pivot = new Vector2(0.5f, 0f);
            area.offsetMin = new Vector2(0f, PosterH * 0.02f);
            area.offsetMax = new Vector2(0f, PosterH * 0.02f + PosterH * TrophyAreaShare);
            float areaH = PosterH * TrophyAreaShare;
            bool story = ProfileRules.OwnsPoster(p, id), second = ProfileRules.OwnsPoster2(p, id);
            var slots = new[]
            {
                new TrophySlot { Key = "poster", How = "Win the story", Left = -0.07f, Bottom = 0.40f, Width = TrophyWidth, Aspect = 1.5f, Tilt = -5f, Earned = story, Art = Art.AltFlyer(id) ?? Art.Flyer(id) },
                new TrophySlot { Key = "backdrop2", How = "Beat the second challenge", Left = -0.05f, Bottom = 0f, Width = TrophyWidth, Aspect = 1.5f, Tilt = -3f, Earned = second, Art = Art.Backdrop(id, Equipment.Alt2) ?? Art.Backdrop(id, Equipment.Default) },
                new TrophySlot { Key = "story", How = "Win the story", Left = -0.07f, FromRight = true, Bottom = 0.73f, Width = TrophyWidth, Aspect = 1f, Tilt = 4f, Earned = story, Art = Art.StoryCard(id) },
                new TrophySlot { Key = "back", How = "Beat the challenge", Left = -0.05f, FromRight = true, Bottom = 0.39f, Width = TrophyWidth - 0.02f, Aspect = 1.5f, Tilt = 2f, Earned = ProfileRules.OwnsBack(p, id), Art = Art.Back(id) ?? Art.DarkStripes() },
                new TrophySlot { Key = "pose2", How = "Beat the second challenge", Left = -0.05f, FromRight = true, Bottom = 0f, Width = TrophyWidth, Aspect = 1.5f, Tilt = 3f, Earned = second, Art = Art.Pose(id, Equipment.Alt2) ?? Art.Pose(id, Equipment.Default) },
            };
            foreach (var slot in slots) Trophy(area, slot, areaH);
        }

        private static void Trophy(RectTransform area, TrophySlot slot, float areaH)
        {
            float w = PosterW * slot.Width, h = slot.Aspect == 1f ? w : w * slot.Aspect;
            float x = slot.FromRight ? PosterW * (1f - slot.Left) - w / 2f : PosterW * slot.Left + w / 2f;
            var node = Ui.Node(area, "trophy:" + slot.Key + (slot.Earned ? ":earned" : ":missing"));
            node.anchorMin = node.anchorMax = new Vector2(0f, 0f);
            node.pivot = new Vector2(0.5f, 0.5f);
            node.sizeDelta = new Vector2(w, h);
            node.anchoredPosition = new Vector2(x, slot.Bottom * areaH + h / 2f);
            node.localRotation = Quaternion.Euler(0f, 0f, -slot.Tilt);
            if (!slot.Earned) { TornTape(node, slot.How); return; }
            var frame = node.gameObject.AddComponent<Image>();
            frame.color = slot.Key == "back" ? Pal.Ink : Pal.Paper;
            frame.raycastTarget = false;
            var drop = node.gameObject.AddComponent<Shadow>();
            drop.effectColor = Shadow75;
            drop.effectDistance = new Vector2(0f, -14f);
            var art = Ui.Picture(node, slot.Art, w, h, "Art");
            art.preserveAspect = false;
            Ui.Stretch((RectTransform)art.transform);
            ((RectTransform)art.transform).offsetMin = new Vector2(8f, 8f);
            ((RectTransform)art.transform).offsetMax = new Vector2(-8f, -8f);
            if (slot.Key == "back") { Staples(node); return; }
            Ui.Tape(node, new Vector2(0.1f, 1f), new Vector2(0f, -4f), w * 0.46f, 42f, 34f);
            Ui.Tape(node, new Vector2(0.9f, 0f), new Vector2(0f, 4f), w * 0.46f, 42f, 30f);
        }

        private static void Staples(RectTransform node)
        {
            foreach (float x in new[] { 0.3f, 0.7f })
            {
                var staple = Ui.Node(node, "Staple");
                staple.anchorMin = staple.anchorMax = new Vector2(x, 1f);
                staple.pivot = new Vector2(0.5f, 0.5f);
                staple.sizeDelta = new Vector2(PosterW * 0.07f, 14f);
                staple.anchoredPosition = new Vector2(0f, -20f);
                staple.localRotation = Quaternion.Euler(0f, 0f, x < 0.5f ? 4f : -5f);
                var img = staple.gameObject.AddComponent<Image>();
                img.color = new Color32(0xC8, 0xC8, 0xC8, 255);
                img.raycastTarget = false;
                staple.gameObject.AddComponent<Outline>().effectColor = Pal.Ink;
            }
        }

        /// <summary>Trophée pas gagné : le résidu collant d'un scotch arraché, avec une bande qui dit comment le gagner.</summary>
        private static void TornTape(RectTransform node, string how)
        {
            var residue = Ui.Paper(node, "Trace", new Color(0.05f, 0.05f, 0.05f, 0.55f), true, true, 8f, 5);
            Ui.Stretch(residue.rectTransform);
            var stripes = Ui.Paper(node, "Residue", new Color(Zine.Tape.r, Zine.Tape.g, Zine.Tape.b, 0.32f), true, true, 7f, 9);
            Ui.Stretch(stripes.rectTransform);
            stripes.rectTransform.offsetMin = new Vector2(14f, 18f);
            stripes.rectTransform.offsetMax = new Vector2(-14f, -18f);
            var band = Ui.Node(node, "How");
            band.anchorMin = new Vector2(0.06f, 0.5f);
            band.anchorMax = new Vector2(0.94f, 0.5f);
            band.pivot = new Vector2(0.5f, 0.5f);
            band.localRotation = Quaternion.Euler(0f, 0f, 3f);
            var fill = band.gameObject.AddComponent<Image>();
            fill.color = Zine.Tape;
            fill.raycastTarget = false;
            var fit = band.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var group = band.gameObject.AddComponent<VerticalLayoutGroup>();
            group.padding = new RectOffset(6, 6, 6, 6);
            group.childControlWidth = group.childControlHeight = true;
            group.childForceExpandWidth = true;
            Ui.Label(band, how.ToUpperInvariant(), 26, Pal.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        // ---- flèches et points ---------------------------------------------------------

        private void StageArrow(Transform stage, string name, bool left, string target)
        {
            var node = Ui.Node(stage, name);
            node.anchorMin = node.anchorMax = new Vector2(left ? 0f : 1f, 0f);
            node.pivot = new Vector2(left ? 0f : 1f, 0f);
            node.sizeDelta = new Vector2(ArrowW, ArrowH);
            node.anchoredPosition = new Vector2(left ? 14f : -14f, 12f);
            var bg = node.gameObject.AddComponent<PaperGraphic>();
            bg.color = Pal.Paper;
            Ui.Hard(node.gameObject, 3f, 6f);
            var b = node.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            int step = left ? -1 : 1;
            b.onClick.AddListener(() => StepTrophy(step));
            var glyph = Ui.Node(node, "Glyph");
            glyph.anchorMin = glyph.anchorMax = glyph.pivot = new Vector2(0.5f, 0.5f);
            glyph.sizeDelta = new Vector2(40f, 52f);
            var arrow = glyph.gameObject.AddComponent<ArrowGraphic>();
            arrow.PointsLeft = left;
            arrow.color = Pal.Ink;
            arrow.raycastTarget = false;
        }

        private void TrophyDots(Transform page, string id)
        {
            var row = Ui.Row(page, "Dots", 8, 0);
            Ui.Size(row, h: WallDotSize + 24f);
            row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            foreach (var info in GameText.Champions)
            {
                bool active = info.Id == id;
                string target = info.Id;
                var dot = Ui.Node(row, "dot:" + target);
                Ui.Size(dot, WallDotSize, WallDotSize, 0f, 0f);
                var bg = dot.gameObject.AddComponent<PaperGraphic>();
                bg.color = active ? Pal.Ink : Pal.Paper;
                Ui.Hard(dot.gameObject, 3f, 5f);
                var b = dot.gameObject.AddComponent<Button>();
                b.targetGraphic = bg;
                int from = GameText.Champions.ToList().FindIndex(c => c.Id == id), to = GameText.Champions.ToList().FindIndex(c => c.Id == target);
                b.onClick.AddListener(() => { if (target != _trophy) JumpTrophy(target, Math.Sign(to - from)); });
                if (active) dot.localScale = Vector3.one * 1.18f;
                var mark = Ui.Node(dot, "Mark");
                mark.anchorMin = mark.anchorMax = mark.pivot = new Vector2(0.5f, 0.5f);
                if (active)
                {
                    mark.sizeDelta = new Vector2(36f, 36f);
                    mark.localRotation = Quaternion.Euler(0f, 0f, 45f);
                    mark.gameObject.AddComponent<Image>().color = Pal.Paper;
                    var core = Ui.Node(mark, "Core");
                    Ui.Stretch(core);
                    core.offsetMin = new Vector2(5f, 5f);
                    core.offsetMax = new Vector2(-5f, -5f);
                    core.gameObject.AddComponent<Image>().color = Pal.AccentOf(id);
                }
                else
                {
                    mark.sizeDelta = new Vector2(21f, 21f);
                    mark.gameObject.AddComponent<Image>().color = Pal.Ink;
                    var hole = Ui.Node(mark, "Hole");
                    Ui.Stretch(hole);
                    hole.offsetMin = new Vector2(5f, 5f);
                    hole.offsetMax = new Vector2(-5f, -5f);
                    hole.gameObject.AddComponent<Image>().color = Pal.Paper;
                }
            }
        }

        // ---- les flyers -------------------------------------------------------------------

        private const int FlyerPad = 30;
        private const int FlyerTitleSize = 46;
        private const int FlyerBodySize = 34;
        private const int FlyerButtonSize = 38;
        private const float FlyerButtonH = 115f;
        private const float HalftonePitch = 14f;

        /// <summary>Feuille photocopiée, bords déchirés, légèrement de travers ; `tilt` en degrés CSS (sens horaire positif).</summary>
        private static RectTransform Flyer(Transform parent, string name, string id, string title, float tilt, int seed)
        {
            var sheet = Ui.Column(parent, name, 8, FlyerPad);
            var paper = sheet.gameObject.AddComponent<PaperGraphic>();
            paper.color = SheetPaper;
            paper.Configure(true, true, 7f, 24f, seed);
            sheet.localRotation = Quaternion.Euler(0f, 0f, -tilt);
            Ui.Size(sheet, w: 0f, flexW: 1f);
            Halftone(sheet);
            var head = Ui.Column(sheet, "Title", 0, 0);
            var bar = Ui.Node(head, "Underline");
            bar.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            bar.gameObject.AddComponent<Image>().color = Pal.AccentOf(id);
            bar.anchorMin = Vector2.zero;
            bar.anchorMax = new Vector2(1f, 0f);
            bar.pivot = new Vector2(0.5f, 0f);
            bar.sizeDelta = new Vector2(0f, 16f);
            bar.anchoredPosition = new Vector2(0f, 4f);
            Ui.Label(head, title, FlyerTitleSize, Pal.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            return sheet;
        }

        /// <summary>Trame de points photocopiée, sous le texte, à l'intérieur des bords déchirés (proto : radial-gradient de 5 px).</summary>
        private static void Halftone(RectTransform sheet)
        {
            var dots = Ui.Node(sheet, "Halftone");
            dots.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Ui.Stretch(dots);
            dots.offsetMin = new Vector2(8f, 8f);
            dots.offsetMax = new Vector2(-8f, -8f);
            var img = dots.gameObject.AddComponent<Image>();
            img.sprite = Art.Halftone();
            img.type = Image.Type.Tiled;
            img.pixelsPerUnitMultiplier = 1f;
            img.raycastTarget = false;
            dots.SetAsFirstSibling();
        }

        private static void FlyerText(Transform sheet, string text, bool bold = false) =>
            Ui.Label(sheet, text, bold ? FlyerBodySize + 3 : FlyerBodySize, Pal.Ink, TextAnchor.UpperLeft);

        private static void FlyerButton(Transform sheet, string key, string label, bool can, string reason, Action click, string id)
        {
            var b = Ui.Button(sheet, key, label, click, primary: can, size: FlyerButtonSize, height: FlyerButtonH);
            b.interactable = can;
            if (can) Accent(b, id);
            if (!can && reason != null) Ui.Label(sheet, reason, FlyerBodySize - 4, Pal.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
        }

        private static string Won(bool owned) => owned ? " (won)" : "";

        private void Story(Transform parent, Profile p, string id)
        {
            var row = FlyerRow(parent);
            var sheet = Flyer(row, "Story", id, "Story", -1f, 11);
            FlyerText(sheet, ChallengeRules.Hooks[id]);
            FlyerText(sheet, "Rewards: alternate poster, story card" + Won(ProfileRules.OwnsPoster(p, id)));
            bool can = ProfileRules.StoryOpen(p, id);
            string reason = can ? null : ProfileRules.IsUnlocked(p, id) ? ReasonRunFirst : $"Unlock {Cards.Champions[id].Name} first";
            FlyerButton(sheet, "story", "Play story", can, reason, () => BeginRun(id, true), id);
        }

        private void Challenge(Transform parent, Profile p, string id)
        {
            var row = parent.Find("FlyerRow");
            var sheet = Flyer(row, "Challenge", id, "Challenge: " + ChallengeRules.Names[id], 1.2f, 12);
            FlyerText(sheet, ChallengeRules.Texts[id]);
            Ui.Label(sheet, p.ChallengeBest.TryGetValue(id, out var best) ? "Best: " + best.Label() : "Best: " + NoAttempt, FlyerBodySize + 3, Pal.Ink, TextAnchor.UpperLeft).name = "best";
            FlyerText(sheet, "Rewards: card back" + Won(ProfileRules.OwnsBack(p, id)));
            bool can = ProfileRules.IsChallengeOpen(p, id);
            string reason = can ? null : ProfileRules.IsUnlocked(p, id) ? ReasonStoryFirst : $"Unlock {Cards.Champions[id].Name} first";
            FlyerButton(sheet, "challenge", "Play challenge", can, reason, () => BeginRun(id, false, true), id);
        }

        private void Challenge2(Transform parent, Profile p, string id)
        {
            var row = FlyerRow(parent);
            var sheet = Flyer(row, "Challenge2", id, "Second challenge: " + Challenge2Rules.Names[id], -0.8f, 13);
            FlyerText(sheet, Challenge2Rules.Texts[id]);
            Ui.Label(sheet, p.ChallengeBest2.TryGetValue(id, out var best) ? "Best: " + best.Label() : "Best: " + NoAttempt, FlyerBodySize + 3, Pal.Ink, TextAnchor.UpperLeft).name = "best2";
            FlyerText(sheet, "Rewards: second challenge background and pose" + Won(ProfileRules.OwnsPoster2(p, id)));
            bool can = ProfileRules.IsChallenge2Open(p, id);
            string reason = can ? null : ProfileRules.IsUnlocked(p, id) ? ReasonChallengeFirst : $"Unlock {Cards.Champions[id].Name} first";
            FlyerButton(sheet, "challenge2", "Play second challenge", can, reason, () => BeginRun(id, false, false, true), id);
            Ui.Size(Ui.Node(row, "Spare"), w: 0f, flexW: 1f);
        }

        /// <summary>Une rangée de flyers : Story et Challenge côte à côte, le second défi seul sur la suivante (grille du proto).</summary>
        private static RectTransform FlyerRow(Transform parent)
        {
            var row = Ui.Row(parent, "FlyerRow", 24, 0);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = true;
            return row;
        }

        // ---- le tiroir d'équipement ---------------------------------------------------------

        private static string NounOf(string slot) => slot == "backdrop" ? "background" : slot == "pose" ? "pose" : "card back";

        private static string LabelOf(string slot, string value) =>
            slot == "back" ? (value == Equipment.Default ? "Default" : Cards.Champions[value].Name)
            : value == Equipment.Default ? "Flyer" : value == Equipment.Alt ? "Story" : "Second challenge";

        /// <summary>Pourquoi une variante n'est pas encore à toi ; null quand elle l'est.</summary>
        private static string LockReason(Profile p, string id, string slot, string value)
        {
            if (slot == "back") return value == Equipment.Default || ProfileRules.OwnsBack(p, value) ? null : "Win this card back first";
            return ProfileRules.OwnsVariant(p, id, value) ? null : value == Equipment.Alt ? "Win the story" : "Beat the second challenge";
        }

        private static string Worn(Equipment worn, string slot) => slot == "backdrop" ? worn.Backdrop : slot == "pose" ? worn.Pose : worn.Back;

        /// <summary>Bouton Equipment, puis le panneau des trois groupes indépendants (fond, pose, dos de cartes) ; il reste construit quand il est fermé.</summary>
        private void Drawer(Transform page, Profile p, string id)
        {
            var toggle = Ui.Column(page, "Drawer", 12, 24);
            var button = Ui.Button(toggle, "equipment", _trophyDrawer ? "Hide equipment" : "Equipment", ToggleDrawer, size: Ui.Body, height: 100f);
            var worn = ProfileRules.EquippedOf(p, id);
            var panel = Ui.Panel(toggle, "Panel", Pal.Paper, Pal.Ink, 14, 20);
            panel.gameObject.SetActive(_trophyDrawer);
            WearGroup(panel, p, id, worn, "backdrop", "Background", Variants);
            WearGroup(panel, p, id, worn, "pose", "Pose", Variants);
            var backs = new[] { Equipment.Default }.Concat(GameText.Champions.Select(c => c.Id).Where(k => ProfileRules.OwnsBack(p, k))).ToArray();
            WearGroup(panel, p, id, worn, "back", "Card back", backs);
            if (backs.Length == 1) Ui.Label(panel, "More card backs come from the challenges.", Ui.Small, Pal.Ink);
        }

        /// <summary>Un groupe encadré dont le titre coupe le trait du haut (le fieldset du proto) ; les choix passent à la ligne selon leur largeur.</summary>
        private void WearGroup(Transform panel, Profile p, string id, Equipment worn, string slot, string title, string[] values)
        {
            var group = Ui.Panel(panel, "Group:" + slot, Pal.Paper, Pal.Ink, 12, 22);
            group.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(22, 22, 44, 22);
            Legend(group, title);
            float room = GroupInnerWidth;
            RectTransform row = null;
            float used = 0f;
            foreach (var value in values)
            {
                float need = OptionWidth(p, id, slot, value, Worn(worn, slot) == value);
                if (row == null || used + need > room)
                {
                    row = Ui.Row(group, "Options:" + slot, 14, 0);
                    row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                    used = 0f;
                }
                used += need + 14f;
                WearOption(row, p, id, slot, value, Worn(worn, slot) == value);
            }
        }

        private static void Legend(RectTransform group, string title)
        {
            var legend = Ui.Node(group, "Legend");
            legend.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            legend.anchorMin = legend.anchorMax = new Vector2(0f, 1f);
            legend.pivot = new Vector2(0f, 0.5f);
            legend.anchoredPosition = new Vector2(30f, 0f);
            legend.gameObject.AddComponent<Image>().color = Pal.Paper;
            var fit = legend.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var line = legend.gameObject.AddComponent<HorizontalLayoutGroup>();
            line.padding = new RectOffset(12, 12, 2, 2);
            line.childControlWidth = line.childControlHeight = true;
            Ui.Label(legend, title, Ui.Body, Pal.Ink, TextAnchor.MiddleLeft).horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        private const float GroupInnerWidth = 900f;
        private const float GlyphWidth = 15f;

        /// <summary>Largeur estimée d'un choix (vignette, marges et le plus long de ses textes), pour décider où passer à la ligne.</summary>
        private static float OptionWidth(Profile p, string id, string slot, string value, bool equipped)
        {
            string reason = LockReason(p, id, slot, value);
            int chars = Math.Max(LabelOf(slot, value).Length, equipped ? 10 : reason?.Length ?? 0);
            return 2f * 14f + ThumbW * 0.7f + 14f + Math.Min(300f, chars * GlyphWidth);
        }

        private void WearOption(Transform row, Profile p, string id, string slot, string value, bool equipped)
        {
            string reason = LockReason(p, id, slot, value);
            var node = Ui.Row(row, $"option:{slot}:{value}", 14, 14);
            node.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.UpperLeft;
            var bg = node.gameObject.AddComponent<PaperGraphic>();
            bg.color = equipped ? Pal.Ink : Pal.Paper;
            Ui.Hard(node.gameObject, 3f, 6f);
            var b = node.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            b.onClick.AddListener(() => OpenPreview(slot, value));
            var thumb = Ui.Node(node, "Thumb");
            Ui.Size(thumb, ThumbW * 0.7f, ThumbH * 0.7f, 0f, 0f);
            var frame = thumb.gameObject.AddComponent<Image>();
            frame.color = Pal.Ink;
            frame.raycastTarget = false;
            var inner = Ui.Node(thumb, "Inner");
            Ui.Stretch(inner);
            inner.offsetMin = new Vector2(5f, 5f);
            inner.offsetMax = new Vector2(-5f, -5f);
            PreviewArt(inner, p, id, slot, value, reason == null ? Color.white : new Color(0.5f, 0.5f, 0.5f, 0.55f), true);
            Color ink = equipped ? Pal.Paper : Pal.Ink;
            var text = Ui.Column(node, "Text", 2, 0);
            Ui.Label(text, LabelOf(slot, value), Ui.Small, ink, TextAnchor.UpperLeft);
            if (equipped) Ui.Label(text, "✓ Equipped", 24, ink);
            else if (reason != null) Ui.Label(text, reason, 22, ink);
        }

        /// <summary>L'image d'un choix : le décor seul, la pose sur le décor porté (sur fond sombre en vignette), ou le dos de cartes.</summary>
        private static void PreviewArt(Transform parent, Profile p, string id, string slot, string value, Color tint, bool thumb)
        {
            Image Fill(Sprite sprite, string name)
            {
                var pic = Ui.Picture(parent, sprite, -1f, -1f, name);
                pic.preserveAspect = false;
                pic.color = tint;
                Ui.Stretch((RectTransform)pic.transform);
                return pic;
            }
            if (slot == "backdrop") { Fill(Art.Backdrop(id, value), "Backdrop"); return; }
            if (slot == "pose")
            {
                if (thumb) Fill(null, "PoseTile").color = PoseTile;
                else Fill(Art.Backdrop(p, id), "Backdrop");
                Fill(Art.Pose(id, value), "Pose");
                return;
            }
            var back = value == Equipment.Default ? null : Art.Back(value);
            var face = Fill(back ?? Art.DarkStripes(), "Back");
            if (back == null) face.type = Image.Type.Tiled;
        }

        private void OpenPreview(string slot, string value)
        {
            _previewSlot = slot;
            _previewValue = value;
            OpenOverlay(OverlayPreview);
        }

        /// <summary>Aperçu en grand d'un choix, comme la boîte de dialogue du proto : le titre, l'image dans son cadre, son état, Equip (grisé quand il est porté ou pas encore gagné) et Close.</summary>
        private void PreviewOverlay()
        {
            string id = _trophy;
            var p = _profile;
            string reason = LockReason(p, id, _previewSlot, _previewValue);
            bool equipped = Worn(ProfileRules.EquippedOf(p, id), _previewSlot) == _previewValue;
            var shade = Ui.Node(_overlay, "Shade");
            Ui.Stretch(shade);
            shade.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.78f);
            shade.gameObject.AddComponent<Entrance>().Seconds = 0.16f;
            var window = Ui.Panel(shade, "Window", Pal.Paper, Pal.Ink, 14, 26);
            window.anchorMin = window.anchorMax = window.pivot = new Vector2(0.5f, 0.5f);
            window.sizeDelta = new Vector2(940f, 0f);
            window.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            window.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.UpperCenter;
            Ui.Label(window, $"{Cards.Champions[id].Name}, {LabelOf(_previewSlot, _previewValue)} {NounOf(_previewSlot)}", Ui.Heading, Pal.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            var line = Ui.Row(window, "Line", 0, 0);
            line.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            var frame = Ui.Node(line, "Frame");
            Ui.Size(frame, 600f, 895f, 0f, 0f);
            frame.gameObject.AddComponent<Image>().color = Pal.Ink;
            frame.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0f, -22f);
            frame.GetComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.5f);
            var inner = Ui.Node(frame, "PreviewArt");
            Ui.Stretch(inner);
            inner.offsetMin = new Vector2(PosterBorder, PosterBorder);
            inner.offsetMax = new Vector2(-PosterBorder, -PosterBorder);
            inner.gameObject.AddComponent<Image>().color = PoseTile;
            PreviewArt(inner, p, id, _previewSlot, _previewValue, Color.white, false);
            Ui.Label(window, equipped ? "Equipped" : reason ?? "Owned", Ui.Body, Pal.Ink, TextAnchor.MiddleCenter, FontStyle.Bold).name = "state";
            var actions = Ui.Row(window, "Actions", 18, 0);
            Ui.Size(actions, h: 110f);
            string slot = _previewSlot, value = _previewValue;
            var equip = Ui.Button(actions, "preview-equip", "Equip", () => { _overlayKind = null; Wear(id, slot, value); }, primary: true, height: 110f);
            Ui.Size(equip, w: 0f, flexW: 1f);
            equip.interactable = !equipped && reason == null;
            Accent(equip, id);
            var close = Ui.Button(actions, "preview-close", "Close", CloseOverlay, height: 110f);
            Ui.Size(close, w: 0f, flexW: 1f);
        }

        private void Wear(string id, string slot, string value)
        {
            _note = Mutate(q => ProfileRules.Equip(q, id, slot, value)) ? $"{Cards.Champions[id].Name} wears it." : "Not possible right now.";
            Render();
        }
    }
}
