using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine
{
    /// <summary>API d'effets de Rasp : les verbes communs plus Feedback, posture et Go Loud.</summary>
    public sealed class RaspFx : Fx
    {
        private readonly RaspKit _kit;
        private readonly PlayRecord _record;

        internal RaspFx(RaspKit kit, PlayRecord record)
        {
            _kit = kit;
            _record = record;
        }

        public int Feedback => _kit.Feedback;
        public void GainFeedback(int n) => _kit.GainFeedback(n);
        public void GoLoud(bool doubled = false) => _kit.GoLoud(_record, doubled);
        public void ReturnQuiet() => _kit.ReturnQuiet();
        public void GuardStatic() => _kit.GuardStatic();
    }

    /// <summary>Le kit de Rasp : Feedback, posture, Go Loud et les anthems et alliés de Rasp.</summary>
    public sealed class RaspKit : IKit
    {
        private const int QuietBraceOnLoud = 6;
        private const int GravyBite = 3;
        private const int GravyHowl = 3;
        private const int NightjarFeedback = 2;
        private const string Quiet = "quiet";
        private const string Loud = "loud";

        private readonly ICombatHost _host;
        private int _feedback;
        private string _posture = Quiet;
        private bool _wentLoud;
        private bool _wentLoudLast;
        private bool _staticGuard;
        private int _goLouds;
        private readonly int _feedbackMax;
        private readonly int _goLoudLimit;

        /// <summary>Défi : la Feedback monte à ChallengeRules.FeedbackMax et un seul Go Loud par combat prend effet.</summary>
        public RaspKit(ICombatHost host)
        {
            _host = host;
            _feedbackMax = host.Challenge ? ChallengeRules.FeedbackMax : Constants.FeedbackMax;
            _goLoudLimit = host.Challenge ? ChallengeRules.GoLoudPerFight : int.MaxValue;
            if (host.Challenge2) _feedback = System.Math.Min(_feedbackMax, host.StartFeedback);
        }

        internal int Feedback => _feedback;

        public bool IsLoud() => _posture == Loud;

        public Dictionary<string, object> PlayerView() => new Dictionary<string, object>
        {
            { "feedback", _feedback }, { "feedbackMax", _feedbackMax }, { "posture", _posture },
        };

        public Dictionary<string, object> ChampionView() => new Dictionary<string, object> { { "id", "rasp" }, { "goLoudSpent", _goLouds >= _goLoudLimit } };

        /// <summary>Beats en plus au début du tour (Slacker).</summary>
        public int BeatBonus() => _wentLoudLast ? 0 : _host.AnthemCount("slacker");

        public int Cost(CardDef def, Card card) => IsLoud() && def.LoudCost.HasValue ? def.LoudCost.Value : def.Cost;

        public void StartTurn()
        {
            _staticGuard = false;
            _wentLoud = false;
            string allyId = _host.AllyId();
            if (allyId == "gravy")
            {
                var target = _host.Rng.Pick(_host.Alive());
                _host.Emit("allyAct", "Gravy and the Strays bite");
                _host.DamageEnemy(target, GravyBite, false);
            }
            else if (allyId == "nightjar")
            {
                GainFeedback(NightjarFeedback);
                _host.Emit("allyAct", $"Nightjar tunes the radio: Feedback {_feedback}");
            }
        }

        public void EndTurn()
        {
            _wentLoudLast = _wentLoud;
            _posture = Quiet;
        }

        public void AfterPlay(CardDef def, PlayRecord record, bool wasLoud, Card card, Enemy target)
        {
            if (!wasLoud && !record.GoLoud && !IsLoud()) GainFeedback(Constants.QuietPlayFeedback);
        }

        public void OnEnemyAttack()
        {
            if (_staticGuard) GainFeedback(1);
        }

        public Fx MakeFx(PlayRecord record, Enemy target, bool loud, Card card) => new RaspFx(this, record);

        internal void GainFeedback(int n)
        {
            _feedback = System.Math.Min(_feedbackMax, _feedback + n);
            if (_host.Challenge2 && _feedback >= Challenge2Rules.RaspBlastAt && !_wentLoud) Blast();
        }

        /// <summary>Second défi : la Feedback au seuil sans Go Loud ce tour blesse Rasp (le Brace absorbe) et retombe à 0.</summary>
        private void Blast()
        {
            _feedback = 0;
            _host.Emit("feedbackBlast", $"{RaspChampion.Name}'s Feedback blasts back");
            _host.HitPlayer(Challenge2Rules.RaspBlastDamage);
        }

        internal void ReturnQuiet()
        {
            _posture = Quiet;
            _host.Emit("posture", $"{RaspChampion.Name} returns to Quiet");
        }

        internal void GuardStatic() => _staticGuard = true;

        internal void GoLoud(PlayRecord record, bool doubled)
        {
            if (_goLouds >= _goLoudLimit)
            {
                _host.Emit("goLoudBlocked", $"{RaspChampion.Name} has already gone loud this fight");
                return;
            }
            _goLouds += 1;
            int feedback = _feedback;
            int releases = _host.AnthemCount("everySpeaker") > 0 ? Constants.EverySpeakerReleases : 1;
            int perRelease = feedback * Constants.GoLoudMultiplier * (doubled ? Constants.OverloadFactor : 1);
            _posture = Loud;
            _wentLoud = true;
            record.GoLoud = true;
            record.Release = feedback;
            var touched = new List<Enemy>();
            var release = new Tally();
            int cap = _host.GoLoudCap();
            var limit = new Limit { Cap = cap };
            for (int r = 0; r < releases; r++) Volley(perRelease, release, touched, true, limit);
            if (limit.Capped) _host.Emit("limiter", $"The Limiter caps Go Loud at {cap} damage");
            _feedback = 0;
            _host.Emit("goLoud", release.Total > 0
                ? $"{RaspChampion.Name} goes loud: {release.Total} damage to all enemies"
                : $"{RaspChampion.Name} goes loud",
                new Dictionary<string, object> { { "feedback", feedback }, { "total", release.Total }, { "targets", release.Targets.ToList() } });
            for (int i = 0; i < _host.AnthemCount("quietLoud"); i++) _host.GainBrace(QuietBraceOnLoud);
            if (_host.AllyId() == "gravy")
            {
                var howl = new Tally();
                Volley(GravyHowl, howl, touched, false);
                _host.Emit("allyAct", howl.Total > 0
                    ? $"The Strays howl: {howl.Total} damage to all enemies"
                    : "The Strays howl",
                    new Dictionary<string, object> { { "total", howl.Total }, { "targets", howl.Targets.ToList() } });
            }
            foreach (var e in touched) _host.SettleEnemy(e);
        }

        private sealed class Limit
        {
            public int Cap;
            public bool Capped;
            public readonly Dictionary<Enemy, int> Used = new Dictionary<Enemy, int>();
        }

        /// <summary>Boss d'histoire (Noise Gate) : la Feedback au-dessus de `max` est perdue ; renvoie combien.</summary>
        public int CapFeedback(int max)
        {
            int lost = System.Math.Max(0, _feedback - max);
            _feedback -= lost;
            return lost;
        }

        private sealed class Tally
        {
            public int Total;
            public readonly List<string> Targets = new List<string>();
        }

        /// <summary>Frappe chaque ennemi encore debout, ajoute les dégâts au `tally` et laisse les morts à l'appelant.</summary>
        private void Volley(int baseDamage, Tally tally, List<Enemy> touched, bool playerCard, Limit limit = null)
        {
            double muffle = _host.MuffleFactor();
            foreach (var e in _host.Alive().Where(x => x.Voice > 0).ToList())
            {
                int ceiling = limit == null ? int.MaxValue : limit.Cap - (limit.Used.TryGetValue(e, out var used) ? used : 0);
                var (amount, _, capped) = _host.StrikeCapped(e, baseDamage, playerCard, muffle, ceiling);
                if (limit != null)
                {
                    limit.Used[e] = (limit.Used.TryGetValue(e, out var before) ? before : 0) + amount;
                    limit.Capped |= capped;
                }
                if (!touched.Contains(e)) touched.Add(e);
                if (amount <= 0) continue;
                tally.Total += amount;
                if (!tally.Targets.Contains(e.Uid)) tally.Targets.Add(e.Uid);
            }
        }
    }

    public static class RaspChampion
    {
        public const string Name = "Rasp";

        private static CardDef Card(
            string id, string name, int cost, CardType type, Rarity rarity, TargetMode target, string text,
            System.Action<RaspFx> play, int? loudCost = null, bool burn = false, int? allyVoice = null, string image = null, bool story = false)
        {
            return new CardDef
            {
                Id = id, Name = name, Cost = cost, LoudCost = loudCost, Type = type, Rarity = rarity, Target = target, Text = text,
                Burn = burn, AllyVoice = allyVoice, Image = image, Story = story,
                Play = fx => play((RaspFx)fx),
            };
        }

        private static readonly CardDef[] CardList =
        {
            Card("hum", "Hum", 1, CardType.Guard, Rarity.Starter, TargetMode.Never,
                "Gain 5 Brace. Quiet: gain 1 more Feedback.",
                fx =>
                {
                    fx.Guard(5);
                    if (!fx.Loud) fx.GainFeedback(1);
                }),
            Card("kickThePedal", "Kick the Pedal", 1, CardType.Attack, Rarity.Starter, TargetMode.Always,
                "Go Loud. Deal 4 damage.",
                fx =>
                {
                    fx.GoLoud();
                    fx.Hit(4);
                }),
            Card("dropD", "Drop D", 1, CardType.Attack, Rarity.Common, TargetMode.Always,
                "Deal 8 damage. Loud: deal 2 more.",
                fx => fx.Hit(fx.Loud ? 10 : 8)),
            Card("fuzz", "Fuzz", 1, CardType.Attack, Rarity.Common, TargetMode.Always,
                "Deal 3 damage twice. Loud: three times.",
                fx =>
                {
                    int times = fx.Loud ? 3 : 2;
                    for (int i = 0; i < times; i++) fx.Hit(3);
                }),
            Card("flannelLayers", "Flannel Layers", 1, CardType.Guard, Rarity.Common, TargetMode.Never,
                "Gain 6 Brace. Quiet: gain 3 more.",
                fx => fx.Guard(fx.Loud ? 6 : 9)),
            Card("meh", "Meh", 0, CardType.Trick, Rarity.Common, TargetMode.Never,
                "Draw a card. Quiet: gain 1 more Feedback.",
                fx =>
                {
                    fx.Draw(1);
                    if (!fx.Loud) fx.GainFeedback(1);
                }),
            Card("snooze", "Snooze", 1, CardType.Trick, Rarity.Common, TargetMode.Never,
                "At the start of your next turn, draw 2 more cards.",
                fx => fx.DrawNextTurn(2)),
            Card("attentionCitizens", "Attention, Citizens", 1, CardType.Attack, Rarity.Common, TargetMode.Quiet,
                "Deal 5 damage. Apply 1 Mute. Loud: to all enemies.",
                fx =>
                {
                    if (fx.Loud)
                    {
                        fx.HitAll(5);
                        fx.Mute(1, true);
                    }
                    else
                    {
                        fx.Hit(5);
                        fx.Mute(1, false);
                    }
                }),
            Card("detune", "Detune", 1, CardType.Attack, Rarity.Common, TargetMode.Always,
                "Deal 5 damage. Apply 1 Crack.",
                fx =>
                {
                    fx.Hit(5);
                    fx.Crack(1, false);
                }),
            Card("sludge", "Sludge", 2, CardType.Attack, Rarity.Common, TargetMode.Always,
                "Deal 12 damage. Loud: costs 1 less.",
                fx => fx.Hit(12), loudCost: 1),
            Card("dustDay", "Dust Day", 1, CardType.Guard, Rarity.Common, TargetMode.Never,
                "Gain 2 Brace. Gain 1 Feedback.",
                fx =>
                {
                    fx.Guard(2);
                    fx.GainFeedback(1);
                }),
            Card("turnItUp", "Turn It Up", 1, CardType.Trick, Rarity.Common, TargetMode.Never,
                "Go Loud. Draw a card.",
                fx =>
                {
                    fx.GoLoud();
                    fx.Draw(1);
                }),
            Card("quietLoud", "Quiet-Loud", 1, CardType.Anthem, Rarity.Uncommon, TargetMode.Never,
                "Whenever you Go Loud, gain 6 Brace.",
                fx => { }),
            Card("touchMeImStatic", "Touch Me I'm Static", 1, CardType.Guard, Rarity.Uncommon, TargetMode.Never,
                "Gain 8 Brace. Whenever an enemy attacks you this turn, gain 1 Feedback.",
                fx =>
                {
                    fx.Guard(8);
                    fx.GuardStatic();
                }),
            Card("forcedSmile", "Forced Smile", 1, CardType.Attack, Rarity.Uncommon, TargetMode.Always,
                "Deal 4 damage, +1 for each Feedback.",
                fx => fx.Hit(4 + fx.Feedback)),
            Card("loFi", "Lo-Fi", 0, CardType.Trick, Rarity.Uncommon, TargetMode.Never,
                "Gain 3 Feedback. Burn.",
                fx => fx.GainFeedback(3), burn: true),
            Card("pirateBroadcast", "Pirate Broadcast", 2, CardType.Attack, Rarity.Uncommon, TargetMode.Never,
                "Deal 6 damage to all enemies. Loud: apply 1 Crack to all enemies.",
                fx =>
                {
                    fx.HitAll(6);
                    if (fx.Loud) fx.Crack(1, true);
                }),
            Card("slacker", "Slacker", 1, CardType.Anthem, Rarity.Uncommon, TargetMode.Never,
                "At the start of your turn, if you didn't Go Loud last turn, gain 1 Beat.",
                fx => { }),
            Card("overload", "Overload", 1, CardType.Attack, Rarity.Uncommon, TargetMode.Never,
                "Go Loud. Your Feedback counts double this time. Burn.",
                fx => fx.GoLoud(true), burn: true),
            Card("gravy", "Gravy and the Strays", 1, CardType.Ally, Rarity.Uncommon, TargetMode.Never,
                "At the start of your turn, deal 3 damage to a random enemy. Whenever you Go Loud, they howl: deal 3 damage to all enemies.",
                fx => { }, allyVoice: 8, image: "gravy_zine_b"),
            Card("blackStaticSun", "Black Static Sun", 2, CardType.Attack, Rarity.Rare, TargetMode.Quiet,
                "Deal 20 damage. Loud: deal 20 damage to all enemies instead.",
                fx =>
                {
                    if (fx.Loud) fx.HitAll(20);
                    else fx.Hit(20);
                }),
            Card("everySpeaker", "Every Speaker", 2, CardType.Anthem, Rarity.Rare, TargetMode.Never,
                "Whenever you Go Loud, release your Feedback twice.",
                fx => { }),
            Card("unplugged", "Unplugged", 1, CardType.Trick, Rarity.Rare, TargetMode.Never,
                "Return to Quiet. Gain 4 Feedback.",
                fx =>
                {
                    fx.ReturnQuiet();
                    fx.GainFeedback(4);
                }),
            Card("nightjar", "Nightjar, Night DJ", 2, CardType.Ally, Rarity.Rare, TargetMode.Never,
                "At the start of your turn, gain 2 Feedback.",
                fx => { }, allyVoice: 12, image: "nightjar_zine_a"),
            Card("pirateSignal", "Pirate Signal", 1, CardType.Trick, Rarity.Rare, TargetMode.Never,
                "Fill your Feedback to 10. Burn.",
                fx => fx.GainFeedback(System.Math.Max(0, Constants.FeedbackMax - fx.Feedback)), burn: true, story: true),
        };

        public static readonly ChampionDef Def = new ChampionDef
        {
            Id = "rasp",
            Name = Name,
            Pronoun = "they",
            StarterDeck = new[] { "hit", "hit", "cover", "cover", "hum", "hum", "kickThePedal", "dropD", "fuzz", "dustDay" },
            // Les 22 cartes de Rasp hors départ qu'une récompense peut proposer.
            RewardPool = CardList
                .Where(d => !d.Story && (d.Rarity == Rarity.Common || d.Rarity == Rarity.Uncommon || d.Rarity == Rarity.Rare))
                .Select(d => d.Id).ToList(),
            Cards = CardList,
            CreateKit = host => new RaspKit(host),
        };
    }
}
