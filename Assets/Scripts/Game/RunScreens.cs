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
        private const float WideCardHeight = 260f;
        private const string OverlayDeck = "deck";
        private const string OverlayPiles = "piles";
        private const string OverlayAbandon = "abandon";
        private const string OverlayCut = "cut";
        private const string OverlayRehearse = "rehearse";

        private RectTransform NewScreen(string name, Sprite backdrop = null)
        {
            var col = Ui.Column(_content, name, 16, 30);
            Ui.Stretch(col);
            Ui.Cover(col, backdrop, Faint);
            return col;
        }

        private Sprite Place(StepType type) => Art.Door(_s.Run.District, type);

        private void VoicePanel(Transform parent)
        {
            var panel = Ui.Panel(parent, "VoicePanel", Pal.PanelHi, Pal.Line, 6f, 14);
            VoiceLine(panel, _s.Run.Voice, _s.Run.MaxVoice);
        }

        // ---- carte ----------------------------------------------------------

        private void BuildMap()
        {
            var run = _s.Run;
            var col = NewScreen("Map", Art.Background(run.District));
            Hud(col);
            VoicePanel(col);
            Ui.Label(col, $"{GameText.District(run.District).ToUpper()}  -  choose a door", Ui.Heading, Pal.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            var doors = Ui.Column(col, "Doors", 16);
            Ui.Size(doors, flexH: 1f);
            for (int i = 0; i < run.Doors.Count; i++) DoorButton(doors, i, run.Doors[i]);
            Ui.Label(col, "Setlist: " + Setlist(), Ui.Small, Pal.Dim);
        }

        private void DoorButton(Transform parent, int index, Door door)
        {
            bool elite = door.Type == StepType.Elite;
            var panel = Ui.Panel(parent, "door:" + index, Pal.PanelHi, elite ? Pal.Danger : Pal.Line, 10f, 24);
            Ui.Size(panel, h: DoorHeight, flexH: 1f);
            Ui.Cover(panel, Art.Door(_s.Run.District, door.Type), Dimmed);
            Ui.Label(panel, GameText.DoorTitle(door.Type), 56, elite ? Pal.Danger : Pal.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            Ui.Label(panel, GameText.DoorHint(door, _s.Run.Config), Ui.Body, Pal.Text);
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
            Ui.Label(col, "VICTORY", Ui.Title, Pal.Good, TextAnchor.MiddleCenter, FontStyle.Bold);
            if (door.Reward == RewardKind.Card || door.Reward == RewardKind.Ally)
            {
                Ui.Label(col, door.Reward == RewardKind.Card ? "Pick a card" : "Pick an ally", Ui.Heading, Pal.Text, TextAnchor.MiddleCenter);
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
            var panel = Ui.Panel(col, "Gain", Pal.PanelHi, Pal.Accent, 8f, 30);
            Ui.Size(panel, flexH: 1f);
            Ui.Label(panel, text, Ui.Title, Pal.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Button(col, "take", "Take it", () => Act(() => _s.ClaimReward()), primary: true);
        }

        // ---- feu de camp ----------------------------------------------------

        private void BuildCampfire()
        {
            var run = _s.Run;
            var col = NewScreen("Campfire", Place(StepType.Campfire));
            Hud(col);
            VoicePanel(col);
            Ui.Label(col, run.ForcedCampfire ? "LAST FIRE BEFORE THE BOSS" : "CAMPFIRE", Ui.Title, Pal.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            if (run.CampfireDone)
            {
                var gap = Ui.Node(col, "Gap");
                Ui.Size(gap, flexH: 1f);
                Ui.Button(col, "continue", run.ForcedCampfire ? "Face the boss" : "Back to the road", () => Act(_s.LeaveCampfire), primary: true);
                return;
            }
            Ui.Label(col, "Choose one.", Ui.Body, Pal.Dim, TextAnchor.MiddleCenter);
            int heal = run.MaxVoice * run.Config.RestPercent / 100;
            Ui.Size(Ui.Button(col, "rest", $"Rest\nHeal {heal} Voice", () => Act(_s.Rest), primary: true, height: 190f), flexH: 1f);
            Ui.Size(Ui.Button(col, "cut", "Cut\nRemove every copy of one card", () => OpenOverlay(OverlayCut), height: 190f), flexH: 1f);
            var full = Ui.Button(col, "full", $"Full Rest\nAll Voice for {run.FullRestCost} gold", () => Act(_s.FullRest), height: 190f);
            full.interactable = run.Gold >= run.FullRestCost;
            Ui.Size(full, flexH: 1f);
        }

        // ---- receleur -------------------------------------------------------

        private void BuildFence()
        {
            var run = _s.Run;
            var col = NewScreen("Fence", Place(StepType.Fence));
            Hud(col);
            Ui.Label(col, "THE FENCE", Ui.Title, Pal.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(col, $"You have {run.Gold} gold.", Ui.Body, Pal.Accent, TextAnchor.MiddleCenter);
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
            Ui.Label(col, title.ToUpper(), Ui.Title, Pal.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(col, text, Ui.Body, Pal.Dim, TextAnchor.MiddleCenter);
            if (run.EventPhase == EventPhases.PickCard) EventPick(col);
            else if (run.EventPhase == EventPhases.RemoveCard) EventRemove(col);
            else EventOptions(col);
        }

        private void EventOptions(Transform col)
        {
            var gap = Ui.Node(col, "Gap");
            Ui.Size(gap, flexH: 1f);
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
            Ui.Label(col, "Pick a card", Ui.Heading, Pal.Text, TextAnchor.MiddleCenter);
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
            Ui.Label(col, "Remove a card", Ui.Heading, Pal.Text, TextAnchor.MiddleCenter);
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
            Ui.Label(col, won ? "VICTORY" : "DEFEAT", 96, won ? Pal.Good : Pal.Danger, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(col, won ? "The Lull is broken." : $"You fell in {GameText.District(run.District)}.", Ui.Heading, Pal.Text, TextAnchor.MiddleCenter);
            var panel = Ui.Panel(col, "Stats", Pal.PanelHi, Pal.Line, 8f, 24);
            Ui.Label(panel, $"{Cards.Champions[_s.Champion].Name}   Combats {run.CombatsPlayed}   Gold {run.Gold}   Deck {run.Deck.Count}", Ui.Body);
            Ui.Label(panel, "Setlist", Ui.Small, Pal.Dim);
            Ui.Label(panel, Setlist(), Ui.Small);
            Ui.Label(panel, $"Runs {_store.Runs}   Wins {_store.Wins}", Ui.Small, Pal.Dim);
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
            var panel = Ui.Panel(shade, "Window", Pal.Panel, Pal.Line, 12f, 24);
            Ui.Stretch(panel);
            panel.offsetMin = new Vector2(30, 120);
            panel.offsetMax = new Vector2(-30, -120);
            Ui.Label(panel, title, Ui.Heading, Pal.Text, TextAnchor.UpperLeft, FontStyle.Bold);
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
                Ui.Label(list, $"{d.Name}  x{group.Count()}   cost {d.Cost}\n{d.Text}", Ui.Small);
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
                Ui.Label(list, $"{title}: {cards.Count}", Ui.Body, Pal.Accent, TextAnchor.UpperLeft, FontStyle.Bold);
                var names = string.Join(", ", cards.GroupBy(c => c.Name).Select(g => g.Count() > 1 ? $"{g.Key} x{g.Count()}" : g.Key));
                Ui.Label(list, names.Length == 0 ? "empty" : names, Ui.Small, Pal.Dim);
            }
            CloseButton(window);
        }

        private void AbandonOverlay()
        {
            var window = Window("Leave the run?");
            Ui.Label(window, "Your run is saved. You can continue it from the menu.", Ui.Body, Pal.Dim);
            var gap = Ui.Node(window, "Gap");
            Ui.Size(gap, flexH: 1f);
            Ui.Button(window, "to-menu", "Back to menu", ToMenu, primary: true);
            Ui.Button(window, "close", "Keep playing", CloseOverlay);
        }
    }
}
