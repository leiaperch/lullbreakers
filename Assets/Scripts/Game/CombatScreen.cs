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
        private const float HandArt = 220f;
        private const float WideArt = 220f;
        private const float StageWidth = 140f;
        private const float StageHeight = 250f;
        private const float AllyArt = 134f;
        private static readonly Color Concrete = new Color32(0x6D, 0x6D, 0x70, 255);
        private static readonly float[] Tilt = { -1.4f, 1.1f, 0.5f, -0.8f };
        private static readonly Color Dimmed = new Color(0.5f, 0.5f, 0.5f, 1f);
        private static readonly Color Faint = new Color(0.32f, 0.32f, 0.32f, 1f);
        private const float EnemiesHeight = 400f;
        private const float PileSize = 150f;
        private const float HandHeight = 560f;
        private const float LogHeight = 100f;
        private const int LogLines = 3;
        private const string ChoosingState = "choosing";

        // ---- commun : bandeau et cartes -------------------------------------

        private void Hud(Transform parent, bool withButtons = true)
        {
            var run = _s.Run;
            var row = Ui.Row(parent, "Hud", 12);
            Ui.Size(row, h: 84f, flexH: 0f);
            string where = run.Stage == MapStage.Campfire && run.ForcedCampfire
                ? $"{GameText.District(run.District)}  last fire"
                : $"{GameText.District(run.District)}  {Mathf.Min(run.Crossroad, run.Config.CrossroadsPerDistrict)}/{run.Config.CrossroadsPerDistrict}";
            var left = Ui.Label(row, $"{where}\nGold {run.Gold}", Ui.Small, Pal.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Size(left, flexW: 1f);
            if (!withButtons) return;
            Ui.Size(Ui.Button(row, "deck", "Deck", () => OpenOverlay("deck"), size: Ui.Small, height: 80f), w: 170f);
            Ui.Size(Ui.Button(row, "menu", "Menu", () => OpenOverlay("abandon"), size: Ui.Small, height: 80f), w: 170f);
        }

        private void VoiceLine(Transform parent, int voice, int max, Color? text = null)
        {
            Ui.Label(parent, $"Voice {voice}/{max}", Ui.Body, text ?? Pal.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Bar(parent, max <= 0 ? 0f : (float)voice / max, voice * 4 <= max ? Pal.Danger : Pal.Good);
        }

        /// <summary>Une carte : nom, coût, type, texte. `onClick` null pour une carte qu'on ne fait que lire.</summary>
        private void CardWidget(Transform parent, string name, string title, int? cost, string type, string text, bool dim, System.Action onClick, float width, float height, bool picked = false, Sprite art = null)
        {
            var panel = Ui.Panel(parent, name, dim ? Pal.Paper2 : Pal.Paper, picked ? Pal.Accent : Pal.Ink, 6f, 12);
            Ui.Size(panel, width, height);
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
            var nameLabel = Ui.Label(body, title, 34, ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Size(nameLabel, h: 52f, flexH: 0f);
            nameLabel.resizeTextForBestFit = true;
            nameLabel.resizeTextMinSize = 18;
            nameLabel.resizeTextMaxSize = Mathf.RoundToInt(34 * 1.12f);
            if (!wide)
            {
                var box = Ui.ArtBox(body, art, dim ? Dimmed : Color.white, Pal.Paper2);
                Ui.Badge(box, costText, Pal.Ink, Pal.Paper);
            }
            Ui.Label(body, type, 22, Concrete);
            Ui.Label(body, text, wide ? 28 : 24, ink);
            if (onClick == null) return;
            var button = panel.gameObject.AddComponent<Button>();
            button.targetGraphic = panel.GetComponent<Image>();
            button.onClick.AddListener(() => onClick());
        }

        private static void TintArt(Image image, bool dim) => image.color = dim ? Dimmed : Color.white;

        private void CardWidget(Transform parent, CardView v, System.Action onClick, float width, float height, bool picked = false) =>
            CardWidget(parent, "card:" + v.Uid, v.Name + (v.Temp ? " (temp)" : ""), v.Cost, TypeLine(v), CardText(v), !v.Playable, onClick, width, height, picked, Art.Card(v.Id, _s.Champion));

        private static string TypeLine(CardView v) => v.AllyVoice.HasValue ? $"{v.Type}, Voice {v.AllyVoice}" : $"{v.Type}";

        private static string CardText(CardView v) => string.IsNullOrEmpty(v.Reason) || v.Playable ? v.Text : $"{v.Text}\n[{v.Reason}]";

        private static string DefText(string id) => Cards.ById[id].Text;

        private void DefCardWidget(Transform parent, string name, string id, System.Action onClick, float width, float height, string footer = null)
        {
            var d = Cards.ById[id];
            string type = d.AllyVoice.HasValue ? $"{d.Type}, Voice {d.AllyVoice}" : $"{d.Type}, {d.Rarity}";
            CardWidget(parent, name, d.Name, d.Cost, type, footer == null ? d.Text : d.Text + "\n" + footer, false, onClick, width, height, false, Art.Card(id, _s.Champion));
        }

        // ---- combat ---------------------------------------------------------

        private void BuildCombat()
        {
            var combat = _s.Run.Combat;
            var snap = combat.Snapshot();
            var col = Ui.Column(_content, "Combat", 10, 24);
            Ui.Stretch(col);
            Ui.Cover(col, CombatBackdrop(), Faint);
            Hud(col);
            if (_toast != null) Ui.Label(col, _toast, Ui.Small, Pal.Accent);
            BuildEnemies(col, snap);
            if (snap.Ally != null) BuildAlly(col, snap.Ally);
            BuildPlayer(col, snap);
            BuildLog(col);
            BuildHand(col, snap);
            var bottom = Ui.Row(col, "Bottom", 12);
            Ui.Size(bottom, h: PileSize, flexH: 0f);
            PileCase(bottom, "closed", "Draw", snap.Piles.Draw);
            PileCase(bottom, "open", "Discard", snap.Piles.Discard);
            PileCase(bottom, "burnt", "Burn", snap.Piles.Burn);
            var end = Ui.Button(bottom, "end", EndLabel(snap), () => Act(_s.EndTurn), primary: true, height: PileSize);
            Ui.Size(end, flexW: 1f);
            end.interactable = snap.State == "player";
            if (snap.State == ChoosingState) BuildChoice(snap.Choice);
        }

        /// <summary>Fond du combat : la rue du quartier, ou la porte de l'élite pour une élite et un boss.</summary>
        private Sprite CombatBackdrop()
        {
            var run = _s.Run;
            var step = run.Path.Count > 0 ? run.Path[run.Path.Count - 1].Type : StepType.Combat;
            return step == StepType.Elite || step == StepType.Boss ? Art.Door(run.District, StepType.Elite) : Art.Background(run.District);
        }

        private void PileCase(Transform parent, string kind, string label, int count)
        {
            var rt = Ui.Node(parent, "pile:" + kind);
            Ui.Size(rt, w: PileSize, flexW: 0f);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Art.Case(kind);
            img.preserveAspect = true;
            img.color = img.sprite == null ? Pal.PanelHi : Color.white;
            var tag = Ui.Label(rt, $"{label} {count}", 24, Pal.Paper, TextAnchor.LowerCenter, FontStyle.Bold);
            Ui.Stretch(tag.rectTransform);
            tag.horizontalOverflow = HorizontalWrapMode.Overflow;
            var outline = tag.gameObject.AddComponent<Outline>();
            outline.effectColor = Pal.Ink;
            outline.effectDistance = new Vector2(3f, -3f);
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            button.onClick.AddListener(() => OpenOverlay("piles"));
        }

        private static string EndLabel(Snapshot snap) =>
            snap.Player.Beats == 0 && snap.Player.Spent >= Constants.FullBarMinSpend ? "End turn  (Full Bar)" : "End turn";

        private void BuildEnemies(Transform parent, Snapshot snap)
        {
            var row = Ui.Row(parent, "Enemies", 12);
            Ui.Size(row, h: EnemiesHeight);
            foreach (var e in snap.Enemies) EnemyPanel(row, e);
        }

        private void EnemyPanel(Transform row, EnemyView e)
        {
            bool target = _pendingCard != null;
            var panel = Ui.Panel(row, "enemy:" + e.Uid, Pal.Paper, target ? Pal.Accent : Pal.Ink, 4f, 10);
            Ui.Size(panel, flexW: 1f);
            panel.localRotation = Quaternion.Euler(0f, 0f, row.childCount % 2 == 0 ? -1.1f : 0.9f);
            var title = Ui.Label(panel, e.Name, 30, Pal.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Size(title, h: 44f, flexH: 0f);
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 16;
            title.resizeTextMaxSize = 34;
            Ui.ArtBox(panel, Art.Portrait(e.Image), Color.white, Pal.Paper2);
            if (e.Intent != null)
            {
                var intent = Ui.Label(panel, e.Intent.Text, 28, Pal.Danger, TextAnchor.MiddleCenter, FontStyle.Bold);
                Ui.Size(intent, h: 40f, flexH: 0f);
            }
            VoiceLine(panel, e.Voice, e.MaxVoice, Pal.Ink);
            string status = string.Join("  ", new[]
            {
                e.Brace > 0 ? $"Brace {e.Brace}" : null, e.Crack > 0 ? $"Crack {e.Crack}" : null,
                e.Mute > 0 ? $"Mute {e.Mute}" : null, e.Muffles ? "Muffles" : null,
            }.Where(s => s != null));
            if (status.Length > 0) Ui.Label(panel, status, 22, Concrete);
            if (target) Ui.Label(panel, "Tap to target", 22, Pal.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            var button = panel.gameObject.AddComponent<Button>();
            button.targetGraphic = panel.GetComponent<Image>();
            button.onClick.AddListener(() => OnEnemy(e.Uid));
        }

        private void OnEnemy(string uid)
        {
            if (_pendingCard == null) return;
            string card = _pendingCard;
            Act(() => _s.PlayCard(card, uid));
        }

        private void BuildAlly(Transform parent, AllyView ally)
        {
            var row = Ui.Row(parent, "Ally", 12);
            var portrait = Art.Portrait(ally.Image);
            Ui.Size(row, h: portrait != null ? AllyArt : -1f, flexH: 0f);
            if (portrait != null) Ui.Picture(row, portrait, AllyArt * 0.67f, AllyArt, "AllyArt");
            var label = Ui.Label(row, $"Ally: {ally.Name}  Voice {ally.Voice}/{ally.MaxVoice}{(ally.Taunt ? "  (draws attacks)" : "")}", Ui.Small, Pal.Good, TextAnchor.MiddleLeft);
            Ui.Size(label, flexW: 1f);
        }

        private void BuildPlayer(Transform parent, Snapshot snap)
        {
            var p = snap.Player;
            var row = Ui.Row(parent, "PlayerRow", 14);
            var stage = Art.Champion(_s.Champion);
            Ui.Size(row, h: stage != null ? StageHeight : -1f, flexH: 0f);
            if (stage != null) Ui.Picture(row, stage, StageWidth, StageHeight, "Stage");
            var panel = Ui.Column(row, "PlayerInfo", 8f);
            Ui.Size(panel, flexW: 1f);
            var head = Ui.Row(panel, "Tags", 10);
            Ui.Size(head, h: 56f, flexH: 0f);
            Ui.Tag(head, Cards.Champions[_s.Champion].Name, 34, -2f, dark: false);
            Ui.Tag(head, $"Voice {p.Voice}/{p.MaxVoice}", 28, 1.2f, dark: true);
            Ui.Bar(panel, p.MaxVoice <= 0 ? 0f : (float)p.Voice / p.MaxVoice, p.Voice * 4 <= p.MaxVoice ? Pal.Danger : Pal.Good);
            var slots = Ui.Row(panel, "Beats", 10);
            Ui.Size(slots, h: 56f, flexH: 0f);
            Ui.Tag(slots, $"Beats {p.Beats}/{p.Slots}", 26, -1f, dark: false);
            for (int i = 0; i < p.Slots; i++) Ui.Block(slots, "Slot", i < p.Beats ? Pal.Paper : Concrete, 48f, 48f);
            string extra = string.Join("   ", new[] { p.Brace > 0 ? $"Brace {p.Brace}" : null, p.Mute > 0 ? $"Mute {p.Mute}" : null, p.Lull > 0 ? $"Lull {p.Lull}" : null, p.AccentNext > 0 ? $"Accent {p.AccentNext}" : null }.Where(s => s != null));
            string chips = Chips(p.Extras, snap.Champion);
            string all = string.Join("   ", new[] { extra, chips }.Where(s => s.Length > 0));
            if (all.Length > 0) Ui.Tag(panel, all, 24, 0.6f, dark: false, anchor: TextAnchor.MiddleLeft);
        }

        private static string Chips(IReadOnlyDictionary<string, object> a, IReadOnlyDictionary<string, object> b)
        {
            var parts = new List<string>();
            foreach (var dict in new[] { a, b })
            {
                if (dict == null) continue;
                foreach (var kv in dict)
                {
                    string chip = Chip(kv.Key, kv.Value, dict);
                    if (chip != null) parts.Add(chip);
                }
            }
            return string.Join("   ", parts);
        }

        private static string Chip(string key, object value, IReadOnlyDictionary<string, object> dict)
        {
            if (key == "id" || key.EndsWith("Max") || key == "slots" || key == "replaysThisTurn") return null;
            string title = char.ToUpper(key[0]) + key.Substring(1);
            if (value is int n)
            {
                if (dict.TryGetValue(key + "Max", out object max)) return (int)max == 0 ? null : $"{title} {n}/{max}";
                return n == 0 ? null : $"{title} {n}";
            }
            if (value is string s) return $"{title} {s}";
            if (value is ICollection list) return list.Count == 0 ? null : $"{title} ({list.Count})";
            return null;
        }

        private void BuildLog(Transform parent)
        {
            var panel = Ui.Panel(parent, "Log", Pal.Paper2, null, 2f, 10);
            Ui.Size(panel, h: LogHeight);
            panel.localRotation = Quaternion.Euler(0f, 0f, -0.4f);
            var lines = _s.Log.Skip(Mathf.Max(0, _s.Log.Count - LogLines));
            foreach (string line in lines) Ui.Label(panel, line, 24, Pal.Ink);
        }

        private void BuildHand(Transform parent, Snapshot snap)
        {
            var content = Ui.Scroll(parent, "Hand", false, 14f, 8);
            Ui.Size(content.parent.parent, h: HandHeight, flexH: 1f);
            for (int i = 0; i < snap.Hand.Count; i++)
            {
                var v = snap.Hand[i];
                CardWidget(content, v, () => OnCard(v), CardWidth, CardHeight, picked: v.Uid == _pendingCard);
                content.GetChild(content.childCount - 1).localRotation = Quaternion.Euler(0f, 0f, Tilt[i % Tilt.Length]);
            }
        }

        private void OnCard(CardView v)
        {
            var enemies = _s.Run.Combat.Snapshot().Enemies;
            if (!v.Playable)
            {
                _toast = v.Reason;
                Render();
                return;
            }
            if (!v.NeedsTarget) { Act(() => _s.PlayCard(v.Uid)); return; }
            if (enemies.Count == 1) { Act(() => _s.PlayCard(v.Uid, enemies[0].Uid)); return; }
            _pendingCard = _pendingCard == v.Uid ? null : v.Uid;
            _toast = _pendingCard == null ? null : "Tap an enemy to target it";
            Render();
        }

        private void BuildChoice(ChoiceView c)
        {
            var shade = Ui.Node(_overlay, "ChoiceShade");
            Ui.Stretch(shade);
            shade.gameObject.AddComponent<Image>().color = Pal.Shade;
            var panel = Ui.Panel(shade, "Choice", Pal.Panel, Pal.Accent, 12f, 24);
            Ui.Stretch(panel);
            panel.offsetMin = new Vector2(30, 200);
            panel.offsetMax = new Vector2(-30, -200);
            Ui.Label(panel, c.Prompt, Ui.Heading, Pal.Text, TextAnchor.UpperLeft, FontStyle.Bold);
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
