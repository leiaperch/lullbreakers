using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Lullbreakers.Engine;

namespace Lullbreakers.Game
{
    /// <summary>La planque : accueil, Setlist, Dealer, galerie des champions et gestion du compte (planque-boutique.md du proto).</summary>
    public sealed partial class GameApp
    {
        private const int AccountIcon = 56;
        private const float AccountHeight = 96f;
        private const float RowHeight = 112f;
        private const float ObjectHeight = 470f;
        private const float ObjectPicture = 230f;
        private const float PlayPicture = 210f;
        private const float ShelfIcon = 84f;
        private const float SideButton = 230f;
        private const float TileHeight = 430f;
        private const int GalleryColumns = 3;
        private const long MillisPerMinute = 60000L;
        private const string AdNote = "No ad available right now.";
        private static readonly Color Disabled = new Color32(0x55, 0x55, 0x58, 255);

        private Profile _profile;
        private RunGains _gains;
        private bool _doubled;
        private readonly HashSet<string> _bring = new HashSet<string>();
        private string _note;
        private string _detail;
        private string _confirm;
        private View _helpFrom = View.Menu;

        // ---- compte ---------------------------------------------------------

        private static long NowMs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        private Profile FreshProfile() => ProfileRules.RefreshLives(ProfileRules.Load(_store.ProfileJson, NowMs()), NowMs());

        private void SaveProfile(Profile p)
        {
            _store.ProfileJson = ProfileRules.ToJson(p);
            _profile = p;
        }

        /// <summary>Applique un changement au compte relu à l'instant ; faux quand il est impossible (null).</summary>
        private bool Mutate(Func<Profile, Profile> change)
        {
            var next = change(FreshProfile());
            if (next == null) return false;
            SaveProfile(next);
            return true;
        }

        private void Spend(Func<Profile, Profile> change, string done = null)
        {
            _note = Mutate(change) ? done : "Not possible right now.";
            _confirm = null;
            Render();
        }

        /// <summary>Compte une run finie (hors entraînement) : XP, cassettes, vie de réserve consommée, cartes croisées.</summary>
        private void SettleAccount()
        {
            var run = _s.Run;
            var result = new RunResult { Played = run.CombatsPlayed, Won = run.CombatsWon, Victory = run.Result == "victory", LivesLeft = run.LivesLeft };
            var seen = _s.Offered.Concat(run.Deck.Select(c => c.Id)).ToList();
            _gains = ProfileRules.GainsOf(result);
            Mutate(p => ProfileRules.MarkSeen(ProfileRules.SettleRun(p, result, _s.Loadout, NowMs()).Profile, seen));
        }

        private void BeginRun(string champion)
        {
            var prep = ProfileRules.PrepareRun(FreshProfile(), _bring, NowMs());
            SaveProfile(prep.Profile);
            _bring.Clear();
            StartRun(champion, null, prep.Loadout);
        }

        private void WatchAd(Action reward)
        {
            var ads = GameServices.Ads;
            void Show() => ads.ShowRewarded(reward, error => { _note = "Ad failed: " + error; Render(); });
            if (ads.IsLoaded) { Show(); return; }
            ads.Load(loaded =>
            {
                if (loaded) Show();
                else { _note = AdNote; Render(); }
            });
        }

        private void ToHub()
        {
            _view = View.Hub;
            _detail = null;
            _confirm = null;
            _note = null;
            _overlayKind = null;
            Render();
        }

        private void GoTo(View view)
        {
            _view = view;
            _detail = null;
            _confirm = null;
            _note = null;
            Render();
        }

        private void OpenHelp(View from)
        {
            _helpFrom = from;
            _view = View.Help;
            Render();
        }

        // ---- briques --------------------------------------------------------

        private static string RewardIcon(TierReward r) =>
            r.Kind == TierReward.Cassettes ? "cassette" : r.Kind == TierReward.Champion ? "champion" : BonusIcon(r.BonusKind);

        private static string BonusIcon(string kind) => kind == ProfileConstants.RareCard ? "rare" : kind == ProfileConstants.ExtraLife ? "life" : "gold";

        private static string BonusName(string kind) => kind == ProfileConstants.RareCard ? "Rare card" : kind == ProfileConstants.ExtraLife ? "Extra life" : "Starting gold";

        private static string BonusText(string kind) =>
            kind == ProfileConstants.RareCard ? "A rare card of your champion's pool joins the starting deck."
            : kind == ProfileConstants.ExtraLife ? "One more life for this run."
            : $"+{ProfileConstants.StartGold} gold at Hock's.";

        private static string RewardLabel(TierReward r) =>
            r.Kind == TierReward.Cassettes ? $"{r.Amount} cassettes"
            : r.Kind == TierReward.Champion ? "Champion: " + Cards.Champions[r.Id].Name
            : "Run bonus: " + BonusName(r.BonusKind).ToLowerInvariant();

        private static Sprite RewardSprite(TierReward r) => r.Kind == TierReward.Champion ? Art.Token(r.Id) : Art.Icon(RewardIcon(r));

        private string LivesText(Profile p)
        {
            long wait = ProfileRules.NextLifeIn(p, NowMs());
            return wait > 0 ? $"Next life in {(wait + MillisPerMinute - 1) / MillisPerMinute} min" : "";
        }

        private void AccountBar(Transform parent)
        {
            var p = _profile;
            var bar = Ui.Row(parent, "Account", 14, 14);
            var bg = bar.gameObject.AddComponent<PaperGraphic>();
            bg.color = Pal.Paper;
            bg.raycastTarget = false;
            Ui.Hard(bar.gameObject, 3f, 0f);
            Ui.Size(bar, h: AccountHeight);
            int tier = ProfileRules.TierReached(p);
            string xp = tier >= ProfileConstants.TierCount ? $"{p.Xp} XP" : $"{ProfileRules.XpInTier(p)}/{ProfileConstants.XpPerTier} XP";
            AccountCell(bar, "life", "Lives", $"{p.Lives}/{ProfileConstants.MaxReserveLives}");
            AccountCell(bar, "cassette", "Cassettes", p.Cassettes.ToString());
            AccountCell(bar, "tier", "Setlist", $"{tier}/{ProfileConstants.TierCount}  {xp}");
        }

        private static void AccountCell(Transform bar, string icon, string label, string value)
        {
            var cell = Ui.Row(bar, label, 8, 0);
            Ui.Size(cell, w: 0f, flexW: label == "Setlist" ? 1.5f : 1f);
            Ui.Picture(cell, Art.Icon(icon), AccountIcon, AccountIcon, "Icon");
            var text = Ui.Column(cell, "Text", 0, 0);
            Ui.Size(text, flexW: 1f);
            Ui.Label(text, label, 20, Pal.AccentInk, TextAnchor.LowerLeft, FontStyle.Bold);
            Ui.Label(text, value, 24, Pal.Ink, TextAnchor.UpperLeft);
        }

        private RectTransform HideoutColumn(string name)
        {
            var col = Ui.Column(_content, name, 14, 24);
            Ui.Stretch(col);
            Ui.Cover(col, Art.Planque("fond"), Faint);
            AccountBar(col);
            return col;
        }

        /// <summary>Feuille de papier collée au mur, sous le bandeau du compte : Setlist, Dealer, galerie.</summary>
        private RectTransform HideoutSheet(string name, string title, string lead)
        {
            var col = HideoutColumn(name);
            var sheet = Ui.Sheet(col, "Sheet", Pal.Paper, true, true, 14, 30, 12f, 31);
            Ui.Size(sheet, flexH: 1f);
            Ui.Tape(sheet, new Vector2(0.5f, 1f), new Vector2(0f, -8f), 240f, 44f, -2f);
            Ui.Label(sheet, title, Ui.Title, Pal.AccentInk, TextAnchor.MiddleCenter, FontStyle.Bold);
            if (!string.IsNullOrEmpty(lead)) Ui.Label(sheet, lead, Ui.Small, Pal.Ink, TextAnchor.MiddleCenter);
            return sheet;
        }

        private static RectTransform ScrollArea(Transform sheet, string name)
        {
            var list = Ui.Scroll(sheet, name, true, 10f);
            Ui.Size(list.parent.parent, flexH: 1f);
            return list;
        }

        private Button SideAction(Transform row, string key, string text, bool enabled, Action click, bool primary = true, float width = SideButton)
        {
            var b = Ui.Button(row, key, text, click, primary && enabled, Ui.Small, 84f);
            Ui.Size(b, w: width, flexW: 0f);
            b.interactable = enabled;
            if (!enabled) b.GetComponentInChildren<Text>().color = Disabled;
            return b;
        }

        private void BackButton(Transform sheet, string text = "Back to the hideout") => Ui.Button(sheet, "hub", text, ToHub, size: Ui.Body, height: 100f);

        private Text Note(Transform parent) => Ui.Label(parent, _note ?? "", Ui.Small, Pal.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);

        // ---- accueil --------------------------------------------------------

        private Button HideObject(Transform parent, string key, string sprite, string label, string hint, string badge, bool wide, Action click)
        {
            var node = wide ? Ui.Row(parent, key, 22, 18) : Ui.Column(parent, key, 6, 12);
            var bg = node.gameObject.AddComponent<PaperGraphic>();
            bg.color = wide ? Pal.Accent : Pal.Panel;
            Ui.Hard(node.gameObject, 3f, 6f);
            var b = node.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            b.onClick.AddListener(() => click());
            Color ink = wide ? Pal.OnAccent : Pal.Text;
            var picture = Ui.Picture(node, Art.Planque(sprite), wide ? PlayPicture : ObjectPicture, wide ? PlayPicture : ObjectPicture);
            var text = wide ? Ui.Column(node, "Text", 6, 0) : (RectTransform)node;
            if (wide) Ui.Size(text, flexW: 1f);
            if (!string.IsNullOrEmpty(badge)) Ui.Tag(text, badge, Ui.Small, 2f, true);
            Ui.Label(text, label, wide ? Ui.Title : Ui.Heading, ink, wide ? TextAnchor.LowerLeft : TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(text, hint, Ui.Small, ink, wide ? TextAnchor.UpperLeft : TextAnchor.UpperCenter);
            return b;
        }

        private void BuildHub()
        {
            var col = HideoutColumn("Hub");
            var list = ScrollArea(col, "Objects");
            var p = _profile;
            bool saved = !string.IsNullOrEmpty(_store.Load());
            HideObject(list, "play", "porte", "Play", "Pick a champion, start a run", null, true, () => GoTo(View.Menu));
            var row = Ui.Row(list, "Shelves", 14, 0);
            Ui.Size(row, h: ObjectHeight);
            int claimable = ProfileRules.ClaimableTiers(p).Count;
            var champions = HideObject(row, "champions", "affiches", "Champions", "The posters on the wall", null, false, () => GoTo(View.Champions));
            var setlist = HideObject(row, "setlist", "setlist", "Setlist", "Your route of tiers", claimable > 0 ? $"{claimable} to claim" : null, false, () => GoTo(View.Setlist));
            var dealer = HideObject(row, "dealer", "caisse", "Dealer", "Spend your cassettes", ProfileRules.FreeOfferAvailable(p, NowMs()) ? "Free offer" : null, false, () => GoTo(View.Dealer));
            foreach (var b in new[] { champions, setlist, dealer }) Ui.Size(b, w: 0f, flexW: 1f);
            if (saved) Ui.Button(list, "continue", "Continue run", ContinueRun, primary: true, size: Ui.Body, height: 100f);
            string next = LivesText(p);
            if (next != "") Ui.Label(list, next, Ui.Small, Pal.Text, TextAnchor.MiddleCenter);
            if (p.Lives < ProfileConstants.MaxReserveLives)
                Ui.Button(list, "life-ad", "Watch an ad: get a life back", () => WatchAd(() => { Mutate(q => ProfileRules.AddReserveLife(q, NowMs())); _note = "A life is back."; Render(); }), size: Ui.Small, height: 90f);
            var note = Note(list);
            note.color = Pal.Text;
            Ui.Button(list, "help", "How to play", () => OpenHelp(View.Hub), size: Ui.Small, height: 90f);
            Ui.Label(list, $"Runs {_store.Runs}   Wins {_store.Wins}", Ui.Small, Pal.Text, TextAnchor.MiddleCenter);
        }

        /// <summary>Gains de la run sur l'écran de fin, et le doublement des cassettes contre une pub (une fois par run).</summary>
        private void AccountGains(Transform panel)
        {
            Ui.Label(panel, "Account", Ui.Small, Pal.Ink, style: FontStyle.Bold);
            var line = Ui.Label(panel, $"+{_gains.Xp} XP   +{_gains.Cassettes} cassettes", Ui.Small, Pal.Ink);
            line.name = "gains";
            if (_gains.Cassettes <= 0 || _doubled) return;
            Ui.Button(panel, "double", "Double the cassettes (watch an ad)", () => WatchAd(() =>
            {
                _doubled = true;
                Mutate(q => ProfileRules.AddCassettes(q, _gains.Cassettes));
                _gains.Cassettes *= 2;
                Render();
            }), size: Ui.Small, height: 90f);
        }

        // ---- Setlist --------------------------------------------------------

        private void BuildSetlist()
        {
            var sheet = HideoutSheet("Setlist", "Setlist", "Every run earns XP, even a lost one. A tier comes every 100 XP.");
            var list = ScrollArea(sheet, "Tiers");
            var p = _profile;
            int reached = ProfileRules.TierReached(p);
            for (int tier = 1; tier <= ProfileConstants.TierCount; tier++) TierRow(list, p, tier, reached);
            Note(sheet);
            BackButton(sheet);
        }

        private void TierRow(Transform list, Profile p, int tier, int reached)
        {
            bool claimed = p.Claimed.Contains(tier);
            bool open = tier <= reached;
            var original = ProfileConstants.TierRewards[tier - 1];
            var reward = claimed && p.ClaimedRewards.TryGetValue(tier, out var recorded) ? recorded : ProfileRules.TierRewardFor(p, tier);
            var row = Ui.Row(list, "tier:" + tier, 14, 12);
            Ui.Size(row, h: RowHeight);
            var bg = row.gameObject.AddComponent<PaperGraphic>();
            bg.color = claimed ? Pal.Paper2 : open ? Color.Lerp(Pal.Paper, Pal.Accent, 0.35f) : Pal.Paper;
            bg.raycastTarget = false;
            Ui.Hard(row.gameObject, 2f, 0f);
            var number = Ui.Label(row, tier + ".", Ui.Heading, Pal.AccentInk, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Size(number, w: 80f);
            Ui.Picture(row, RewardSprite(reward), 76f, 76f, "Icon");
            var text = Ui.Column(row, "Text", 2, 0);
            Ui.Size(text, flexW: 1f);
            Ui.Label(text, RewardLabel(reward), Ui.Small, Pal.Ink, TextAnchor.LowerLeft);
            bool refunded = original.Kind == TierReward.Champion && reward.Kind == TierReward.Cassettes;
            if (refunded) Ui.Label(text, $"({Cards.Champions[original.Id].Name} is already yours)", 20, Pal.Ink, TextAnchor.UpperLeft);
            if (claimed) Ui.Label(row, "Claimed", Ui.Small, Pal.Ink, TextAnchor.MiddleCenter).name = "claimed:" + tier;
            else if (open) SideAction(row, "claim:" + tier, "Claim", true, () => Spend(q => ProfileRules.ClaimTier(q, tier), "Claimed."), true, 200f);
            else
            {
                int gap = tier * ProfileConstants.XpPerTier - p.Xp;
                string status = tier == reached + 1 ? $"{ProfileRules.XpInTier(p)}/{ProfileConstants.XpPerTier} XP" : $"{gap} XP to go";
                var label = Ui.Label(row, status, 22, Pal.Ink, TextAnchor.MiddleCenter);
                Ui.Size(label, w: 200f);
            }
        }

        // ---- Dealer ---------------------------------------------------------

        private void BuildDealer()
        {
            var sheet = HideoutSheet("Dealer", "Dealer", "Spend your cassettes: champions, run bonuses.");
            var list = ScrollArea(sheet, "Shelves");
            var p = _profile;
            Shelf(list, "Daily offer");
            if (ProfileRules.FreeOfferAvailable(p, NowMs()))
                Ui.Button(list, "daily", $"{ProfileConstants.FreeOfferCassettes} cassettes, watch an ad", () => WatchAd(() => Spend(q => ProfileRules.ClaimFreeOffer(q, NowMs()), "Cassettes added.")), primary: true, size: Ui.Small, height: 90f);
            else SideAction(list, "daily", "Taken today, come back tomorrow", false, null, true, 0f);
            Shelf(list, "Champions");
            var locked = GameText.Champions.Where(c => !ProfileRules.IsUnlocked(p, c.Id)).Select(c => c.Id).ToList();
            if (locked.Count == 0) Ui.Label(list, "Every champion is yours.", Ui.Small, Pal.Ink);
            foreach (string id in locked) ChampionOffer(list, p, id);
            Shelf(list, "Run bonuses");
            foreach (string kind in ProfileConstants.BonusKinds) BonusOffer(list, p, kind);
            Shelf(list, "Cassette packs");
            foreach (var pack in ProfileConstants.CassettePacks) PackRow(list, pack);
            Ui.Label(list, ProfileConstants.PacksNote, 22, Pal.Ink, TextAnchor.MiddleCenter);
            Note(sheet);
            BackButton(sheet);
        }

        private static void Shelf(Transform list, string title) => Ui.Label(list, title, Ui.Heading, Pal.AccentInk, TextAnchor.MiddleLeft, FontStyle.Bold);

        private RectTransform OfferRow(Transform list, string key, Sprite sprite, string title, string text)
        {
            var row = Ui.Row(list, key, 14, 12);
            Ui.Size(row, h: RowHeight + 20f);
            var bg = row.gameObject.AddComponent<PaperGraphic>();
            bg.color = Pal.Paper2;
            bg.raycastTarget = false;
            Ui.Hard(row.gameObject, 2f, 0f);
            Ui.Picture(row, sprite, ShelfIcon, ShelfIcon, "Icon");
            var col = Ui.Column(row, "Text", 2, 0);
            Ui.Size(col, flexW: 1f);
            Ui.Label(col, title, Ui.Small, Pal.Ink, TextAnchor.LowerLeft, FontStyle.Bold);
            Ui.Label(col, text, 20, Pal.Ink, TextAnchor.UpperLeft);
            return row;
        }

        private void ChampionOffer(Transform list, Profile p, string id)
        {
            int price = ProfileConstants.ChampionPrice;
            bool can = p.Cassettes >= price;
            var def = Cards.Champions[id];
            var row = OfferRow(list, "offer:" + id, Art.Token(id), $"{def.Name}, {Faces[id].Genre}", $"Setlist tier {ProfileRules.TierOfChampion(id)}" + (can ? "" : $", need {price - p.Cassettes} more cassettes"));
            string key = "buy:" + id;
            string text = !can ? "Locked" : _confirm == key ? $"Confirm: spend {price}" : $"Unlock {price}";
            SideAction(row, key, text, can, () =>
            {
                if (_confirm == key) Spend(q => ProfileRules.BuyChampion(q, id), def.Name + " is yours.");
                else { _confirm = key; Render(); }
            });
        }

        private void BonusOffer(Transform list, Profile p, string kind)
        {
            int price = ProfileConstants.BonusPrices[kind];
            bool can = p.Cassettes >= price;
            var row = OfferRow(list, "offer:" + kind, Art.Icon(BonusIcon(kind)), BonusName(kind), $"{BonusText(kind)} In reserve: {p.Bonuses[kind]}");
            SideAction(row, "buy:" + kind, can ? $"Buy {price}" : $"Need {price - p.Cassettes}", can, () => Spend(q => ProfileRules.BuyBonus(q, kind), BonusName(kind) + " is in reserve."));
        }

        private void PackRow(Transform list, ProfileConstants.CassettePack pack)
        {
            var row = OfferRow(list, "pack:" + pack.Id, Art.Icon("cassette"), $"{pack.Cassettes} cassettes", pack.Price);
            SideAction(row, "buy:" + pack.Id, pack.Price, false, null);
        }

        // ---- galerie des champions ------------------------------------------

        private void BuildChampions()
        {
            if (_detail != null) { BuildChampionDetail(_detail); return; }
            var sheet = HideoutSheet("Champions", "Champions", "Touch a poster to see the deck.");
            var list = ScrollArea(sheet, "Gallery");
            var all = GameText.Champions;
            for (int start = 0; start < all.Count; start += GalleryColumns)
            {
                var row = Ui.Row(list, "GalleryRow", 14, 0);
                Ui.Size(row, h: TileHeight);
                for (int i = start; i < Math.Min(all.Count, start + GalleryColumns); i++) Tile(row, all[i].Id);
            }
            BackButton(sheet);
        }

        private void Tile(Transform row, string id)
        {
            bool open = ProfileRules.IsUnlocked(_profile, id);
            var node = Ui.Column(row, "champion:" + id, 4, 10);
            Ui.Size(node, w: 0f, flexW: 1f);
            var bg = node.gameObject.AddComponent<PaperGraphic>();
            bg.color = open ? Pal.Paper : Pal.Paper2;
            Ui.Hard(node.gameObject, 3f, 6f);
            var b = node.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            b.onClick.AddListener(() => { _detail = id; Render(); });
            var pic = Ui.Picture(node, Art.Champion(id), 280f, 290f, "Cutout");
            pic.color = open ? Color.white : new Color(0.25f, 0.25f, 0.27f, 1f);
            Ui.Label(node, Cards.Champions[id].Name, Ui.Heading, Pal.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(node, open ? Faces[id].Genre : "Locked", Ui.Small, open ? Pal.AccentInkOf(id) : Pal.Ink, TextAnchor.MiddleCenter);
        }

        private void BuildChampionDetail(string id)
        {
            var def = Cards.Champions[id];
            var p = _profile;
            bool open = ProfileRules.IsUnlocked(p, id);
            var sheet = HideoutSheet("ChampionDetail", def.Name, Faces[id].Genre);
            var list = ScrollArea(sheet, "Detail");
            var head = Ui.Row(list, "Head", 18, 0);
            Ui.Size(head, h: 330f);
            var pic = Ui.Picture(head, Art.Champion(id), 220f, 320f, "Cutout");
            pic.color = open ? Color.white : new Color(0.25f, 0.25f, 0.27f, 1f);
            var info = Ui.Column(head, "Info", 8, 0);
            Ui.Size(info, flexW: 1f);
            Ui.Label(info, Faces[id].Mechanic, Ui.Small, Pal.Ink, TextAnchor.UpperLeft);
            if (!open) LockBlock(info, p, id);
            Shelf(list, "Starting deck");
            foreach (var group in def.StarterDeck.GroupBy(c => c)) Ui.Label(list, $"x{group.Count()}  {Cards.ById[group.Key].Name}", Ui.Small, Pal.Ink);
            var pool = def.RewardPool.Distinct().ToList();
            int met = pool.Count(c => p.SeenCards.Contains(c));
            Shelf(list, "Reward cards");
            Ui.Label(list, $"{met} of {pool.Count} cards met", Ui.Small, Pal.Ink).name = "met";
            foreach (string card in pool)
            {
                bool seen = p.SeenCards.Contains(card);
                Ui.Label(list, seen ? Cards.ById[card].Name : Cards.ById[card].Name + "  (Not met yet)", Ui.Small, seen ? Pal.Ink : Disabled);
            }
            Note(sheet);
            Ui.Button(sheet, "back", "Back to the posters", () => { _detail = null; _confirm = null; Render(); }, size: Ui.Body, height: 100f);
        }

        private void LockBlock(Transform info, Profile p, string id)
        {
            int price = ProfileConstants.ChampionPrice;
            var box = Ui.Panel(info, "Lock", Pal.Paper2, Pal.Ink, 6f, 12);
            Ui.Label(box, $"Locked. Reach Setlist tier {ProfileRules.TierOfChampion(id)}, or unlock now for {price} cassettes.", 22, Pal.Ink);
            bool can = p.Cassettes >= price;
            string key = "unlock:" + id;
            var b = Ui.Button(box, key, _confirm == key ? $"Confirm: spend {price} cassettes" : $"Unlock for {price} cassettes", () =>
            {
                if (_confirm == key) Spend(q => ProfileRules.BuyChampion(q, id), Cards.Champions[id].Name + " is yours.");
                else { _confirm = key; Render(); }
            }, primary: can, size: 22, height: 76f);
            b.interactable = can;
            if (!can) b.GetComponentInChildren<Text>().color = Disabled;
        }
    }
}
