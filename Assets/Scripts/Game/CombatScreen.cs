using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Lullbreakers.Engine;

namespace Lullbreakers.Game
{
    public sealed partial class GameApp
    {
        private const float CardWidth = 300f;
        private const float CardHeight = 560f;
        private const float FanOverlap = -92f;
        private const float WideArt = 220f;
        private static readonly Color Concrete = new Color32(0x6D, 0x6D, 0x70, 255);
        private static readonly float[] Tilt = { -1.4f, 1.1f, 0.5f, -0.8f };
        private static readonly Color Dimmed = new Color(0.5f, 0.5f, 0.5f, 1f);
        private static readonly Color Faint = new Color(0.32f, 0.32f, 0.32f, 1f);
        private const string ChoosingState = "choosing";

        // ---- commun : bandeau et cartes -------------------------------------

        private void Hud(Transform parent, bool withButtons = true, bool onPaper = true)
        {
            var run = _s.Run;
            var row = Ui.Row(parent, "Hud", 12);
            Ui.Size(row, h: 84f, flexH: 0f);
            int district = run.Stage == MapStage.Halt ? Mathf.Max(0, run.District - 1) : run.District;
            string where = run.Stage == MapStage.Campfire && run.ForcedCampfire
                ? $"{GameText.District(district)}  last fire"
                : $"{GameText.District(district)}  {Mathf.Min(run.Crossroad, run.Config.CrossroadsPerDistrict)}/{run.Config.CrossroadsPerDistrict}";
            var left = Ui.Label(row, $"{where}\nGold {run.Gold}", Ui.Small, onPaper ? Pal.Ink : Pal.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Size(left, flexW: 1f);
            if (!withButtons) return;
            Ui.Size(Ui.Button(row, "deck", "Deck", () => OpenOverlay("deck"), size: Ui.Small, height: 80f), w: 170f);
            Ui.Size(Ui.Button(row, "menu", "Menu", () => OpenOverlay("abandon"), size: Ui.Small, height: 80f), w: 170f);
        }

        private void VoiceLine(Transform parent, int voice, int max, Color? text = null)
        {
            Ui.Label(parent, $"Voice {voice}/{max}", Ui.Body, text ?? Pal.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Bar(parent, max <= 0 ? 0f : (float)voice / max, voice * 4 <= max ? Pal.Danger : Pal.Good);
        }

        /// <summary>Une carte : nom, coût, type, texte. `onClick` null pour une carte qu'on ne fait que lire.</summary>
        private void CardWidget(Transform parent, string name, string title, int? cost, string type, string text, bool dim, System.Action onClick, float width, float height, bool picked = false, Sprite art = null, bool compact = false)
        {
            var panel = Ui.Panel(parent, name, dim ? Pal.Paper2 : Pal.Paper, picked ? Pal.Accent : Pal.Ink, 6f, 12);
            Ui.Size(panel, width, height);
            AddShadow(panel.gameObject, 6f);
            Color ink = dim ? Concrete : Pal.Ink;
            bool wide = width > CardWidth * 2f;
            Transform body = panel;
            string costText = cost.HasValue ? cost.Value.ToString() : "-";
            if (wide)
            {
                var row = Ui.Row(panel, "Wide", 16);
                Ui.Size(row, flexH: 1f);
                var box = Ui.ArtBox(row, art, dim ? Dimmed : Color.white, Pal.Paper2);
                Ui.Size(box, w: WideArt, flexW: 0f);
                Ui.Badge(box, costText, Pal.Ink, Pal.Paper);
                body = Ui.Column(row, "Body", 6f);
                Ui.Size(body, flexW: 1f);
            }
            float room = wide ? width - WideArt - 80f : width - 40f;
            var nameRow = Ui.Ransom(body, title, compact ? 30 : 34, room);
            Ui.Size(nameRow, h: 60f, flexH: 0f);
            if (!wide)
            {
                var box = Ui.ArtBox(body, art, dim ? Dimmed : Color.white, Pal.Paper2);
                Ui.Badge(box, costText, Pal.Ink, Pal.Paper);
            }
            if (compact) { AddButton(panel, onClick); return; }
            Ui.Label(body, type, 22, Concrete);
            Ui.Label(body, text, wide ? 28 : 24, ink);
            AddButton(panel, onClick);
        }

        private static void AddButton(RectTransform panel, System.Action onClick)
        {
            if (onClick == null) return;
            var button = panel.gameObject.AddComponent<Button>();
            button.targetGraphic = panel.GetComponent<Graphic>();
            button.targetGraphic.raycastTarget = true;
            button.onClick.AddListener(() => onClick());
        }

        private static void AddShadow(GameObject go, float offset)
        {
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = Pal.Ink;
            shadow.effectDistance = new Vector2(offset, -offset);
        }

        /// <summary>Donne au fond papier d'un panneau des bords déchirés, sans toucher à la mise en page.</summary>
        private static void Torn(RectTransform panel, bool top, bool bottom, float amplitude, int seed)
        {
            var paper = panel.GetComponent<PaperGraphic>();
            if (paper != null) paper.Configure(top, bottom, amplitude, 22f, seed);
        }

        private static void TintArt(Image image, bool dim) => image.color = dim ? Dimmed : Color.white;

        private void CardWidget(Transform parent, CardView v, System.Action onClick, float width, float height, bool picked = false) =>
            CardWidget(parent, "card:" + v.Uid, v.Name + (v.Temp ? " (temp)" : ""), v.Cost, TypeLine(v), CardText(v), !v.Playable, onClick, width, height, picked, Art.Card(v.Id, _s.Champion));

        private static string TypeLine(CardView v) => v.AllyVoice.HasValue ? $"{v.Type}, Voice {v.AllyVoice}" : $"{v.Type}";

        private static string CardText(CardView v) => string.IsNullOrEmpty(v.Reason) || v.Playable ? v.Text : $"{v.Text}\n[{v.Reason}]";

        private static string DefText(string id) => Cards.ById[id].Text;

        private void DefCardWidget(Transform parent, string name, string id, System.Action onClick, float width, float height, string footer = null, bool dim = false, string champion = null)
        {
            var d = Cards.ById[id];
            string type = d.AllyVoice.HasValue ? $"{d.Type}, Voice {d.AllyVoice}" : $"{d.Type}, {d.Rarity}";
            CardWidget(parent, name, d.Name, d.Cost, type, footer == null ? d.Text : d.Text + "\n" + footer, dim, onClick, width, height, false, Art.Card(id, champion ?? _s?.Champion));
        }

        // ---- combat ---------------------------------------------------------

        /// <summary>Uid de la carte soulevée si elle est jouable et vise un ennemi (un appui sur l'ennemi la joue, comme le lâcher du proto).</summary>
        private string LiftedTargetedCard()
        {
            if (_lifted == null) return null;
            var card = _s.Run.Combat.Snapshot().Hand.FirstOrDefault(c => c.Uid == _lifted);
            return card != null && card.Playable && card.NeedsTarget ? card.Uid : null;
        }

        private void OnEnemy(string uid)
        {
            string card = _pendingCard ?? LiftedTargetedCard();
            if (card == null) return;
            Act(() => _s.PlayCard(card, uid));
        }


        private void BuildChoice(ChoiceView c)
        {
            var shade = Ui.Node(_overlay, "ChoiceShade");
            Ui.Stretch(shade);
            shade.gameObject.AddComponent<Image>().color = Pal.Shade;
            var panel = Ui.Panel(shade, "Choice", Pal.Paper, Pal.Ink, 12f, 24);
            Ui.Stretch(panel);
            panel.offsetMin = new Vector2(30, 200);
            panel.offsetMax = new Vector2(-30, -200);
            Ui.Label(panel, c.Prompt, Ui.Heading, Pal.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            var content = Ui.Scroll(panel, "Options", true, 12f);
            Ui.Size(content.parent.parent, flexH: 1f);
            foreach (string uid in c.Options)
            {
                var card = c.Cards?.FirstOrDefault(v => v.Uid == uid);
                string id = uid;
                if (card != null) CardWidget(content, "choice:" + uid, card.Name, card.Cost, TypeLine(card), card.Text, false, () => Act(() => _s.Choose(id)), 900f, 240f);
                else Ui.Button(content, "choice:" + uid, uid, () => Act(() => _s.Choose(id)), primary: true);
            }
        }
    }
}
