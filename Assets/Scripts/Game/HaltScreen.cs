using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Lullbreakers.Engine;

namespace Lullbreakers.Game
{
    /// <summary>Réplique du visiteur de la halte : une par champion et par halte (docs/repliques-haltes.md), voix `<champion>_halt_<n>`.</summary>
    public static class HaltLines
    {
        private static readonly Dictionary<string, string[]> Texts = new Dictionary<string, string[]>
        {
            { "rasp", new[] { "Heard the hammer stop from here. Sit, you're shaking.", "Ears still ringing? Good. Means they still work." } },
            { "keena", new[] { "Still breathing, sweetheart? The Bailiff isn't. Come sit with me.", "Furnace is out, love. Rest your bones, I'll mind the candles." } },
            { "lathe", new[] { "One bailiff down. They'll print another by Monday. Eat.", "Furnace cools in an hour. Factory reopens in two. Take this." } },
            { "bodge", new[] { "You flattened him? Sit, sit! I made a chair out of a door!", "Furnace guy's toast. Toast! Get it? Here, I fixed this. Mostly." } },
            { "rally", new[] { "You still standing? Good. Who's next on your list?", "Burns all over. Show me your hands. Who's patching you?" } },
            { "mend", new[] { "Hell's bells, kid, you did it. Sit before you fall.", "Three clans owe you a drink for that furnace. I'm collecting." } },
            { "fray", new[] { "Pardon me. I believe you've just ended a man's career. Tea?", "Excuse the mess, it's my heart. You must be exhausted. Sit." } },
            { "tarry", new[] { "When he fell, the whole street went flat. I liked it.", "The furnace hums lower now. Almost a lullaby. Lie down." } },
            { "crank", new[] { "Eviction notice? ...Nah. Return to sender. Sit down.", "Heat. ...Gone. Cold now. Eat something." } },
            { "pager", new[] { "Bailiff's offline. Wow. Tragic. Anyway, who wants snacks?", "Furnace boss rage-quit. Classic. Free loot, don't tell the city." } },
            { "silt", new[] { "Bailiff's down? Sit. Water's warm, more or less.", "Furnace is out. Fish come back when it's quiet. Rest." } },
        };

        public static string Id(string champion, int halt) => $"{champion}_halt_{halt}";

        public static string Text(string champion, int halt) => Texts[champion][halt - 1];
    }

    /// <summary>Le visiteur entre par le côté : fondu et glissement en 0,4 s, ease-out.</summary>
    public sealed class HaltVisitorEntry : MonoBehaviour
    {
        public const float Seconds = 0.4f, SlideFraction = 0.35f;

        public Image Target;
        public float StartOffset;
        private float _t;
        private Vector2 _home;

        private void Start()
        {
            _home = Target.rectTransform.anchoredPosition;
            Apply(0f);
        }

        private void Update()
        {
            if (_t >= Seconds) return;
            _t += Time.unscaledDeltaTime;
            Apply(Mathf.Clamp01(_t / Seconds));
        }

        private void Apply(float k)
        {
            float ease = 1f - Mathf.Pow(1f - k, 2.2f);
            Target.rectTransform.anchoredPosition = _home + new Vector2(-StartOffset * (1f - ease), 0f);
            Target.color = new Color(1f, 1f, 1f, ease);
        }
    }

    public sealed partial class GameApp
    {
        private const float HaltSceneMinHeight = 560f;
        private object _haltSpokenFor;

        private void BuildHalt()
        {
            var run = _s.Run;
            var col = NewScreen("Halt");
            Hud(col);
            if (run.HaltPhase == HaltPhases.Pick) { HaltPick(col); return; }
            if (run.HaltPhase == HaltPhases.Remove) { HaltRemove(col); return; }
            Ui.Label(col, "A BREATHER", Ui.Title, Pal.AccentInk, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(col, $"+{run.HaltHealed} Voice. {Cards.Champions[run.HaltVisitor].Name} is waiting by the road.", Ui.Body, Pal.Ink, TextAnchor.MiddleCenter);
            BuildHaltScene(col, run.HaltNumber, run.HaltVisitor);
            string line = HaltLines.Text(run.HaltVisitor, run.HaltNumber);
            BuildSpeakerBubble(col, Cards.Champions[run.HaltVisitor].Name, line);
            if (!ReferenceEquals(_haltSpokenFor, run.HaltVisitors))
            {
                _haltSpokenFor = run.HaltVisitors;
                VoicePlayer.Line(run.HaltVisitor, HaltLines.Id(run.HaltVisitor, run.HaltNumber));
            }
            var gifts = run.HaltGifts();
            for (int i = 0; i < gifts.Count; i++)
            {
                int index = i;
                var b = Ui.Button(col, "gift:" + gifts[i].Id, gifts[i].Label, () => Act(() => _s.ChooseHaltGift(index)), primary: i == 0, height: 150f, size: 38);
                b.interactable = gifts[i].Enabled;
            }
            Ui.Button(col, "leave", "No thanks, keep walking", () => Act(_s.LeaveHalt), height: 110f, size: Ui.Body);
        }

        /// <summary>Fond de route de la halte, découpe du visiteur en bas au milieu.</summary>
        private void BuildHaltScene(Transform col, int number, string visitor)
        {
            var scene = Ui.ArtBox(col, Art.Halt(number), Color.white, Pal.Paper2);
            Ui.Size(scene, h: HaltSceneMinHeight, flexH: 1f);
            var cutout = Art.Champion(visitor);
            if (cutout == null) return;
            var node = Ui.Node(scene, "Visitor");
            node.anchorMin = new Vector2(0f, 0f);
            node.anchorMax = new Vector2(1f, 0.94f);
            node.pivot = new Vector2(0.5f, 0f);
            node.offsetMin = node.offsetMax = Vector2.zero;
            var image = node.gameObject.AddComponent<Image>();
            image.sprite = cutout;
            image.preserveAspect = true;
            image.raycastTarget = false;
            if (Motion.Reduced) return;
            var entry = node.gameObject.AddComponent<HaltVisitorEntry>();
            entry.Target = image;
            entry.StartOffset = 1080f * HaltVisitorEntry.SlideFraction;
        }

        private void HaltPick(Transform col)
        {
            var run = _s.Run;
            Ui.Label(col, run.RewardChoices.Count > 0 && Cards.ById[run.RewardChoices[0]].Type == CardType.Ally ? "Pick an ally" : "Pick a rare card", Ui.Heading, Pal.Ink, TextAnchor.MiddleCenter);
            var list = Ui.Scroll(col, "Choices", true, 14f);
            Ui.Size(list.parent.parent, flexH: 1f);
            foreach (string id in run.RewardChoices)
            {
                string pick = id;
                DefCardWidget(list, "pick:" + id, id, () => Act(() => _s.PickHaltCard(pick)), WideCard, WideCardHeight);
            }
            Ui.Button(col, "back", "Back", () => Act(_s.BackToHaltGifts));
        }

        private void HaltRemove(Transform col)
        {
            var run = _s.Run;
            Ui.Label(col, run.HaltRemovalsLeft == 1 ? "Remove 1 more card" : $"Remove {run.HaltRemovalsLeft} cards", Ui.Heading, Pal.Ink, TextAnchor.MiddleCenter);
            var list = Ui.Scroll(col, "Deck", true, 10f);
            Ui.Size(list.parent.parent, flexH: 1f);
            foreach (var entry in run.Deck)
            {
                string uid = entry.Uid;
                Ui.Button(list, "remove:" + uid, entry.Name, () => Act(() => _s.HaltRemoveCard(uid)), size: Ui.Body, height: 100f);
            }
        }
    }
}
