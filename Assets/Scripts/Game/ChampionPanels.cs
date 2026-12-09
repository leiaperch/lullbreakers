using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Lullbreakers.Engine;

namespace Lullbreakers.Game
{
    /// <summary>Panneau de mécanique propre à chaque champion, à la place de l'ampli de Rasp (`combatView.js`, #paint*).</summary>
    public sealed partial class GameApp
    {
        private const float PanelW = 112f;

        private static int Int(IReadOnlyDictionary<string, object> d, string key) => d != null && d.TryGetValue(key, out object v) && v is int n ? n : 0;

        private static string Str(IReadOnlyDictionary<string, object> d, string key) => d != null && d.TryGetValue(key, out object v) ? v as string : null;

        private static bool Flag(IReadOnlyDictionary<string, object> d, string key) => d != null && d.TryGetValue(key, out object v) && v is bool b && b;

        private static Text PanelLine(Transform amp, string text, float y, float h, float px = 10.5f, Font font = null, Color? color = null)
        {
            var t = Txt(amp, text, px, font ?? Ui.Font, color ?? Cream, TextAnchor.UpperLeft, 6f, y, PanelW - 12f, h);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            return t;
        }

        /// <summary>Dessine le panneau du champion de `snap` dans `amp` ; faux pour Rasp, qui garde l'ampli.</summary>
        private bool BuildChampionPanel(Transform amp, Snapshot snap)
        {
            var c = _championPreview ?? snap.Champion;
            switch (Str(c, "id"))
            {
                case "bodge": BodgePanel(amp, c); return true;
                case "keena": KeenaPanel(amp, c); return true;
                case "lathe": LathePanel(amp, c, snap); return true;
                case "rally": RallyPanel(amp, c); return true;
                case "mend": MendPanel(amp, c); return true;
                default: return false;
            }
        }

        private void BodgePanel(Transform amp, IReadOnlyDictionary<string, object> c)
        {
            PanelLine(amp, "Cards this turn", 8f, 14f);
            FitOneLine(PanelLine(amp, Int(c, "playedThisTurn").ToString(), 22f, 40f, 34f, Zine.Marker, Pal.Accent), 14);
            PanelLine(amp, $"Deck {Int(c, "deckSize")} · floor {Int(c, "floor")}", 70f, 16f);
            PanelLine(amp, $"Scraps in hand {Int(c, "scraps")}", 92f, 28f);
        }

        private void KeenaPanel(Transform amp, IReadOnlyDictionary<string, object> c)
        {
            int choir = Int(c, "choir");
            const int shownMax = 8;
            int shown = Mathf.Min(choir, shownMax);
            float bar = 9f, gap = 3f;
            for (int i = 0; i < shown; i++)
            {
                float h = 12f + i * 5f;
                Fill(amp, "Voice", 8f + i * (bar + gap), 62f - h + 8f, bar, h, Pal.Accent);
            }
            FitOneLine(PanelLine(amp, $"Choir {choir}", 76f, 18f, 14f, Zine.Marker), 8);
            PanelLine(amp, $"Burned {Int(c, "burnedCount")}", 96f, 16f);
        }

        private void LathePanel(Transform amp, IReadOnlyDictionary<string, object> c, Snapshot snap)
        {
            var machine = c != null && c.TryGetValue("machine", out object m) ? m as IList<Dictionary<string, object>> : null;
            int slots = Mathf.Max(1, Int(c, "slots"));
            int used = machine?.Count ?? 0;
            PanelLine(amp, $"Machine {used}/{slots}", 6f, 14f, 11.5f, Zine.Marker);
            float rowH = Mathf.Min(24f, 100f / slots);
            for (int i = 0; i < slots; i++)
            {
                var row = Fill(amp, "Slot", 6f, 24f + i * (rowH + 2f), PanelW - 12f, rowH, used > i ? Cream : new Color(Cream.r, Cream.g, Cream.b, 0.18f));
                var entry = used > i ? machine[i] : null;
                string label = entry == null ? $"{i + 1}" : $"{i + 1} {Cards.ById[Str(entry, "cardId")].Name}  x{Int(entry, "loops")}";
                var t = Txt(row, label, 9f, Ui.Font, entry == null ? Cream : Pal.Ink, TextAnchor.MiddleLeft, 4f, 0f, PanelW - 20f, rowH);
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
            }
        }


        private int _rallyLifts;
        private IReadOnlyDictionary<string, object> _championPreview;

        /// <summary>Captures seulement : remplace les données du panneau du champion (le moteur n'est pas touché).</summary>
        public void PreviewChampion(IReadOnlyDictionary<string, object> data)
        {
            _championPreview = data;
            Render();
        }

        /// <summary>Dix places : debout (encre), couchée (tombée, grisée) ou libre (contour). Un X rouge marque les relevés.</summary>
        private void RallyPanel(Transform amp, IReadOnlyDictionary<string, object> c)
        {
            int crowd = Int(c, "crowd"), fallen = Int(c, "fallen"), lifts = Int(c, "lifts"), max = Mathf.Max(1, Int(c, "max"));
            int raised = lifts > _rallyLifts ? lifts - _rallyLifts : 0;
            if (lifts < _rallyLifts) raised = 0;
            int firstRaised = crowd - Mathf.Min(raised, crowd);
            _rallyLifts = lifts;
            const int perRow = 5;
            const float rowH = 31f, figW = 14.5f, figH = 29f;
            int rows = (max + perRow - 1) / perRow;
            var strip = Sheet(amp, "Crowd", 4f, 4f, PanelW - 8f, rows * rowH + 3f, Cream, 0f, true, true, 1.5f, 77);
            float cell = (PanelW - 16f) / perRow;
            for (int i = 0; i < max; i++)
            {
                bool standing = i < crowd, down = !standing && i < crowd + fallen;
                int pose = CrowdArt.PoseOf(i);
                float cx = 4f + (i % perRow) * cell + cell / 2f, top = 1.5f + (i / perRow) * rowH;
                var box = Box(strip, standing ? "stand" : down ? "down" : "free", cx - figW / 2f, down ? top + rowH - figH / 2f - figW / 2f - 1f : top + 1f, figW, figH, 0f);
                var img = box.gameObject.AddComponent<Image>();
                img.raycastTarget = false;
                img.sprite = standing || down ? CrowdArt.Figure(pose) : CrowdArt.Empty(pose);
                img.color = standing ? Pal.Ink : down ? new Color(Pal.Ink.r, Pal.Ink.g, Pal.Ink.b, 0.6f) : new Color(Pal.Ink.r, Pal.Ink.g, Pal.Ink.b, 0.75f);
                if (down)
                {
                    box.localRotation = Quaternion.Euler(0f, 0f, i % 2 == 0 ? -90f : 90f);
                    box.localScale = Vector3.one * 0.68f;
                }
                else if (standing && i >= firstRaised && i < crowd && raised > 0) box.gameObject.AddComponent<Raise>();
                if (standing && i < lifts) Txt(box, "X", 17f, Zine.Marker, RedInk, TextAnchor.MiddleCenter, 0f, 5f, figW, 18f);
            }
            PanelLine(amp, $"Crowd {crowd} · down {fallen} · lifted {lifts}", rows * rowH + 10f, 26f);
            if (crowd > 0) PanelLine(amp, Flag(c, "singalong") ? $"Singalong: the chant hits every enemy for {crowd}" : $"The chant hits one enemy for {crowd}", rows * rowH + 37f, 26f, 9.5f);
        }

        private void MendPanel(Transform amp, IReadOnlyDictionary<string, object> c)
        {
            int chain = Int(c, "chain"), max = Mathf.Max(1, Int(c, "max"));
            float cell = (PanelW - 12f) / max;
            for (int i = 0; i < max; i++)
            {
                var link = Fill(amp, "Link", 6f + i * cell + 1f, 8f, cell - 2f, 18f, i < chain ? Pal.Accent : new Color(Cream.r, Cream.g, Cream.b, 0.18f));
                Txt(link, (i + 1).ToString(), 9f, Zine.Marker, i < chain ? Pal.Ink : Cream, TextAnchor.MiddleCenter, 0f, 0f, cell - 2f, 18f);
            }
            string voice = Str(c, "lastVoice");
            string voiceName = voice == "clean" ? "Clean" : voice == "scream" ? "Scream" : voice == "any" ? "Any" : "none yet";
            PanelLine(amp, $"Chain {chain}/{max} · last voice {voiceName}", 32f, 28f);
            var notes = new List<string>();
            if (Flag(c, "keeps")) notes.Add("Open Council: the Chain stays between turns.");
            if (Flag(c, "feud")) notes.Add("The End of the Feud: any order raises the Chain.");
            if (Int(c, "signs") > 0) notes.Add($"All Clans Sign: the next Breakdown counts the Chain x{1 << Int(c, "signs")}.");
            if (notes.Count > 0) PanelLine(amp, string.Join(" ", notes), 62f, 58f, 9f);
        }
    }
}
