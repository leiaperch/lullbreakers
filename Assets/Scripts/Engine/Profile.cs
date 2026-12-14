using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Lullbreakers.Engine
{
    /// <summary>Le compte du joueur : cassettes, XP, paliers de la Setlist, champions ouverts, bonus en réserve, vies, offre du jour, cartes croisées.</summary>
    public sealed class Profile
    {
        public int Cassettes;
        public int Xp;
        public List<int> Claimed = new List<int>();
        public Dictionary<int, TierReward> ClaimedRewards = new Dictionary<int, TierReward>();
        public List<string> Unlocked = new List<string>();
        public Dictionary<string, int> Bonuses = ProfileConstants.BonusKinds.ToDictionary(k => k, k => 0);
        public int Lives = ProfileConstants.MaxReserveLives;
        public long LivesAt;
        public string FreeOfferDay;
        public List<string> SeenCards = new List<string>();
        /// <summary>Champions avec lesquels une run normale a été gagnée : ils ouvrent la run d'histoire.</summary>
        public List<string> Victories = new List<string>();
        /// <summary>Champions dont l'affiche alternative est gagnée (run d'histoire réussie) ; leur carte d'histoire entre alors dans les récompenses.</summary>
        public List<string> Posters = new List<string>();
        /// <summary>Champions dont le dos de carte est gagné (défi réussi).</summary>
        public List<string> Backs = new List<string>();
        /// <summary>Champions dont la seconde affiche (fond et pose alt2) est gagnée au second défi.</summary>
        public List<string> Posters2 = new List<string>();
        /// <summary>Ce que porte chaque champion : fond, pose et dos de carte.</summary>
        public Dictionary<string, Equipment> Equipped = new Dictionary<string, Equipment>();
        /// <summary>Meilleur score de défi par champion.</summary>
        public Dictionary<string, ChallengeScore> ChallengeBest = new Dictionary<string, ChallengeScore>();
        /// <summary>Meilleur score du second défi par champion.</summary>
        public Dictionary<string, ChallengeScore> ChallengeBest2 = new Dictionary<string, ChallengeScore>();

        public Profile Clone() => new Profile
        {
            Cassettes = Cassettes,
            Xp = Xp,
            Claimed = new List<int>(Claimed),
            ClaimedRewards = new Dictionary<int, TierReward>(ClaimedRewards),
            Unlocked = new List<string>(Unlocked),
            Bonuses = new Dictionary<string, int>(Bonuses),
            Lives = Lives,
            LivesAt = LivesAt,
            FreeOfferDay = FreeOfferDay,
            SeenCards = new List<string>(SeenCards),
            Victories = new List<string>(Victories),
            Posters = new List<string>(Posters),
            Backs = new List<string>(Backs),
            Posters2 = new List<string>(Posters2),
            Equipped = new Dictionary<string, Equipment>(Equipped),
            ChallengeBest = new Dictionary<string, ChallengeScore>(ChallengeBest),
            ChallengeBest2 = new Dictionary<string, ChallengeScore>(ChallengeBest2),
        };
    }

    /// <summary>Fond, pose et dos de carte portés par un champion ; `Default` désigne celui d'origine, `Alt` et `Alt2` les variantes gagnées.</summary>
    public sealed class Equipment
    {
        public const string Default = "default";
        public const string Alt = "alt";
        public const string Alt2 = "alt2";
        public string Backdrop = Default;
        public string Pose = Default;
        public string Back = Default;
    }

    /// <summary>Score d'un défi : une victoire avec la Voice restante, ou une défaite au quartier et au nœud atteints.</summary>
    public sealed class ChallengeScore
    {
        public const int Districts = 3;
        public const int NodesPerDistrict = 8;
        public const int BossNode = 9;
        public static readonly string[] DistrictNames = { "The Outskirts", "The Works", "The Core" };
        public bool Cleared;
        public int District;
        public int Node;
        public int VoiceLeft;

        public static ChallengeScore Win(int voiceLeft) => new ChallengeScore { Cleared = true, District = Districts, Node = NodesPerDistrict, VoiceLeft = Math.Max(0, voiceLeft) };
        public static ChallengeScore Defeat(int district, int node) => new ChallengeScore { Cleared = false, District = district, Node = node };

        /// <summary>Positif quand `a` bat `b` : une victoire bat toute défaite ; deux victoires se comparent à la Voice restante, deux défaites au quartier puis au nœud.</summary>
        public static int Compare(ChallengeScore a, ChallengeScore b)
        {
            if (a.Cleared != b.Cleared) return a.Cleared ? 1 : -1;
            if (a.Cleared) return a.VoiceLeft - b.VoiceLeft;
            return a.District != b.District ? a.District - b.District : a.Node - b.Node;
        }

        /// <summary>« The Works 6/8 », « The Core boss » ou « Cleared, 34 Voice left ».</summary>
        public string Label()
        {
            if (Cleared) return $"Cleared, {VoiceLeft} Voice left";
            string district = DistrictNames[District - 1];
            return Node == BossNode ? $"{district} boss" : $"{district} {Node}/{NodesPerDistrict}";
        }

        internal bool Valid() => Cleared || (District >= 1 && District <= Districts && Node >= 1 && Node <= BossNode);
    }

    /// <summary>Ce qu'une run emporte du compte : vies, carte rare, or de départ.</summary>
    public sealed class RunLoadout
    {
        public int Lives;
        public int ReserveLife;
        public int BonusLife;
        public bool RareCard;
        public int StartGold;

        public static readonly RunLoadout None = new RunLoadout();
    }

    public struct RunResult
    {
        public int Played;
        public int Won;
        public bool Victory;
        public int LivesLeft;
    }

    public struct RunGains
    {
        public int Xp;
        public int Cassettes;
    }

    /// <summary>Calculs du compte : fonctions pures sur un Profile, l'heure (`now`, en millisecondes Unix) est un paramètre. Un achat ou une réclamation impossible rend null.</summary>
    public static class ProfileRules
    {
        private static readonly string[] LockedChampions = ProfileConstants.TierRewards.Where(r => r.Kind == TierReward.Champion).Select(r => r.Id).Concat(ProfileConstants.PurchaseOnlyChampions).ToArray();

        public static Profile NewProfile(long now) => new Profile { LivesAt = now };

        // ---- lecture tolérante et écriture ----------------------------------

        private static int Count(object value) => value is double d && !double.IsNaN(d) && !double.IsInfinity(d) && d >= 0 ? (int)Math.Min(Math.Floor(d), int.MaxValue) : 0;

        private static bool IsInteger(object value, out int number)
        {
            number = 0;
            if (!(value is double d) || double.IsNaN(d) || double.IsInfinity(d) || Math.Floor(d) != d || d > int.MaxValue || d < int.MinValue) return false;
            number = (int)d;
            return true;
        }

        private static List<string> CleanStrings(object list, Func<string, bool> accept)
        {
            var result = new List<string>();
            if (!(list is List<object> items)) return result;
            foreach (var item in items) if (item is string s && accept(s) && !result.Contains(s)) result.Add(s);
            return result;
        }

        private static TierReward CleanReward(object raw)
        {
            if (!(raw is Dictionary<string, object> map)) return null;
            map.TryGetValue("kind", out object kind);
            if (kind as string == TierReward.Cassettes && map.TryGetValue("amount", out object amount) && amount is double a && !double.IsNaN(a) && !double.IsInfinity(a) && a >= 0)
                return TierReward.OfCassettes((int)Math.Min(Math.Floor(a), int.MaxValue));
            if (kind as string == TierReward.Champion && map.TryGetValue("id", out object id) && id is string champion && LockedChampions.Contains(champion)) return TierReward.OfChampion(champion);
            if (kind as string == TierReward.Bonus && map.TryGetValue("bonus", out object bonus) && bonus is string b && ProfileConstants.BonusKinds.Contains(b)) return TierReward.OfBonus(b);
            return null;
        }

        /// <summary>Reconstruit un compte champ par champ à partir du JSON lu ; ce qui est inutilisable reprend la valeur d'un compte neuf.</summary>
        public static Profile Sanitize(object raw, long now)
        {
            var result = NewProfile(now);
            if (!(raw is Dictionary<string, object> map)) return result;
            object Field(Dictionary<string, object> source, string key) => source.TryGetValue(key, out object v) ? v : null;
            result.Cassettes = Count(Field(map, "cassettes"));
            result.Xp = Count(Field(map, "xp"));
            if (Field(map, "claimed") is List<object> claimed)
                foreach (var item in claimed)
                    if (IsInteger(item, out int tier) && tier >= 1 && tier <= ProfileConstants.TierCount && !result.Claimed.Contains(tier)) result.Claimed.Add(tier);
            if (Field(map, "claimedRewards") is Dictionary<string, object> rewards)
                foreach (int tier in result.Claimed)
                {
                    var reward = CleanReward(Field(rewards, tier.ToString(CultureInfo.InvariantCulture)));
                    if (reward != null) result.ClaimedRewards[tier] = reward;
                }
            result.Unlocked = CleanStrings(Field(map, "unlocked"), id => LockedChampions.Contains(id));
            var bonuses = Field(map, "bonuses") as Dictionary<string, object>;
            foreach (string kind in ProfileConstants.BonusKinds) result.Bonuses[kind] = bonuses == null ? 0 : Count(Field(bonuses, kind));
            var lives = Field(map, "lives");
            result.Lives = lives is double l && !double.IsNaN(l) && !double.IsInfinity(l) ? Math.Min(ProfileConstants.MaxReserveLives, Count(lives)) : ProfileConstants.MaxReserveLives;
            var at = Field(map, "livesAt");
            result.LivesAt = at is double t && !double.IsNaN(t) && !double.IsInfinity(t) ? (long)Math.Min(t, now) : now;
            result.FreeOfferDay = Field(map, "freeOfferDay") as string;
            result.SeenCards = CleanStrings(Field(map, "seenCards"), id => id != "");
            result.Victories = CleanStrings(Field(map, "victories"), id => Cards.Champions.ContainsKey(id));
            result.Posters = CleanStrings(Field(map, "posters"), id => Cards.Champions.ContainsKey(id));
            result.Backs = CleanStrings(Field(map, "backs"), id => Cards.Champions.ContainsKey(id));
            result.Posters2 = CleanStrings(Field(map, "posters2"), id => Cards.Champions.ContainsKey(id));
            if (Field(map, "equipped") is Dictionary<string, object> worn)
                foreach (string id in Cards.Champions.Keys)
                    if (Field(worn, id) is Dictionary<string, object> mine)
                    {
                        string back = Field(mine, "back") as string;
                        string old = Field(mine, "poster") as string;
                        result.Equipped[id] = new Equipment
                        {
                            Backdrop = CleanVariant(result, id, Field(mine, "backdrop") as string ?? old),
                            Pose = CleanVariant(result, id, Field(mine, "pose") as string ?? old),
                            Back = back != null && result.Backs.Contains(back) ? back : Equipment.Default,
                        };
                    }
            if (Field(map, "challengeBest") is Dictionary<string, object> best)
                foreach (string id in Cards.Champions.Keys)
                    if (Field(best, id) is Dictionary<string, object> entry)
                    {
                        var score = CleanScore(entry);
                        if (score != null) result.ChallengeBest[id] = score;
                    }
            if (Field(map, "challengeBest2") is Dictionary<string, object> best2)
                foreach (string id in Cards.Champions.Keys)
                    if (Field(best2, id) is Dictionary<string, object> entry)
                    {
                        var score = CleanScore(entry);
                        if (score != null) result.ChallengeBest2[id] = score;
                    }
            return result;
        }

        /// <summary>Une variante lue : celle d'origine quand elle est inconnue ou pas encore gagnée. L'ancien champ « poster » vaut pour le fond et la pose.</summary>
        private static string CleanVariant(Profile p, string champion, string value) =>
            value == Equipment.Alt || value == Equipment.Alt2 ? (OwnsVariant(p, champion, value) ? value : Equipment.Default) : Equipment.Default;

        /// <summary>Le compte enregistré, ou un compte neuf quand le texte est absent ou illisible.</summary>
        public static Profile Load(string json, long now) => Sanitize(TinyJson.Parse(json), now);

        public static string ToJson(Profile p)
        {
            var sb = new StringBuilder("{");
            sb.Append("\"cassettes\":").Append(p.Cassettes).Append(",\"xp\":").Append(p.Xp);
            sb.Append(",\"claimed\":[").Append(string.Join(",", p.Claimed)).Append(']');
            sb.Append(",\"claimedRewards\":{").Append(string.Join(",", p.ClaimedRewards.OrderBy(e => e.Key).Select(e => $"\"{e.Key}\":{RewardJson(e.Value)}"))).Append('}');
            sb.Append(",\"unlocked\":[").Append(string.Join(",", p.Unlocked.Select(TinyJson.Quote))).Append(']');
            sb.Append(",\"bonuses\":{").Append(string.Join(",", ProfileConstants.BonusKinds.Select(k => $"\"{k}\":{p.Bonuses[k]}"))).Append('}');
            sb.Append(",\"lives\":").Append(p.Lives).Append(",\"livesAt\":").Append(p.LivesAt.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"freeOfferDay\":").Append(p.FreeOfferDay == null ? "null" : TinyJson.Quote(p.FreeOfferDay));
            sb.Append(",\"seenCards\":[").Append(string.Join(",", p.SeenCards.Select(TinyJson.Quote))).Append(']');
            sb.Append(",\"victories\":[").Append(string.Join(",", p.Victories.Select(TinyJson.Quote))).Append(']');
            sb.Append(",\"posters\":[").Append(string.Join(",", p.Posters.Select(TinyJson.Quote))).Append(']');
            sb.Append(",\"backs\":[").Append(string.Join(",", p.Backs.Select(TinyJson.Quote))).Append(']');
            sb.Append(",\"posters2\":[").Append(string.Join(",", p.Posters2.Select(TinyJson.Quote))).Append(']');
            sb.Append(",\"equipped\":{").Append(string.Join(",", p.Equipped.OrderBy(e => e.Key).Select(e => $"{TinyJson.Quote(e.Key)}:{{\"backdrop\":{TinyJson.Quote(e.Value.Backdrop)},\"pose\":{TinyJson.Quote(e.Value.Pose)},\"back\":{TinyJson.Quote(e.Value.Back)}}}"))).Append('}');
            sb.Append(",\"challengeBest\":{").Append(string.Join(",", p.ChallengeBest.OrderBy(e => e.Key).Select(e => $"{TinyJson.Quote(e.Key)}:{ScoreJson(e.Value)}"))).Append('}');
            sb.Append(",\"challengeBest2\":{").Append(string.Join(",", p.ChallengeBest2.OrderBy(e => e.Key).Select(e => $"{TinyJson.Quote(e.Key)}:{ScoreJson(e.Value)}"))).Append("}}");
            return sb.ToString();
        }

        private static string ScoreJson(ChallengeScore s) =>
            s.Cleared ? $"{{\"cleared\":true,\"voiceLeft\":{s.VoiceLeft}}}" : $"{{\"cleared\":false,\"district\":{s.District},\"node\":{s.Node}}}";

        /// <summary>Un score lisible ; une victoire se place toujours au dernier nœud du dernier quartier. Null quand le texte est inutilisable.</summary>
        private static ChallengeScore CleanScore(Dictionary<string, object> raw)
        {
            if (raw.TryGetValue("cleared", out object c) && c is bool cleared && cleared)
                return ChallengeScore.Win(raw.TryGetValue("voiceLeft", out object v) ? Count(v) : 0);
            if (!raw.TryGetValue("district", out object d) || !raw.TryGetValue("node", out object n) || !IsInteger(d, out int district) || !IsInteger(n, out int node)) return null;
            var score = ChallengeScore.Defeat(district, node);
            return score.Valid() ? score : null;
        }

        private static string RewardJson(TierReward r)
        {
            if (r.Kind == TierReward.Cassettes) return $"{{\"kind\":\"cassettes\",\"amount\":{r.Amount}}}";
            if (r.Kind == TierReward.Champion) return $"{{\"kind\":\"champion\",\"id\":{TinyJson.Quote(r.Id)}}}";
            return $"{{\"kind\":\"bonus\",\"bonus\":{TinyJson.Quote(r.BonusKind)}}}";
        }

        /// <summary>Ajoute des identifiants de carte sans doublon ; rend le même objet quand rien n'est neuf, pour que l'appelant évite l'écriture.</summary>
        public static Profile MarkSeen(Profile p, IEnumerable<string> ids)
        {
            var fresh = ids.Where(id => !string.IsNullOrEmpty(id) && !p.SeenCards.Contains(id)).Distinct().ToList();
            if (fresh.Count == 0) return p;
            var next = p.Clone();
            next.SeenCards.AddRange(fresh);
            return next;
        }

        /// <summary>Note une run normale gagnée avec ce champion ; rend le même objet quand elle l'était déjà.</summary>
        public static Profile RecordVictory(Profile p, string champion)
        {
            if (!Cards.Champions.ContainsKey(champion) || p.Victories.Contains(champion)) return p;
            var next = p.Clone();
            next.Victories.Add(champion);
            return next;
        }

        public static bool HasWon(Profile p, string champion) => p.Victories.Contains(champion);

        /// <summary>Gagne l'affiche alternative d'un champion ; rend le même objet quand elle l'est déjà.</summary>
        public static Profile WinPoster(Profile p, string champion)
        {
            if (!Cards.Champions.ContainsKey(champion) || p.Posters.Contains(champion)) return p;
            var next = p.Clone();
            next.Posters.Add(champion);
            return next;
        }

        public static bool OwnsPoster(Profile p, string champion) => p.Posters.Contains(champion);

        /// <summary>Gagne la seconde affiche d'un champion (second défi réussi) ; rend le même objet quand elle l'est déjà.</summary>
        public static Profile WinPoster2(Profile p, string champion)
        {
            if (!Cards.Champions.ContainsKey(champion) || p.Posters2.Contains(champion)) return p;
            var next = p.Clone();
            next.Posters2.Add(champion);
            return next;
        }

        public static bool OwnsPoster2(Profile p, string champion) => p.Posters2.Contains(champion);

        /// <summary>La variante `default` est toujours à toi ; `alt` demande l'affiche gagnée à l'histoire, `alt2` celle du second défi.</summary>
        public static bool OwnsVariant(Profile p, string champion, string variant) =>
            variant == Equipment.Default || (variant == Equipment.Alt && OwnsPoster(p, champion)) || (variant == Equipment.Alt2 && OwnsPoster2(p, champion));

        /// <summary>Gagne le dos de carte d'un champion (défi réussi) ; rend le même objet quand il l'est déjà.</summary>
        public static Profile WinBack(Profile p, string champion)
        {
            if (!Cards.Champions.ContainsKey(champion) || p.Backs.Contains(champion)) return p;
            var next = p.Clone();
            next.Backs.Add(champion);
            return next;
        }

        public static bool OwnsBack(Profile p, string champion) => p.Backs.Contains(champion);

        /// <summary>Toutes les affiches alternatives et tous les dos de cartes, pour l'interrupteur de debug (proto : `?unlock=all`) ; rend le même objet quand rien ne manque.</summary>
        public static Profile WinAllCosmetics(Profile p) =>
            Cards.Champions.Keys.Aggregate(p, (acc, id) => WinPoster2(WinBack(WinPoster(acc, id), id), id));

        /// <summary>Le défi d'un champion se joue quand il est à toi et que son affiche alternative est gagnée (ou que tout est ouvert).</summary>
        public static bool IsChallengeOpen(Profile p, string champion, bool unlockAll = false) =>
            IsUnlocked(p, champion, unlockAll) && (unlockAll || OwnsPoster(p, champion));

        /// <summary>Le second défi se joue quand le premier est gagné (dos de carte en main) et que le champion est à toi, ou que tout est ouvert.</summary>
        public static bool IsChallenge2Open(Profile p, string champion, bool unlockAll = false) =>
            IsUnlocked(p, champion, unlockAll) && (unlockAll || OwnsBack(p, champion));

        /// <summary>Garde le meilleur score du second défi ; rend le même objet quand `score` ne bat pas l'enregistré.</summary>
        public static Profile RecordChallenge2Score(Profile p, string champion, ChallengeScore score)
        {
            if (!Cards.Champions.ContainsKey(champion) || score == null || !score.Valid()) return p;
            if (p.ChallengeBest2.TryGetValue(champion, out var best) && ChallengeScore.Compare(score, best) <= 0) return p;
            var next = p.Clone();
            next.ChallengeBest2[champion] = score;
            return next;
        }

        /// <summary>Ce que porte le champion ; l'origine pour tout ce qui n'est pas gagné.</summary>
        public static Equipment EquippedOf(Profile p, string champion)
        {
            p.Equipped.TryGetValue(champion, out var saved);
            return new Equipment
            {
                Backdrop = saved != null && OwnsVariant(p, champion, saved.Backdrop) ? saved.Backdrop : Equipment.Default,
                Pose = saved != null && OwnsVariant(p, champion, saved.Pose) ? saved.Pose : Equipment.Default,
                Back = saved != null && OwnsBack(p, saved.Back) ? saved.Back : Equipment.Default,
            };
        }

        /// <summary>Fait porter `value` au champion dans l'emplacement "backdrop", "pose" ou "back" ; null quand ce n'est pas gagné ou inconnu.</summary>
        public static Profile Equip(Profile p, string champion, string slot, string value)
        {
            if (!Cards.Champions.ContainsKey(champion)) return null;
            bool ok = slot == "backdrop" || slot == "pose" ? OwnsVariant(p, champion, value)
                : slot == "back" && (value == Equipment.Default || OwnsBack(p, value));
            if (!ok) return null;
            var next = p.Clone();
            var now = EquippedOf(p, champion);
            if (slot == "backdrop") now.Backdrop = value; else if (slot == "pose") now.Pose = value; else now.Back = value;
            next.Equipped[champion] = now;
            return next;
        }

        /// <summary>Garde le meilleur score de défi du champion ; rend le même objet quand `score` ne bat pas l'enregistré.</summary>
        public static Profile RecordChallengeScore(Profile p, string champion, ChallengeScore score)
        {
            if (!Cards.Champions.ContainsKey(champion) || score == null || !score.Valid()) return p;
            if (p.ChallengeBest.TryGetValue(champion, out var best) && ChallengeScore.Compare(score, best) <= 0) return p;
            var next = p.Clone();
            next.ChallengeBest[champion] = score;
            return next;
        }

        /// <summary>La run d'histoire s'ouvre quand le champion est à toi et qu'une run normale est gagnée avec lui.</summary>
        public static bool StoryOpen(Profile p, string champion) => IsUnlocked(p, champion) && HasWon(p, champion);

        // ---- gains de run, paliers -------------------------------------------

        public static RunGains GainsOf(RunResult r) => new RunGains
        {
            Xp = r.Played * ProfileConstants.XpPerFight + (r.Victory ? ProfileConstants.XpWinBonus : 0),
            Cassettes = r.Won * ProfileConstants.CassettesPerFightWon + (r.Victory ? ProfileConstants.CassettesWinBonus : 0),
        };

        /// <summary>XP total qu'il faut pour atteindre <paramref name="tier"/> : la somme des coûts jusqu'à lui, 0 pour le palier 0.</summary>
        public static int XpToReach(int tier)
        {
            int sum = 0;
            for (int i = 0; i < Math.Min(tier, ProfileConstants.TierCount); i++) sum += ProfileConstants.TierXpCosts[i];
            return sum;
        }

        public static int TierReached(Profile p)
        {
            int tier = 0;
            while (tier < ProfileConstants.TierCount && p.Xp >= XpToReach(tier + 1)) tier++;
            return tier;
        }

        /// <summary>Coût du palier en cours ; celui du dernier palier quand la route est finie.</summary>
        public static int NextTierCost(Profile p) => ProfileConstants.TierXpCosts[Math.Min(TierReached(p), ProfileConstants.TierCount - 1)];

        /// <summary>XP amassé vers le palier suivant ; le coût du dernier palier quand la route est finie.</summary>
        public static int XpInTier(Profile p)
        {
            int tier = TierReached(p);
            return tier >= ProfileConstants.TierCount ? NextTierCost(p) : p.Xp - XpToReach(tier);
        }

        public static List<int> ClaimableTiers(Profile p)
        {
            var tiers = new List<int>();
            for (int tier = 1; tier <= TierReached(p); tier++) if (!p.Claimed.Contains(tier)) tiers.Add(tier);
            return tiers;
        }

        public static int TierOfChampion(string id)
        {
            for (int i = 0; i < ProfileConstants.TierRewards.Count; i++)
                if (ProfileConstants.TierRewards[i].Kind == TierReward.Champion && ProfileConstants.TierRewards[i].Id == id) return i + 1;
            return 0;
        }

        public static bool IsUnlocked(Profile p, string id, bool unlockAll = false) => unlockAll || ProfileConstants.StarterChampions.Contains(id) || p.Unlocked.Contains(id);

        /// <summary>Ce qu'un palier donne à ce compte : un champion déjà possédé devient DuplicateChampionRefund cassettes.</summary>
        public static TierReward TierRewardFor(Profile p, int tier)
        {
            var reward = ProfileConstants.TierRewards[tier - 1];
            if (reward.Kind == TierReward.Champion && p.Unlocked.Contains(reward.Id)) return TierReward.OfCassettes(ProfileConstants.DuplicateChampionRefund);
            return reward;
        }

        private static Profile Apply(Profile p, TierReward reward)
        {
            var next = p.Clone();
            if (reward.Kind == TierReward.Cassettes) next.Cassettes += reward.Amount;
            else if (reward.Kind == TierReward.Champion) next.Unlocked.Add(reward.Id);
            else next.Bonuses[reward.BonusKind] += 1;
            return next;
        }

        /// <summary>Réclame un palier atteint et garde le lot réellement donné ; null si le palier n'est pas atteint ou déjà pris.</summary>
        public static Profile ClaimTier(Profile p, int tier)
        {
            if (!ClaimableTiers(p).Contains(tier)) return null;
            var reward = TierRewardFor(p, tier);
            var next = Apply(p, reward);
            next.Claimed.Add(tier);
            next.ClaimedRewards[tier] = reward;
            return next;
        }

        // ---- dealer ---------------------------------------------------------

        /// <summary>Achète un champion verrouillé ; null s'il est déjà ouvert ou trop cher.</summary>
        public static Profile BuyChampion(Profile p, string id)
        {
            if (!LockedChampions.Contains(id) || IsUnlocked(p, id) || p.Cassettes < ProfileConstants.ChampionPrice) return null;
            var next = p.Clone();
            next.Cassettes -= ProfileConstants.ChampionPrice;
            next.Unlocked.Add(id);
            return next;
        }

        /// <summary>Achète un bonus de run pour la réserve ; null pour un bonus inconnu ou une bourse trop légère.</summary>
        public static Profile BuyBonus(Profile p, string kind)
        {
            if (!ProfileConstants.BonusPrices.TryGetValue(kind, out int price) || p.Cassettes < price) return null;
            var next = p.Clone();
            next.Cassettes -= price;
            next.Bonuses[kind] += 1;
            return next;
        }

        public static Profile AddCassettes(Profile p, int amount)
        {
            var next = p.Clone();
            next.Cassettes += amount;
            return next;
        }

        /// <summary>Jour du calendrier local de `now`, clé de l'offre du jour.</summary>
        public static string DayKey(long now)
        {
            var date = DateTimeOffset.FromUnixTimeMilliseconds(now).ToLocalTime();
            return $"{date.Year}-{date.Month}-{date.Day}";
        }

        public static bool FreeOfferAvailable(Profile p, long now) => p.FreeOfferDay != DayKey(now);

        public static Profile ClaimFreeOffer(Profile p, long now)
        {
            if (!FreeOfferAvailable(p, now)) return null;
            var next = AddCassettes(p, ProfileConstants.FreeOfferCassettes);
            next.FreeOfferDay = DayKey(now);
            return next;
        }

        // ---- vies -----------------------------------------------------------

        /// <summary>Met la réserve à jour : une vie par LifeRechargeMs depuis l'ancre, jamais au-dessus du maximum.</summary>
        public static Profile RefreshLives(Profile raw, long now)
        {
            var p = raw.Clone();
            if (p.LivesAt > now) p.LivesAt = now;
            if (p.Lives >= ProfileConstants.MaxReserveLives)
            {
                p.Lives = ProfileConstants.MaxReserveLives;
                p.LivesAt = now;
                return p;
            }
            long gained = Math.Max(0L, now - p.LivesAt) / ProfileConstants.LifeRechargeMs;
            int lives = (int)Math.Min(ProfileConstants.MaxReserveLives, p.Lives + gained);
            p.Lives = lives;
            p.LivesAt = lives >= ProfileConstants.MaxReserveLives ? now : p.LivesAt + gained * ProfileConstants.LifeRechargeMs;
            return p;
        }

        /// <summary>Millisecondes avant la prochaine vie ; 0 quand la réserve est pleine. Le compte doit sortir de RefreshLives.</summary>
        public static long NextLifeIn(Profile p, long now) =>
            p.Lives >= ProfileConstants.MaxReserveLives ? 0L : Math.Max(0L, p.LivesAt + ProfileConstants.LifeRechargeMs - now);

        public static Profile SpendReserveLife(Profile p, long now)
        {
            var fresh = RefreshLives(p, now);
            fresh.Lives = Math.Max(0, fresh.Lives - 1);
            return fresh;
        }

        /// <summary>Rend une vie, comme la pub.</summary>
        public static Profile AddReserveLife(Profile p, long now)
        {
            var fresh = RefreshLives(p, now);
            fresh.Lives = Math.Min(ProfileConstants.MaxReserveLives, fresh.Lives + 1);
            if (fresh.Lives >= ProfileConstants.MaxReserveLives) fresh.LivesAt = now;
            return fresh;
        }

        // ---- avant et après une run ------------------------------------------

        /// <summary>Les bonus de `bring` qui sont en réserve, sans doublon, dans l'ordre des bonus.</summary>
        public static List<string> BroughtBonuses(Profile p, IEnumerable<string> bring) =>
            ProfileConstants.BonusKinds.Where(kind => bring.Contains(kind) && p.Bonuses[kind] > 0).ToList();

        /// <summary>Ce qu'une run emporte : une vie de la réserve s'il y en a une, plus les bonus choisis, qui quittent la réserve.</summary>
        public static (Profile Profile, RunLoadout Loadout) PrepareRun(Profile p, IEnumerable<string> bring, long now)
        {
            var fresh = RefreshLives(p, now);
            var chosen = BroughtBonuses(fresh, bring);
            foreach (string kind in chosen) fresh.Bonuses[kind] -= 1;
            int reserve = Math.Min(ProfileConstants.ReserveLivesPerRun, fresh.Lives);
            int bonus = chosen.Contains(ProfileConstants.ExtraLife) ? 1 : 0;
            return (fresh, new RunLoadout
            {
                Lives = reserve + bonus,
                ReserveLife = reserve,
                BonusLife = bonus,
                RareCard = chosen.Contains(ProfileConstants.RareCard),
                StartGold = chosen.Contains(ProfileConstants.StartGoldBonus) ? ProfileConstants.StartGold : 0,
            });
        }

        /// <summary>Enregistre une run finie : XP, cassettes, et la vie de réserve si la run en a consommé une (la vie bonus part d'abord).</summary>
        public static (Profile Profile, RunGains Gains) SettleRun(Profile p, RunResult result, RunLoadout loadout, long now)
        {
            var gains = GainsOf(result);
            int spent = loadout.Lives - result.LivesLeft;
            int reserveSpent = Math.Min(loadout.ReserveLife, Math.Max(0, spent - loadout.BonusLife));
            var next = p.Clone();
            next.Xp += gains.Xp;
            next.Cassettes += gains.Cassettes;
            for (int i = 0; i < reserveSpent; i++) next = SpendReserveLife(next, now);
            return (next, gains);
        }
    }
}
