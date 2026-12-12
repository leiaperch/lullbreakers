using System;
using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine
{
    /// <summary>API d'effets de Rally : les verbes communs plus la foule (Crowd), les Lift, la chute (Fall) et le renvoi d'un ennemi.</summary>
    public sealed class RallyFx : Fx
    {
        private readonly RallyKit _kit;
        private readonly Enemy _target;

        internal RallyFx(RallyKit kit, Enemy target)
        {
            _kit = kit;
            _target = target;
        }

        public int Crowd => _kit.Crowd;
        public int Lifts => _kit.Lifts;
        public bool CrowdFell => _kit.CrowdFell;
        public void GainCrowd(int n) => _kit.GainCrowd(n);
        public void Lift(int n) => _kit.Lift(n);
        public void LiftAll() => _kit.LiftAll();
        public void Fall() => _kit.Fall();
        public void Dismiss() => _kit.Dismiss(_target);
    }

    /// <summary>Le kit de Rally : Crowd, Fall, Lift, chant de la foule, Tamsin et Hollis.</summary>
    public sealed class RallyKit : IKit
    {
        private const int BannedCrowd = 2;
        private const int HollisCrowd = 1;

        private readonly ICombatHost _host;
        private int _crowd;
        private int _fallen;
        private int _lifts;
        private bool _fellSinceTurn;
        private bool _fellBeforeTurn;
        private bool _tamsinUsed;

        private readonly int _max;
        private readonly int _fallPerHit;

        /// <summary>Défi : la Foule monte à ChallengeRules.CrowdMax et chaque coup reçu fait tomber ChallengeRules.CrowdFallPerHit personnes.</summary>
        public RallyKit(ICombatHost host)
        {
            _host = host;
            _max = host.Challenge ? ChallengeRules.CrowdMax : Constants.CrowdMax;
            _fallPerHit = host.Challenge ? ChallengeRules.CrowdFallPerHit : 1;
        }

        internal int Crowd => _crowd;
        internal int Lifts => _lifts;

        /// <summary>Une personne est tombée depuis le début du tour précédent.</summary>
        internal bool CrowdFell => _fellBeforeTurn || _fellSinceTurn;

        public bool IsLoud() => false;

        public Dictionary<string, object> PlayerView() => new Dictionary<string, object>
        {
            { "feedback", 0 }, { "feedbackMax", 0 }, { "posture", "quiet" },
        };

        public Dictionary<string, object> ChampionView() => new Dictionary<string, object>
        {
            { "id", "rally" },
            { "crowd", _crowd },
            { "fallen", _fallen },
            { "lifts", _lifts },
            { "max", _max },
            { "singalong", _host.AnthemCount(RallyChampion.Singalong) > 0 },
        };

        public int BeatBonus() => 0;

        public int Cost(CardDef def, Card card) => def.Cost;

        /// <summary>Second défi : le combat s'ouvre avec Challenge2Rules.RallyStartCrowd personnes debout.</summary>
        public void StartFight()
        {
            if (_host.Challenge2) GainCrowd(Challenge2Rules.RallyStartCrowd);
        }

        /// <summary>Tamsin est prête, le drapeau de chute passe au tour d'avant, puis Banned in the City et Hollis font entrer du monde.</summary>
        public void StartTurn()
        {
            _tamsinUsed = false;
            _fellBeforeTurn = _fellSinceTurn;
            _fellSinceTurn = false;
            GainCrowd(BannedCrowd * _host.AnthemCount(RallyChampion.BannedInTheCity));
            if (_host.AllyId() != RallyChampion.Hollis || Room() <= 0) return;
            _host.Emit("allyAct", "Hollis brings someone to the front");
            GainCrowd(HollisCrowd);
        }

        /// <summary>Hold the Line : du Brace par personne, par exemplaire, avant le chant.</summary>
        public void EndTurn()
        {
            int brace = _crowd * _host.AnthemCount(RallyChampion.HoldTheLine);
            if (brace > 0) _host.GainBrace(brace);
        }

        /// <summary>Le chant : des dégâts égaux à la foule, sur un ennemi au hasard ou sur tous avec Singalong.</summary>
        public void BeforeEnemies()
        {
            if (_crowd <= 0) return;
            _host.CrowdHit(_crowd, _host.AnthemCount(RallyChampion.Singalong) > 0);
        }

        public void AfterPlay(CardDef def, PlayRecord record, bool wasLoud, Card card, Enemy target) { }

        public void OnEnemyAttack() { }

        /// <summary>Une personne tombe pour chaque coup ennemi qui a pris de la Voice.</summary>
        public void OnVoiceLost(int amount)
        {
            for (int i = 0; i < _fallPerHit; i++) Fall();
        }

        public Fx MakeFx(PlayRecord record, Enemy target, bool loud, Card card) => new RallyFx(this, target);

        internal void Dismiss(Enemy target)
        {
            if (target != null) _host.Dismiss(target);
        }

        internal void LiftAll() => Lift(_fallen);

        /// <summary>Places libres : la foule et les tombés se partagent CrowdMax.</summary>
        private int Room() => _max - _crowd - _fallen;

        /// <summary>Ce qui ne tient pas dans les places libres est perdu.</summary>
        internal int GainCrowd(int n)
        {
            int gained = Math.Min(n, Room());
            if (gained <= 0) return 0;
            _crowd += gained;
            _host.Emit("crowd", $"Crowd +{gained} ({_crowd})", new Dictionary<string, object> { { "delta", gained }, { "crowd", _crowd }, { "fallen", _fallen } });
            return gained;
        }

        /// <summary>Boss d'histoire (Riot Line) : `n` personnes rejoignent la Foule ; renvoie combien tiennent.</summary>
        public int JoinCrowd(int n) => GainCrowd(n);

        /// <summary>Relève au plus les tombés ; seuls ceux vraiment relevés comptent comme Lifts.</summary>
        internal void Lift(int n)
        {
            if (_host.Challenge2) return;
            int lifted = Math.Min(n, _fallen);
            if (lifted <= 0) return;
            _fallen -= lifted;
            _crowd += lifted;
            _lifts += lifted;
            _host.Emit("lift", $"Lift {lifted}", new Dictionary<string, object> { { "amount", lifted }, { "lifts", _lifts } });
        }

        internal void Fall()
        {
            if (_crowd <= 0) return;
            _crowd -= 1;
            _fallen += 1;
            _fellSinceTurn = true;
            _host.Emit("fall", "A person in the crowd falls", new Dictionary<string, object> { { "crowd", _crowd }, { "fallen", _fallen } });
            TamsinLifts();
        }

        private void TamsinLifts()
        {
            if (_host.AllyId() != RallyChampion.Tamsin || _tamsinUsed || _host.Challenge2) return;
            _tamsinUsed = true;
            _host.Emit("allyAct", "Tamsin pulls them back up");
            Lift(1);
        }
    }

    public static class RallyChampion
    {
        public const string Name = "Rally";

        private const int LayDownArmsBracePerCrowd = 2;
        internal const string Singalong = "singalong";
        internal const string HoldTheLine = "holdTheLine";
        internal const string BannedInTheCity = "bannedInTheCity";
        internal const string Tamsin = "tamsin";
        internal const string Hollis = "hollis";

        private const int DoorsBrace = 4;
        private const int HandUpBrace = 5;
        private const int GangVocalsBase = 4;
        private const int StageDiveDamage = 9;
        private const int BarricadeBrace = 12;
        private const int CirclePitDamage = 5;
        private const int StrongTeaBrace = 5;
        private const int StrongTeaLift = 2;
        private const int ShoulderPadsBrace = 7;
        private const int ShoulderPadsCrowd = 5;
        private const int ShoulderPadsBonus = 3;
        private const int WhoDidThisDamage = 6;
        private const int MoshCallDamage = 7;
        private const int XMarksBase = 4;
        private const int XMarksPerLift = 2;
        private const int WhistleDamage = 8;
        private const int WhistleMute = 1;
        private const int WallBracePerCrowd = 2;
        private const int PileOnPerCrowd = 2;
        private const int PileOnHits = 2;
        private const int JoinUsCrowd = 3;
        private const int EveryNamePerLift = 3;

        private static CardDef Card(
            string id, string name, int cost, CardType type, Rarity rarity, TargetMode target, string text,
            Action<RallyFx> play, bool burn = false, int? allyVoice = null, string image = null, bool taunt = false, bool dismissable = false)
        {
            return new CardDef
            {
                Id = id, Name = name, Cost = cost, Type = type, Rarity = rarity, Target = target, Text = text,
                Burn = burn, AllyVoice = allyVoice, Image = image, Taunt = taunt, Dismissable = dismissable,
                Play = fx => play((RallyFx)fx),
            };
        }

        private static readonly CardDef[] CardList =
        {
            Card("doorsAtSeven", "Doors at Seven", 1, CardType.Guard, Rarity.Starter, TargetMode.Never, "Gain 4 Brace. Gain 1 Crowd.",
                fx =>
                {
                    fx.Guard(DoorsBrace);
                    fx.GainCrowd(1);
                }),
            Card("handUp", "Hand Up", 1, CardType.Guard, Rarity.Starter, TargetMode.Never, "Gain 5 Brace. Lift 1.",
                fx =>
                {
                    fx.Guard(HandUpBrace);
                    fx.Lift(1);
                }),
            Card("gangVocals", "Gang Vocals", 1, CardType.Attack, Rarity.Common, TargetMode.Always, "Deal 4 damage, +1 for each Crowd.",
                fx => fx.Hit(GangVocalsBase + fx.Crowd)),
            Card("stageDive", "Stage Dive", 1, CardType.Attack, Rarity.Common, TargetMode.Always, "Deal 9 damage. 1 Crowd falls.",
                fx =>
                {
                    fx.Hit(StageDiveDamage);
                    fx.Fall();
                }),
            Card("barricade", "Barricade", 2, CardType.Guard, Rarity.Common, TargetMode.Never, "Gain 12 Brace.",
                fx => fx.Guard(BarricadeBrace)),
            Card("flyer", "Flyer", 0, CardType.Trick, Rarity.Common, TargetMode.Never, "Gain 1 Crowd.",
                fx => fx.GainCrowd(1)),
            Card("circlePit", "Circle Pit", 1, CardType.Attack, Rarity.Common, TargetMode.Never, "Deal 5 damage to all enemies. Gain 1 Crowd.",
                fx =>
                {
                    fx.HitAll(CirclePitDamage);
                    fx.GainCrowd(1);
                }),
            Card("strongTea", "Strong Tea", 1, CardType.Guard, Rarity.Common, TargetMode.Never, "Gain 5 Brace. Lift 2.",
                fx =>
                {
                    fx.Guard(StrongTeaBrace);
                    fx.Lift(StrongTeaLift);
                }),
            Card("youOkay", "You Okay?", 0, CardType.Guard, Rarity.Common, TargetMode.Never, "Lift 1. Draw a card.",
                fx =>
                {
                    fx.Lift(1);
                    fx.Draw(1);
                }),
            Card("shoulderPads", "Shoulder Pads", 1, CardType.Guard, Rarity.Common, TargetMode.Never,
                "Gain 7 Brace. If you have 5 or more Crowd, gain 3 more.",
                fx => fx.Guard(ShoulderPadsBrace + (fx.Crowd >= ShoulderPadsCrowd ? ShoulderPadsBonus : 0))),
            Card("whoDidThis", "Who Did This?", 1, CardType.Attack, Rarity.Common, TargetMode.Always,
                "Deal 6 damage. Deal 6 more if a Crowd fell since your last turn.",
                fx => fx.Hit(WhoDidThisDamage * (fx.CrowdFell ? 2 : 1))),
            Card("moshCall", "Mosh Call", 1, CardType.Attack, Rarity.Common, TargetMode.Always, "Deal 7 damage. Gain 1 Crowd.",
                fx =>
                {
                    fx.Hit(MoshCallDamage);
                    fx.GainCrowd(1);
                }),
            Card("xMarks", "X Marks", 1, CardType.Attack, Rarity.Uncommon, TargetMode.Always, "Deal 4 damage, +2 for each Lift this combat.",
                fx => fx.Hit(XMarksBase + XMarksPerLift * fx.Lifts)),
            Card(HoldTheLine, "Hold the Line", 1, CardType.Anthem, Rarity.Uncommon, TargetMode.Never,
                "At the end of your turn, gain 1 Brace for each Crowd.", fx => { }),
            Card(Singalong, "Singalong", 1, CardType.Anthem, Rarity.Uncommon, TargetMode.Never,
                "Your Crowd's chant hits all enemies.", fx => { }),
            Card("killTheWhistle", "Kill the Whistle", 1, CardType.Attack, Rarity.Uncommon, TargetMode.Always, "Deal 8 damage. Apply 1 Mute.",
                fx =>
                {
                    fx.Hit(WhistleDamage);
                    fx.Mute(WhistleMute, false);
                }),
            Card("wallOfBodies", "Wall of Bodies", 1, CardType.Guard, Rarity.Uncommon, TargetMode.Never, "Gain 2 Brace for each Crowd.",
                fx =>
                {
                    if (fx.Crowd > 0) fx.Guard(WallBracePerCrowd * fx.Crowd);
                }),
            Card("rollCall", "Roll Call", 0, CardType.Trick, Rarity.Uncommon, TargetMode.Never, "Lift everyone who fell. Burn.",
                fx => fx.LiftAll(), burn: true),
            Card("pileOn", "Pile-On", 2, CardType.Attack, Rarity.Uncommon, TargetMode.Always, "Deal 2 damage for each Crowd, twice.",
                fx =>
                {
                    if (fx.Crowd == 0) return;
                    for (int i = 0; i < PileOnHits; i++) fx.Hit(PileOnPerCrowd * fx.Crowd);
                }),
            Card("joinUs", "Join Us", 2, CardType.Trick, Rarity.Rare, TargetMode.Always,
                "A non-boss enemy with 15 or less health lays down its arms and leaves the fight. Gain 3 Crowd. Burn.",
                fx =>
                {
                    fx.Dismiss();
                    fx.GainCrowd(JoinUsCrowd);
                }, burn: true, dismissable: true),
            Card(BannedInTheCity, "Banned in the City", 3, CardType.Anthem, Rarity.Rare, TargetMode.Never,
                "At the start of your turn, gain 2 Crowd.", fx => { }),
            Card("everyName", "Every Name", 1, CardType.Attack, Rarity.Rare, TargetMode.Always, "Deal 3 damage for each Lift this combat. Burn.",
                fx =>
                {
                    if (fx.Lifts > 0) fx.Hit(EveryNamePerLift * fx.Lifts);
                }, burn: true),
            Card(Tamsin, "Tamsin, First One Lifted", 1, CardType.Ally, Rarity.Uncommon, TargetMode.Never,
                "Once per turn, when a Crowd falls, Lift 1.", fx => { }, allyVoice: 10, image: "tamsin_zine_a"),
            Card(Hollis, "Hollis, Turned Guard", 3, CardType.Ally, Rarity.Rare, TargetMode.Never,
                "Enemies attack this ally first. At the start of your turn, gain 1 Crowd.",
                fx => { }, allyVoice: 18, image: "hollis_zine_b", taunt: true),
            Card("layDownArms", "Lay Down Arms", 1, CardType.Trick, Rarity.Rare, TargetMode.Never,
                "Lift everyone who fell. Gain 2 Brace per Crowd. Burn.",
                fx =>
                {
                    fx.LiftAll();
                    if (fx.Crowd > 0) fx.Guard(LayDownArmsBracePerCrowd * fx.Crowd);
                }, burn: true).AsStory(),
        };

        public static readonly ChampionDef Def = new ChampionDef
        {
            Id = "rally",
            Name = Name,
            Pronoun = "she",
            StarterDeck = new[] { "hit", "hit", "cover", "doorsAtSeven", "doorsAtSeven", "handUp", "handUp", "gangVocals", "youOkay", "flyer" },
            // Les 22 cartes de Rally hors départ qu'une récompense peut proposer.
            RewardPool = CardList
                .Where(d => !d.Story && (d.Rarity == Rarity.Common || d.Rarity == Rarity.Uncommon || d.Rarity == Rarity.Rare))
                .Select(d => d.Id).ToList(),
            Cards = CardList,
            CreateKit = host => new RallyKit(host),
        };
    }
}
