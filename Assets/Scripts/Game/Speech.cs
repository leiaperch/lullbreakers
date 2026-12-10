using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Lullbreakers.Engine;

namespace Lullbreakers.Game
{
    /// <summary>Bulle de réplique en combat : qui parle, quoi, et la suite éventuelle.</summary>
    public sealed class Spoken
    {
        public string Speaker, Name, Text, Source, After;
        public int Priority;
        public double Until;
    }

    public sealed partial class GameApp
    {
        private const float BubbleSeconds = 3.6f, VoiceTail = 0.35f, BubbleMaxW = 260f, BubblePadX = 12f, BubbleFont = 13.6f;

        private Spoken _spoken;
        private RectTransform _bubbleLayer;
        private object _speechCombat;
        private SpeechContext _speech;
        private readonly Dictionary<string, double> _spokeAt = new Dictionary<string, double>();
        private readonly Dictionary<string, string> _spokeLast = new Dictionary<string, string>();
        private System.Random _talk = new System.Random();

        /// <summary>La réplique affichée (null quand rien ne parle).</summary>
        public Spoken Spoken => _spoken;

        private static double Clock => Time.realtimeSinceStartupAsDouble;

        /// <summary>Remet la parole à zéro : au premier événement d'un nouveau combat et quand on quitte le combat.</summary>
        private void ResetSpeech(object combat)
        {
            _speechCombat = combat;
            _speech = new SpeechContext { Champion = _s?.Champion ?? "rasp" };
            _spoken = null;
            _spokeAt.Clear();
            _spokeLast.Clear();
            VoicePlayer.StopLine();
        }

        private void Hear(GameEvent e)
        {
            if (_s == null || _s.Run.Stage != MapStage.Combat) return;
            var combat = _s.Run.Combat;
            bool fresh = !ReferenceEquals(_speechCombat, combat);
            if (fresh) ResetSpeech(combat);
            var snap = combat.Snapshot();
            var c = _speech;
            foreach (var en in snap.Enemies) c.Enemies[en.Uid] = en.Id;
            c.Ally = snap.Ally?.Id;
            c.Voice = snap.Player.Voice;
            c.Turn = snap.Turn;
            c.Now = Clock;
            c.Choir = Int(snap.Champion, "choir");
            c.Crowd = Int(snap.Champion, "crowd");
            if (e.Type == "turn") c.Played = 0;
            if (e.Type == "play") c.Played++;
            if (fresh) Say(new GameEvent { Type = "combatStart" }, c);
            Say(e, c);
        }

        private void Say(GameEvent e, SpeechContext c)
        {
            string group = VoiceLines.GroupFor(e, c);
            if (group == null) return;
            string source = e.Get<string>("enemy") ?? e.Get<string>("target");
            Speak(group, source, c);
        }

        /// <summary>Dit une réplique du groupe si le rythme et la priorité le permettent ; vrai quand elle s'affiche.</summary>
        private bool Speak(string group, string source, SpeechContext c)
        {
            var (priority, cooldown, chance) = VoiceLines.Rules[group];
            if (_spoken != null && Clock < _spoken.Until && priority <= _spoken.Priority) return false;
            if (cooldown > 0 && _spokeAt.TryGetValue(group, out double last) && Clock - last < cooldown / 1000.0) return false;
            if (chance >= 0f && _talk.NextDouble() >= chance) return false;
            var options = VoiceLines.Variants(group, c.Champion);
            if (options.Count == 0) return false;
            if (options.Count > 1 && _spokeLast.TryGetValue(group, out string before)) options = options.Where(o => o.Id != before).ToList();
            var line = options[_talk.Next(options.Count)];
            _spokeLast[group] = line.Id;
            _spokeAt[group] = Clock;
            string speaker = VoiceLines.SpeakerOf(line.Id);
            if (group == "keena_choir") c.ChoirSaidAt = Clock;
            if (group == "bodge_scrap") c.ScrapSaidTurn = c.Turn;
            if (group == "rally_fall") c.FallSaidTurn = c.Turn;
            if (group.EndsWith("_low")) c.LowSaid = true;
            float spoken = VoicePlayer.Line(speaker, line.Id);
            _spoken = new Spoken
            {
                Speaker = speaker,
                Name = VoiceLines.SpeakerNames.TryGetValue(speaker, out string name) ? name : speaker,
                Text = line.Text,
                Source = source,
                After = VoiceLines.FollowUp(group, c),
                Priority = priority,
                Until = Clock + (spoken > 0f ? spoken + VoiceTail : BubbleSeconds),
            };
            return true;
        }

        /// <summary>Où poser la bulle : à droite du champion, au-dessus de l'allié, sur l'affiche d'un ennemi.</summary>
        private (float X, float Y, string Tail, float Tip) BubbleSpot(Spoken s, Snapshot snap, float w, float h)
        {
            if (VoiceLines.IsChampion(s.Speaker)) return (108f, 220f - TopPx, "left", 30f);
            if (s.Speaker == "nightjar") return (Mathf.Clamp(150f, 8f, 374f - w), 346f - TopPx - h - 8f, "bottom", 70f);
            int n = snap.Enemies.Count;
            int i = s.Source != null ? snap.Enemies.ToList().FindIndex(en => en.Uid == s.Source) : -1;
            if (i < 0) i = Mathf.Max(0, snap.Enemies.ToList().FindIndex(en => en.Id == VoiceLines.EnemyOf(s.Speaker)));
            float col = n == 3 ? 111f : 168f, step = n == 1 ? 0f : n == 2 ? 182f : 121f;
            float left = 195f - (n - 1) * step / 2f - col / 2f + i * step;
            float centre = left + col / 2f;
            float x = Mathf.Clamp(centre - w / 2f, 8f, 386f - w);
            return (x, 66f - TopPx + 142f * 0.45f - h / 2f, "top", Mathf.Clamp(centre - x, 14f, w - 14f));
        }

        /// <summary>Bulle du proto : bandelette de ruban déchirée, penchée de 1,5°, « NOM : réplique » en un paragraphe, pointe vers celui qui parle.</summary>
        private void BuildBubble(Transform layer, Snapshot snap)
        {
            if (_spoken == null) return;
            if (Application.isPlaying && Clock >= _spoken.Until) { _spoken = null; return; }
            var s = _spoken;
            string markup = $"<b>{s.Name.ToUpperInvariant()}:</b> {s.Text}";
            var probe = Txt(layer, markup, BubbleFont, Ui.Font, Pal.Ink, TextAnchor.UpperLeft, 0f, 0f, 10f, 10f);
            probe.supportRichText = true;
            probe.horizontalOverflow = HorizontalWrapMode.Overflow;
            float wide = probe.preferredWidth / K;
            Object.DestroyImmediate(probe.gameObject);
            float w = Mathf.Min(BubbleMaxW, wide + 2f * BubblePadX + 4f);
            probe = Txt(layer, markup, BubbleFont, Ui.Font, Pal.Ink, TextAnchor.UpperLeft, 0f, 0f, w - 2f * BubblePadX, 10f);
            probe.supportRichText = true;
            probe.horizontalOverflow = HorizontalWrapMode.Wrap;
            probe.lineSpacing = 1.1f;
            float h = probe.preferredHeight / K + 8f;
            Object.DestroyImmediate(probe.gameObject);
            var (x, y, tail, tip) = BubbleSpot(s, snap, w, h);
            const float t = 11f;
            float tx = tail == "left" ? x - t / 2f + 1f : x + tip - t / 2f;
            float ty = tail == "top" ? y - t / 2f + 1f : tail == "bottom" ? y + h - t / 2f - 1f : y + tip - t / 2f;
            var tailBox = Fill(layer, "Tail", tx, ty, t, t, Zine.Tape, 45f);
            tailBox.GetComponent<Image>().raycastTarget = false;
            var body = Sheet(layer, "Bubble", x, y, w, h, Zine.Tape, -1.5f, true, true, 2f, 61);
            var words = Txt(body, markup, BubbleFont, Ui.Font, Pal.Ink, TextAnchor.UpperLeft, BubblePadX, 3f, w - 2f * BubblePadX, h - 4f);
            words.supportRichText = true;
            words.horizontalOverflow = HorizontalWrapMode.Wrap;
            words.verticalOverflow = VerticalWrapMode.Overflow;
            words.lineSpacing = 1.1f;
            if (!Motion.Reduced) body.gameObject.AddComponent<Pop>();
            double left = s.Until - Clock;
            if (Application.isPlaying) body.gameObject.AddComponent<Expire>().Init((float)left, () => EndBubble(s));
        }

        /// <summary>Force une réplique du groupe (tests et captures) en ignorant délai et hasard, puis redessine.</summary>
        public bool SayForTest(string group, string source = null)
        {
            if (_s == null || _s.Run.Stage != MapStage.Combat) return false;
            if (!ReferenceEquals(_speechCombat, _s.Run.Combat)) ResetSpeech(_s.Run.Combat);
            _spoken = null;
            _spokeAt.Clear();
            foreach (var en in _s.Run.Combat.Snapshot().Enemies) _speech.Enemies[en.Uid] = en.Id;
            for (int i = 0; i < 50 && !Speak(group, source, _speech); i++) { }
            Render();
            return _spoken != null;
        }

        /// <summary>Ouvre la fenêtre du deck (tests et captures).</summary>
        public void OpenDeckForTest() => OpenOverlay("deck");

        private void EndBubble(Spoken s)
        {
            if (_spoken != s) return;
            _spoken = null;
            if (_bubbleLayer == null || _s == null || _s.Run.Stage != MapStage.Combat) return;
            string next = s.After;
            if (next != null && Speak(next, s.Source, _speech)) _spoken.Source ??= s.Source;
            Clear(_bubbleLayer);
            BuildBubble(_bubbleLayer, _s.Run.Combat.Snapshot());
        }
    }
}
