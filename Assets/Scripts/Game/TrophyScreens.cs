using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Lullbreakers.Engine;

namespace Lullbreakers.Game
{
    /// <summary>Le mur des trophées : dix cadres, la fiche d'un champion (histoire, défi, ce qu'il porte) (docs/mur-et-defis-spec.md, section 2).</summary>
    public sealed partial class GameApp
    {
        private const float FrameHeight = 740f;
        private const float FrameFlyerW = 300f;
        private const float FrameFlyerH = 448f;
        private const float ThumbW = 100f;
        private const float ThumbH = 150f;
        private const int WallColumns = 2;
        private const int TrophySlots = 5;
        private const int OptionsPerRow = 4;
        private const string OverlayPreview = "preview";
        private const string ReasonChallengeFirst = "Beat the challenge first";
        private static readonly string[] Variants = { Equipment.Default, Equipment.Alt, Equipment.Alt2 };
        private string _previewSlot;
        private string _previewValue;
        private const string ReasonStoryFirst = "Finish the story first";
        private const string ReasonRunFirst = "Win a normal run with this champion first.";
        private string _trophy;

        private static Color OnAccentOf(string id)
        {
            var c = Pal.AccentOf(id);
            return 0.299f * c.r + 0.587f * c.g + 0.114f * c.b > 0.4f ? Pal.Ink : Color.white;
        }

        /// <summary>Trophées gagnés sur cinq : l'affiche alternative et la carte d'histoire (histoire), le dos de cartes (défi), le fond et la pose du second défi.</summary>
        private static int WonCount(Profile p, string id) =>
            (ProfileRules.OwnsPoster(p, id) ? 2 : 0) + (ProfileRules.OwnsBack(p, id) ? 1 : 0) + (ProfileRules.OwnsPoster2(p, id) ? 2 : 0);

        private static readonly Color Dim = new Color(0.3f, 0.3f, 0.32f, 1f);

        /// <summary>Le décor d'une affiche avec sa pose détourée par-dessus, au même cadre (proto : wornBackdropPath et wornPosePath).</summary>
        private static RectTransform PosterStack(Transform parent, Sprite backdrop, Sprite pose, float w, float h, Color tint, string name, string poseName = "PosterStage")
        {
            var root = Ui.Node(parent, name);
            Ui.Size(root, w, h);
            foreach (var layer in new[] { (backdrop, name + "Backdrop"), (pose, poseName) })
            {
                var pic = Ui.Picture(root, layer.Item1, w, h, layer.Item2);
                pic.color = tint;
                Ui.Stretch((RectTransform)pic.transform);
            }
            return root;
        }

        private void OpenTrophy(string id)
        {
            _trophy = id;
            _confirm = null;
            _note = null;
            Render();
        }

        private void BuildTrophies()
        {
            if (_trophy != null) { BuildTrophyDetail(_trophy); return; }
            var sheet = HideoutSheet("Trophies", "Trophies", null);
            var list = ScrollArea(sheet, "Wall");
            var all = GameText.Champions;
            for (int start = 0; start < all.Count; start += WallColumns)
            {
                var row = Ui.Row(list, "WallRow", 14, 0);
                Ui.Size(row, h: FrameHeight);
                for (int i = start; i < Math.Min(all.Count, start + WallColumns); i++) TrophyFrame(row, all[i].Id);
            }
            Note(sheet);
            BackButton(sheet);
        }

        private void TrophyFrame(Transform row, string id)
        {
            var p = _profile;
            bool open = ProfileRules.IsUnlocked(p, id);
            var node = Ui.Column(row, "frame:" + id, 6, 12);
            Ui.Size(node, w: 0f, flexW: 1f);
            var bg = node.gameObject.AddComponent<PaperGraphic>();
            bg.color = Pal.Paper2;
            Ui.Hard(node.gameObject, 3f, 6f);
            var b = node.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            b.onClick.AddListener(() => OpenTrophy(id));
            PosterStack(node, Art.Backdrop(p, id), Art.Pose(p, id), FrameFlyerW, FrameFlyerH, open ? Color.white : Dim, "Worn");
            if (!open) Ui.Tag(node, "LOCKED", Ui.Small, -3f, true);
            var plate = Ui.Panel(node, "Plate", Pal.AccentOf(id), Pal.Ink, 0f, 6);
            Ui.Label(plate, Cards.Champions[id].Name, Ui.Heading, OnAccentOf(id), TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(node, $"{WonCount(p, id)}/{TrophySlots} trophies", Ui.Small, Pal.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        private void CloseTrophy()
        {
            _trophy = null;
            _confirm = null;
            _note = null;
            Render();
        }

        private void BuildTrophyDetail(string id)
        {
            var def = Cards.Champions[id];
            var p = _profile;
            bool open = ProfileRules.IsUnlocked(p, id);
            var sheet = HideoutSheet("TrophyDetail", def.Name, null);
            var list = ScrollArea(sheet, "Detail");
            var head = Ui.Row(list, "Head", 18, 0);
            Ui.Size(head, h: FrameFlyerH + 10f);
            var poster = BuildPoster(head, p, id, open);
            var info = Ui.Column(head, "Info", 8, 0);
            Ui.Size(info, flexW: 1f);
            var plate = Ui.Panel(info, "Plate", Pal.AccentOf(id), Pal.Ink, 0f, 8);
            Ui.Label(plate, def.Name, Ui.Heading, OnAccentOf(id), TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(info, $"{WonCount(p, id)}/{TrophySlots} trophies", Ui.Body, Pal.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            if (!open) Ui.Label(info, $"Locked. Unlock {def.Name} on the Champions wall first.", Ui.Small, Pal.Ink);
            poster.Caption = Ui.Label(info, "", Ui.Small, Pal.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            poster.Caption.name = "BackName";
            poster.Caption.gameObject.SetActive(false);
            StoryBlock(list, p, id);
            ChallengeBlock(list, p, id);
            Challenge2Block(list, p, id);
            if (open) WearsBlock(list, p, id);
            Note(sheet);
            Ui.Button(sheet, "back", "Back to the wall", CloseTrophy, size: Ui.Body, height: 100f);
        }

        /// <summary>
        /// Affiche principale : la pose portée sur le décor porté ; un appui la retourne sur le dos de cartes porté
        /// (rayures par défaut). Les affiches voisines du mur gardent le flyer entier.
        /// </summary>
        private static PosterFlip BuildPoster(Transform parent, Profile p, string id, bool open)
        {
            var tint = open ? Color.white : Dim;
            var root = Ui.Node(parent, "Poster");
            Ui.Size(root, FrameFlyerW, FrameFlyerH);
            var front = PosterStack(root, Art.Backdrop(p, id), Art.Pose(p, id), FrameFlyerW, FrameFlyerH, tint, "PosterFront");
            Ui.Stretch(front);
            var back = Ui.Node(root, "PosterBack");
            Ui.Stretch(back);
            var worn = ProfileRules.EquippedOf(p, id).Back;
            var art = Art.Back(worn);
            var face = Ui.Picture(back, art ?? Art.Stripes(), FrameFlyerW, FrameFlyerH, "PosterBackArt");
            Ui.Stretch((RectTransform)face.transform);
            face.preserveAspect = art != null;
            var button = root.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            var flip = root.gameObject.AddComponent<PosterFlip>();
            flip.Setup(front.gameObject, back.gameObject, worn == Equipment.Default ? "Default" : Cards.Champions[worn].Name);
            button.onClick.AddListener(flip.Toggle);
            return flip;
        }

        private void StoryBlock(Transform list, Profile p, string id)
        {
            var panel = Ui.Panel(list, "Story", Pal.Paper2, Pal.Ink, 8f, 20);
            Ui.Label(panel, "Story", Ui.Heading, Pal.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            Ui.Label(panel, ChallengeRules.Hooks[id], Ui.Small, Pal.Ink);
            var row = Ui.Row(panel, "Wins", 14, 0);
            Ui.Size(row, h: ThumbH + 6f);
            Ui.Picture(row, Art.AltFlyer(id), ThumbW, ThumbH, "Alternate poster");
            Ui.Picture(row, Art.StoryCard(id), ThumbW, ThumbH, "Story card");
            var text = Ui.Column(row, "Caption", 4, 0);
            Ui.Size(text, flexW: 1f);
            Ui.Label(text, "Wins the alternate poster and the story card:", Ui.Small, Pal.Ink);
            Ui.Label(text, StoryConstants.CardNames[id], Ui.Small, Pal.AccentInk, TextAnchor.UpperLeft, FontStyle.Bold);
            bool can = ProfileRules.StoryOpen(p, id);
            var b = Ui.Button(panel, "story", "Play story", () => BeginRun(id, true), primary: can, size: Ui.Body, height: 100f);
            b.interactable = can;
            if (!can) Ui.Label(panel, ProfileRules.IsUnlocked(p, id) ? ReasonRunFirst : $"Unlock {Cards.Champions[id].Name} first", Ui.Small, Pal.Ink, TextAnchor.MiddleCenter);
        }

        private void ChallengeBlock(Transform list, Profile p, string id)
        {
            var panel = Ui.Panel(list, "Challenge", Pal.Paper2, Pal.Ink, 8f, 20);
            Ui.Label(panel, "Challenge: " + ChallengeRules.Names[id], Ui.Heading, Pal.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            Ui.Label(panel, ChallengeRules.Texts[id], Ui.Small, Pal.Ink);
            Ui.Label(panel, p.ChallengeBest.TryGetValue(id, out var best) ? "Best: " + best.Label() : "No attempt", Ui.Small, Pal.AccentInk, TextAnchor.UpperLeft, FontStyle.Bold).name = "best";
            var row = Ui.Row(panel, "Wins", 14, 0);
            Ui.Size(row, h: ThumbH + 6f);
            Ui.Picture(row, Art.Back(id), ThumbW * 0.67f, ThumbH, "Card back");
            var text = Ui.Column(row, "Caption", 4, 0);
            Ui.Size(text, flexW: 1f);
            Ui.Label(text, "Wins this champion's card back.", Ui.Small, Pal.Ink);
            bool can = ProfileRules.IsChallengeOpen(p, id);
            var b = Ui.Button(panel, "challenge", "Play challenge", () => BeginRun(id, false, true), primary: can, size: Ui.Body, height: 100f);
            b.interactable = can;
            if (!can) Ui.Label(panel, ProfileRules.IsUnlocked(p, id) ? ReasonStoryFirst : $"Unlock {Cards.Champions[id].Name} first", Ui.Small, Pal.Ink, TextAnchor.MiddleCenter);
        }

        private void Challenge2Block(Transform list, Profile p, string id)
        {
            var panel = Ui.Panel(list, "Challenge2", Pal.Paper2, Pal.Ink, 8f, 20);
            Ui.Label(panel, "Second challenge: " + Challenge2Rules.Names[id], Ui.Heading, Pal.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            Ui.Label(panel, Challenge2Rules.Texts[id], Ui.Small, Pal.Ink);
            Ui.Label(panel, p.ChallengeBest2.TryGetValue(id, out var best) ? "Best: " + best.Label() : "No attempt", Ui.Small, Pal.AccentInk, TextAnchor.UpperLeft, FontStyle.Bold).name = "best2";
            var row = Ui.Row(panel, "Wins", 14, 0);
            Ui.Size(row, h: ThumbH + 6f);
            PosterStack(row, Art.Backdrop(id, Equipment.Alt2), Art.Pose(id, Equipment.Alt2), ThumbW, ThumbH, Color.white, "Second challenge poster");
            var text = Ui.Column(row, "Caption", 4, 0);
            Ui.Size(text, flexW: 1f);
            Ui.Label(text, "Wins the second challenge background and pose.", Ui.Small, Pal.Ink);
            bool can = ProfileRules.IsChallenge2Open(p, id);
            var b = Ui.Button(panel, "challenge2", "Play second challenge", () => BeginRun(id, false, false, true), primary: can, size: Ui.Body, height: 100f);
            b.interactable = can;
            if (!can) Ui.Label(panel, ProfileRules.IsUnlocked(p, id) ? ReasonChallengeFirst : $"Unlock {Cards.Champions[id].Name} first", Ui.Small, Pal.Ink, TextAnchor.MiddleCenter);
        }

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

        /// <summary>Trois groupes indépendants (fond, pose, dos de cartes) ; un appui ouvre l'aperçu, qui porte le bouton Equip.</summary>
        private void WearsBlock(Transform list, Profile p, string id)
        {
            var worn = ProfileRules.EquippedOf(p, id);
            var panel = Ui.Panel(list, "Wears", Pal.Paper2, Pal.Ink, 8f, 20);
            Ui.Label(panel, "Wears", Ui.Heading, Pal.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            WearGroup(panel, p, id, worn, "backdrop", "Background", Variants);
            WearGroup(panel, p, id, worn, "pose", "Pose", Variants);
            var backs = new[] { Equipment.Default }.Concat(Cards.Champions.Keys.Where(k => ProfileRules.OwnsBack(p, k))).ToArray();
            WearGroup(panel, p, id, worn, "back", "Card back", backs);
        }

        private void WearGroup(Transform panel, Profile p, string id, Equipment worn, string slot, string title, string[] values)
        {
            Ui.Label(panel, title, Ui.Small, Pal.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            for (int start = 0; start < values.Length; start += OptionsPerRow)
            {
                var row = Ui.Row(panel, "Options:" + slot, 10, 0);
                Ui.Size(row, h: ThumbH + 120f);
                for (int i = start; i < start + OptionsPerRow; i++)
                {
                    if (i >= values.Length) { Ui.Size(Ui.Node(row, "Spare"), flexW: 1f); continue; }
                    WearOption(row, p, id, slot, values[i], Worn(worn, slot) == values[i]);
                }
            }
        }

        private void WearOption(Transform row, Profile p, string id, string slot, string value, bool equipped)
        {
            string reason = LockReason(p, id, slot, value);
            var node = Ui.Column(row, $"option:{slot}:{value}", 4, 8);
            Ui.Size(node, w: 0f, flexW: 1f);
            var bg = node.gameObject.AddComponent<PaperGraphic>();
            bg.color = equipped ? Pal.Accent : Pal.Paper;
            Ui.Hard(node.gameObject, 3f, 4f);
            var b = node.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            b.onClick.AddListener(() => OpenPreview(slot, value));
            var tint = reason == null ? Color.white : Dim;
            var thumb = Ui.Node(node, "Thumb");
            Ui.Size(thumb, ThumbW, ThumbH);
            PreviewArt(thumb, p, id, slot, value, tint, true);
            Color ink = equipped ? Pal.OnAccent : Pal.Ink;
            Ui.Label(node, LabelOf(slot, value), Ui.Small, ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(node, equipped ? "✓ Equipped" : reason ?? "Owned", Ui.Small, ink, TextAnchor.MiddleCenter);
        }

        /// <summary>L'image d'un choix : le décor seul, la pose sur le décor porté (sur fond sombre en vignette), ou le dos de cartes.</summary>
        private static void PreviewArt(Transform parent, Profile p, string id, string slot, string value, Color tint, bool thumb)
        {
            Image Fill(Sprite sprite, string name)
            {
                var pic = Ui.Picture(parent, sprite, -1f, -1f, name);
                pic.color = tint;
                Ui.Stretch((RectTransform)pic.transform);
                return pic;
            }
            if (slot == "backdrop") { Fill(Art.Backdrop(id, value), "Backdrop"); return; }
            if (slot == "pose")
            {
                if (thumb) Fill(null, "Tile").color = new Color(0.1f, 0.1f, 0.12f, 1f);
                else Fill(Art.Backdrop(p, id), "Backdrop");
                Fill(Art.Pose(id, value), "Pose");
                return;
            }
            var back = value == Equipment.Default ? null : Art.Back(value);
            var face = Fill(back ?? Art.Stripes(), "Back");
            face.preserveAspect = back != null;
        }

        private void OpenPreview(string slot, string value)
        {
            _previewSlot = slot;
            _previewValue = value;
            OpenOverlay(OverlayPreview);
        }

        /// <summary>Aperçu en grand d'un choix : l'image, son état, Equip (grisé quand il est porté ou pas encore gagné) et Close.</summary>
        private void PreviewOverlay()
        {
            string id = _trophy;
            var p = _profile;
            string reason = LockReason(p, id, _previewSlot, _previewValue);
            bool equipped = Worn(ProfileRules.EquippedOf(p, id), _previewSlot) == _previewValue;
            var window = Window($"{Cards.Champions[id].Name}, {LabelOf(_previewSlot, _previewValue)} {NounOf(_previewSlot)}");
            var stage = Ui.Node(window, "PreviewArt");
            Ui.Size(stage, flexH: 1f);
            var frame = Ui.Node(stage, "Frame");
            var fitter = frame.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = _previewSlot == "back" ? 268f / 400f : 402f / 600f;
            Ui.Stretch(frame);
            PreviewArt(frame, p, id, _previewSlot, _previewValue, Color.white, false);
            Ui.Label(window, equipped ? "Equipped" : reason ?? "Owned", Ui.Body, Pal.Ink, TextAnchor.MiddleCenter, FontStyle.Bold).name = "state";
            string slot = _previewSlot, value = _previewValue;
            var equip = Ui.Button(window, "preview-equip", "Equip", () => { _overlayKind = null; Wear(id, slot, value); }, primary: true, height: 110f);
            equip.interactable = !equipped && reason == null;
            Ui.Button(window, "preview-close", "Close", CloseOverlay, height: 110f);
        }

        private void Wear(string id, string slot, string value)
        {
            _note = Mutate(q => ProfileRules.Equip(q, id, slot, value)) ? $"{Cards.Champions[id].Name} wears it." : "Not possible right now.";
            Render();
        }
    }
}
