using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Lullbreakers.Engine;

namespace Lullbreakers.Game
{
    /// <summary>
    /// Panneaux de Fray (cœur cousu), Tarry (fenêtre de nuit), Crank (sampler), Pager (rack) et Silt (Sludge par ennemi) : un objet dessiné par champion,
    /// avec le texte écrit en toutes lettres à côté (kitPanels.js du prototype).
    /// </summary>
    public sealed partial class GameApp
    {
        private const float KitX = 211f, KitW = 163f, KitH = 125f;
        private static readonly Color PaperTone = new Color32(0xEF, 0xEC, 0xE4, 255);

        private static bool IsKitChampion(string id) => id == "fray" || id == "tarry" || id == "crank" || id == "pager" || id == "silt";

        private static Color AccentHi => Color.Lerp(Pal.Accent, Color.white, 0.4f);

        private static List<Dictionary<string, object>> Entries(IReadOnlyDictionary<string, object> c, string key) =>
            c != null && c.TryGetValue(key, out object v) && v is IEnumerable<Dictionary<string, object>> list ? list.ToList() : new List<Dictionary<string, object>>();

        private static string EnemyName(Snapshot snap, string uid) => snap.Enemies.FirstOrDefault(e => e.Uid == uid)?.Name;

        private static void Seg(Transform parent, float x1, float y1, float x2, float y2, float thick, Color color)
        {
            float dx = x2 - x1, dy = y2 - y1, len = Mathf.Sqrt(dx * dx + dy * dy);
            Fill(parent, "Seg", (x1 + x2) / 2f - len / 2f, (y1 + y2) / 2f - thick / 2f, len, thick, color, Mathf.Atan2(dy, dx) * Mathf.Rad2Deg);
        }

        private static Image Dot(Transform parent, float cx, float cy, float d, Color color)
        {
            var rt = Box(parent, "Dot", cx - d / 2f, cy - d / 2f, d, d);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Ui.DiscSprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static RectTransform Frame(Transform parent, float x, float y, float w, float h, Color border, Color fill, float edge = 1.6f)
        {
            var outer = Fill(parent, "Frame", x, y, w, h, border);
            Fill(outer, "Inner", edge, edge, w - 2f * edge, h - 2f * edge, fill);
            return outer;
        }

        private static Text KitText(Transform parent, string text, float px, Color color, float x, float y, float w, float h, TextAnchor anchor = TextAnchor.UpperLeft)
        {
            var t = Txt(parent, text, px, Ui.Font, color, anchor, x, y, w, h);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            return t;
        }

        // ---- Fray : le cœur cousu --------------------------------------------------------------------------

        private const float HeartViewW = 120f;
        private const float SeamCenterX = 60f, SeamSway = 4f, SeamBottomY = 90f, SeamTopY = 26f, StitchHalf = 7f;

        private static Sprite _heart;

        /// <summary>Cœur plein à bord franc (courbe implicite classique), généré une fois et teinté à l'usage.</summary>
        private static Sprite HeartSprite
        {
            get
            {
                if (_heart != null) return _heart;
                const int size = 128;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float px = (x + 0.5f - size / 2f) / (size * 0.36f), py = (y + 0.5f - size * 0.48f) / (size * 0.36f);
                        float a = px * px + py * py - 1f;
                        float f = a * a * a - px * px * py * py * py;
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - f * 6f)));
                    }
                tex.Apply();
                return _heart = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            }
        }

        private static Vector3 StitchPoint(int index, int count)
        {
            float t = (index + 0.5f) / count;
            float dx = SeamSway * 2f * Mathf.PI * Mathf.Cos(2f * Mathf.PI * t);
            float height = SeamBottomY - SeamTopY;
            return new Vector3(SeamCenterX + SeamSway * Mathf.Sin(2f * Mathf.PI * t), SeamBottomY - t * height, Mathf.Atan2(dx, height) * Mathf.Rad2Deg);
        }

        private void FrayPanel(Transform parent, IReadOnlyDictionary<string, object> c, Snapshot snap)
        {
            var panel = KitPanel(parent, PaperTone);
            int heartache = Int(c, "heartache"), max = Mathf.Max(1, Int(c, "heartacheMax"));
            bool halved = snap.Anthems.Any(a => a.Id == "perfectlyFine");
            int spend = heartache == 0 ? 0 : halved ? (heartache + 1) / 2 : heartache;
            const float heartW = 84f, heartH = 84f, heartX = 3f, heartY = 6f;
            float s = heartW / HeartViewW;
            Func<float, float, Vector2> at = (vx, vy) => new Vector2(heartX + vx * s, heartY + vy * s);
            var draw = Box(panel, "Heart", 0f, 0f, KitW, KitH);
            var ink = Box(draw, "Edge", heartX - 2f, heartY - 4f, heartW + 4f, heartH + 4f);
            var inkImg = ink.gameObject.AddComponent<Image>(); inkImg.sprite = HeartSprite; inkImg.color = Pal.Ink; inkImg.raycastTarget = false;
            foreach (var v in new[] { new[] { 66f, 28f, 96f, 8f }, new[] { 54f, 28f, 32f, 10f }, new[] { 80f, 20f, 104f, 16f } })
            {
                var a = at(v[0], v[1]); var b = at(v[2], v[3]);
                Seg(draw, a.x, a.y, b.x, b.y, 8f * s * 1.3f, Pal.Ink);
            }
            int vi = 0;
            foreach (var v in new[] { new[] { 66f, 28f, 96f, 8f }, new[] { 54f, 28f, 32f, 10f }, new[] { 80f, 20f, 104f, 16f } })
            {
                var a = at(v[0], v[1]); var b = at(v[2], v[3]);
                Seg(draw, a.x, a.y, b.x, b.y, 5f * s * 1.3f, vi++ == 0 ? new Color32(0xB4, 0x47, 0x3D, 255) : new Color32(0x6B, 0x7B, 0xB0, 255));
            }
            var body = Box(draw, "Body", heartX, heartY - 2f, heartW, heartH);
            var bodyImg = body.gameObject.AddComponent<Image>(); bodyImg.sprite = HeartSprite; bodyImg.color = new Color32(0xCF, 0x9A, 0x86, 255); bodyImg.raycastTarget = false;
            var tornGraphics = new List<Graphic>();
            for (int i = 0; i < max; i++)
            {
                var p = StitchPoint(i, max);
                var pos = at(p.x, p.y);
                bool on = i < heartache, torn = on && i >= heartache - spend;
                float len = StitchHalf * 2f * s;
                if (!on) { Fill(draw, "Off", pos.x - len / 2f, pos.y - 0.5f, len, 1f, new Color(Pal.Ink.r, Pal.Ink.g, Pal.Ink.b, 0.55f), p.z); continue; }
                if (torn)
                {
                    float off = len * 0.27f, piece = len * 0.42f;
                    float rad = p.z * Mathf.Deg2Rad;
                    foreach (float side in new[] { -1f, 1f })
                    {
                        float cx = pos.x + Mathf.Cos(rad) * off * side, cy = pos.y + Mathf.Sin(rad) * off * side;
                        Fill(draw, "TornEdge", cx - piece / 2f, cy - 2.4f, piece, 4.8f, Pal.Ink, p.z);
                        tornGraphics.Add(Fill(draw, "Torn", cx - piece / 2f, cy - 1.6f, piece, 3.2f, Pal.Accent, p.z).GetComponent<Image>());
                    }
                }
                else
                {
                    Fill(draw, "OnEdge", pos.x - len / 2f - 1f, pos.y - 2.8f, len + 2f, 5.6f, Pal.Ink, p.z);
                    Fill(draw, "On", pos.x - len / 2f, pos.y - 1.8f, len, 3.6f, Pal.Accent, p.z);
                }
            }
            if (tornGraphics.Count > 0)
            {
                var torn = Enumerable.Range(0, max).Where(i => i < heartache && i >= heartache - spend).ToList();
                var low = at(0f, StitchPoint(torn.First(), max).y); var high = at(0f, StitchPoint(torn.Last(), max).y);
                float bx = at(SeamCenterX + StitchHalf + 9f, 0f).x;
                Fill(draw, "Bracket", bx, high.y - 3f, 1.4f, low.y - high.y + 6f, Pal.Ink);
                Fill(draw, "BracketTop", bx - 4f, high.y - 3f, 5f, 1.4f, Pal.Ink);
                Fill(draw, "BracketBottom", bx - 4f, low.y + 2f, 5f, 1.4f, Pal.Ink);
                var m = draw.gameObject.AddComponent<KitMotion>();
                m.Mode = KitMotion.Kind.Blink; m.Targets = tornGraphics.ToArray(); m.A = Pal.Accent; m.B = AccentHi; m.Speed = 0.45f;
            }
            var plate = Frame(panel, 90f, 8f, 70f, 109f, Pal.Ink, PaperTone);
            KitText(plate, $"Heartache {heartache}/{max}", 12f, Pal.Ink, 4f, 3f, 62f, 30f);
            string scream = heartache == 0 ? "Scream: nothing to spend yet" : $"Scream: spends {spend} of {heartache}{(halved ? " (Perfectly Fine)" : "")}";
            KitText(plate, scream, 10f, Pal.Ink, 4f, 36f, 62f, 50f);
            if (heartache >= max) KitText(plate, "Heartache is full: more is lost", 9f, Pal.Ink, 4f, 86f, 62f, 20f);
        }

        private RectTransform KitPanel(Transform parent, Color fill)
        {
            var back = (RectTransform)parent;
            back.GetComponent<Image>().color = fill;
            return back;
        }

        // ---- Tarry : la fenêtre de nuit -------------------------------------------------------------------

        private static string StarKind(string kind)
        {
            switch (kind)
            {
                case "hit": return "Hit";
                case "hitAll": return "Hit all";
                case "guard": return "Brace";
                case "draw": return "Draw";
                case "crack": return "Crack";
                default: return kind;
            }
        }

        private void TarryPanel(Transform parent, IReadOnlyDictionary<string, object> c, Snapshot snap)
        {
            var panel = KitPanel(parent, new Color32(0x0A, 0x14, 0x40, 255));
            var sky = Entries(c, "sky").OrderBy(s => Int(s, "slot")).ToList();
            int capacity = Mathf.Max(1, Int(c, "capacity"));
            const float wx = 4f, wy = 4f, ww = 155f, wh = 72f, floorH = 12f, cardTop = 7f, cardH = 38f;
            var win = Frame(panel, wx, wy, ww, wh, Pal.Ink, new Color32(0x07, 0x10, 0x38, 255), 2f);
            foreach (var d in new[] { new Vector3(14f, 14f, 2.4f), new Vector3(50f, 10f, 2f), new Vector3(104f, 12f, 2.4f), new Vector3(138f, 26f, 2f), new Vector3(30f, 44f, 1.8f), new Vector3(8f, 60f, 1.8f), new Vector3(124f, 54f, 1.8f) })
                Dot(win, d.x, d.y, d.z, Color.white);
            float maxSlot = Mathf.Max(3, sky.Count == 0 ? 3 : sky.Max(s => Int(s, "slot")));
            float travel = wh - cardTop - cardH - floorH - 6f;
            float colW = (ww - 4f) / capacity;
            for (int i = 0; i < capacity; i++)
            {
                float cx = 2f + colW * (i + 0.5f);
                Dot(win, cx, 6f, 4f, AccentHi);
                if (i >= sky.Count) continue;
                var star = sky[i];
                int slot = Int(star, "slot");
                float level = maxSlot <= 1 ? 0f : Mathf.Clamp01((slot - 1f) / (maxSlot - 1f));
                float top = cardTop + (1f - level) * travel;
                Fill(win, "Thread", cx - 0.8f, 7f, 1.6f, top - 5f, PaperTone);
                float cw = Mathf.Min(colW - 3f, 42f);
                var hang = Box(win, "Hang", cx - cw / 2f, top, cw, cardH);
                var card = Frame(hang, 0f, 0f, cw, cardH, Pal.Ink, PaperTone, star.ContainsKey("starlight") && Int(star, "starlight") > 0 ? 3f : 1.8f);
                var kind = KitText(card, StarKind(Str(star, "kind")), 12f, Pal.Ink, 1f, 2f, cw - 2f, 16f, TextAnchor.UpperCenter);
                var amount = Txt(card, Int(star, "amount").ToString(), 16f, Ui.Display, Pal.Ink, TextAnchor.LowerCenter, 0f, cardH - 20f, cw, 18f);
                var sway = hang.gameObject.AddComponent<KitMotion>();
                sway.Mode = KitMotion.Kind.Sway; sway.Speed = 3.2f; sway.Amplitude = 3f; sway.Phase = i * 1.6f;
            }
            var floor = Fill(win, "Floor", 0f, wh - floorH - 4f, ww - 4f, floorH, new Color(0f, 0f, 0f, 0.5f));
            Fill(floor, "Dash", 0f, 0f, ww - 4f, 1.4f, AccentHi);
            KitText(floor, "NEXT TURN", 9f, PaperTone, 0f, 1f, ww - 4f, 11f, TextAnchor.UpperCenter);
            var tag = Fill(panel, "Plate", 4f, 79f, ww, 42f, PaperTone);
            KitText(tag, $"Night Sky {sky.Count}/{capacity}", 12f, Pal.Ink, 4f, 2f, ww - 8f, 15f).fontStyle = FontStyle.Bold;
            string effects = sky.Count == 0 ? "No star waiting" : string.Join(" · ", sky.Select(st => $"{StarKind(Str(st, "kind"))} {Int(st, "amount")}"));
            FitOneLine(KitText(tag, effects, 11f, Pal.Ink, 4f, 20f, ww - 8f, 16f), 8);
        }

        // ---- Crank : le sampler ---------------------------------------------------------------------------

        private static string SampleEffect(Dictionary<string, object> s)
        {
            int amount = Int(s, "amount"), times = Int(s, "times");
            switch (Str(s, "kind"))
            {
                case "attack": return $"{amount} dmg{(times > 1 ? $" x{times}" : "")}";
                case "brace": return $"Brace {amount}";
                case "mute":
                case "lull": return $"Mute {amount}";
                case "static": return $"Crack {amount}";
                case "sweep": return "Sweep";
                case "cadence": return $"Cadence {amount}";
                default: return Str(s, "kind");
            }
        }

        private void CrankPanel(Transform parent, IReadOnlyDictionary<string, object> c)
        {
            var panel = KitPanel(parent, new Color32(0x5C, 0x2A, 0x12, 255));
            var samples = Entries(c, "samples");
            int keep = Mathf.Max(1, Int(c, "keep"));
            bool remix = samples.Any(s => s.TryGetValue("remixes", out object r) && r is ICollection<string> l && l.Count > 0);
            var tape = Fill(panel, "Label", 6f, 6f, 96f, 18f, Zine.Tape, -1f);
            KitText(tape, $"Sampled {samples.Count}/{keep}", 12f, Pal.Ink, 4f, 1f, 90f, 16f);
            var vinyl = Dot(panel, 134f, 20f, 34f, new Color32(0x15, 0x15, 0x15, 255));
            Dot(vinyl.transform, 17f, 17f, 20f, new Color32(0x2B, 0x2B, 0x2B, 255));
            Dot(vinyl.transform, 17f, 17f, 14f, AccentHi);
            Dot(vinyl.transform, 17f, 17f, 4f, PaperTone);
            Fill(vinyl.transform, "Notch", 14f, 3f, 5f, 5f, PaperTone);
            if (remix) { var spin = vinyl.gameObject.AddComponent<KitMotion>(); spin.Mode = KitMotion.Kind.Spin; spin.Speed = 1.8f; }
            int pads = Mathf.Min(3, Mathf.Max(keep, samples.Count));
            const float padW = 47f, padH = 62f, gap = 5f;
            for (int i = 0; i < pads; i++)
            {
                float x = 6f + i * (padW + gap);
                bool filled = i < samples.Count;
                var pad = Frame(panel, x, 32f, padW, padH, filled ? Pal.Ink : new Color32(0x9A, 0x94, 0x8C, 255), filled ? new Color32(0x8A, 0x40, 0x16, 255) : new Color32(0x4A, 0x46, 0x42, 255), 2f);
                Txt(pad, (i + 1).ToString(), 10f, Ui.Display, PaperTone, TextAnchor.UpperLeft, 4f, 2f, 14f, 14f);
                Dot(pad, padW - 8f, 8f, 7f, filled ? AccentHi : new Color(0f, 0f, 0f, 0.35f));
                if (!filled) continue;
                var tag = Fill(pad, "Tag", 3f, 19f, padW - 6f, padH - 24f, Zine.Tape, i % 2 == 0 ? -1f : 1f);
                var t = KitText(tag, SampleEffect(samples[i]), 10f, Pal.Ink, 2f, 2f, padW - 10f, padH - 28f);
                t.fontStyle = FontStyle.Bold;
            }
            string note = samples.Count == 0 ? "No Sampled card in hand" : (Int(c, "sampledThisTurn") > 0 ? $"Sampled cards played this turn {Int(c, "sampledThisTurn")}" : null);
            if (note != null)
            {
                var plate = Fill(panel, "Plate", 6f, 100f, KitW - 12f, 20f, PaperTone);
                KitText(plate, note, 10f, Pal.Ink, 4f, 3f, KitW - 20f, 16f);
            }
        }

        // ---- Pager : le rack ----------------------------------------------------------------------------

        private static string EffectName(string id)
        {
            switch (id)
            {
                case "lowPass": return "Low-pass";
                case "bitcrush": return "Bitcrush";
                case "gate": return "Gate";
                case "boost": return "Boost";
                case "stereo": return "Stereo";
                case "compressor": return "Compressor";
                default: return id;
            }
        }

        private void PagerPanel(Transform parent, IReadOnlyDictionary<string, object> c, Snapshot snap)
        {
            var panel = KitPanel(parent, new Color32(0x23, 0x23, 0x27, 255));
            var rack = Entries(c, "rack");
            int capacity = Mathf.Max(1, Int(c, "capacity")), maxLevel = Mathf.Max(1, Int(c, "maxLevel"));
            KitText(panel, $"Rack {rack.Count}/{capacity}", 12f, PaperTone, 6f, 2f, 100f, 15f);
            KitText(panel, "ENEMY SIDE", 8.5f, new Color32(0xC4, 0xC4, 0xC9, 255), 16f, 16f, 66f, 10f);
            KitText(panel, "YOUR SIDE", 8.5f, new Color32(0xC4, 0xC4, 0xC9, 255), 82f, 16f, 66f, 10f, TextAnchor.UpperRight);
            const float unitH = 22f, unitGap = 2f, unitX = 4f, unitW = 155f;
            for (int i = 0; i < capacity; i++)
            {
                float y = 28f + i * (unitH + unitGap);
                var unit = Frame(panel, unitX, y, unitW, unitH, Pal.Ink, new Color32(0x9D, 0x9D, 0xA3, 255), 1.6f);
                foreach (float sx in new[] { 6f, unitW - 6f }) Dot(unit, sx, unitH / 2f, 6f, new Color32(0xC8, 0xC8, 0xCE, 255));
                if (i >= rack.Count)
                {
                    var empty = Fill(unit, "Empty", 12f, 2f, unitW - 24f, unitH - 4f, new Color32(0xD4, 0xD4, 0xD9, 255));
                    KitText(empty, $"{i + 1}. empty", 10f, Pal.Ink, 4f, 3f, 100f, 14f);
                    continue;
                }
                var plug = rack[i];
                bool you = Str(plug, "target") == "self";
                float half = (unitW - 24f) / 2f;
                float textX = you ? 12f + half : 12f, ctlX = you ? 12f : 12f + half;
                var text = Fill(unit, "Text", textX, 2f, half, unitH - 4f, new Color32(0xD4, 0xD4, 0xD9, 255));
                string aim = you ? "" : (EnemyName(snap, Str(plug, "target")) is string n ? " " + n : "");
                KitText(text, $"{i + 1}. {EffectName(Str(plug, "effect"))} {Int(plug, "level")}/{maxLevel}", 10f, Pal.Ink, 3f, 3f, half - 4f, 14f);
                var ctl = Fill(unit, "Controls", ctlX, 2f, half, unitH - 4f, new Color32(0x17, 0x17, 0x1A, 255));
                var knob = Dot(ctl, 10f, (unitH - 4f) / 2f, 11f, new Color32(0xB9, 0xB9, 0xC0, 255));
                Fill(knob.transform, "Pointer", 5f, 0.5f, 1.4f, 4.5f, Pal.Ink, (Int(plug, "level") - 1) * 60f - 30f);
                for (int l = 0; l < maxLevel; l++)
                    Dot(ctl, 26f + l * 11f, (unitH - 4f) / 2f, 6.5f, l < Int(plug, "level") ? Pal.Accent : new Color(1f, 1f, 1f, 0.16f));
            }
        }

        // ---- Silt : la Sludge de chaque ennemi ----------------------------------------------------------

        private static string SludgeState(IReadOnlyDictionary<string, object> extras, int bogAt)
        {
            if (Flag(extras, "furious")) return "Free and furious: acts twice";
            if (Flag(extras, "delayed")) return "Intent delayed";
            if (Flag(extras, "bogging")) return "Bogged down at its next action";
            return $"{Mathf.Max(0, bogAt - Int(extras, "sludge"))} more to bog";
        }

        private void SiltPanel(Transform parent, IReadOnlyDictionary<string, object> c, Snapshot snap)
        {
            var panel = KitPanel(parent, PaperTone);
            int bogAt = Mathf.Max(1, Int(c, "bogAt"));
            KitText(panel, $"Bog at {bogAt} Sludge", 12f, Pal.Ink, 6f, 2f, KitW - 12f, 15f);
            var plate = Fill(panel, "Plate", 4f, 18f, KitW - 8f, 28f, new Color32(0xDD, 0xD8, 0xCB, 255));
            KitText(plate, $"Bog: the enemy loses its action, Sludge -{Int(c, "bogCost")}, next intent -{Int(c, "bogMalus")}.", 9f, Pal.Ink, 4f, 2f, KitW - 16f, 24f);
            var rows = snap.Enemies.Where(e => e.Extras != null && e.Extras.ContainsKey("sludge")).ToList();
            if (rows.Count == 0)
            {
                KitText(plate, "No enemy left", 9f, Pal.Ink, 4f, 2f, KitW - 16f, 22f);
                return;
            }
            const float rowH = 28f, rowGap = 1f, rowW = KitW - 8f;
            for (int i = 0; i < rows.Count && i < 3; i++)
            {
                var e = rows[i];
                bool bogging = Flag(e.Extras, "bogging");
                float y = 49f + i * (rowH + rowGap), edge = bogging ? 3f : 1.6f;
                var row = Frame(panel, 4f, y, rowW, rowH, Pal.Ink, PaperTone, edge);
                KitText(row, e.Name, 9.5f, Pal.Ink, 4f, 1f, 92f, 11f);
                KitText(row, $"Sludge {Int(e.Extras, "sludge")}", 9.5f, Pal.Ink, rowW - 62f, 1f, 58f, 11f, TextAnchor.UpperRight);
                var gauge = Fill(row, "Gauge", 4f, 12f, rowW - 8f, 4.5f, Pal.Ink);
                float fraction = Mathf.Clamp01(Int(e.Extras, "sludge") / (float)bogAt);
                Fill(gauge, "Fill", 1f, 1f, (rowW - 10f) * fraction, 2.5f, Pal.Accent);
                KitText(row, SludgeState(e.Extras, bogAt), 8f, Pal.Ink, 4f, 17f, rowW - 8f, 10f);
            }
        }
    }
}
