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
            var c = snap.Champion;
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
            PanelLine(amp, Int(c, "playedThisTurn").ToString(), 22f, 40f, 34f, Zine.Marker, Pal.Accent);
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
            PanelLine(amp, $"Choir {choir}", 76f, 18f, 14f, Zine.Marker);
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

        private void RallyPanel(Transform amp, IReadOnlyDictionary<string, object> c)
        {
            int crowd = Int(c, "crowd"), fallen = Int(c, "fallen"), max = Mathf.Max(1, Int(c, "max"));
            float cell = (PanelW - 12f) / max;
            for (int i = 0; i < max; i++)
            {
                var color = i < crowd ? Pal.Accent : i < crowd + fallen ? new Color(Cream.r, Cream.g, Cream.b, 0.45f) : new Color(Cream.r, Cream.g, Cream.b, 0.12f);
                float h = i < crowd ? 26f : i < crowd + fallen ? 10f : 6f;
                Fill(amp, "Fig", 6f + i * cell + 1f, 40f - h, cell - 2f, h, color);
            }
            PanelLine(amp, $"Crowd {crowd} · down {fallen} · lifted {Int(c, "lifts")}", 46f, 28f);
            if (crowd > 0) PanelLine(amp, Flag(c, "singalong") ? $"Singalong: the chant hits every enemy for {crowd}" : $"The chant hits one enemy for {crowd}", 76f, 44f, 9.5f);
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
