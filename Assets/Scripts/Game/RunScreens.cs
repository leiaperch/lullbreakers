using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Lullbreakers.Engine;

namespace Lullbreakers.Game
{
    public sealed partial class GameApp
    {
        private const float DoorHeight = 300f;
        private const float WideCard = 960f;
        private const float WideCardHeight = 340f;
        private const string OverlayDeck = "deck";
        private const string OverlayPiles = "piles";
        private const string OverlayAbandon = "abandon";
        private const string OverlayCut = "cut";
        private const string OverlayRehearse = "rehearse";

        private RectTransform NewScreen(string name, Sprite backdrop = null)
        {
            var col = Ui.Column(_content, name, 0, 24);
            Ui.Stretch(col);
            Ui.Cover(col, backdrop, Faint);
            var sheet = Ui.Sheet(col, "Sheet", Pal.Paper, true, true, 16, 30, 12f, 21);
            Ui.Size(sheet, flexH: 1f);
            Ui.Tape(sheet, new Vector2(0.5f, 1f), new Vector2(0f, -8f), 240f, 44f, -2f);
            return sheet;
        }

        private Sprite Place(StepType type) => Art.Door(_s.Run.District, type);

        private void VoicePanel(Transform parent)
        {
            var panel = Ui.Panel(parent, "VoicePanel", Pal.Paper2, Pal.Ink, 6f, 14);
            VoiceLine(panel, _s.Run.Voice, _s.Run.MaxVoice);
        }

        // ---- carte ----------------------------------------------------------

        private const float RouteWidth = 1000f;
        private const float RouteHeight = 1180f;
        private const float DotSize = 22f;
        private const float DotGap = 52f;
        private const float NodeSize = 78f;
        private const float DoorWidth = 300f;
        private const float DoorTall = 360f;
        private const float StepRise = 0.075f;
        private const float BaseRise = 0.07f;

        /// <summary>
        /// La route : un chemin à points qui monte sur la rue du quartier. Les carrefours franchis sont des points à icône, le carrefour
        /// courant porte 2 ou 3 embranchements qui finissent sur des portes en polaroïd, et le brouillard recouvre la suite avec le boss en repère.
        /// </summary>
        private void BuildMap()
        {
            var run = _s.Run;
            var col = Ui.Column(_content, "Map", 10, 24);
            Ui.Stretch(col);
            Ui.Cover(col, Art.Background(run.District), new Color(0.78f, 0.78f, 0.78f, 1f));
            Hud(col, true, false);
            var voice = Ui.Panel(col, "VoicePanel", Pal.Paper2, Pal.Ink, 6f, 12);
            Torn(voice, true, true, 6f, 8);
            VoiceLine(voice, run.Voice, run.MaxVoice);
            var route = Ui.Node(col, "Route");
            Ui.Size(route, flexH: 1f);
            int cleared = run.Path.Count;
            var points = new List<Vector2>();
            for (int i = 0; i <= cleared; i++) points.Add(RoutePoint(i));
            for (int i = 0; i < cleared; i++)
            {
                if (i + 1 < points.Count) RouteDots(route, points[i], points[i + 1], Pal.Paper);
                RouteNode(route, points[i], GameText.StepName(run.Path[i].Type), true);
            }
            var here = points[cleared];
            int count = run.Doors.Count;
            for (int i = 0; i < count; i++)
            {
                var doorAt = DoorPoint(i, count);
                RouteDots(route, here, doorAt + new Vector2(0f, -0.14f), Pal.Paper2);
                DoorButton(route, i, run.Doors[i], doorAt);
            }
            RouteNode(route, here, "here", false);
            Fog(route, run);
            Ui.Label(col, "Setlist: " + Setlist(), Ui.Small, Pal.Text);
        }

        /// <summary>Position (0 à 1, depuis le bas) du carrefour d'indice i : une sinusoïde qui serpente.</summary>
        private static Vector2 RoutePoint(int i) => new Vector2(0.5f + 0.2f * Mathf.Sin(i * 1.5f), BaseRise + i * StepRise);

        private static Vector2 DoorPoint(int index, int count)
        {
            float x = count == 2 ? (index == 0 ? 0.27f : 0.73f) : 0.19f + 0.31f * index;
            return new Vector2(x, 0.62f + (index % 2 == 0 ? 0f : 0.04f));
        }

        private static void PlaceAt(RectTransform rt, Vector2 normalized, float w, float h)
        {
            rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(normalized.x * RouteWidth + 20f, normalized.y * RouteHeight);
        }

        private static void RouteDots(Transform route, Vector2 from, Vector2 to, Color color)
        {
            var a = new Vector2(from.x * RouteWidth, from.y * RouteHeight);
            var b = new Vector2(to.x * RouteWidth, to.y * RouteHeight);
            int n = Mathf.Max(1, Mathf.FloorToInt(Vector2.Distance(a, b) / DotGap));
            for (int i = 1; i < n; i++)
            {
                var dot = Ui.Picture(route, Ui.DiscSprite, DotSize, DotSize, "Dot");
                dot.color = color;
                var rt = dot.rectTransform;
                var at = Vector2.Lerp(a, b, (float)i / n);
                PlaceAt(rt, new Vector2(at.x / RouteWidth, at.y / RouteHeight), DotSize, DotSize);
                var ring = dot.gameObject.AddComponent<Outline>();
                ring.effectColor = Pal.Ink;
                ring.effectDistance = new Vector2(2f, -2f);
            }
        }

        private static void RouteNode(Transform route, Vector2 at, string kind, bool done)
        {
            var node = Ui.Picture(route, Ui.DiscSprite, NodeSize, NodeSize, "Node");
            node.color = done ? Pal.Paper : Pal.Accent;
            PlaceAt(node.rectTransform, at, NodeSize, NodeSize);
            var ring = node.gameObject.AddComponent<Outline>();
            ring.effectColor = Pal.Ink;
            ring.effectDistance = new Vector2(3f, -3f);
            string mark = kind == "here" ? "" : kind.Substring(0, 1).ToUpperInvariant();
            if (mark.Length == 0) return;
            var label = Ui.Label(node.transform, mark, 40, Pal.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Stretch(label.rectTransform);
        }

        /// <summary>Brouillard au-dessus des portes : un voile d'encre, le repère du boss et le compteur de carrefours.</summary>
        private void Fog(Transform route, MapRun run)
        {
            var veil = Ui.Paper(route, "Fog", new Color(Pal.Ink.r, Pal.Ink.g, Pal.Ink.b, 0.8f), false, true, 70f, 17);
            var rt = veil.rectTransform;
            rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(0f, 150f);
            int total = run.Config.CrossroadsPerDistrict;
            var tag = Ui.Tag(rt, $"Crossroad {Mathf.Min(run.Crossroad, total)}/{total}   Boss ahead", 30, -1.5f);
            tag.font = Zine.Marker;
            var holder = tag.transform.parent;
            var hrt = (RectTransform)holder;
            hrt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            hrt.anchorMin = hrt.anchorMax = new Vector2(0.5f, 0.5f);
            hrt.sizeDelta = new Vector2(620f, 64f);
            hrt.anchoredPosition = Vector2.zero;
        }

        /// <summary>Porte en polaroïd scotché : image du lieu, type, récompense.</summary>
        private void DoorButton(Transform route, int index, Door door, Vector2 at)
        {
            bool elite = door.Type == StepType.Elite;
            var panel = Ui.Panel(route, "door:" + index, Pal.Paper, Pal.Ink, 4f, 12);
            PlaceAt(panel, at, DoorWidth, DoorTall);
            panel.localRotation = Quaternion.Euler(0f, 0f, index % 2 == 0 ? -2f : 2f);
            var drop = panel.gameObject.AddComponent<Shadow>();
            drop.effectColor = Pal.Ink;
            drop.effectDistance = new Vector2(6f, -6f);
            Ui.Tape(panel, new Vector2(0.5f, 1f), new Vector2(0f, -4f), 120f, 38f, index % 2 == 0 ? 8f : -8f);
            Ui.Size(Ui.Label(panel, GameText.DoorTitle(door.Type), 38, elite ? Pal.Danger : Pal.Ink, TextAnchor.MiddleCenter, FontStyle.Bold), h: 56f);
            var box = Ui.ArtBox(panel, Art.Door(_s.Run.District, door.Type), Color.white, Pal.Paper2);
            Ui.Size(box, flexH: 1f);
            var hint = Ui.Label(panel, GameText.DoorHint(door, _s.Run.Config), 22, Pal.Ink, TextAnchor.MiddleCenter);
            Ui.Size(hint, h: 70f, flexH: 0f);
            var button = panel.gameObject.AddComponent<Button>();
            button.targetGraphic = panel.GetComponent<Graphic>();
            int i = index;
            button.onClick.AddListener(() => Act(() => _s.ChooseDoor(i)));
        }

        private string Setlist()
        {
            var path = _s.Run.Path;
            if (path.Count == 0) return "empty so far";
            return string.Join(", ", path.Select(p => GameText.StepName(p.Type)));
        }

        // ---- récompense -----------------------------------------------------

        private void BuildReward()
        {
            var run = _s.Run;
            var door = run.PendingReward;
            var col = NewScreen("Reward", Art.Background(run.District));
            Hud(col);
            Ui.Label(col, "VICTORY", Ui.Title, Pal.AccentInk, TextAnchor.MiddleCenter, FontStyle.Bold);
            if (door.Reward == RewardKind.Card || door.Reward == RewardKind.Ally)
            {
                Ui.Label(col, door.Reward == RewardKind.Card ? "Pick a card" : "Pick an ally", Ui.Heading, Pal.Ink, TextAnchor.MiddleCenter);
                var list = Ui.Scroll(col, "Choices", true, 14f);
                Ui.Size(list.parent.parent, flexH: 1f);
                foreach (string id in run.RewardChoices)
                {
                    string pick = id;
                    DefCardWidget(list, "claim:" + id, id, () => Act(() => _s.ClaimReward(pick)), WideCard, WideCardHeight);
                }
                Ui.Button(col, "skip", "Skip", () => Act(() => _s.ClaimReward(null)));
                return;
            }
            string text = door.Reward == RewardKind.Gold
                ? $"{door.Amount} gold"
                : $"+{run.Config.VoiceMaxBonus} max Voice and heal {door.Amount}";
            Ui.Size(Ui.ArtBox(col, Place(door.Reward == RewardKind.Gold ? StepType.Fence : StepType.Campfire), Color.white, Pal.Paper2), flexH: 1f);
            Ui.Label(col, text, Ui.Title, Pal.AccentInk, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Button(col, "take", "Take it", () => Act(() => _s.ClaimReward()), primary: true);
        }

        // ---- feu de camp ----------------------------------------------------

        private void BuildCampfire()
        {
            var run = _s.Run;
            var col = NewScreen("Campfire", Place(StepType.Campfire));
            Hud(col);
            VoicePanel(col);
            Ui.Label(col, run.ForcedCampfire ? "LAST FIRE BEFORE THE BOSS" : "CAMPFIRE", Ui.Title, Pal.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            if (run.CampfireDone)
            {
                Ui.Size(Ui.ArtBox(col, Place(StepType.Campfire), Color.white, Pal.Paper2), flexH: 1f);
                Ui.Button(col, "continue", run.ForcedCampfire ? "Face the boss" : "Back to the road", () => Act(_s.LeaveCampfire), primary: true);
                return;
            }
            Ui.Size(Ui.ArtBox(col, Place(StepType.Campfire), Color.white, Pal.Paper2), h: 330f, flexH: 0f);
            Ui.Label(col, "Choose one.", Ui.Body, Concrete, TextAnchor.MiddleCenter);
            int heal = run.MaxVoice * run.Config.RestPercent / 100;
            Ui.Size(Ui.Button(col, "rest", $"Rest\nHeal {heal} Voice", () => Act(_s.Rest), primary: true, height: 150f), flexH: 1f);
            Ui.Size(Ui.Button(col, "cut", "Cut\nRemove every copy of one card", () => OpenOverlay(OverlayCut), height: 150f), flexH: 1f);
            var full = Ui.Button(col, "full", $"Full Rest\nAll Voice for {run.FullRestCost} gold", () => Act(_s.FullRest), height: 150f);
            full.interactable = run.Gold >= run.FullRestCost;
            Ui.Size(full, flexH: 1f);
        }

        // ---- receleur -------------------------------------------------------

        private void BuildFence()
        {
            var run = _s.Run;
            var col = NewScreen("Fence", Place(StepType.Fence));
            Hud(col);
            Ui.Label(col, "THE FENCE", Ui.Title, Pal.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(col, $"You have {run.Gold} gold.", Ui.Body, Pal.AccentInk, TextAnchor.MiddleCenter);
            Ui.Size(Ui.ArtBox(col, Place(StepType.Fence), Color.white, Pal.Paper2), h: 250f, flexH: 0f);
            var list = Ui.Scroll(col, "Stock", true, 14f);
            Ui.Size(list.parent.parent, flexH: 1f);
            for (int i = 0; i < run.Shop.Count; i++) ShopRow(list, i, run.Shop[i]);
            var remove = Ui.Button(col, "rehearse", $"Remove a card  ({run.RehearsePrice} gold)", () => OpenOverlay(OverlayRehearse), height: 100f, size: Ui.Body);
            remove.interactable = !run.RehearseUsed && run.Gold >= run.RehearsePrice;
            Ui.Button(col, "leave", "Leave", () => Act(_s.LeaveStep), primary: true);
        }

        private void ShopRow(Transform parent, int index, ShopItem item)
        {
            bool afford = _s.Run.Gold >= item.Price && !item.Sold;
            string footer = item.Sold ? "SOLD" : $"{item.Price} gold" + (afford ? "" : "  (not enough)");
            int i = index;
            DefCardWidget(parent, "buy:" + index, item.CardId, afford ? (System.Action)(() => Act(() => _s.Buy(i))) : null, WideCard, WideCardHeight, footer);
        }

        // ---- événement ------------------------------------------------------

        private void BuildEvent()
        {
            var run = _s.Run;
            var (title, text) = GameText.EventText(run.EventId);
            var col = NewScreen("Event", Place(StepType.Event));
            Hud(col);
            Ui.Label(col, title.ToUpper(), Ui.Title, Pal.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(col, text, Ui.Body, Concrete, TextAnchor.MiddleCenter);
            if (run.EventPhase == EventPhases.PickCard) EventPick(col);
            else if (run.EventPhase == EventPhases.RemoveCard) EventRemove(col);
            else EventOptions(col);
        }

        private void EventOptions(Transform col)
        {
            var picture = Art.Door(_s.Run.District, StepType.Event);
            if (picture != null) Ui.Size(Ui.ArtBox(col, picture, Color.white, Pal.Paper2), flexH: 1f);
            else Ui.Size(Ui.Node(col, "Gap"), flexH: 1f);
            var options = _s.Run.EventOptions();
            for (int i = 0; i < options.Count; i++)
            {
                int index = i;
                var b = Ui.Button(col, "event:" + i, options[i].Label, () => Act(() => _s.ChooseEventOption(index)), primary: i == 0, height: 170f, size: 38);
                b.interactable = options[i].Enabled;
            }
        }

        private void EventPick(Transform col)
        {
            Ui.Label(col, "Pick a card", Ui.Heading, Pal.Ink, TextAnchor.MiddleCenter);
            var list = Ui.Scroll(col, "Choices", true, 14f);
            Ui.Size(list.parent.parent, flexH: 1f);
            foreach (string id in _s.Run.RewardChoices)
            {
                string pick = id;
                DefCardWidget(list, "pick:" + id, id, () => Act(() => _s.PickEventCard(pick)), WideCard, WideCardHeight);
            }
            Ui.Button(col, "skip", "Take none", () => Act(() => _s.PickEventCard(null)));
        }

        private void EventRemove(Transform col)
        {
            Ui.Label(col, "Remove a card", Ui.Heading, Pal.Ink, TextAnchor.MiddleCenter);
            var list = Ui.Scroll(col, "Deck", true, 10f);
            Ui.Size(list.parent.parent, flexH: 1f);
            foreach (var entry in _s.Run.Deck)
            {
                string uid = entry.Uid;
                Ui.Button(list, "remove:" + uid, entry.Name, () => Act(() => _s.EventRemoveCard(uid)), size: Ui.Body, height: 100f);
            }
        }

        // ---- fin ------------------------------------------------------------

        private void BuildEnd()
        {
            var run = _s.Run;
            bool won = run.Result == "victory";
            var col = NewScreen("End");
            Ui.Label(col, won ? "VICTORY" : "DEFEAT", 96, won ? Pal.AccentInk : Pal.Danger, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(col, won ? "The Lull is broken." : $"You fell in {GameText.District(run.District)}.", Ui.Heading, Pal.Ink, TextAnchor.MiddleCenter);
            var panel = Ui.Panel(col, "Stats", Pal.Paper2, Pal.Ink, 8f, 24);
            Ui.Label(panel, $"{Cards.Champions[_s.Champion].Name}   Combats {run.CombatsPlayed}   Gold {run.Gold}   Deck {run.Deck.Count}", Ui.Body, Pal.Ink);
            Ui.Label(panel, "Setlist", Ui.Small, Pal.Ink, style: FontStyle.Bold);
            Ui.Label(panel, Setlist(), Ui.Small, Pal.Ink);
            Ui.Label(panel, $"Runs {_store.Runs}   Wins {_store.Wins}", Ui.Small, Pal.Ink);
            var gap = Ui.Node(col, "Gap");
            Ui.Size(gap, flexH: 1f);
            Ui.Button(col, "again", "New run", () => StartRun(_s.Champion), primary: true);
            Ui.Button(col, "menu", "Menu", ToMenu);
        }

        // ---- fenêtres -------------------------------------------------------

        private void BuildOverlay()
        {
            switch (_overlayKind)
            {
                case OverlayDeck: DeckOverlay(); break;
                case OverlayPiles: PilesOverlay(); break;
                case OverlayAbandon: AbandonOverlay(); break;
                case OverlayCut: PickerOverlay("Cut which card?", UniqueDeck(), id => Act(() => _s.Cut(id))); break;
                case OverlayRehearse: PickerOverlay("Remove which card?", _s.Run.Deck.Select(c => (c.Uid, c.Name)).ToList(), uid => Act(() => _s.BuyRehearse(uid))); break;
            }
        }

        private Transform Window(string title)
        {
            var shade = Ui.Node(_overlay, "Shade");
            Ui.Stretch(shade);
            var img = shade.gameObject.AddComponent<Image>();
            img.color = Pal.Shade;
            var panel = Ui.Panel(shade, "Window", Pal.Paper, Pal.Ink, 12f, 24);
            Ui.Stretch(panel);
            panel.offsetMin = new Vector2(30, 120);
            panel.offsetMax = new Vector2(-30, -120);
            Ui.Label(panel, title, Ui.Heading, Pal.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            var drop = panel.gameObject.AddComponent<Shadow>();
            drop.effectColor = Pal.Accent;
            drop.effectDistance = new Vector2(10f, -10f);
            return panel;
        }

        private void CloseButton(Transform window) => Ui.Button(window, "close", "Close", CloseOverlay, primary: true, height: 110f);

        private List<(string Key, string Name)> UniqueDeck() =>
            _s.Run.Deck.GroupBy(c => c.Id).Select(g => (g.Key, g.Count() > 1 ? $"{g.First().Name}  x{g.Count()}" : g.First().Name)).ToList();

        private void PickerOverlay(string title, List<(string Key, string Name)> items, System.Action<string> onPick)
        {
            var window = Window(title);
            var list = Ui.Scroll(window, "Items", true, 10f);
            Ui.Size(list.parent.parent, flexH: 1f);
            foreach (var item in items)
            {
                string key = item.Key;
                Ui.Button(list, "pick:" + item.Key, item.Name, () => onPick(key), size: Ui.Body, height: 100f);
            }
            CloseButton(window);
        }

        private void DeckOverlay()
        {
            var window = Window($"Deck  ({_s.Run.Deck.Count} cards)");
            var list = Ui.Scroll(window, "Items", true, 8f);
            Ui.Size(list.parent.parent, flexH: 1f);
            foreach (var group in _s.Run.Deck.GroupBy(c => c.Id).OrderBy(g => g.First().Name))
            {
                var d = Cards.ById[group.Key];
                Ui.Label(list, $"{d.Name}  x{group.Count()}   cost {d.Cost}\n{d.Text}", Ui.Small, Pal.Ink);
            }
            CloseButton(window);
        }

        private void PilesOverlay()
        {
            var window = Window("Piles");
            var combat = _s.Run.Combat;
            var list = Ui.Scroll(window, "Items", true, 8f);
            Ui.Size(list.parent.parent, flexH: 1f);
            foreach (var (key, title) in new[] { ("draw", "Draw pile (order hidden)"), ("discard", "Discard pile"), ("burn", "Burned") })
            {
                var cards = combat.Pile(key);
                Ui.Label(list, $"{title}: {cards.Count}", Ui.Body, Pal.AccentInk, TextAnchor.UpperLeft, FontStyle.Bold);
                var names = string.Join(", ", cards.GroupBy(c => c.Name).Select(g => g.Count() > 1 ? $"{g.Key} x{g.Count()}" : g.Key));
                Ui.Label(list, names.Length == 0 ? "empty" : names, Ui.Small, Concrete);
            }
            CloseButton(window);
        }

        private void AbandonOverlay()
        {
            var window = Window("Leave the run?");
            Ui.Label(window, "Your run is saved. You can continue it from the menu.", Ui.Body, Concrete);
            var gap = Ui.Node(window, "Gap");
            Ui.Size(gap, flexH: 1f);
            Ui.Button(window, "to-menu", "Back to menu", ToMenu, primary: true);
            Ui.Button(window, "close", "Keep playing", CloseOverlay);
        }
    }
}
