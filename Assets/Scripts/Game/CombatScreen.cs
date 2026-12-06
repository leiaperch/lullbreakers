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
        private const float CardHeight = 450f;
        private const float EnemiesHeight = 400f;
        private const float HandHeight = 470f;
        private const float LogHeight = 170f;
        private const int LogLines = 4;
        private const string ChoosingState = "choosing";

        // ---- commun : bandeau et cartes -------------------------------------

        private void Hud(Transform parent, bool withButtons = true)
        {
            var run = _s.Run;
            var row = Ui.Row(parent, "Hud", 12);
            Ui.Size(row, h: 84f);
            string where = run.Stage == MapStage.Campfire && run.ForcedCampfire
                ? $"{GameText.District(run.District)}  last fire"
                : $"{GameText.District(run.District)}  {Mathf.Min(run.Crossroad, run.Config.CrossroadsPerDistrict)}/{run.Config.CrossroadsPerDistrict}";
            var left = Ui.Label(row, $"{where}\nGold {run.Gold}", Ui.Small, Pal.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Size(left, flexW: 1f);
            if (!withButtons) return;
            var piles = _s.Run.Stage == MapStage.Combat
                ? Ui.Button(row, "piles", "Piles", () => OpenOverlay("piles"), size: Ui.Small, height: 80f)
                : null;
            if (piles != null) Ui.Size(piles, w: 170f);
            Ui.Size(Ui.Button(row, "deck", "Deck", () => OpenOverlay("deck"), size: Ui.Small, height: 80f), w: 170f);
            Ui.Size(Ui.Button(row, "menu", "Menu", () => OpenOverlay("abandon"), size: Ui.Small, height: 80f), w: 170f);
        }

        private void VoiceLine(Transform parent, int voice, int max)
        {
            Ui.Label(parent, $"Voice {voice}/{max}", Ui.Body, Pal.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Bar(parent, max <= 0 ? 0f : (float)voice / max, voice * 4 <= max ? Pal.Danger : Pal.Good);
        }

        /// <summary>Une carte : nom, coût, type, texte. `onClick` null pour une carte qu'on ne fait que lire.</summary>
        private void CardWidget(Transform parent, string name, string title, int? cost, string type, string text, bool dim, System.Action onClick, float width, float height, bool picked = false)
        {
            var panel = Ui.Panel(parent, name, dim ? Pal.Panel : Pal.PanelHi, picked ? Pal.Accent : Pal.Line, 6f, 16);
            Ui.Size(panel, width, height);
            var top = Ui.Row(panel, "Top", 8);
            Ui.Size(top, h: 64f);
            var nameLabel = Ui.Label(top, title, 32, dim ? Pal.Dim : Pal.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Size(nameLabel, flexW: 1f);
            var costLabel = Ui.Label(top, cost.HasValue ? cost.Value.ToString() : "-", 52, dim ? Pal.Dim : Pal.Accent, TextAnchor.MiddleRight, FontStyle.Bold);
            Ui.Size(costLabel, w: 60f);
            Ui.Label(panel, type, 24, Pal.Dim);
            Ui.Label(panel, text, 28, dim ? Pal.Dim : Pal.Text);
            if (onClick == null) return;
            var button = panel.gameObject.AddComponent<Button>();
            button.targetGraphic = panel.GetComponent<Image>();
            button.onClick.AddListener(() => onClick());
        }

        private void CardWidget(Transform parent, CardView v, System.Action onClick, float width, float height, bool picked = false) =>
            CardWidget(parent, "card:" + v.Uid, v.Name + (v.Temp ? " (temp)" : ""), v.Cost, TypeLine(v), CardText(v), !v.Playable, onClick, width, height, picked);

        private static string TypeLine(CardView v) => v.AllyVoice.HasValue ? $"{v.Type}, Voice {v.AllyVoice}" : $"{v.Type}";

        private static string CardText(CardView v) => string.IsNullOrEmpty(v.Reason) || v.Playable ? v.Text : $"{v.Text}\n[{v.Reason}]";

        private static string DefText(string id) => Cards.ById[id].Text;

        private void DefCardWidget(Transform parent, string name, string id, System.Action onClick, float width, float height, string footer = null)
        {
            var d = Cards.ById[id];
            string type = d.AllyVoice.HasValue ? $"{d.Type}, Voice {d.AllyVoice}" : $"{d.Type}, {d.Rarity}";
            CardWidget(parent, name, d.Name, d.Cost, type, footer == null ? d.Text : d.Text + "\n" + footer, false, onClick, width, height);
        }

        // ---- combat ---------------------------------------------------------

        private void BuildCombat()
        {
            var combat = _s.Run.Combat;
            var snap = combat.Snapshot();
            var col = Ui.Column(_content, "Combat", 10, 24);
            Ui.Stretch(col);
            Hud(col);
            if (_toast != null) Ui.Label(col, _toast, Ui.Small, Pal.Accent);
            BuildEnemies(col, snap);
            if (snap.Ally != null) Ui.Label(col, $"Ally: {snap.Ally.Name}  Voice {snap.Ally.Voice}/{snap.Ally.MaxVoice}{(snap.Ally.Taunt ? "  (draws attacks)" : "")}", Ui.Small, Pal.Good);
            BuildPlayer(col, snap);
            BuildLog(col);
            BuildHand(col, snap);
            var end = Ui.Button(col, "end", EndLabel(snap), () => Act(_s.EndTurn), primary: true, height: 130f);
            end.interactable = snap.State == "player";
            if (snap.State == ChoosingState) BuildChoice(snap.Choice);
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
            var panel = Ui.Panel(row, "enemy:" + e.Uid, Pal.Panel, target ? Pal.Accent : Pal.Danger, 6f, 14);
            Ui.Size(panel, flexW: 1f);
            Ui.Label(panel, e.Name, 30, Pal.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            VoiceLine(panel, e.Voice, e.MaxVoice);
            string status = string.Join("  ", new[]
            {
                e.Brace > 0 ? $"Brace {e.Brace}" : null, e.Crack > 0 ? $"Crack {e.Crack}" : null,
                e.Mute > 0 ? $"Mute {e.Mute}" : null, e.Muffles ? "Muffles" : null,
            }.Where(s => s != null));
            if (status.Length > 0) Ui.Label(panel, status, 24, Pal.Dim);
            if (e.Intent != null) Ui.Label(panel, "Next: " + e.Intent.Text, 28, Pal.Danger, TextAnchor.UpperLeft, FontStyle.Bold);
            if (target) Ui.Label(panel, "Tap to target", 24, Pal.Accent);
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

        private void BuildPlayer(Transform parent, Snapshot snap)
        {
            var p = snap.Player;
            var panel = Ui.Panel(parent, "Player", Pal.PanelHi, Pal.Line, 6f, 14);
            VoiceLine(panel, p.Voice, p.MaxVoice);
            string beats = $"Beats {p.Beats}/{p.Slots}";
            string extra = string.Join("   ", new[] { p.Brace > 0 ? $"Brace {p.Brace}" : null, p.Mute > 0 ? $"Mute {p.Mute}" : null, p.Lull > 0 ? $"Lull {p.Lull}" : null, p.AccentNext > 0 ? $"Accent {p.AccentNext}" : null }.Where(s => s != null));
            Ui.Label(panel, beats + (extra.Length > 0 ? "   " + extra : ""), Ui.Body, Pal.Accent, TextAnchor.UpperLeft, FontStyle.Bold);
            string chips = Chips(p.Extras, snap.Champion);
            if (chips.Length > 0) Ui.Label(panel, chips, Ui.Small, Pal.Text);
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
            var panel = Ui.Panel(parent, "Log", Pal.Panel, null, 2f, 10);
            Ui.Size(panel, h: LogHeight);
            var lines = _s.Log.Skip(Mathf.Max(0, _s.Log.Count - LogLines));
            foreach (string line in lines) Ui.Label(panel, line, 24, Pal.Dim);
        }

        private void BuildHand(Transform parent, Snapshot snap)
        {
            var content = Ui.Scroll(parent, "Hand", false, 14f, 8);
            Ui.Size(content.parent.parent, h: HandHeight, flexH: 1f);
            foreach (var card in snap.Hand)
            {
                var v = card;
                CardWidget(content, v, () => OnCard(v), CardWidth, CardHeight, picked: v.Uid == _pendingCard);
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
