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
        private const int TrophySlots = 3;
        private const float StageShare = 0.92f;
        private const string ReasonStoryFirst = "Finish the story first";
        private const string ReasonRunFirst = "Win a normal run with this champion first.";
        private string _trophy;

        private static Color OnAccentOf(string id)
        {
            var c = Pal.AccentOf(id);
            return 0.299f * c.r + 0.587f * c.g + 0.114f * c.b > 0.4f ? Pal.Ink : Color.white;
        }

        /// <summary>Trophées gagnés sur trois : l'affiche alternative, le dos de cartes, la carte d'histoire.</summary>
        private static int WonCount(Profile p, string id) => (ProfileRules.OwnsPoster(p, id) ? 2 : 0) + (ProfileRules.OwnsBack(p, id) ? 1 : 0);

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
            var pic = Ui.Picture(node, Art.Worn(p, id), FrameFlyerW, FrameFlyerH, Cards.Champions[id].Name);
            pic.color = open ? Color.white : new Color(0.3f, 0.3f, 0.32f, 1f);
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
            if (open) WearsBlock(list, p, id);
            Note(sheet);
            Ui.Button(sheet, "back", "Back to the wall", CloseTrophy, size: Ui.Body, height: 100f);
        }

        /// <summary>
        /// Affiche principale : le sprite de combat sur le décor sans personnage ; un appui la retourne sur le dos de cartes porté
        /// (rayures par défaut). Les affiches voisines du mur gardent le flyer entier.
        /// </summary>
        private static PosterFlip BuildPoster(Transform parent, Profile p, string id, bool open)
        {
            var tint = open ? Color.white : new Color(0.3f, 0.3f, 0.32f, 1f);
            var root = Ui.Node(parent, "Poster");
            Ui.Size(root, FrameFlyerW, FrameFlyerH);
            var front = Ui.Node(root, "PosterFront");
            Ui.Stretch(front);
            Ui.Picture(front, Art.Backdrop(p, id), FrameFlyerW, FrameFlyerH, Cards.Champions[id].Name).color = tint;
            var stage = Ui.Picture(front, Art.Champion(id), FrameFlyerW, FrameFlyerH * StageShare, "PosterStage");
            stage.color = tint;
            var stageRect = (RectTransform)stage.transform;
            stageRect.anchorMin = stageRect.anchorMax = new Vector2(0.5f, 0f);
            stageRect.pivot = new Vector2(0.5f, 0f);
            stageRect.anchoredPosition = Vector2.zero;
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

        private void WearsBlock(Transform list, Profile p, string id)
        {
            var worn = ProfileRules.EquippedOf(p, id);
            var panel = Ui.Panel(list, "Wears", Pal.Paper2, Pal.Ink, 8f, 20);
            Ui.Label(panel, "Wears", Ui.Heading, Pal.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            Ui.Label(panel, "Poster", Ui.Small, Pal.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            WearChoice(panel, "poster:default", Art.Flyer(id), "Default", worn.Poster == Equipment.Default, true, null, () => Wear(id, "poster", Equipment.Default));
            bool altOwned = ProfileRules.OwnsPoster(p, id);
            WearChoice(panel, "poster:alt", Art.AltFlyer(id), "Alternate", worn.Poster == Equipment.Alt, altOwned, "Win this champion's story first", () => Wear(id, "poster", Equipment.Alt));
            Ui.Label(panel, "Card back", Ui.Small, Pal.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            WearChoice(panel, "back:default", null, "Default", worn.Back == Equipment.Default, true, null, () => Wear(id, "back", Equipment.Default));
            foreach (string owner in Cards.Champions.Keys.Where(k => ProfileRules.OwnsBack(p, k)))
            {
                string key = owner;
                WearChoice(panel, "back:" + key, Art.Back(key), Cards.Champions[key].Name, worn.Back == key, true, null, () => Wear(id, "back", key));
            }
        }

        private void Wear(string id, string slot, string value)
        {
            _note = Mutate(q => ProfileRules.Equip(q, id, slot, value)) ? $"{Cards.Champions[id].Name} wears it." : "Not possible right now.";
            Render();
        }

        private void WearChoice(Transform parent, string key, Sprite sprite, string label, bool equipped, bool enabled, string reason, Action click)
        {
            var row = Ui.Row(parent, key, 14, 8);
            Ui.Size(row, h: ThumbH * 0.8f + 20f);
            var bg = row.gameObject.AddComponent<PaperGraphic>();
            bg.color = equipped ? Pal.Accent : Pal.Paper;
            Ui.Hard(row.gameObject, 3f, 4f);
            var b = row.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            b.interactable = enabled;
            b.onClick.AddListener(() => click());
            var pic = Ui.Picture(row, sprite, ThumbW * 0.6f, ThumbH * 0.8f, label);
            if (sprite == null) pic.color = new Color(0.1f, 0.1f, 0.12f, 1f);
            if (!enabled) pic.color = new Color(0.4f, 0.4f, 0.42f, 1f);
            var text = Ui.Column(row, "Text", 2, 0);
            Ui.Size(text, flexW: 1f);
            Color ink = equipped ? Pal.OnAccent : Pal.Ink;
            Ui.Label(text, label, Ui.Body, ink, TextAnchor.LowerLeft, FontStyle.Bold);
            string state = equipped ? "✓ Equipped" : enabled ? "Tap to wear" : reason;
            Ui.Label(text, state, Ui.Small, ink, TextAnchor.UpperLeft);
        }
    }
}
