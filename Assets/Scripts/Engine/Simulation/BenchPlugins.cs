using System;
using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine.Simulation
{
    // ---- Fray ------------------------------------------------------------------------------------------------

    /// <summary>Fray : un point de Heartache gagné sous le plafond vaut HeartacheValue, et le dépenser coûte autant.</summary>
    internal sealed class FrayPlugin : BenchPlugin
    {
        private const double HeartacheValue = 1.6;
        private const double HeartacheFullValue = 0.2;
        private const int HeartacheCap = 10;
        private const int TruancyCap = 15;
        private const int DetentionSafeVoice = 35;

        internal sealed class Data
        {
            public int Heartache;
            public int Cap;
            public bool Halved;
            public bool Moth;
        }

        public FrayPlugin()
        {
            Priority = new[]
            {
                "kitDrummer", "moth", "rooftopSleepover", "openTuning", "sourCandy", "tornSleeve", "rippedTie",
                "perfectlyFine", "politeSmile", "crescendo", "awayMessage", "fringe", "twinkle", "truancy",
                "frayStageDive", "nightPatrol", "eyelinerTears", "wail", "spokenWord", "catharsis", "overshare",
                "detention",
            };
            Skip = new HashSet<string>
            {
                "awayMessage", "fringe", "twinkle", "truancy", "frayStageDive", "nightPatrol", "eyelinerTears", "wail",
                "spokenWord", "catharsis", "overshare", "detention",
            };
        }

        public override object State(Snapshot snap) => new Data
        {
            Heartache = Convert.ToInt32(snap.Champion["heartache"]),
            Cap = Count(snap, "truancy") > 0 ? TruancyCap : HeartacheCap,
            Halved = Count(snap, "perfectlyFine") > 0,
            Moth = snap.Ally?.Id == "moth",
        };

        public override Fx CreateFx(BenchRecorder rec, BenchLocal local, SimEnemy target, CardView card) =>
            new FrayFx(new Api(rec, local, (Data)local.Champ), target?.Target());

        public override double CardScore(CardView card, Snapshot snap, SimContext ctx, BenchLocal local)
        {
            if (card.Type == CardType.Anthem)
            {
                if (card.Id == "detention") return snap.Player.Voice > DetentionSafeVoice ? AnthemScore : -1;
                return AnthemScore;
            }
            return card.Type == CardType.Ally ? (snap.Ally != null ? AllyReplaceScore : AllyScore) : 0;
        }

        private const double AnthemScore = BenchBot.AnthemScore;
        private const double AllyScore = BenchBot.AllyScore;
        private const double AllyReplaceScore = BenchBot.AllyReplaceScore;

        private sealed class Api : IFrayApi
        {
            private readonly BenchRecorder _rec;
            private readonly BenchLocal _local;
            private readonly Data _s;

            public Api(BenchRecorder rec, BenchLocal local, Data s)
            {
                _rec = rec;
                _local = local;
                _s = s;
            }

            public int Heartache => _s.Heartache;

            public void Gain(int n, string source)
            {
                int gained = Math.Min(n, _s.Cap - _s.Heartache);
                _s.Heartache += gained;
                _local.Value += gained * HeartacheValue + (n - gained) * HeartacheFullValue;
            }

            public int Scream() => Spend(_s.Halved ? (_s.Heartache + 1) / 2 : _s.Heartache);

            public bool ScreamX(int x)
            {
                int cost = _s.Halved ? (x + 1) / 2 : x;
                if (_s.Heartache < cost) return false;
                Spend(cost);
                return true;
            }

            private int Spend(int n)
            {
                _s.Heartache -= n;
                _local.Value -= n * HeartacheValue;
                if (_s.Moth && n > 0)
                {
                    var list = _local.Alive();
                    if (list.Count > 0) _rec.Strike(list[0], (double)n / list.Count, false);
                }
                return n;
            }

            public void LoseVoice(int n) => _rec.LoseVoice(n);

            public void Heal(int n) => _rec.Heal(n);
        }
    }

    // ---- Tarry -----------------------------------------------------------------------------------------------

    /// <summary>Tarry : une étoile vaut son effet plus la Starlight qu'elle rapporte, escomptée par tour d'attente.</summary>
    internal sealed class TarryPlugin : BenchPlugin
    {
        private const int Starlight = 2;
        private const double StarDiscount = 0.85;
        private const double StarGuardShare = 0.6;
        private const double FullSkyCost = 2;
        private const double StarReaction = 3;
        private const double SkyShiftValue = 1.5;

        internal sealed class Star
        {
            public int Slot;
            public string Kind;
            public int Amount;
            public int Starlight;
        }

        internal sealed class Data
        {
            public List<Star> Sky;
            public int Capacity;
            public bool Wenna;
            public int Afterglow;
        }

        public TarryPlugin()
        {
            Priority = new[]
            {
                "braidedCable", "ebbe", "tarryLoFi", "downtempo", "afterglow", "spareBatteries", "wenna", "halfTime",
                "brokenAlarm", "rewind", "coldTea", "daybreak", "vinylCrackle", "breakbeat", "insomnia", "tapeDelay",
                "slowMotion", "stardrop", "dishSweep", "pitchDown", "sleeplessTimes", "namedStar",
            };
            Skip = new HashSet<string>
            {
                "daybreak", "vinylCrackle", "breakbeat", "insomnia", "tapeDelay", "slowMotion", "stardrop", "dishSweep",
                "pitchDown", "sleeplessTimes", "namedStar",
            };
        }

        public override object State(Snapshot snap) => new Data
        {
            Sky = Maps(snap.Champion["sky"]).Select(m => new Star
            {
                Slot = Int(m, "slot"), Kind = (string)m["kind"], Amount = Int(m, "amount"), Starlight = Int(m, "starlight"),
            }).ToList(),
            Capacity = Convert.ToInt32(snap.Champion["capacity"]),
            Wenna = snap.Ally?.Id == "wenna",
            Afterglow = Count(snap, "afterglow"),
        };

        public override Fx CreateFx(BenchRecorder rec, BenchLocal local, SimEnemy target, CardView card) =>
            new TarryFx(new Api(local, (Data)local.Champ), target?.Target());

        public override double CardScore(CardView card, Snapshot snap, SimContext ctx, BenchLocal local) => AnthemAndAlly(card, snap);

        private static double StarValue(BenchLocal local, Data s, int slot, string kind, int amount, double earned)
        {
            int alive = local.Alive().Count;
            double wait = Math.Pow(StarDiscount, slot);
            double power = amount + earned;
            double v;
            if (kind == "hit") v = power;
            else if (kind == "hitAll") v = power * alive;
            else if (kind == "guard") v = power * StarGuardShare * local.Ctx.DefWeight;
            else if (kind == "draw") v = BenchBot.DrawValue * amount;
            else v = BenchBot.CrackValue;
            double reactions = (s.Wenna ? StarReaction * alive : 0) + s.Afterglow * StarReaction * StarGuardShare;
            return (v + reactions) * wait;
        }

        private sealed class Api : ITarryApi
        {
            private readonly BenchLocal _local;
            private readonly Data _s;

            public Api(BenchLocal local, Data s)
            {
                _local = local;
                _s = s;
            }

            public int ExtraDelay => 0;
            public int SetDelay => 0;

            public void Place(int slot, StarEffect effect)
            {
                if (_s.Sky.Count >= _s.Capacity) _local.Value -= FullSkyCost;
                _s.Sky.Add(new Star { Slot = slot, Kind = effect.Kind, Amount = effect.Amount, Starlight = 0 });
                _local.Value += StarValue(_local, _s, slot, effect.Kind, effect.Amount, Starlight * slot);
            }

            public void Rewind() => _local.Value += _s.Sky.Count * SkyShiftValue;

            public void SlowDown() => _local.Value += _s.Sky.Count(x => x.Slot < 3) * SkyShiftValue;

            public void FallNearest()
            {
                if (_s.Sky.Count == 0) return;
                var near = _s.Sky[0];
                foreach (var b in _s.Sky) if (b.Slot < near.Slot) near = b;
                Fall(near);
            }

            public void FallAll()
            {
                foreach (var star in _s.Sky) Fall(star);
            }

            private void Fall(Star star)
            {
                double earned = star.Starlight + Starlight * star.Slot;
                _local.Value += StarValue(_local, _s, 0, star.Kind, star.Amount, earned) - StarValue(_local, _s, star.Slot, star.Kind, star.Amount, earned);
            }
        }
    }

    // ---- Crank -----------------------------------------------------------------------------------------------

    /// <summary>Crank : une copie est une future carte gratuite qui vaut l'essentiel de l'intention copiée.</summary>
    internal sealed class CrankPlugin : BenchPlugin
    {
        private const double SampleShare = 0.85;
        private const double SampleBraceShare = 0.4;
        private const double SampleStatusValue = 3;
        private const double Pitch = 1.5;
        private const double SampleAttackShare = 0.5;
        private const double OverflowCost = 2;
        private const double CadenceValue = 2;
        private const double ToolsBrace = 2;
        private const double Turntablism = 3;
        private const double SweepBraceShare = 0.5;

        internal sealed class Sample
        {
            public string Kind;
            public double Amount;
            public int Times;
            public string Uid;
            public List<string> Remixes = new List<string>();
        }

        internal sealed class Data
        {
            public List<Sample> Samples;
            public int Keep;
            public int Played;
            public bool Hobb;
            public int Tools;
            public int Turntablism;
        }

        public CrankPlugin()
        {
            Priority = new[]
            {
                "wallOfSirens", "scrapyardWall", "nib", "sirenTap", "hobbDriver", "grumble", "hotPepper", "hoodieUp",
                "crankSpareParts", "turntablism", "dontTouchMyTools", "sirenOnALeash", "rapVerse", "babyScratch",
                "megaphoneRip", "crossfader", "loopIt", "lowRiff", "chopAndScrew", "bounce", "dropTuning",
                "downWithTheSirens",
            };
            Skip = new HashSet<string>
            {
                "turntablism", "dontTouchMyTools", "sirenOnALeash", "rapVerse", "babyScratch", "megaphoneRip",
                "crossfader", "loopIt", "lowRiff", "chopAndScrew", "bounce", "dropTuning", "downWithTheSirens",
            };
        }

        private static List<Sample> SamplesOf(Snapshot snap) => Maps(snap.Champion["samples"]).Select(m => new Sample
        {
            Uid = (string)m["uid"], Kind = (string)m["kind"], Amount = Int(m, "amount"), Times = Int(m, "times"),
            Remixes = ((IEnumerable<string>)m["remixes"]).ToList(),
        }).ToList();

        public override object State(Snapshot snap) => new Data
        {
            Samples = SamplesOf(snap),
            Keep = Convert.ToInt32(snap.Champion["keep"]),
            Played = Convert.ToInt32(snap.Champion["sampledThisTurn"]),
            Hobb = snap.Ally?.Id == "hobbDriver",
            Tools = Count(snap, "dontTouchMyTools"),
            Turntablism = Count(snap, "turntablism"),
        };

        public override Fx CreateFx(BenchRecorder rec, BenchLocal local, SimEnemy target, CardView card)
        {
            var s = (Data)local.Champ;
            var own = SamplesOf(local.Snap).FirstOrDefault(x => x.Uid == card.Uid);
            bool all = own != null && (own.Remixes.Contains("spread") || s.Hobb);
            var sampled = own == null ? null : new SampledCharge { Kind = own.Kind, Amount = (int)own.Amount, Times = own.Times, All = all };
            return new CrankFx(new Api(local, s, sampled), target?.Target(), new Card { Uid = card.Uid, Id = card.Id });
        }

        public override double CardScore(CardView card, Snapshot snap, SimContext ctx, BenchLocal local)
        {
            var s = (Data)local.Champ;
            if (card.Id == "sampled") return s.Tools * ToolsBrace * 0.5 + s.Turntablism * Turntablism;
            return AnthemAndAlly(card, snap);
        }

        public override string PickChoice(Snapshot snap, SimContext ctx)
        {
            if (snap.Choice.Kind != ChoiceKinds.Remix) return null;
            var samples = SamplesOf(snap).Where(s => snap.Choice.Options.Contains(s.Uid)).ToList();
            if (samples.Count == 0) return snap.Choice.Options[0];
            return samples.OrderByDescending(s => s.Amount * s.Times).First().Uid;
        }

        /// <summary>Ce que copier l'intention de `enemy` donne ; null quand rien ne se copie.</summary>
        private static Sample ChargeOf(SimEnemy enemy)
        {
            string kind = enemy.IntentKind;
            if (kind == IntentKind.Attack || kind == IntentKind.AttackBrace)
            {
                var m = BenchBot.ParseAttack(enemy.IntentText);
                if (!m.Success) return null;
                return new Sample { Kind = "attack", Amount = Math.Ceiling(double.Parse(m.Groups[1].Value) * SampleAttackShare), Times = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 1 };
            }
            if (kind == IntentKind.Brace) return new Sample { Kind = "brace", Amount = 0, Times = 1 };
            if (kind == IntentKind.Mute || kind == IntentKind.Lull || kind == IntentKind.Static || kind == IntentKind.Cadence || kind == IntentKind.Sweep)
                return new Sample { Kind = kind, Amount = 1, Times = 1 };
            return null;
        }

        private static double ChargeValue(BenchLocal local, Data s, Sample ch, IReadOnlyList<string> remixes)
        {
            if (ch == null) return 0;
            double amount = remixes.Contains("pitchDown") ? Math.Ceiling(ch.Amount * Pitch) : ch.Amount;
            int spread = remixes.Contains("spread") || s.Hobb ? Math.Max(1, local.Alive().Count) : 1;
            int loop = remixes.Contains("loop") ? 2 : 1;
            if (ch.Kind == "attack") return amount * ch.Times * spread * loop * SampleShare;
            if (ch.Kind == "brace") return amount * SampleBraceShare * loop;
            return SampleStatusValue * loop;
        }

        private static double RemixGain(BenchLocal local, Data s, Sample sample, string remix)
        {
            if (sample.Remixes.Contains(remix)) return 0;
            var more = new List<string>(sample.Remixes) { remix };
            return ChargeValue(local, s, sample, more) - ChargeValue(local, s, sample, sample.Remixes);
        }

        private sealed class Api : ICrankApi
        {
            private readonly BenchLocal _local;
            private readonly Data _s;
            private readonly SampledCharge _sampled;
            private readonly int _inHand;
            private readonly int _played;

            public Api(BenchLocal local, Data s, SampledCharge sampled)
            {
                _local = local;
                _s = s;
                _sampled = sampled;
                _inHand = s.Samples.Count;
                _played = s.Played;
            }

            public int SampledPlayed => _played;
            public int SampledCount => _inHand;
            public SampledCharge Resolve(Card card) => _sampled;

            private void AddSample(Sample ch, IEnumerable<string> remixes)
            {
                if (ch == null) return;
                if (_s.Samples.Count >= _s.Keep) _local.Value -= OverflowCost;
                ch.Remixes = remixes.ToList();
                _s.Samples.Add(ch);
                _local.Value += ChargeValue(_local, _s, ch, ch.Remixes);
            }

            public void SampleWith(FxTarget target, IEnumerable<string> remixes)
            {
                var enemy = _local.Find(target?.Uid);
                AddSample(enemy == null ? null : ChargeOf(enemy), remixes);
            }

            public void SampleAll()
            {
                foreach (var e in _local.Alive()) AddSample(ChargeOf(e), new string[0]);
            }

            public void RemixOne(string remix)
            {
                double best = 0;
                foreach (var sample in _s.Samples) best = Math.Max(best, RemixGain(_local, _s, sample, remix));
                _local.Value += best;
            }

            public void RemixAll(string remix)
            {
                foreach (var sample in _s.Samples) _local.Value += RemixGain(_local, _s, sample, remix);
            }

            public void Sweep(FxTarget target, bool all)
            {
                var list = all ? _local.Enemies : new List<SimEnemy> { _local.Find(target?.Uid) };
                foreach (var e in list.Where(x => x != null))
                {
                    _local.Value += e.Brace * SweepBraceShare;
                    e.Brace = 0;
                }
            }

            public void AddCadence(int n) => _local.Value += n * CadenceValue;
        }
    }

    // ---- Pager -----------------------------------------------------------------------------------------------

    /// <summary>Pager : un effet branché vaut ce qu'il économise ou ajoute sur les prochains tours du combat.</summary>
    internal sealed class PagerPlugin : BenchPlugin
    {
        private const int PlugTurns = 3;
        private const int LevelMax = 2;
        private const int LowPassCut = 1;
        private const int BitcrushBonus = 2;
        private const int BoostBonus = 2;
        private const int HitsPerTurn = 3;
        private const int CompressorBrace = 2;
        private const int Overclock = 3;
        private const int UnplugCost = 4;
        private const int RackCapacity = 4;
        private const string Self = "self";
        private static readonly int[] Gates = { 3, 5 };
        private static readonly int[] StereoPenalty = { 2, 1 };
        private static readonly string[] EnemyEffects = { "lowPass", "bitcrush", "gate" };
        private static readonly string[] Preference = { "boost", "lowPass", "bitcrush", "compressor", "gate", "stereo" };

        internal sealed class Entry
        {
            public string Uid;
            public string Effect;
            public string Target;
            public int Level;
        }

        internal sealed class Data
        {
            public List<Entry> Rack;
            public int Overclock;
        }

        public PagerPlugin()
        {
            Priority = new[]
            {
                "patchCable", "wowScary", "shunt", "tweak", "lag", "arpeggiator", "blip", "stereo", "compressor",
                "squatTape", "tekknoTram", "hotSwap", "smileyHack", "gate", "warmSoda", "weGotThePlugs", "breakcore",
                "pullThePlug", "bitcrush", "boost", "deadAir", "overclock",
            };
            Skip = new HashSet<string>
            {
                "squatTape", "tekknoTram", "hotSwap", "smileyHack", "gate", "warmSoda", "weGotThePlugs", "breakcore",
                "pullThePlug", "bitcrush", "boost", "deadAir", "overclock",
            };
        }

        private static List<Entry> RackOf(Snapshot snap) => Maps(snap.Champion["rack"]).Select(m => new Entry
        {
            Uid = (string)m["uid"], Effect = (string)m["effect"], Target = (string)m["target"], Level = Int(m, "level"),
        }).ToList();

        public override object State(Snapshot snap) => new Data { Rack = RackOf(snap), Overclock = Count(snap, "overclock") };

        private static int Level(Data s, string effect, string uid) =>
            s.Rack.FirstOrDefault(r => r.Effect == effect && r.Target == uid)?.Level ?? 0;

        public override double DamageBonus(BenchLocal local, SimEnemy e, bool playerCard)
        {
            var s = (Data)local.Champ;
            return BitcrushBonus * Level(s, "bitcrush", e.Uid) + (playerCard ? BoostBonus * Level(s, "boost", Self) : 0);
        }

        public override Fx CreateFx(BenchRecorder rec, BenchLocal local, SimEnemy target, CardView card) =>
            new PagerFx(new Api(rec, local, (Data)local.Champ, target), target?.Target());

        public override double CardScore(CardView card, Snapshot snap, SimContext ctx, BenchLocal local) => AnthemAndAlly(card, snap);

        public override string PickChoice(Snapshot snap, SimContext ctx)
        {
            if (snap.Choice.Kind != ChoiceKinds.Rack) return null;
            var entries = RackOf(snap).Where(r => snap.Choice.Options.Contains(r.Uid)).ToList();
            if (entries.Count == 0) return snap.Choice.Options[0];
            if (ctx.LastCard == "pullThePlug") return entries.OrderByDescending(e => e.Level).First().Uid;
            var open = entries.Where(e => e.Level < LevelMax).ToList();
            return (open.Count > 0 ? open : entries).OrderBy(e => Array.IndexOf(Preference, e.Effect)).First().Uid;
        }

        private static (double Per, int Times) EnemyHits(SimEnemy e)
        {
            var m = BenchBot.ParseAttack(e?.IntentText);
            return m.Success ? (double.Parse(m.Groups[1].Value), m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 1) : (0, 0);
        }

        /// <summary>Valeur d'un niveau de plus de `effect` sur `target` (null pour un effet sur soi).</summary>
        private static double LevelGain(BenchLocal local, Data s, string effect, SimEnemy target)
        {
            int alive = local.Alive().Count;
            int turns = target != null ? (int)Math.Min(PlugTurns, Math.Ceiling(target.Voice / 10)) : PlugTurns;
            int lvl = s.Rack.FirstOrDefault(r => r.Effect == effect && r.Target == (target?.Uid ?? Self))?.Level ?? 0;
            if (lvl >= LevelMax) return 0;
            var (per, times) = EnemyHits(target);
            double w = local.Ctx.DefWeight;
            switch (effect)
            {
                case "lowPass": return Math.Min(LowPassCut, Math.Max(0, per - LowPassCut * lvl)) * times * turns * w * 0.7;
                case "gate":
                {
                    int cutLevel = s.Rack.FirstOrDefault(r => r.Effect == "lowPass" && r.Target == target?.Uid)?.Level ?? 0;
                    double cut = Math.Max(0, per - LowPassCut * cutLevel);
                    return cut > 0 && cut <= Gates[lvl] ? cut * times * turns * w * 0.7 : 1;
                }
                case "bitcrush": return BitcrushBonus * HitsPerTurn * turns * 0.6;
                case "boost": return BoostBonus * HitsPerTurn * PlugTurns * 0.6;
                case "stereo": return alive > 1 ? 2 * HitsPerTurn * (alive - 1) * 0.6 : 0.5;
                case "compressor": return CompressorBrace * PlugTurns * w * 0.7;
                default: return 0;
            }
        }

        private sealed class Api : IPagerApi
        {
            private readonly BenchRecorder _rec;
            private readonly BenchLocal _local;
            private readonly Data _s;
            private readonly int _count;
            private readonly bool _plugged;

            public Api(BenchRecorder rec, BenchLocal local, Data s, SimEnemy target)
            {
                _rec = rec;
                _local = local;
                _s = s;
                _count = s.Rack.Count;
                _plugged = s.Rack.Any(r => r.Target == target?.Uid);
            }

            public int RackCount => _count;
            public int RackCapacity => PagerChampion.RackSize;

            public int UnplugFilters() => 0;

            public bool IsPlugged(FxTarget target) => _plugged;

            public void Hit(FxTarget fxTarget, int n)
            {
                var target = _local.Find(fxTarget?.Uid);
                _rec.Strike(target, n);
                int lvl = _s.Rack.FirstOrDefault(r => r.Effect == "stereo")?.Level ?? 0;
                int spill = lvl > 0 ? Math.Max(0, n - StereoPenalty[lvl - 1]) : 0;
                if (spill <= 0) return;
                foreach (var e in _local.Enemies.Where(x => x != target && x.Voice > 0).ToList()) _rec.Strike(e, spill);
            }

            public void Plug(string effect, string targetUid)
            {
                bool onEnemy = EnemyEffects.Contains(effect);
                var t = onEnemy ? _local.Find(targetUid) : null;
                string key = onEnemy ? t?.Uid : Self;
                var existing = _s.Rack.FirstOrDefault(r => r.Effect == effect && r.Target == key);
                _local.Value += LevelGain(_local, _s, effect, t);
                if (existing != null) existing.Level = Math.Min(LevelMax, existing.Level + 1);
                else
                {
                    if (_s.Rack.Count >= RackCapacity)
                    {
                        _local.Value -= UnplugCost;
                        _s.Rack.RemoveAt(0);
                    }
                    _s.Rack.Add(new Entry { Effect = effect, Target = key, Level = 1 });
                }
            }

            private SimEnemy EnemyOf(Entry r) => r.Target == Self ? null : _local.Find(r.Target);

            public void TweakChoice()
            {
                double best = 0;
                foreach (var r in _s.Rack)
                {
                    var target = EnemyOf(r);
                    if (r.Target != Self && (target == null || target.Voice <= 0)) continue;
                    best = Math.Max(best, LevelGain(_local, _s, r.Effect, target));
                }
                _local.Value += best + (_s.Rack.Any(r => r.Level < LevelMax) ? _s.Overclock * Overclock : 0);
            }

            public void TweakAll()
            {
                foreach (var r in _s.Rack)
                    _local.Value += LevelGain(_local, _s, r.Effect, EnemyOf(r)) + (r.Level < LevelMax ? _s.Overclock * Overclock : 0);
            }

            public void PullThePlug(Action<int> then)
            {
                if (_s.Rack.Count == 0) return;
                var top = _s.Rack[0];
                foreach (var r in _s.Rack) if (r.Level > top.Level) top = r;
                _local.Value -= top.Level * UnplugCost;
                _s.Rack.Remove(top);
                then(top.Level);
            }

            public void HotSwap(FxTarget target) => _local.Value += _s.Rack.Any(r => r.Target != Self) ? 2 : 0;

            public int UnplugAll()
            {
                int levels = _s.Rack.Sum(r => r.Level);
                _local.Value -= levels * UnplugCost;
                _s.Rack = new List<Entry>();
                return levels;
            }
        }
    }

    /// <summary>Silt : la Sludge vaut un peu par point, et beaucoup quand elle amène un ennemi qui attaque au seuil d'enlisement.</summary>
    internal sealed class SiltPlugin : BenchPlugin
    {
        private const double SludgePointValue = 0.8;
        private const double SludgeOverBogValue = 0.3;
        private const double SludgeBogAt = 4;
        private const double BogExtraValue = 2;
        private const double HoldSludgeValue = 0.5;
        private const double RingValue = 2;
        private const int HeavyPerSludge = 2;

        internal sealed class Data
        {
            public int HeavyCounted;
        }

        public SiltPlugin()
        {
            Priority = new[]
            {
                "ironMud", "sinking", "riptide", "warBogs", "tenTonRiff", "undertow", "patrolBoots", "lowTide", "bogDown",
                "wadeIn", "murk", "lowE", "siltLine", "slowHand", "letItRing", "castTheLine", "bottomFeeder", "waitItOut",
                "patient", "greatcoat", "deadCalm", "wallOfAmps", "stagnantWater",
            };
            Skip = new HashSet<string>();
        }

        public override object State(Snapshot snap) => new Data();

        public override double DamageBonus(BenchLocal local, SimEnemy e, bool playerCard)
        {
            int counted = ((Data)local.Champ).HeavyCounted;
            return counted > 0 ? HeavyPerSludge * counted * e.Sludge : 0;
        }

        public override Fx CreateFx(BenchRecorder rec, BenchLocal local, SimEnemy target, CardView card) =>
            new SiltFx(new Api(rec, local, (Data)local.Champ), target?.Target());

        public override double CardScore(CardView card, Snapshot snap, SimContext ctx, BenchLocal local) => AnthemAndAlly(card, snap);

        private sealed class Api : ISiltApi
        {
            private readonly BenchRecorder _rec;
            private readonly BenchLocal _local;
            private readonly Data _s;

            public Api(BenchRecorder rec, BenchLocal local, Data s)
            {
                _rec = rec;
                _local = local;
                _s = s;
            }

            private SimEnemy Of(FxTarget t) => _local.Find(t?.Uid);

            private void Add(SimEnemy e, double n)
            {
                if (e == null || e.Voice <= 0 || n <= 0) return;
                double before = e.Sludge;
                e.Sludge += n;
                _local.Value += n * (before >= SludgeBogAt ? SludgeOverBogValue : SludgePointValue);
                if (before < SludgeBogAt && e.Sludge >= SludgeBogAt) _local.Value += e.Attack * _local.Ctx.DefWeight + BogExtraValue;
            }

            private void Heavy(SimEnemy e, int n, int counted)
            {
                _s.HeavyCounted = counted;
                _rec.Strike(e, n);
                _s.HeavyCounted = 0;
            }

            public int SludgeOn(FxTarget target) => (int)(Of(target)?.Sludge ?? 0);
            public void Sludge(FxTarget target, int n) => Add(Of(target), n);

            public void SludgeAll(int n)
            {
                foreach (var e in _local.Alive()) Add(e, n);
            }

            public void SludgeRandom(int n)
            {
                var list = _local.Alive();
                foreach (var e in list) Add(e, (double)n / list.Count);
            }

            public void DoubleSludge(FxTarget target) => Add(Of(target), Of(target)?.Sludge ?? 0);
            public void HoldSludge(FxTarget target) => _local.Value += HoldSludgeValue;
            public void ArmHeavy(int n) => _local.Value += RingValue;
            public void HeavyHit(FxTarget target, int n, int counted) => Heavy(Of(target), n, counted);

            public void HeavyHitAll(int n)
            {
                foreach (var e in _local.Alive()) Heavy(e, n, 1);
            }

            public int EnemiesWithSludge() => _local.Alive().Count(e => e.Sludge > 0);
            public int TotalSludge() => (int)_local.Alive().Sum(e => e.Sludge);
            public bool BoggedThisTurn() => _local.Alive().Any(e => e.Sludge >= SludgeBogAt);

            public void LowTide()
            {
                foreach (var e in _local.Alive().Where(x => x.Sludge > 0))
                {
                    _local.Value += e.Attack * _local.Ctx.DefWeight + BogExtraValue;
                    e.Sludge = 0;
                }
            }

            public void MoveSludge(FxTarget target) { }
        }
    }
}
