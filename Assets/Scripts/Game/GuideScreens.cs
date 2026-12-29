using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Lullbreakers.Engine;

namespace Lullbreakers.Game
{
    /// <summary>
    /// Le combat d'essai guidé (proto : guideUi.js, guideFlow.js) : la bulle de guide au-dessus du combat avec la zone qu'elle montre
    /// cerclée, le bouton « Try a fight » des champions verrouillés, et la fenêtre « Keep ? » qui clôt l'essai.
    /// Un combat guidé ne passe ni par la sauvegarde ni par le compte : il ne rapporte et ne coûte rien.
    /// </summary>
    public sealed partial class GameApp
    {
        private const string OverlayKeep = "keep";
        private const float GuideBandCss = 128f;
        private const float GuideGapCss = 6f;
        private const float CombatDesignCss = 693f - TopPx;
        private const float GuideRingCss = 4f;

        private sealed class GuidedFight
        {
            public string Champion;
            public bool Trial;
            public View From;
            public string Detail;
            /// <summary>L'événement de fin de tutoriel a déjà été envoyé pour ce combat.</summary>
            public bool Reported;
        }

        private GuidedFight _fight;
        private string _keepFor;
        private bool _keepConfirm;
        private Coroutine _holdTimer;

        /// <summary>Un combat guidé est ouvert (tests).</summary>
        public bool GuidedOpen => _fight != null;
        /// <summary>Le combat guidé est un essai d'un champion verrouillé (tests).</summary>
        public bool GuidedTrial => _fight != null && _fight.Trial;

        // ---- départ et sortie --------------------------------------------------

        /// <summary>Ouvre le combat guidé de ce champion depuis l'écran courant ; un champion verrouillé le fait en essai.</summary>
        private void StartGuided(string champion)
        {
            if (!Guides.Has(champion)) return;
            View from = _view == View.Help ? _helpFrom : _view == View.Run && _fight != null ? _fight.From : _view;
            string detail = _view == View.Run && _fight != null ? _fight.Detail : _detail;
            BeginGuided(champion, !ProfileRules.IsUnlocked(FreshProfile(), champion), from, detail);
        }

        private void BeginGuided(string champion, bool trial, View from, string detail)
        {
            StopHold();
            if (_s != null) _s.Heard -= OnHeard;
            _fight = new GuidedFight { Champion = champion, Trial = trial, From = from, Detail = detail };
            _s = new GameSession((uint)_seeds.Next(1, int.MaxValue), champion);
            _s.Heard += OnHeard;
            _s.StartGuided();
            GameServices.Track(AnalyticsEvents.TutorialBegin, new AnalyticsParam(AnalyticsEvents.Champion, champion));
            _recorded = true;
            _gains = default;
            _doubled = false;
            _champion = champion;
            _view = View.Run;
            _overlayKind = null;
            _keepFor = null;
            Render();
        }

        /// <summary>Quitte le combat guidé. Un essai ouvre la fenêtre Keep sur l'écran d'où il est parti ; sinon on y revient, ou la run commence.</summary>
        private void LeaveGuided(bool startRun)
        {
            var fight = _fight;
            if (fight == null) return;
            StopHold();
            _s.Heard -= OnHeard;
            _s = null;
            _fight = null;
            if (startRun)
            {
                BeginRun(fight.Champion);
                return;
            }
            ReturnFrom(fight);
            if (fight.Trial) OfferKeep(fight.Champion);
        }

        private void ReturnFrom(GuidedFight fight)
        {
            _confirm = null;
            _note = null;
            _overlayKind = null;
            if (fight.From == View.Menu || fight.From == View.Help)
            {
                ShowSelect(fight.Champion);
                return;
            }
            _view = fight.From;
            _detail = fight.Detail;
            Render();
        }

        // ---- fenêtre Keep ---------------------------------------------------------

        private void OfferKeep(string champion)
        {
            if (ProfileRules.IsUnlocked(FreshProfile(), champion))
            {
                _note = $"{Cards.Champions[champion].Name} is already yours.";
                Render();
                return;
            }
            _keepFor = champion;
            _keepConfirm = false;
            OpenOverlay(OverlayKeep);
        }

        private void KeepChampion(string id)
        {
            string name = Cards.Champions[id].Name;
            _overlayKind = null;
            _keepFor = null;
            if (Mutate(p => ProfileRules.BuyChampion(p, id))) TrackChampionPurchase(id);
            else
            {
                _note = $"{name} could not be unlocked: not enough cassettes.";
                Render();
                return;
            }
            ShowSelect(id);
            _note = $"{name} is yours.";
            Render();
        }

        private void KeepOverlay()
        {
            string id = _keepFor;
            if (id == null || !Cards.Champions.ContainsKey(id)) return;
            string name = Cards.Champions[id].Name;
            int price = ProfileConstants.ChampionPrice;
            int missing = price - _profile.Cassettes;
            bool can = missing <= 0;
            var shade = Ui.Node(_overlay, "Keep");
            Ui.Stretch(shade);
            var dim = shade.gameObject.AddComponent<Image>();
            dim.color = Pal.Shade;
            var panel = Ui.Panel(shade, "Window", Pal.Paper, Pal.Ink, 22f, 40);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(960f, 0f);
            panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var drop = panel.gameObject.AddComponent<Shadow>();
            drop.effectColor = Pal.Accent;
            drop.effectDistance = new Vector2(10f, -10f);
            Ui.Label(panel, $"Keep {name}?", Ui.Heading, Pal.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            if (!can)
            {
                var need = Ui.Label(panel, $"Need {missing} more cassettes", Ui.Small, Pal.Danger, TextAnchor.UpperLeft, FontStyle.Bold);
                need.name = "keep-need";
            }
            var status = Ui.Label(panel, _keepConfirm ? $"Press again to spend {price} cassettes on {name}." : "", Ui.Small, Pal.Ink);
            status.name = "keep-status";
            string text = _keepConfirm ? $"Confirm: spend {price} cassettes" : $"Unlock for {price} cassettes";
            var unlock = Ui.Button(panel, "keep-unlock", text, () =>
            {
                if (_keepConfirm) KeepChampion(id);
                else { _keepConfirm = true; Render(); }
            }, primary: can, size: Ui.Small, height: 110f);
            Ui.IconOn(unlock, Art.Icon("cassette"));
            unlock.interactable = can;
            if (!can) unlock.GetComponentInChildren<Text>().color = Disabled;
            Ui.Button(panel, "keep-later", "Later", CloseOverlay, size: Ui.Small, height: 110f);
            Ui.Label(panel, ProfileRules.TierOfChampion(id) > 0 ? $"Or reach Setlist tier {ProfileRules.TierOfChampion(id)} to open {name} for free." : $"{name} is sold by the dealer only.", Ui.Small, Pal.Ink);
            if (Application.isPlaying && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(panel.Find("keep-later").gameObject);
        }

        // ---- attente de la victoire ----------------------------------------------------

        private void StopHold()
        {
            if (_holdTimer != null) StopCoroutine(_holdTimer);
            _holdTimer = null;
        }

        private IEnumerator HoldThenKeep()
        {
            yield return new WaitForSecondsRealtime(Guides.TrialWonHoldSeconds);
            _holdTimer = null;
            if (_fight != null) LeaveGuided(false);
        }

        /// <summary>Tests : l'écran de victoire d'un essai a tenu son temps, la fenêtre Keep s'ouvre.</summary>
        public void ReleaseHoldForTest() => LeaveGuided(false);

        // ---- bulle de guide --------------------------------------------------------------

        private enum GuideMode { Step, Free, Waiting, Won, Lost }

        private GuideMode GuideState(Snapshot snap, out GuideFlow.Now now)
        {
            now = default;
            string result = _s.Run.Combat.Result;
            if (result == "won") return GuideMode.Won;
            if (result == "lost") return GuideMode.Lost;
            var current = _s.Guide.Current(snap.Turn);
            if (current == null) return GuideMode.Free;
            now = current.Value;
            return now.Waiting ? GuideMode.Waiting : GuideMode.Step;
        }

        /// <summary>Pose la bulle en haut du contenu, réduit le combat sous elle, et cerne ce que l'étape montre.</summary>
        private void BuildGuide(RectTransform combat, Snapshot snap)
        {
            var mode = GuideState(snap, out var now);
            float height = _content.rect.height > 100f ? _content.rect.height : ReferenceHeight - TopbarHeight;
            float below = height / K - GuideBandCss - GuideGapCss;
            combat.pivot = new Vector2(0.5f, 1f);
            combat.offsetMax = new Vector2(0f, -(GuideBandCss + GuideGapCss) * K);
            combat.localScale = Vector3.one * Mathf.Min(1f, below / CombatDesignCss);
            BuildGuideBand(mode, now);
            if (mode == GuideMode.Won && !_fight.Reported)
            {
                _fight.Reported = true;
                GameServices.Track(AnalyticsEvents.TutorialComplete, new AnalyticsParam(AnalyticsEvents.Champion, _fight.Champion));
            }
            if (mode == GuideMode.Won && _fight.Trial && _holdTimer == null && Application.isPlaying) _holdTimer = StartCoroutine(HoldThenKeep());
            if (mode != GuideMode.Step) return;
            var target = GuideTarget(combat, now.Step.Target, snap);
            if (target != null) GuideRing(target);
        }

        private void BuildGuideBand(GuideMode mode, GuideFlow.Now now)
        {
            var band = Ui.Node(_content, "Guide");
            band.anchorMin = new Vector2(0f, 1f);
            band.anchorMax = Vector2.one;
            band.pivot = new Vector2(0.5f, 1f);
            band.offsetMin = new Vector2(8f * K, -GuideBandCss * K);
            band.offsetMax = new Vector2(-8f * K, 0f);
            var bubble = Ui.Node(band, "Bubble");
            Ui.Stretch(bubble);
            bubble.gameObject.AddComponent<PaperGraphic>().color = Pal.Paper;
            Ui.Hard(bubble.gameObject, 3f, 0f);
            var shadow = bubble.gameObject.AddComponent<Shadow>();
            shadow.effectColor = Pal.Accent;
            shadow.effectDistance = new Vector2(5f * K, -5f * K);
            string count = mode == GuideMode.Step ? $"Step {now.Number} of {_s.Guide.Total}" : "";
            string text = mode == GuideMode.Step ? now.Step.Text
                : mode == GuideMode.Free ? Guides.FreeText
                : mode == GuideMode.Waiting ? Guides.WaitingText
                : mode == GuideMode.Won ? Guides.WonText : Guides.LostText;
            var row = Ui.Row(bubble, "Row", 8f * K, Mathf.RoundToInt(8f * K));
            Ui.Stretch(row);
            var words = Ui.Column(row, "Words", 2f * K, 0);
            Ui.Size(words, flexW: 1f);
            var countText = Ui.Label(words, count.ToUpperInvariant(), Mathf.RoundToInt(10.5f * K), Pal.AccentInk, TextAnchor.UpperLeft, FontStyle.Normal);
            countText.name = "guide-count";
            Ui.Size(countText, h: count.Length == 0 ? 0f : 14f * K);
            var body = Ui.Label(words, text, Mathf.RoundToInt(12.5f * K), Pal.Ink, TextAnchor.UpperLeft);
            body.name = "guide-text";
            body.verticalOverflow = VerticalWrapMode.Truncate;
            Ui.Size(body, flexH: 1f);
            var buttons = Ui.Column(row, "Buttons", 4f * K, 0);
            Ui.Size(buttons, w: 96f * K, flexW: 0f);
            string keepName = _fight.Trial ? Cards.Champions[_fight.Champion].Name : null;
            if (mode == GuideMode.Step && now.Step.IsNext) GuideButton(buttons, "guide-next", Guides.NextLabel, () => { _s.Guide.Ack(); Render(); }, true);
            if (mode == GuideMode.Won) GuideButton(buttons, "guide-start", keepName != null ? $"Keep {keepName}?" : Guides.StartLabel, () => LeaveGuided(keepName == null), true);
            if (mode == GuideMode.Won || mode == GuideMode.Lost) GuideButton(buttons, "guide-again", Guides.AgainLabel, () => BeginGuided(_fight.Champion, _fight.Trial, _fight.From, _fight.Detail), false);
            if (mode != GuideMode.Won) GuideButton(buttons, "guide-skip", Guides.SkipLabel, () => LeaveGuided(false), false);
        }

        private void GuideButton(Transform parent, string name, string label, System.Action click, bool primary)
        {
            var b = Ui.Button(parent, name, label, click, primary, Mathf.RoundToInt(12f * K), 44f * K);
            var t = b.GetComponentInChildren<Text>();
            t.font = Ui.Font;
            t.fontStyle = FontStyle.Normal;
            t.fontSize = Mathf.RoundToInt(12f * K);
            t.text = label;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = Mathf.RoundToInt(9f * K);
            t.resizeTextMaxSize = Mathf.RoundToInt(12f * K);
        }

        /// <summary>Le nœud de la zone qu'une étape montre : Beats, l'intention du premier ennemi, la pédale, l'ampli du champion ou une carte de la main.</summary>
        private static RectTransform GuideTarget(Transform combat, string target, Snapshot snap)
        {
            switch (target)
            {
                case "beats": return Descendant(combat, "Beats");
                case "intent": return Descendant(combat, "Intent");
                case "endTurn": return Descendant(combat, "end");
                case "meter": return Descendant(combat, "Amp");
            }
            if (target == null || !target.StartsWith("card:")) return null;
            string id = target.Substring("card:".Length);
            var card = snap.Hand.FirstOrDefault(c => c.Id == id);
            return card == null ? null : Descendant(combat, "card:" + card.Uid);
        }

        private static RectTransform Descendant(Transform root, string name)
        {
            foreach (var rt in root.GetComponentsInChildren<RectTransform>(false)) if (rt.name == name) return rt;
            return null;
        }

        /// <summary>Anneau d'encre et trait d'accent clair de 4 px autour de la zone montrée ; il pulse sauf si les animations sont réduites.</summary>
        private static void GuideRing(RectTransform target)
        {
            var ring = Ui.Node(target, "GuideRing");
            Ui.Stretch(ring);
            float outer = GuideRingCss * K, ink = 3f * K;
            Frame(ring, "Ink", -(outer + ink), ink, Pal.Ink);
            var line = Frame(ring, "Line", -outer, outer, Color.Lerp(Pal.Accent, Color.white, 0.35f));
            if (!Motion.Reduced) line.gameObject.AddComponent<GuidePulse>();
            ring.SetAsLastSibling();
        }

        private static RectTransform Frame(Transform parent, string name, float inset, float thickness, Color color)
        {
            var frame = Ui.Node(parent, name);
            frame.anchorMin = Vector2.zero;
            frame.anchorMax = Vector2.one;
            frame.offsetMin = new Vector2(inset, inset);
            frame.offsetMax = new Vector2(-inset, -inset);
            void Edge(string n, Vector2 a0, Vector2 a1, Vector2 o0, Vector2 o1)
            {
                var e = Ui.Node(frame, n);
                e.anchorMin = a0; e.anchorMax = a1; e.offsetMin = o0; e.offsetMax = o1;
                var img = e.gameObject.AddComponent<Image>();
                img.color = color;
                img.raycastTarget = false;
            }
            Edge("Top", new Vector2(0, 1), Vector2.one, new Vector2(0, -thickness), Vector2.zero);
            Edge("Bottom", Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, thickness));
            Edge("Left", Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(thickness, 0));
            Edge("Right", new Vector2(1, 0), Vector2.one, new Vector2(-thickness, 0), Vector2.zero);
            return frame;
        }

        /// <summary>Fait respirer le trait clair : l'opacité oscille entre 0,55 et 1.</summary>
        private sealed class GuidePulse : MonoBehaviour
        {
            private const float Period = 1.1f;
            private Image[] _edges;

            private void OnEnable() => _edges = GetComponentsInChildren<Image>();

            private void Update()
            {
                float a = 0.775f + 0.225f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / Period);
                foreach (var e in _edges) if (e != null) e.color = new Color(e.color.r, e.color.g, e.color.b, a);
            }
        }
    }
}
