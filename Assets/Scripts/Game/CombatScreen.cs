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
        private const float FanWidth = 290f;
        private const float FanHeight = 400f;
        private const float FanOverlap = -92f;
        private const float LiftRise = 70f;
        private const float LiftScale = 1.14f;
        private const float HandArt = 220f;
        private const float WideArt = 220f;
        private const float StageWidth = 210f;
        private const float StageHeight = 380f;
        private const float AllyArt = 134f;
        private static readonly Color Concrete = new Color32(0x6D, 0x6D, 0x70, 255);
        private static readonly float[] Tilt = { -1.4f, 1.1f, 0.5f, -0.8f };
        private static readonly Color Dimmed = new Color(0.5f, 0.5f, 0.5f, 1f);
        private static readonly Color Faint = new Color(0.32f, 0.32f, 0.32f, 1f);
        private const float EnemiesHeight = 450f;
        private const float PileSize = 150f;
        private const float HandHeight = 500f;
        private const float LogHeight = 100f;
        private const int LogLines = 3;
        private const string ChoosingState = "choosing";

        // ---- commun : bandeau et cartes -------------------------------------

        private void Hud(Transform parent, bool withButtons = true, bool onPaper = true)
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
            float room = wide ? width - WideArt - 80f : compact ? width + FanOverlap - 30f : width - 40f;
            var nameRow = Ui.Ransom(body, title, compact ? 30 : 34, room);
            Ui.Size(nameRow, h: 60f, flexH: 0f);
            if (compact) nameRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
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
            Hud(col, true, false);
            var floor = Ui.Paper(col, "Floor", Zine.Floor, true, false, 22f, 7);
            floor.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var floorRt = floor.rectTransform;
            floorRt.anchorMin = new Vector2(0f, 0f);
            floorRt.anchorMax = new Vector2(1f, 0f);
            floorRt.pivot = new Vector2(0.5f, 0f);
            floorRt.offsetMin = new Vector2(-24f, -24f);
            floorRt.sizeDelta = new Vector2(48f, HandHeight + PileSize + 70f);
            floor.transform.SetSiblingIndex(1);
            if (_toast != null) Ui.Label(col, _toast, Ui.Small, Pal.Accent);
            BuildEnemies(col, snap);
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
            end.GetComponent<Graphic>().color = new Color32(0x55, 0x55, 0x5A, 255);
            var endLabel = end.GetComponentInChildren<Text>();
            endLabel.font = Zine.Marker;
            endLabel.text = EndLabel(snap);
            endLabel.fontSize = 40;
            endLabel.color = Pal.Paper;
            AddKnobs(end.transform);
            end.interactable = snap.State == "player";
            if (snap.State == ChoosingState) BuildChoice(snap.Choice);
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

        /// <summary>Trois boutons d'ampli au-dessus du libellé, le dernier à l'accent du champion.</summary>
        private static void AddKnobs(Transform amp)
        {
            var row = Ui.Row(amp, "Knobs", 14);
            row.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(1f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.offsetMin = new Vector2(24f, -50f);
            row.offsetMax = new Vector2(-24f, -14f);
            row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            for (int i = 0; i < 3; i++)
            {
                var knob = Ui.Picture(row, Ui.DiscSprite, 34f, 34f, "Knob");
                knob.color = i == 2 ? Pal.Accent : Pal.Ink;
            }
        }

        private static string EndLabel(Snapshot snap) =>
            snap.Player.Beats == 0 && snap.Player.Spent >= Constants.FullBarMinSpend ? "Play the bar  (Full Bar)" : "Play the bar";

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
            AddShadow(panel.gameObject, 6f);
            Ui.Tape(panel, new Vector2(0f, 1f), new Vector2(56f, -6f), 110f, 36f, -32f);
            Ui.Tape(panel, new Vector2(1f, 1f), new Vector2(-56f, -6f), 110f, 36f, 30f);
            var title = Ui.Label(panel, e.Name, 30, Pal.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Size(title, h: 44f, flexH: 0f);
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 16;
            title.resizeTextMaxSize = 34;
            Ui.ArtBox(panel, Art.Portrait(e.Image), Color.white, Pal.Paper2);
            if (e.Intent != null)
            {
                var stamp = Ui.Panel(panel, "Intent", new Color(Pal.Paper.r, Pal.Paper.g, Pal.Paper.b, 0.88f), Pal.Danger, 0f, 4);
                stamp.localRotation = Quaternion.Euler(0f, 0f, -2.5f);
                Ui.Size(stamp, h: 52f, flexH: 0f);
                var intent = Ui.Label(stamp, e.Intent.Text, 28, Pal.Danger, TextAnchor.MiddleCenter, FontStyle.Bold);
                Ui.Size(intent, h: 44f, flexH: 0f);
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
            button.targetGraphic = panel.GetComponent<Graphic>();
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
            Ui.Size(row, h: StageHeight, flexH: 1f);
            if (stage != null) Ui.Picture(row, stage, StageWidth, StageHeight, "Stage");
            var panel = Ui.Column(row, "PlayerInfo", 8f);
            Ui.Size(panel, flexW: 1f);
            var head = Ui.Row(panel, "Tags", 10);
            Ui.Size(head, h: 60f, flexH: 0f);
            var nameTag = Ui.Tag(head, Cards.Champions[_s.Champion].Name, 34, -2f, dark: false);
            nameTag.font = Zine.Marker;
            Ui.Size(Ui.Label(panel, $"Voice {p.Voice}/{p.MaxVoice}", 34, p.Voice * 4 <= p.MaxVoice ? Pal.Danger : Pal.Accent, TextAnchor.MiddleLeft, FontStyle.Bold), h: 44f);
            Ui.Size(Ui.Label(panel, $"Brace {p.Brace}", 30, Pal.Text, TextAnchor.MiddleLeft, FontStyle.Bold), h: 40f);
            if (p.Mute > 0 || p.Lull > 0 || p.AccentNext > 0)
                Ui.Tag(panel, string.Join("   ", new[] { p.Mute > 0 ? $"Mute {p.Mute}" : null, p.Lull > 0 ? $"Lull {p.Lull}" : null, p.AccentNext > 0 ? $"Accent {p.AccentNext}" : null }.Where(s => s != null)), 24, 0.6f, dark: false, anchor: TextAnchor.MiddleLeft);
            var gap = Ui.Node(panel, "Gap");
            Ui.Size(gap, flexH: 1f);
            if (snap.Ally != null) Ui.Tag(panel, $"{snap.Ally.Name}  Voice {snap.Ally.Voice}/{snap.Ally.MaxVoice}{(snap.Ally.Taunt ? "  draws attacks" : "")}", 22, 0.8f, dark: false, anchor: TextAnchor.MiddleLeft);
            else Ui.Label(panel, "No ally on stage", 22, Pal.Text, TextAnchor.MiddleLeft);
            BuildMeter(row, p, snap);
            var slots = Ui.Row(parent, "Beats", 10);
            Ui.Size(slots, h: 70f, flexH: 0f);
            var strip = slots.gameObject.AddComponent<PaperGraphic>();
            strip.color = Pal.Paper2;
            strip.Configure(true, true, 7f, 20f, 5);
            slots.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(10, 10, 8, 8);
            slots.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            var beatsTag = Ui.Label(slots, $"BEATS {p.Beats}/{p.Slots}", 26, Pal.Ink, TextAnchor.MiddleCenter, FontStyle.Italic);
            Ui.Size(beatsTag, w: 190f, flexW: 0f);
            beatsTag.horizontalOverflow = HorizontalWrapMode.Overflow;
            for (int i = 0; i < p.Slots; i++)
            {
                var slot = Ui.Block(slots, "Slot", i < p.Beats ? Pal.Paper : Pal.Accent, 44f, 44f);
                var line = slot.gameObject.AddComponent<Outline>();
                line.effectColor = Pal.Ink;
                line.effectDistance = new Vector2(3f, -3f);
            }
        }

        /// <summary>L'ampli : une case par point de la jauge du champion, le nom de la posture en tampon.</summary>
        private void BuildMeter(Transform row, PlayerView p, Snapshot snap)
        {
            var chips = new List<string>();
            var cells = new List<(string Title, int Value, int Max)>();
            foreach (var dict in new[] { p.Extras, snap.Champion })
            {
                if (dict == null) continue;
                foreach (var kv in dict)
                {
                    if (kv.Value is int n && dict.TryGetValue(kv.Key + "Max", out object max) && (int)max > 0) cells.Add((char.ToUpper(kv.Key[0]) + kv.Key.Substring(1), n, (int)max));
                    else
                    {
                        string chip = Chip(kv.Key, kv.Value, dict);
                        if (chip != null) chips.Add(chip);
                    }
                }
            }
            var amp = Ui.Panel(row, "Amp", new Color32(0x16, 0x16, 0x18, 255), Pal.Ink, 6f, 12);
            Ui.Size(amp, w: 330f, h: 230f, flexW: 0f, flexH: 0f);
            AddShadow(amp.gameObject, 6f);
            foreach (var (title, value, max) in cells.Take(2))
            {
                var cellRow = Ui.Row(amp, "Cells", 4);
                Ui.Size(cellRow, h: 22f, flexH: 0f);
                int shown = Mathf.Min(max, 10);
                for (int i = 0; i < shown; i++) Ui.Size(Ui.Block(cellRow, "Cell", i < value * shown / max ? Pal.Accent : Concrete), h: 22f, flexW: 1f);
                var line = Ui.Tag(amp, $"{title} {value}/{max}", 22, -0.5f, dark: false);
                line.horizontalOverflow = HorizontalWrapMode.Overflow;
                Ui.Size(line.transform.parent, h: 44f, flexH: 0f);
            }
            foreach (string chip in chips.Take(4)) Ui.Label(amp, chip, 22, Pal.Paper, TextAnchor.MiddleCenter);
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
            var panel = Ui.Panel(parent, "Log", Zine.Tape, null, 2f, 14);
            Torn(panel, true, true, 9f, 3);
            Ui.Size(panel, h: LogHeight);
            panel.localRotation = Quaternion.Euler(0f, 0f, -0.4f);
            var lines = _s.Log.Skip(Mathf.Max(0, _s.Log.Count - LogLines));
            foreach (string line in lines) Ui.Label(panel, line, 24, Pal.Ink);
        }

        /// <summary>
        /// La main en éventail, comme le proto : cartes qui se recouvrent, nom en lettres découpées. Un premier appui soulève la carte
        /// (elle se lit en entier), un second la joue.
        /// </summary>
        private void BuildHand(Transform parent, Snapshot snap)
        {
            var content = Ui.Scroll(parent, "Hand", false, FanOverlap, 8);
            Ui.Size(content.parent.parent, h: HandHeight, flexH: 1f);
            var group = content.GetComponent<HorizontalLayoutGroup>();
            group.padding = new RectOffset(8, 8, (int)LiftRise, 8);
            group.childAlignment = TextAnchor.LowerCenter;
            group.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = content.GetComponentInParent<ScrollRect>();
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.viewport.GetComponent<RectMask2D>().padding = Vector4.zero;
            for (int i = 0; i < snap.Hand.Count; i++)
            {
                var v = snap.Hand[i];
                bool lifted = v.Uid == _lifted;
                CardWidget(content, "card:" + v.Uid, v.Name + (v.Temp ? " (temp)" : ""), v.Cost, TypeLine(v), CardText(v), !v.Playable, () => OnCard(v), FanWidth, lifted ? FanHeight + 60f : FanHeight, v.Uid == _pendingCard, Art.Card(v.Id, _s.Champion), compact: !lifted);
                var card = (RectTransform)content.GetChild(content.childCount - 1);
                card.localRotation = Quaternion.Euler(0f, 0f, lifted ? 0f : Tilt[i % Tilt.Length]);
                if (!lifted) continue;
                card.localScale = Vector3.one * LiftScale;
                var canvas = card.gameObject.AddComponent<Canvas>();
                canvas.overrideSorting = true;
                canvas.sortingOrder = 5;
                card.gameObject.AddComponent<GraphicRaycaster>();
            }
            if (_lifted != null && snap.Hand.All(h => h.Uid != _lifted)) _lifted = null;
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
            if (_lifted != v.Uid)
            {
                _lifted = v.Uid;
                _pendingCard = null;
                _toast = null;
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
