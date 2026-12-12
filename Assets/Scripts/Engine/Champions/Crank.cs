using System;
using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine
{
    /// <summary>La charge d'une carte Sampled résolue pour jouer : `All` vient de Spread ou de Hobb.</summary>
    public sealed class SampledCharge
    {
        public string Kind;
        public int Amount;
        public int Times;
        public bool All;
    }

    /// <summary>API d'effets de Crank : les verbes communs plus Sample, Remix, Cadence et la charge de la carte Sampled jouée.</summary>
    public interface ICrankApi
    {
        int SampledPlayed { get; }
        int SampledCount { get; }
        SampledCharge Resolve(Card card);
        void SampleWith(FxTarget target, IEnumerable<string> remixes);
        void SampleAll();
        void RemixOne(string remix);
        void RemixAll(string remix);
        void Sweep(FxTarget target, bool all);
        void AddCadence(int n);
    }

    public sealed class CrankFx : Fx
    {
        private readonly ICrankApi _kit;
        private readonly FxTarget _target;
        private readonly Card _card;

        internal CrankFx(ICrankApi kit, FxTarget target, Card card)
        {
            _kit = kit;
            _target = target;
            _card = card;
        }

        public SampledCharge Sampled => _kit.Resolve(_card);
        public int SampledInHand => _kit.SampledCount;
        public int SampledPlayed => _kit.SampledPlayed;
        public void Sample(params string[] remixes) => _kit.SampleWith(_target, remixes);
        public void SampleAll() => _kit.SampleAll();
        public void RemixOne(string remix) => _kit.RemixOne(remix);
        public void RemixAll(string remix) => _kit.RemixAll(remix);
        public void Sweep(bool all) => _kit.Sweep(_target, all);
        public void Cadence(int n) => _kit.AddCadence(n);
    }

    /// <summary>Le kit de Crank : Sample, cartes Sampled, Remix, Cadence copiée.</summary>
    public sealed class CrankKit : IKit, ICrankApi
    {
        private sealed class Payload
        {
            public string Kind;
            public int Amount;
            public int Times;
            public string From;
            public int BaseAmount;
            public bool Looped;
            public List<string> Remixes = new List<string>();
        }

        private readonly ICombatHost _host;
        private readonly Dictionary<string, Payload> _payloads = new Dictionary<string, Payload>();
        private int _sampledPlayed;
        private int _cadence;

        private readonly double _sampleShare;

        /// <summary>
        /// Défi : une carte Sampled copie ChallengeRules.CrankSampleShare de l'attaque et brûle en fin de tour. Second défi : elle en copie
        /// Challenge2Rules.CrankSampleShare, et la carte qui échantillonne ne coûte pas de Beat.
        /// </summary>
        public CrankKit(ICombatHost host)
        {
            _host = host;
            _sampleShare = host.Challenge ? ChallengeRules.CrankSampleShare : host.Challenge2 ? Challenge2Rules.CrankSampleShare : CrankChampion.SampleAttackShare;
        }

        public int SampledPlayed => _sampledPlayed;

        public int SampledCount => SampledHand().Count;

        public bool IsLoud() => false;

        public Dictionary<string, object> PlayerView() => new Dictionary<string, object>
        {
            { "feedback", 0 }, { "feedbackMax", 0 }, { "posture", "quiet" },
        };

        public Dictionary<string, object> ChampionView()
        {
            var samples = SampledHand().Select(c =>
            {
                var p = _payloads[c.Uid];
                return new Dictionary<string, object>
                {
                    { "uid", c.Uid }, { "kind", p.Kind }, { "amount", p.Amount }, { "times", p.Times }, { "from", p.From },
                    { "remixes", new List<string>(p.Remixes) },
                };
            }).ToList();
            return new Dictionary<string, object>
            {
                { "id", "crank" }, { "samples", samples }, { "keep", KeepLimit() }, { "sampledThisTurn", _sampledPlayed },
            };
        }

        public int BeatBonus() => 0;

        public int Cost(CardDef def, Card card) => _host.Challenge2 && CrankChampion.Samplers.Contains(def.Id) ? 0 : def.Cost;

        /// <summary>Second défi : une carte Sampled choisit sa cible, un ennemi vivant tiré sur le générateur du défi.</summary>
        public bool PicksTarget(Card card) => _host.Challenge2 && card.Id == CrankChampion.SampledId;

        public Enemy PickTarget(Card card)
        {
            var alive = _host.Alive();
            return alive.Count == 0 ? null : _host.ChallengeRng.Pick(alive);
        }

        /// <summary>Wall of Sirens échantillonne d'abord, pour que Nib règle aussi les nouvelles copies.</summary>
        public void StartTurn()
        {
            _sampledPlayed = 0;
            _cadence = 0;
            int walls = _host.AnthemCount(CrankChampion.WallOfSirens);
            for (int i = 0; i < walls; i++) SampleRandom();
            if (_host.AllyId() == CrankChampion.Nib) Nib();
        }

        public void EndTurn()
        {
            _cadence = 0;
            if (_host.Challenge) _host.BurnHand(c => c.Id == CrankChampion.SampledId);
        }

        public bool KeepsInHand(Card card) => card.Id == CrankChampion.SampledId;

        /// <summary>La Cadence copiée d'un ennemi : un bonus fixe sur les coups des cartes de Crank.</summary>
        public int DamageBonus(Enemy enemy, bool playerCard) => playerCard ? _cadence : 0;

        public void OnBurn(Card card) => _payloads.Remove(card.Uid);

        public void OnEnemyAttack() { }

        /// <summary>Une carte Sampled jouée compte, paie les hymnes, puis revient une fois sous Loop.</summary>
        public void AfterPlay(CardDef def, PlayRecord record, bool wasLoud, Card card, Enemy target)
        {
            if (def.Id != CrankChampion.SampledId) return;
            _payloads.TryGetValue(card.Uid, out var payload);
            _sampledPlayed += 1;
            int tools = _host.AnthemCount(CrankChampion.DontTouchMyTools);
            if (tools > 0) _host.GainBrace(CrankChampion.ToolsBrace * tools);
            int turntablism = _host.AnthemCount(CrankChampion.Turntablism);
            for (int i = 0; i < turntablism; i++) _host.HitRandom(CrankChampion.TurntablismDamage, false);
            if (payload != null && payload.Remixes.Contains(CrankChampion.RemixLoop) && !payload.Looped) LoopBack(payload);
        }

        public Fx MakeFx(PlayRecord record, Enemy target, bool loud, Card card) => new CrankFx(this, FxTarget.Of(target), card);

        public void AddCadence(int n) => _cadence += n;

        public void Sweep(FxTarget target, bool all)
        {
            var targets = all ? _host.Alive() : new List<Enemy> { target?.Enemy };
            foreach (var e in targets.Where(e => e != null)) e.Brace = 0;
        }

        private int KeepLimit() => _host.AnthemCount(CrankChampion.DontTouchMyTools) > 0 ? CrankChampion.SampleKeepTools : CrankChampion.SampleKeep;

        /// <summary>Cartes Sampled en main qui portent une charge, la plus ancienne d'abord.</summary>
        internal List<Card> SampledHand() => _host.Hand().Where(c => c.Id == CrankChampion.SampledId && _payloads.ContainsKey(c.Uid)).ToList();

        public SampledCharge Resolve(Card card)
        {
            if (card == null || !_payloads.TryGetValue(card.Uid, out var p)) return null;
            bool all = p.Remixes.Contains(CrankChampion.RemixSpread) || _host.AllyId() == CrankChampion.Hobb;
            return new SampledCharge { Kind = p.Kind, Amount = p.Amount, Times = p.Times, All = all };
        }

        public void SampleWith(FxTarget target, IEnumerable<string> remixes)
        {
            string uid = Sample(target?.Enemy);
            if (uid == null) return;
            foreach (var r in remixes) Remix(uid, r);
        }

        public void SampleAll()
        {
            foreach (var e in _host.Alive()) Sample(e);
        }

        private void SampleRandom()
        {
            var alive = _host.Alive();
            if (alive.Count > 0) Sample(_host.Rng.Pick(alive));
        }

        /// <summary>Copie l'intention de l'ennemi dans une nouvelle carte Sampled ; rend son uid, ou null quand rien n'est copié.</summary>
        private string Sample(Enemy enemy)
        {
            if (enemy == null || enemy.Dead) return null;
            if (_host.IntentHidden(enemy))
            {
                _host.Emit("sampleEmpty", $"{CrankChampion.Name} cannot sample {enemy.Def.Name}: its intent is hidden", new Dictionary<string, object> { { "enemy", enemy.Uid }, { "hidden", true } });
                return null;
            }
            var charge = ChargeOf(enemy);
            if (charge == null)
            {
                _host.Emit("sampleEmpty", $"{CrankChampion.Name} finds nothing to sample on {enemy.Def.Name}", new Dictionary<string, object> { { "enemy", enemy.Uid } });
                return null;
            }
            charge.From = enemy.Def.Name;
            charge.BaseAmount = charge.Amount;
            string uid = AddCopy(charge);
            if (uid != null)
            {
                _host.Emit("sample", $"{CrankChampion.Name} samples {enemy.Def.Name}: {charge.Kind} {charge.Amount}",
                    new Dictionary<string, object> { { "enemy", enemy.Uid }, { "uid", uid } });
            }
            return uid;
        }

        private Payload ChargeOf(Enemy enemy)
        {
            var intent = enemy.Intent;
            switch (intent.Kind)
            {
                case IntentKind.Attack:
                case IntentKind.AttackBrace: return AttackCharge(enemy);
                case IntentKind.Brace: return BraceCharge(enemy);
                case IntentKind.Mute: return new Payload { Kind = "mute", Amount = intent.Amount, Times = 1 };
                case IntentKind.Lull: return new Payload { Kind = "lull", Amount = intent.Amount, Times = 1 };
                case IntentKind.Static: return new Payload { Kind = "static", Amount = CrankChampion.StaticCrack, Times = 1 };
                case IntentKind.Sweep: return new Payload { Kind = "sweep", Amount = 0, Times = 1 };
                case IntentKind.Cadence: return new Payload { Kind = "cadence", Amount = intent.Amount, Times = 1 };
                default: return null;
            }
        }

        /// <summary>Une attaque visant un allié tombé est perdue : rien à copier.</summary>
        private Payload AttackCharge(Enemy enemy)
        {
            if (enemy.Target == "ally" && string.IsNullOrEmpty(_host.AllyId())) return null;
            var intent = enemy.Intent;
            int amount = (int)Math.Ceiling(_host.AttackValue(enemy, intent.Amount) * _sampleShare);
            return new Payload { Kind = "attack", Amount = amount, Times = intent.Times };
        }

        /// <summary>Un Brace visé sur « les autres » est affiché inactif quand aucun autre ennemi ne reste.</summary>
        private Payload BraceCharge(Enemy enemy)
        {
            var intent = enemy.Intent;
            if (intent.To == "others" && _host.Alive().All(x => x == enemy)) return null;
            return new Payload { Kind = "brace", Amount = intent.Amount, Times = 1 };
        }

        /// <summary>Ajoute une carte Sampled qui porte `charge` ; la plus ancienne brûle d'abord à la limite. Null quand la main est pleine.</summary>
        private string AddCopy(Payload charge)
        {
            TrimToLimit();
            if (_host.HandFull())
            {
                _host.Emit("sampleEmpty", $"{CrankChampion.Name}'s hand is full: nothing is sampled", new Dictionary<string, object> { { "handFull", true } });
                return null;
            }
            var (card, _) = _host.AddToHand(CrankChampion.SampledId);
            _payloads[card.Uid] = charge;
            return card.Uid;
        }

        private void TrimToLimit()
        {
            for (var copies = SampledHand(); copies.Count >= KeepLimit(); copies = SampledHand())
            {
                string oldest = copies[0].Uid;
                _host.BurnHand(c => c.Uid == oldest);
            }
        }

        private void LoopBack(Payload payload)
        {
            var charge = new Payload
            {
                Kind = payload.Kind, Amount = payload.BaseAmount, Times = payload.Times, From = payload.From, BaseAmount = payload.BaseAmount, Looped = true,
            };
            string uid = AddCopy(charge);
            if (uid != null) _host.Emit("loop", $"{CrankChampion.Name}'s {payload.From} sample loops back", new Dictionary<string, object> { { "uid", uid } });
        }

        /// <summary>Copies de la main qui peuvent encore prendre ce Remix (une copie déjà bouclée ne reboucle pas).</summary>
        private List<Card> Candidates(string remix)
        {
            return SampledHand().Where(c =>
            {
                var p = _payloads[c.Uid];
                return !p.Remixes.Contains(remix) && !(remix == CrankChampion.RemixLoop && p.Looped);
            }).ToList();
        }

        public void RemixOne(string remix)
        {
            var options = Candidates(remix);
            _host.OpenChoice(ChoiceKinds.Remix, uid =>
            {
                if (uid != null) Remix(uid, remix);
            }, options);
        }

        public void RemixAll(string remix)
        {
            foreach (var c in SampledHand()) Remix(c.Uid, remix);
        }

        /// <summary>Applique un Remix une fois par copie ; Pitch Down monte le chiffre de PitchFactor, arrondi au-dessus.</summary>
        private void Remix(string uid, string remix, string source = CrankChampion.RemixByCard)
        {
            if (!_payloads.TryGetValue(uid, out var p) || p.Remixes.Contains(remix)) return;
            p.Remixes.Add(remix);
            if (remix == CrankChampion.RemixPitch) p.Amount = (int)Math.Ceiling(p.Amount * CrankChampion.PitchFactor);
            _host.Emit("remix", $"{CrankChampion.Name} remixes {p.From}: {remix}", new Dictionary<string, object> { { "uid", uid }, { "remix", remix }, { "source", source } });
        }

        /// <summary>Nib règle une copie au hasard qui n'est pas encore en Pitch Down.</summary>
        private void Nib()
        {
            var options = Candidates(CrankChampion.RemixPitch);
            if (options.Count == 0) return;
            _host.Emit("allyAct", "Nib tunes a sample down");
            Remix(_host.Rng.Pick(options).Uid, CrankChampion.RemixPitch, CrankChampion.RemixByNib);
        }
    }

    public static class CrankChampion
    {
        public const string Name = "Crank";
        internal const string SampledId = "sampled";
        internal const string RemixPitch = "pitchDown";
        internal const string RemixSpread = "spread";
        internal const string RemixLoop = "loop";
        internal const string RemixByCard = "card";
        internal const string RemixByNib = "nib";
        internal const string Hobb = "hobbDriver";
        internal const string Nib = "nib";
        internal const string WallOfSirens = "wallOfSirens";
        internal const string DontTouchMyTools = "dontTouchMyTools";
        internal const string Turntablism = "turntablism";

        internal const double PitchFactor = 1.5;
        /// <summary>Part de l'attaque copiée que porte une carte Sampled, arrondie au-dessus.</summary>
        internal const double SampleAttackShare = 0.5;

        /// <summary>Les cartes qui échantillonnent (`samples` du proto) : le second défi les rend gratuites.</summary>
        internal static readonly HashSet<string> Samplers = new HashSet<string>
        {
            "needleDrop", "babyScratch", "sirenTap", "scrapyardWall", "megaphoneRip", "sirenOnALeash", "sirenBank",
        };
        internal const int SampleKeep = 3;
        internal const int SampleKeepTools = 5;
        internal const int StaticCrack = 1;
        internal const int ToolsBrace = 2;
        internal const int TurntablismDamage = 3;

        private const int NeedleDropBrace = 3;
        private const int DropDDamage = 6;
        private const int LowRiffDamage = 7;
        private const int HoodieUpBrace = 6;
        private const int BabyScratchDraw = 1;
        private const int SirenTapDamage = 4;
        private const int SparePartsBrace = 5;
        private const int SparePartsMore = 3;
        private const int BounceDamage = 3;
        private const int BounceHits = 2;
        private const int GrumbleBrace = 4;
        private const int GrumbleMute = 1;
        private const int HotPepperDamage = 3;
        private const int HotPepperMore = 4;
        private const int RapVerseDamage = 5;
        private const int RapVerseDraw = 1;
        private const int ScrapyardWallBrace = 10;
        private const int SirensDamage = 4;
        private const int SirensPerCopy = 4;

        private const string SampledText = "Replays a sampled enemy intent; a copied attack deals half its damage, rounded up. Burn.";

        private static CardDef Card(
            string id, string name, int cost, CardType type, Rarity rarity, TargetMode target, string text,
            Action<CrankFx> play, bool burn = false, bool choice = false, int? allyVoice = null, string image = null)
        {
            return new CardDef
            {
                Id = id, Name = name, Cost = cost, Type = type, Rarity = rarity, Target = target, Text = text,
                Burn = burn, Choice = choice, AllyVoice = allyVoice, Image = image,
                Play = fx => play((CrankFx)fx),
            };
        }

        /// <summary>Rejoue une charge résolue avec les verbes d'effet de Combat et du kit.</summary>
        private static void PlaySampled(CrankFx fx)
        {
            var s = fx.Sampled;
            if (s == null) return;
            switch (s.Kind)
            {
                case "attack":
                    for (int i = 0; i < s.Times; i++)
                    {
                        if (s.All) fx.HitAll(s.Amount);
                        else fx.Hit(s.Amount);
                    }
                    break;
                case "brace": fx.Guard(s.Amount); break;
                case "mute":
                case "lull": fx.Mute(s.Amount, s.All); break;
                case "static": fx.Crack(s.Amount, s.All); break;
                case "sweep": fx.Sweep(s.All); break;
                case "cadence": fx.Cadence(s.Amount); break;
            }
        }

        private static readonly CardDef[] CardList =
        {
            Card("needleDrop", "Needle Drop", 1, CardType.Trick, Rarity.Starter, TargetMode.Always, "Sample an enemy. Gain 3 Brace.",
                fx =>
                {
                    fx.Sample();
                    fx.Guard(NeedleDropBrace);
                }),
            Card("crankDropD", "Drop D", 1, CardType.Attack, Rarity.Starter, TargetMode.Always, "Deal 6 damage.",
                fx => fx.Hit(DropDDamage)),
            Card("lowRiff", "Low Riff", 1, CardType.Attack, Rarity.Common, TargetMode.Always, "Deal 7 damage.",
                fx => fx.Hit(LowRiffDamage)),
            Card("hoodieUp", "Hoodie Up", 1, CardType.Guard, Rarity.Common, TargetMode.Never, "Gain 6 Brace.",
                fx => fx.Guard(HoodieUpBrace)),
            Card("babyScratch", "Baby Scratch", 1, CardType.Trick, Rarity.Common, TargetMode.Always, "Sample an enemy. Draw a card.",
                fx =>
                {
                    fx.Sample();
                    fx.Draw(BabyScratchDraw);
                }),
            Card("sirenTap", "Siren Tap", 1, CardType.Attack, Rarity.Common, TargetMode.Always, "Deal 4 damage. Sample that enemy.",
                fx =>
                {
                    fx.Hit(SirenTapDamage);
                    fx.Sample();
                }),
            Card("dropTuning", "Drop Tuning", 0, CardType.Trick, Rarity.Common, TargetMode.Never, "Remix a Sampled card in your hand: Pitch Down.",
                fx => fx.RemixOne(RemixPitch), choice: true),
            Card("crankSpareParts", "Spare Parts", 1, CardType.Guard, Rarity.Common, TargetMode.Never,
                "Gain 5 Brace. If you have a Sampled card in hand, gain 3 more.",
                fx =>
                {
                    fx.Guard(SparePartsBrace);
                    if (fx.SampledInHand > 0) fx.Guard(SparePartsMore);
                }),
            Card("bounce", "Bounce", 1, CardType.Attack, Rarity.Common, TargetMode.Always,
                "Deal 3 damage twice. If you played a Sampled card this turn, deal 3 more twice.",
                fx =>
                {
                    int hits = BounceHits * (fx.SampledPlayed > 0 ? 2 : 1);
                    for (int i = 0; i < hits; i++) fx.Hit(BounceDamage);
                }),
            Card("grumble", "Grumble", 1, CardType.Guard, Rarity.Common, TargetMode.Always, "Gain 4 Brace. Apply 1 Mute.",
                fx =>
                {
                    fx.Guard(GrumbleBrace);
                    fx.Mute(GrumbleMute, false);
                }),
            Card("hotPepper", "Hot Pepper", 0, CardType.Attack, Rarity.Common, TargetMode.Always,
                "Deal 3 damage. If you played a Sampled card this turn, deal 4 more.",
                fx => fx.Hit(HotPepperDamage + (fx.SampledPlayed > 0 ? HotPepperMore : 0))),
            Card("rapVerse", "Rap Verse", 1, CardType.Attack, Rarity.Common, TargetMode.Always,
                "Deal 5 damage. If you have a Sampled card in hand, draw a card.",
                fx =>
                {
                    fx.Hit(RapVerseDamage);
                    if (fx.SampledInHand > 0) fx.Draw(RapVerseDraw);
                }),
            Card("crossfader", "Crossfader", 1, CardType.Trick, Rarity.Uncommon, TargetMode.Never, "Remix a Sampled card in your hand: Spread.",
                fx => fx.RemixOne(RemixSpread), choice: true),
            Card("loopIt", "Loop It", 0, CardType.Trick, Rarity.Uncommon, TargetMode.Never, "Remix a Sampled card in your hand: Loop.",
                fx => fx.RemixOne(RemixLoop), choice: true),
            Card("scrapyardWall", "Scrapyard Wall", 2, CardType.Guard, Rarity.Uncommon, TargetMode.Always, "Gain 10 Brace. Sample an enemy.",
                fx =>
                {
                    fx.Guard(ScrapyardWallBrace);
                    fx.Sample();
                }),
            Card("megaphoneRip", "Megaphone Rip", 2, CardType.Trick, Rarity.Uncommon, TargetMode.Never, "Sample every enemy.",
                fx => fx.SampleAll()),
            Card("chopAndScrew", "Chop and Screw", 1, CardType.Trick, Rarity.Uncommon, TargetMode.Never,
                "Remix every Sampled card in your hand: Pitch Down.", fx => fx.RemixAll(RemixPitch)),
            Card(Turntablism, "Turntablism", 1, CardType.Anthem, Rarity.Uncommon, TargetMode.Never,
                "Whenever you play a Sampled card, deal 3 damage to a random enemy.", fx => { }),
            Card(DontTouchMyTools, "Don't Touch My Tools", 1, CardType.Anthem, Rarity.Uncommon, TargetMode.Never,
                "You can keep up to 5 Sampled cards in hand. Whenever you play one, gain 2 Brace.", fx => { }),
            Card(Nib, "Nib, Toolbox Kid", 1, CardType.Ally, Rarity.Uncommon, TargetMode.Never,
                "At the start of your turn, Remix a random Sampled card in your hand: Pitch Down.", fx => { }, allyVoice: 10, image: "nib_zine_a"),
            Card("sirenOnALeash", "Siren on a Leash", 2, CardType.Trick, Rarity.Rare, TargetMode.Always,
                "Sample an enemy. Remix that copy: Pitch Down and Spread.", fx => fx.Sample(RemixPitch, RemixSpread)),
            Card("downWithTheSirens", "Down with the Sirens", 3, CardType.Attack, Rarity.Rare, TargetMode.Never,
                "Deal 4 damage to all enemies, +4 for each Sampled card you played this turn. Burn.",
                fx => fx.HitAll(SirensDamage + SirensPerCopy * fx.SampledPlayed), burn: true),
            Card(WallOfSirens, "Wall of Sirens", 2, CardType.Anthem, Rarity.Rare, TargetMode.Never,
                "At the start of your turn, Sample a random enemy.", fx => { }),
            Card(Hobb, "Hobb, Deserted Driver", 2, CardType.Ally, Rarity.Rare, TargetMode.Never,
                "Your Sampled cards hit all enemies.", fx => { }, allyVoice: 14, image: "hobb_zine_b"),
            Card(SampledId, "Sampled", 0, CardType.Trick, Rarity.Token, TargetMode.Always, SampledText, PlaySampled, burn: true),
            Card("sirenBank", "Siren Bank", 1, CardType.Trick, Rarity.Rare, TargetMode.Never,
                "Sample every enemy's intent. Burn.",
                fx => fx.SampleAll(), burn: true).AsStory(),
        };

        public static readonly ChampionDef Def = new ChampionDef
        {
            Id = "crank",
            Name = Name,
            Pronoun = "he",
            StarterDeck = new[] { "hit", "hit", "cover", "cover", "needleDrop", "needleDrop", "crankDropD", "crankDropD", "sirenTap", "hoodieUp" },
            // Les 22 cartes de Crank hors départ qu'une récompense peut proposer (le jeton Sampled reste dehors).
            RewardPool = CardList
                .Where(d => !d.Story && (d.Rarity == Rarity.Common || d.Rarity == Rarity.Uncommon || d.Rarity == Rarity.Rare))
                .Select(d => d.Id).ToList(),
            Cards = CardList,
            CreateKit = host => new CrankKit(host),
        };
    }
}
