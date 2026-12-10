using System;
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
                case "fray": FrayPanel(amp, c); return true;
                case "tarry": TarryPanel(amp, c); return true;
                case "crank": CrankPanel(amp, c); return true;
                case "pager": PagerPanel(amp, c); return true;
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

        private int _keenaChoir;

        /// <summary>Hauteur d'une voix sur la portée (0 = ligne du bas, 8 = ligne du haut) : les voix paires dans le grave, les impaires à l'octave, comme keenaVoicing.js.</summary>
        private static int NoteStep(int voice) => voice % 2 == 0 ? voice / 2 : 5 + voice / 2;

        /// <summary>Le Choir sur une portée : une note noire par voix en accord, les voix brûlées en contour barré.</summary>
        private void KeenaPanel(Transform amp, IReadOnlyDictionary<string, object> c)
        {
            const int shownMax = 8, burnedMax = 4;
            const float lineGap = 8f, bottom = 52f, headW = 8f, headH = 6.5f, spacing = 8.2f;
            int choir = Int(c, "choir"), burned = Int(c, "burnedCount");
            int shown = Mathf.Min(choir, shownMax), burnedShown = Mathf.Min(burned, burnedMax);
            int fresh = choir > _keenaChoir ? choir - _keenaChoir : 0;
            _keenaChoir = choir;
            var strip = Sheet(amp, "Staff", 4f, 4f, PanelW - 8f, 66f, Cream, 0f, true, true, 1.5f, 91);
            for (int l = 0; l < 5; l++)
                Fill(strip, "Line", 4f, bottom - l * lineGap - 0.6f + 4f, PanelW - 16f, 1.3f, Pal.Ink, l % 2 == 0 ? 0.3f : -0.3f);
            float stepH = lineGap / 2f;
            Func<int, float, float> y = (step, _) => bottom + 4f - step * stepH;
            DrawNotes(strip, "Voice", shown, 11f, spacing, true, fresh, y, headW, headH);
            DrawNotes(strip, "Burnt", burnedShown, 79f, 7.5f, false, 0, y, 7f, 6f);
            FitOneLine(PanelLine(amp, $"Choir {choir}", 74f, 18f, 14f, Zine.Marker), 8);
            PanelLine(amp, $"Burned {burned}", 96f, 16f);
        }

        /// <summary>Les notes se posent en arpège, chacune à droite de la précédente : deux notes voisines dans la portée sont toujours à registres éloignés, aucune ne recouvre l'autre.</summary>
        private static void DrawNotes(Transform strip, string name, int count, float x0, float spacing, bool active, int fresh, Func<int, float, float> y, float headW, float headH)
        {
            for (int i = 0; i < count; i++)
            {
                float cx = x0 + i * spacing, cy = y(NoteStep(i), 0f);
                var note = Box(strip, name, cx - headW / 2f, cy - headH / 2f, headW, headH, 0f);
                var img = note.gameObject.AddComponent<Image>();
                img.raycastTarget = false;
                img.sprite = active ? NoteArt.Solid : NoteArt.Ring;
                img.color = active ? Pal.Ink : new Color(Pal.Ink.r, Pal.Ink.g, Pal.Ink.b, 0.85f);
                if (active && i >= count - fresh) note.gameObject.AddComponent<Pop>();
                if (!active) Fill(note, "Strike", -1f, headH / 2f - 0.7f, headW + 2f, 1.4f, RedInk, 35f);
            }
        }

        private const int NotchesMax = 6;
        private const float GhostSeconds = 1.2f;
        private List<Dictionary<string, object>> _machinePrev = new List<Dictionary<string, object>>();
        private readonly List<(Dictionary<string, object> Entry, int Index, float Until)> _ghosts = new List<(Dictionary<string, object>, int, float)>();

        /// <summary>Cartes sorties de la Machine depuis le dernier rendu : elles restent un instant en fantôme à la place d'une case vide.</summary>
        private List<(Dictionary<string, object> Entry, int Index)> MachineGhosts(IList<Dictionary<string, object>> now)
        {
            float t = Time.realtimeSinceStartup;
            var uids = new HashSet<string>(now.Select(e => Str(e, "uid")));
            if (!Motion.Reduced)
                for (int i = 0; i < _machinePrev.Count; i++)
                    if (!uids.Contains(Str(_machinePrev[i], "uid")) && !_ghosts.Any(g => Str(g.Entry, "uid") == Str(_machinePrev[i], "uid")))
                        _ghosts.Add((_machinePrev[i], i, t + GhostSeconds));
            _ghosts.RemoveAll(g => g.Until <= t || uids.Contains(Str(g.Entry, "uid")));
            _machinePrev = now.ToList();
            return _ghosts.Select(g => (g.Entry, g.Index)).ToList();
        }

        /// <summary>La Machine : cases numérotées, la plus ancienne en premier ; chaque carte porte ses boucles en crans.</summary>
        private void LathePanel(Transform amp, IReadOnlyDictionary<string, object> c, Snapshot snap)
        {
            var machine = c != null && c.TryGetValue("machine", out object m) && m is IList<Dictionary<string, object>> list ? list : new List<Dictionary<string, object>>();
            int slots = Mathf.Max(1, Int(c, "slots"));
            var ghosts = MachineGhosts(machine);
            if (ghosts.Count > 0) amp.gameObject.AddComponent<Expire>().Init(GhostSeconds, Render);
            var items = machine.Select(e => (Entry: e, Ghost: false, Number: 0)).ToList();
            foreach (var g in ghosts) items.Insert(Mathf.Min(g.Index, items.Count), (g.Entry, true, 0));
            PanelLine(amp, $"Machine {machine.Count}/{slots}", 6f, 14f, 11.5f, Zine.Marker);
            const int cols = 2;
            int rows = (Mathf.Max(slots, items.Count) + cols - 1) / cols;
            float gap = 3f, w = (PanelW - 12f - gap) / cols, h = Mathf.Min(48f, (98f - gap * (rows - 1)) / rows);
            for (int i = 0; i < Mathf.Max(slots, items.Count); i++)
            {
                float x = 6f + (i % cols) * (w + gap), y = 24f + (i / cols) * (h + gap);
                if (i >= items.Count) { EmptySlot(amp, i + 1, x, y, w, h); continue; }
                MachineSlot(amp, items[i].Entry, items[i].Ghost, i + 1, x, y, w, h, snap);
            }
        }

        private static void EmptySlot(Transform amp, int shown, float x, float y, float w, float h)
        {
            var slot = Sheet(amp, "Slot", x, y, w, h, new Color(Cream.r, Cream.g, Cream.b, 0.14f), 0f, true, true, 1f, 40 + shown);
            Txt(slot, shown.ToString(), 11f, Zine.Marker, new Color(Cream.r, Cream.g, Cream.b, 0.5f), TextAnchor.UpperLeft, 4f, 2f, 16f, 14f);
        }

        private void MachineSlot(Transform amp, Dictionary<string, object> entry, bool ghost, int shown, float x, float y, float w, float h, Snapshot snap)
        {
            var slot = Sheet(amp, ghost ? "Ghost" : "Slot", x, y, w, h, Cream, shown % 2 == 0 ? 0.8f : -0.8f, true, true, 1.2f, 40 + shown);
            if (ghost) slot.gameObject.AddComponent<CanvasGroup>().alpha = 0.45f;
            int loops = Int(entry, "loops");
            Txt(slot, shown.ToString(), 11f, Zine.Marker, RedInk, TextAnchor.UpperLeft, 4f, 2f, 12f, 13f);
            var name = Txt(slot, Cards.ById[Str(entry, "cardId")].Name, 9f, Ui.Font, Pal.Ink, TextAnchor.UpperLeft, 15f, 3f, w - 18f, 12f);
            FitOneLine(name, 14);
            Txt(slot, $"x{loops}", 10f, Zine.Marker, Pal.Ink, TextAnchor.UpperRight, w - 24f, h - 14f, 21f, 12f);
            int shownNotches = Mathf.Min(loops, NotchesMax);
            for (int n = 0; n < shownNotches; n++)
            {
                var frame = Fill(slot, "Notch", 4f + n * 6f, h - 14f, 5f, 9f, Pal.Ink);
                Fill(frame, "Fill", 1f, 1f, 3f, 7f, Pal.Accent);
            }
            if (loops > NotchesMax) Txt(slot, $"+{loops - NotchesMax}", 8f, Ui.Font, Pal.Ink, TextAnchor.MiddleLeft, 4f + NotchesMax * 6f, h - 15f, 12f, 11f);
            string target = entry.TryGetValue("target", out object tg) ? tg as string : null;
            if (target != null)
            {
                string who = snap.Enemies.FirstOrDefault(e => e.Uid == target)?.Name ?? "next enemy";
                FitOneLine(Txt(slot, "→ " + who, 8f, Ui.Font, Pal.Ink, TextAnchor.UpperLeft, 4f, 16f, w - 8f, 10f), 12);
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

        private void FrayPanel(Transform amp, IReadOnlyDictionary<string, object> c)
        {
            PanelLine(amp, "Heartache", 8f, 14f);
            FitOneLine(PanelLine(amp, $"{Int(c, "heartache")}/{Int(c, "heartacheMax")}", 22f, 40f, 34f, Zine.Marker, Pal.Accent), 14);
            PanelLine(amp, "Lost Voice turns into Heartache; screamed cards spend it.", 70f, 50f, 9f);
        }

        private static List<Dictionary<string, object>> Entries(IReadOnlyDictionary<string, object> c, string key) =>
            c != null && c.TryGetValue(key, out object v) && v is IEnumerable<Dictionary<string, object>> list ? list.ToList() : new List<Dictionary<string, object>>();

        private void TarryPanel(Transform amp, IReadOnlyDictionary<string, object> c)
        {
            var sky = Entries(c, "sky");
            PanelLine(amp, "Night Sky", 6f, 14f);
            FitOneLine(PanelLine(amp, $"{sky.Count}/{Int(c, "capacity")}", 18f, 30f, 24f, Zine.Marker, Pal.Accent), 14);
            for (int i = 0; i < Mathf.Min(sky.Count, 5); i++)
            {
                var star = sky[i];
                string light = Int(star, "starlight") > 0 ? $" +{Int(star, "starlight")}" : "";
                PanelLine(amp, $"{Int(star, "slot") + 1}. {Str(star, "kind")} {Int(star, "amount")}{light}", 50f + i * 14f, 14f, 9.5f);
            }
            if (sky.Count == 0) PanelLine(amp, "Cards wait here, then fall a turn later, stronger.", 50f, 50f, 9f);
        }

        private void CrankPanel(Transform amp, IReadOnlyDictionary<string, object> c)
        {
            var samples = Entries(c, "samples");
            PanelLine(amp, "Sampled", 6f, 14f);
            FitOneLine(PanelLine(amp, $"{samples.Count}/{Int(c, "keep")}", 18f, 30f, 24f, Zine.Marker, Pal.Accent), 14);
            for (int i = 0; i < Mathf.Min(samples.Count, 5); i++)
            {
                var sample = samples[i];
                string times = Int(sample, "times") > 1 ? $" x{Int(sample, "times")}" : "";
                string remix = sample.TryGetValue("remixes", out object r) && r is ICollection<string> list && list.Count > 0 ? $" +{list.Count}" : "";
                PanelLine(amp, $"{Str(sample, "kind")} {Int(sample, "amount")}{times}{remix}", 50f + i * 14f, 14f, 9.5f);
            }
            if (samples.Count == 0) PanelLine(amp, "Sample the enemy's next move, Remix it, play it back.", 50f, 50f, 9f);
        }

        private void PagerPanel(Transform amp, IReadOnlyDictionary<string, object> c)
        {
            var rack = Entries(c, "rack");
            int capacity = Mathf.Max(1, Int(c, "capacity"));
            PanelLine(amp, "Rack", 6f, 14f);
            FitOneLine(PanelLine(amp, $"{rack.Count}/{capacity}", 18f, 30f, 24f, Zine.Marker, Pal.Accent), 14);
            for (int i = 0; i < capacity; i++)
            {
                if (i >= rack.Count) { PanelLine(amp, $"{i + 1}. empty", 50f + i * 14f, 14f, 9.5f, null, Pal.Dim); continue; }
                var plug = rack[i];
                string aim = Str(plug, "target") == "self" ? "you" : "foe";
                PanelLine(amp, $"{i + 1}. {Str(plug, "effect")} L{Int(plug, "level")} > {aim}", 50f + i * 14f, 14f, 9.5f);
            }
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
