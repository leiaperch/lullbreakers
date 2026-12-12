using System;
using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine
{
    /// <summary>L'effet d'une étoile du Night Sky de Tarry : `hit`, `hitAll`, `guard`, `draw` ou `crack`.</summary>
    public sealed class StarEffect
    {
        public string Kind;
        public int Amount;
        public string TargetUid;

        public static StarEffect Hit(int amount, string targetUid) => new StarEffect { Kind = "hit", Amount = amount, TargetUid = targetUid };
        public static StarEffect HitAll(int amount) => new StarEffect { Kind = "hitAll", Amount = amount };
        public static StarEffect Guard(int amount) => new StarEffect { Kind = "guard", Amount = amount };
        public static StarEffect Draw(int amount) => new StarEffect { Kind = "draw", Amount = amount };
        public static StarEffect Crack(int amount, string targetUid) => new StarEffect { Kind = "crack", Amount = amount, TargetUid = targetUid };
    }

    /// <summary>API d'effets de Tarry : les verbes communs plus Delay, Rewind, Slow Down et les chutes forcées.</summary>
    public interface ITarryApi
    {
        void Place(int slot, StarEffect effect);
        /// <summary>Delay ajouté par le défi à toute carte (0 hors défi).</summary>
        int ExtraDelay { get; }
        /// <summary>Second défi : Delay ajouté à chaque Delay posé (0 hors second défi).</summary>
        int SetDelay { get; }
        void Rewind();
        void SlowDown();
        void FallNearest();
        void FallAll();
    }

    public sealed class TarryFx : Fx
    {
        private readonly ITarryApi _kit;
        private readonly FxTarget _target;

        internal TarryFx(ITarryApi kit, FxTarget target)
        {
            _kit = kit;
            _target = target;
        }

        public string TargetUid => _target?.Uid;
        public void Delay(int slot, StarEffect effect) => _kit.Place(slot + _kit.ExtraDelay + _kit.SetDelay, effect);

        /// <summary>Défi : les verbes immédiats d'une carte passent par le Night Sky à Delay 1 (le délai d'une carte immédiate plus le Delay en plus).</summary>
        public override void Hit(int n)
        {
            if (_kit.ExtraDelay == 0) base.Hit(n);
            else if (_target != null) _kit.Place(_kit.ExtraDelay, StarEffect.Hit(n, _target.Uid));
        }

        public override void HitAll(int n)
        {
            if (_kit.ExtraDelay == 0) base.HitAll(n);
            else _kit.Place(_kit.ExtraDelay, StarEffect.HitAll(n));
        }

        public override void Guard(int n)
        {
            if (_kit.ExtraDelay == 0) base.Guard(n);
            else _kit.Place(_kit.ExtraDelay, StarEffect.Guard(n));
        }

        public override void Draw(int n)
        {
            if (_kit.ExtraDelay == 0) base.Draw(n);
            else _kit.Place(_kit.ExtraDelay, StarEffect.Draw(n));
        }
        public void Rewind() => _kit.Rewind();
        public void SlowDown() => _kit.SlowDown();
        public void FallNearest() => _kit.FallNearest();
        public void FallAll() => _kit.FallAll();
    }

    /// <summary>Le kit de Tarry : Night Sky, Delay, chute, Starlight, Rewind et Slow Down.</summary>
    public sealed class TarryKit : IKit, ITarryApi
    {
        private sealed class Star
        {
            public int Seq;
            public int Slot;
            public StarEffect Effect;
            public int Starlight;
        }

        private readonly ICombatHost _host;
        private List<Star> _sky = new List<Star>();
        private int _seq;
        private bool _starting;

        private readonly int _extraDelay;
        private readonly double _fallFactor;

        /// <summary>Défi : tout Delay grandit de ChallengeRules.TarryDelay et ce qui tombe frappe ChallengeRules.TarryFallFactor fois plus fort, arrondi à l'inférieur.</summary>
        public TarryKit(ICombatHost host)
        {
            _host = host;
            _extraDelay = host.Challenge ? ChallengeRules.TarryDelay : 0;
            _fallFactor = host.Challenge ? ChallengeRules.TarryFallFactor : 1.0;
        }

        public int ExtraDelay => _extraDelay;

        /// <summary>Second défi : Delay ajouté à chaque étoile posée, celles d'Ebbe comprises.</summary>
        public int SetDelay => _host.Challenge2 ? Challenge2Rules.TarryDelay : 0;

        public bool IsLoud() => false;

        public Dictionary<string, object> PlayerView() => new Dictionary<string, object>
        {
            { "feedback", 0 }, { "feedbackMax", 0 }, { "posture", "quiet" },
        };

        public Dictionary<string, object> ChampionView()
        {
            var sky = _sky.OrderBy(s => s.Slot).ThenBy(s => s.Seq).Select(s => new Dictionary<string, object>
            {
                { "slot", s.Slot }, { "kind", s.Effect.Kind }, { "amount", s.Effect.Amount }, { "starlight", s.Starlight }, { "target", s.Effect.TargetUid },
            }).ToList();
            return new Dictionary<string, object> { { "id", "tarry" }, { "sky", sky }, { "capacity", Capacity() } };
        }

        public int BeatBonus() => 0;

        public int Cost(CardDef def, Card card) => def.Cost;

        /// <summary>Les étoiles tombent (après la remise à zéro du Brace, avant la pioche), puis Insomnia et Ebbe.</summary>
        public void StartTurn()
        {
            _starting = true;
            int fallen = Advance();
            int insomnia = _host.AnthemCount(TarryChampion.Insomnia);
            if (fallen > 0 && insomnia > 0)
            {
                _host.Emit("allyAct", "Insomnia: one more card next turn");
                _host.DrawNextTurn(TarryChampion.InsomniaDraw * insomnia);
            }
            if (_host.AllyId() == TarryChampion.Ebbe)
            {
                _host.Emit("allyAct", "Ebbe adds a star");
                Place(TarryChampion.EbbeDelay + SetDelay, StarEffect.Hit(TarryChampion.EbbeDamage, null));
            }
            _starting = false;
        }

        public void EndTurn() { }

        public void AfterPlay(CardDef def, PlayRecord record, bool wasLoud, Card card, Enemy target) { }

        public void OnEnemyAttack() { }

        public Fx MakeFx(PlayRecord record, Enemy target, bool loud, Card card) => new TarryFx(this, FxTarget.Of(target));

        private int Capacity() => _host.AnthemCount(TarryChampion.SlowMotion) > 0 ? TarryChampion.SkyMaxSlowMotion : TarryChampion.SkyMax;

        /// <summary>Un ciel plein fait d'abord tomber son étoile la plus proche, avec la Starlight déjà gagnée.</summary>
        public void Place(int slot, StarEffect effect)
        {
            if (_sky.Count >= Capacity()) Fall(Nearest(), 0);
            _seq += 1;
            _sky.Add(new Star { Seq = _seq, Slot = slot, Effect = effect, Starlight = 0 });
            _host.Emit("starSet", $"A star is set in slot {slot}", new Dictionary<string, object> { { "slot", slot }, { "kind", effect.Kind } });
            BraceEnemies();
            if (_sky.Count >= Capacity()) _host.Emit("skyFull", null);
        }

        /// <summary>Second défi : chaque ennemi vivant gagne Challenge2Rules.TarryEnemyBrace Brace quand une étoile est posée.</summary>
        private void BraceEnemies()
        {
            if (!_host.Challenge2) return;
            foreach (var e in _host.Alive()) e.Brace += Challenge2Rules.TarryEnemyBrace;
            _host.Emit("starBrace", $"Every enemy gains {Challenge2Rules.TarryEnemyBrace} Brace", new Dictionary<string, object> { { "amount", Challenge2Rules.TarryEnemyBrace } });
        }

        /// <summary>La plus petite case, la plus ancienne à égalité.</summary>
        private Star Nearest()
        {
            Star best = _sky[0];
            foreach (var s in _sky)
            {
                if (s.Slot < best.Slot || (s.Slot == best.Slot && s.Seq < best.Seq)) best = s;
            }
            return best;
        }

        /// <summary>Chaque étoile se rapproche d'une case et gagne de la Starlight ; rend le nombre de chutes.</summary>
        private int Advance()
        {
            foreach (var star in _sky)
            {
                star.Slot -= 1;
                star.Starlight += TarryChampion.Starlight;
            }
            return DropDue();
        }

        private int DropDue()
        {
            var due = _sky.Where(s => s.Slot <= 0).OrderBy(s => s.Seq).ToList();
            foreach (var s in due) Fall(s, 0);
            return due.Count;
        }

        public void Rewind()
        {
            foreach (var s in _sky) s.Slot -= 1;
            _host.Emit("skyShift", "Rewind: the stars move closer", new Dictionary<string, object> { { "dir", "rewind" }, { "moved", _sky.Count } });
            DropDue();
        }

        public void SlowDown()
        {
            int moved = _sky.Count(s => s.Slot < TarryChampion.MaxSlot);
            foreach (var s in _sky) s.Slot = Math.Min(TarryChampion.MaxSlot, s.Slot + 1);
            _host.Emit("skyShift", "Slow Down: the stars move away", new Dictionary<string, object> { { "dir", "slow" }, { "moved", moved } });
        }

        public void FallNearest()
        {
            if (_sky.Count == 0) return;
            var star = Nearest();
            Fall(star, TarryChampion.Starlight * star.Slot);
        }

        public void FallAll()
        {
            foreach (var s in _sky.OrderBy(x => x.Seq).ToList()) Fall(s, TarryChampion.Starlight * s.Slot);
        }

        private void Fall(Star star, int extra)
        {
            _sky = _sky.Where(s => s != star).ToList();
            int power = star.Starlight + extra;
            string kind = star.Effect.Kind;
            _host.Emit("starFall", $"A star falls ({kind}, Starlight {power})", new Dictionary<string, object> { { "kind", kind }, { "starlight", power } });
            Resolve(star.Effect, power);
            int afterglow = _host.AnthemCount(TarryChampion.Afterglow);
            if (afterglow > 0) _host.GainBrace(TarryChampion.AfterglowBrace * afterglow);
            if (_host.AllyId() == TarryChampion.Wenna) WennaSpeaks();
        }

        /// <summary>Effet d'une étoile qui tombe ; le boss Curfew Warden le réduit de moitié un tour sur deux (Lights Out).</summary>
        private int Total(int amount, int power) => (int)Math.Floor((amount + power) * _fallFactor * _host.StarFactor());

        private void Resolve(StarEffect effect, int power)
        {
            int amount = effect.Amount;
            switch (effect.Kind)
            {
                case "hit": StrikeOne(effect, Total(amount, power), (e, n) => _host.DamageEnemy(e, n, true)); break;
                case "hitAll":
                    foreach (var e in _host.Alive()) _host.DamageEnemy(e, Total(amount, power), true);
                    break;
                case "guard": _host.GainBrace(Total(amount, power)); break;
                case "draw": DrawCards(amount); break;
                case "crack": StrikeOne(effect, amount, ApplyCrack); break;
            }
        }

        /// <summary>La cible propre de l'étoile si elle vit, sinon un ennemi vivant au hasard, sinon l'étoile se perd.</summary>
        private void StrikeOne(StarEffect effect, int amount, Action<Enemy, int> apply)
        {
            var alive = _host.Alive();
            var own = alive.Find(e => e.Uid == effect.TargetUid);
            var victim = own ?? (alive.Count > 0 ? _host.Rng.Pick(alive) : null);
            if (victim == null)
            {
                _host.Emit("starLost", "The star fades: no enemy left", new Dictionary<string, object> { { "kind", effect.Kind } });
                return;
            }
            apply(victim, amount);
        }

        private void ApplyCrack(Enemy e, int n)
        {
            e.Crack += n;
            _host.Emit("status", $"{e.Def.Name} gets Crack {n}");
        }

        private void DrawCards(int n)
        {
            if (_starting) _host.DrawNextTurn(n);
            else _host.Draw(n);
        }

        private void WennaSpeaks()
        {
            _host.Emit("allyAct", $"Wenna's voice: {TarryChampion.WennaDamage} damage to all enemies");
            foreach (var e in _host.Alive()) _host.DamageEnemy(e, TarryChampion.WennaDamage, false);
        }
    }

    public static class TarryChampion
    {
        public const string Name = "Tarry";
        internal const string SlowMotion = "slowMotion";
        internal const string Insomnia = "insomnia";
        internal const string Afterglow = "afterglow";
        internal const string Ebbe = "ebbe";
        internal const string Wenna = "wenna";

        internal const int SkyMax = 4;
        internal const int SkyMaxSlowMotion = 6;
        internal const int MaxSlot = 3;
        internal const int Starlight = 2;
        internal const int InsomniaDraw = 1;
        internal const int AfterglowBrace = 3;
        internal const int WennaDamage = 3;
        internal const int EbbeDelay = 2;
        internal const int EbbeDamage = 5;

        private const int DistantHumDamage = 7;
        private const int NightParkaBrace = 3;
        private const int NightParkaLater = 4;
        private const int BreakbeatDamage = 6;
        private const int SpareBatteriesBrace = 6;
        private const int TapeDelayDamage = 3;
        private const int TapeDelayLater = 5;
        private const int DowntempoBrace = 9;
        private const int VinylCrackleDamage = 4;
        private const int NamedStarDamage = 8;
        private const int HalfTimeDamage = 4;
        private const int HalfTimeMute = 1;
        private const int HalfTimeCrack = 1;
        private const int PitchDownBrace = 4;
        private const int BraidedCableBrace = 5;
        private const int BraidedCableLater = 8;
        private const int DishSweepDamage = 8;
        private const int LoFiDamage = 5;
        private const int SleeplessDamage = 5;
        private const int StardropDamage = 14;

        private static CardDef Card(
            string id, string name, int cost, CardType type, Rarity rarity, TargetMode target, string text,
            Action<TarryFx> play, bool burn = false, int? allyVoice = null, string image = null)
        {
            return new CardDef
            {
                Id = id, Name = name, Cost = cost, Type = type, Rarity = rarity, Target = target, Text = text,
                Burn = burn, AllyVoice = allyVoice, Image = image,
                Play = fx => play((TarryFx)fx),
            };
        }

        private static readonly CardDef[] CardList =
        {
            Card("distantHum", "Distant Hum", 1, CardType.Attack, Rarity.Starter, TargetMode.Always, "Delay 1: deal 7 damage.",
                fx => fx.Delay(1, StarEffect.Hit(DistantHumDamage, fx.TargetUid))),
            Card("nightParka", "Night Parka", 1, CardType.Guard, Rarity.Starter, TargetMode.Never, "Gain 3 Brace. Delay 1: gain 4 Brace.",
                fx =>
                {
                    fx.Guard(NightParkaBrace);
                    fx.Delay(1, StarEffect.Guard(NightParkaLater));
                }),
            Card("breakbeat", "Breakbeat", 1, CardType.Attack, Rarity.Common, TargetMode.Always, "Deal 6 damage.",
                fx => fx.Hit(BreakbeatDamage)),
            Card("spareBatteries", "Spare Batteries", 1, CardType.Guard, Rarity.Common, TargetMode.Never, "Gain 6 Brace.",
                fx => fx.Guard(SpareBatteriesBrace)),
            Card("coldTea", "Cold Tea", 0, CardType.Trick, Rarity.Common, TargetMode.Never, "Draw a card. Delay 1: draw a card.",
                fx =>
                {
                    fx.Draw(1);
                    fx.Delay(1, StarEffect.Draw(1));
                }),
            Card("tapeDelay", "Tape Delay", 1, CardType.Attack, Rarity.Common, TargetMode.Always, "Deal 3 damage. Delay 2: deal 5 damage.",
                fx =>
                {
                    fx.Hit(TapeDelayDamage);
                    fx.Delay(2, StarEffect.Hit(TapeDelayLater, fx.TargetUid));
                }),
            Card("downtempo", "Downtempo", 1, CardType.Guard, Rarity.Common, TargetMode.Never, "Delay 1: gain 9 Brace.",
                fx => fx.Delay(1, StarEffect.Guard(DowntempoBrace))),
            Card("vinylCrackle", "Vinyl Crackle", 1, CardType.Attack, Rarity.Common, TargetMode.Never, "Delay 1: deal 4 damage to all enemies.",
                fx => fx.Delay(1, StarEffect.HitAll(VinylCrackleDamage))),
            Card("namedStar", "Named Star", 1, CardType.Attack, Rarity.Common, TargetMode.Always, "Delay 3: deal 8 damage.",
                fx => fx.Delay(3, StarEffect.Hit(NamedStarDamage, fx.TargetUid))),
            Card("halfTime", "Half-Time", 1, CardType.Attack, Rarity.Common, TargetMode.Always, "Deal 4 damage. Apply 1 Mute. Delay 1: apply 1 Crack.",
                fx =>
                {
                    fx.Hit(HalfTimeDamage);
                    fx.Mute(HalfTimeMute, false);
                    fx.Delay(1, StarEffect.Crack(HalfTimeCrack, fx.TargetUid));
                }),
            Card("rewind", "Rewind", 0, CardType.Trick, Rarity.Common, TargetMode.Never, "Rewind. Draw a card.",
                fx =>
                {
                    fx.Rewind();
                    fx.Draw(1);
                }),
            Card("pitchDown", "Pitch Down", 1, CardType.Guard, Rarity.Common, TargetMode.Never, "Gain 4 Brace. Slow Down.",
                fx =>
                {
                    fx.Guard(PitchDownBrace);
                    fx.SlowDown();
                }),
            Card("braidedCable", "Braided Cable", 1, CardType.Guard, Rarity.Uncommon, TargetMode.Never, "Gain 5 Brace. Delay 2: gain 8 Brace.",
                fx =>
                {
                    fx.Guard(BraidedCableBrace);
                    fx.Delay(2, StarEffect.Guard(BraidedCableLater));
                }),
            Card("dishSweep", "Dish Sweep", 2, CardType.Attack, Rarity.Uncommon, TargetMode.Never, "Delay 2: deal 8 damage to all enemies.",
                fx => fx.Delay(2, StarEffect.HitAll(DishSweepDamage))),
            Card("tarryLoFi", "Lo-Fi", 0, CardType.Attack, Rarity.Uncommon, TargetMode.Always, "Delay 1: deal 5 damage.",
                fx => fx.Delay(1, StarEffect.Hit(LoFiDamage, fx.TargetUid))),
            Card("brokenAlarm", "Broken Alarm", 1, CardType.Trick, Rarity.Uncommon, TargetMode.Never,
                "The nearest star falls now. It gains the Starlight it would have earned by waiting. Draw a card.",
                fx =>
                {
                    fx.FallNearest();
                    fx.Draw(1);
                }),
            Card(SlowMotion, "Slow Motion", 1, CardType.Anthem, Rarity.Uncommon, TargetMode.Never, "Your Night Sky holds 6 stars.", fx => { }),
            Card(Insomnia, "Insomnia", 1, CardType.Anthem, Rarity.Uncommon, TargetMode.Never,
                "At the start of your turn, if at least one star falls, draw a card.", fx => { }),
            Card("sleeplessTimes", "Sleepless Times", 2, CardType.Attack, Rarity.Uncommon, TargetMode.Always,
                "Deal 5 damage. Delay 1: deal 5 damage. Delay 2: deal 5 damage. Delay 3: deal 5 damage.",
                fx =>
                {
                    fx.Hit(SleeplessDamage);
                    for (int slot = 1; slot <= MaxSlot; slot++) fx.Delay(slot, StarEffect.Hit(SleeplessDamage, fx.TargetUid));
                }),
            Card(Ebbe, "Ebbe, Old Lookout", 1, CardType.Ally, Rarity.Uncommon, TargetMode.Never,
                "At the start of your turn, after stars fall, add a star: Delay 2: deal 5 damage.", fx => { }, allyVoice: 10, image: "ebbe_zine_b"),
            Card("stardrop", "Stardrop", 3, CardType.Attack, Rarity.Rare, TargetMode.Never, "Delay 3: deal 14 damage to all enemies. Burn.",
                fx => fx.Delay(3, StarEffect.HitAll(StardropDamage)), burn: true),
            Card("daybreak", "Daybreak", 1, CardType.Trick, Rarity.Rare, TargetMode.Never,
                "Every star falls now, with the Starlight it would have earned by waiting. Burn.", fx => fx.FallAll(), burn: true),
            Card(Afterglow, "Afterglow", 2, CardType.Anthem, Rarity.Rare, TargetMode.Never, "Whenever a star falls, gain 3 Brace.", fx => { }),
            Card(Wenna, "Wenna, First Awake", 2, CardType.Ally, Rarity.Rare, TargetMode.Never,
                "Whenever a star falls, deal 3 damage to all enemies.", fx => { }, allyVoice: 14, image: "wenna_zine_a"),
            Card("wakeCall", "Wake Call", 1, CardType.Trick, Rarity.Rare, TargetMode.Never,
                "Every star falls now. Burn.",
                fx => fx.FallAll(), burn: true).AsStory(),
        };

        public static readonly ChampionDef Def = new ChampionDef
        {
            Id = "tarry",
            Name = Name,
            Pronoun = "she",
            StarterDeck = new[] { "hit", "hit", "cover", "cover", "distantHum", "distantHum", "nightParka", "nightParka", "tapeDelay", "spareBatteries" },
            // Les 22 cartes de Tarry hors départ qu'une récompense peut proposer.
            RewardPool = CardList
                .Where(d => !d.Story && (d.Rarity == Rarity.Common || d.Rarity == Rarity.Uncommon || d.Rarity == Rarity.Rare))
                .Select(d => d.Id).ToList(),
            Cards = CardList,
            CreateKit = host => new TarryKit(host),
        };
    }
}
