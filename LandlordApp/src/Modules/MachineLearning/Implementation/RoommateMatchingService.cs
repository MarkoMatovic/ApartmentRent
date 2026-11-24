using Lander.src.Modules.MachineLearning.Dtos;
using Lander.src.Modules.MachineLearning.Interfaces;
using Lander.src.Modules.Roommates.Dtos.Dto;
using Lander.src.Modules.Roommates.Models;
using Lander.src.Common;
using Microsoft.EntityFrameworkCore;
namespace Lander.src.Modules.MachineLearning.Implementation;

/// <summary>
/// Scores how well two roommate profiles fit, by weighted rules (budget 30%, lifestyle 25%, habits 25%,
/// location 20%). This is a scoring system, not a trained model: there is no data yet to learn from.
/// </summary>
public class RoommateMatchingService : IRoommateMatchingService
{
    /// <summary>
    /// Upper bound of candidates scored per request (the newest first). Scoring is cheap, so this only
    /// guards against loading an unbounded table; below it every candidate in the city and budget is scored.
    /// </summary>
    public const int MaxCandidates = 2000;

    private readonly RoommatesContext _roommatesContext;
    private readonly UsersContext _usersContext;
    private const float BUDGET_WEIGHT = 0.30f;
    private const float LIFESTYLE_WEIGHT = 0.25f;
    private const float PREFERENCES_WEIGHT = 0.25f;
    private const float LOCATION_WEIGHT = 0.20f;
    public RoommateMatchingService(RoommatesContext roommatesContext, UsersContext usersContext)
    {
        _roommatesContext = roommatesContext;
        _usersContext = usersContext;
    }
    public async Task<List<RoommateMatchScoreDto>> GetMatchesForUserAsync(int userId, int topN = 10)
    {
        var userRoommate = await _roommatesContext.Roommates
            .FirstOrDefaultAsync(r => r.UserId == userId && r.IsActive);
        if (userRoommate == null)
        {
            return new List<RoommateMatchScoreDto>();
        }
        // Pre-filter candidates in SQL: same city (when set) and overlapping budget range.
        // This drastically reduces the in-memory set before scoring — avoids loading the
        // entire table for every request.
        var candidateQuery = _roommatesContext.Roommates
            .AsNoTracking()
            .Where(r => r.UserId != userId && r.IsActive)
            // People who already agreed to be roommates with someone are not available to be matched.
            .Where(r => !_roommatesContext.Pairings.Any(p =>
                p.Status == PairingStatus.Accepted
                && (p.RequesterUserId == r.UserId || p.PartnerUserId == r.UserId)));

        if (!string.IsNullOrEmpty(userRoommate.PreferredLocation))
            candidateQuery = candidateQuery
                .Where(r => r.PreferredLocation == null ||
                            r.PreferredLocation == userRoommate.PreferredLocation);

        if (userRoommate.BudgetMin.HasValue && userRoommate.BudgetMax.HasValue)
            candidateQuery = candidateQuery
                .Where(r => (r.BudgetMin == null || r.BudgetMin <= userRoommate.BudgetMax) &&
                            (r.BudgetMax == null || r.BudgetMax >= userRoommate.BudgetMin));

        // Every candidate that passed the city and budget filters is scored, so the best ones are never
        // left out by an arbitrary cut; the cap only bounds a very large table (newest profiles first).
        var otherRoommates = await candidateQuery
            .OrderByDescending(r => r.ModifiedDate ?? r.CreatedDate)
            .ThenByDescending(r => r.RoommateId)
            .Take(MaxCandidates)
            .ToListAsync();

        var matchScores = new List<RoommateMatchScoreDto>(otherRoommates.Count);
        foreach (var candidate in otherRoommates)
        {
            var score = CalculateMatchScore(userRoommate, candidate);
            var featureScores = CalculateFeatureScores(userRoommate, candidate);
            var matchQuality = score >= 80 ? "Excellent" :
                              score >= 60 ? "Good" :
                              score >= 40 ? "Fair" : "Poor";
            matchScores.Add(new RoommateMatchScoreDto
            {
                RoommateId = candidate.RoommateId,
                MatchPercentage = score,
                FeatureScores = featureScores,
                MatchQuality = matchQuality
            });
        }
        var topMatches = matchScores
            .OrderByDescending(m => m.MatchPercentage)
            .Take(topN)
            .ToList();

        // Batch-load top roommates + their users in two queries — avoids N*2 FindAsync calls
        var topRoommateIds = topMatches.Select(m => m.RoommateId).ToList();
        var roommateMap = await _roommatesContext.Roommates
            .AsNoTracking()
            .Where(r => topRoommateIds.Contains(r.RoommateId))
            .ToDictionaryAsync(r => r.RoommateId);

        var userIds = roommateMap.Values.Select(r => r.UserId).Distinct().ToList();
        var userMap = await _usersContext.Users
            .AsNoTracking()
            .Where(u => userIds.Contains(u.UserId))
            .ToDictionaryAsync(u => u.UserId);

        foreach (var match in topMatches)
        {
            if (!roommateMap.TryGetValue(match.RoommateId, out var r)) continue;
            if (!userMap.TryGetValue(r.UserId, out var u)) continue;
            match.Roommate = MapToRoommateDto(r, u);
        }
        return topMatches;
    }
    public async Task<float> CalculateMatchScoreAsync(int userId1, int userId2)
    {
        var roommate1 = await _roommatesContext.Roommates
            .FirstOrDefaultAsync(r => r.UserId == userId1 && r.IsActive);
        var roommate2 = await _roommatesContext.Roommates
            .FirstOrDefaultAsync(r => r.UserId == userId2 && r.IsActive);
        if (roommate1 == null || roommate2 == null)
        {
            return 0;
        }
        return CalculateMatchScore(roommate1, roommate2);
    }
    private float CalculateMatchScore(Lander.src.Modules.Roommates.Models.Roommate user, Lander.src.Modules.Roommates.Models.Roommate candidate)
    {
        var budgetScore = CalculateBudgetCompatibility(user, candidate);
        var lifestyleScore = CalculateLifestyleCompatibility(user, candidate);
        var preferencesScore = CalculatePreferencesCompatibility(user, candidate);
        var locationScore = CalculateLocationCompatibility(user, candidate);
        var totalScore = (budgetScore * BUDGET_WEIGHT) +
                        (lifestyleScore * LIFESTYLE_WEIGHT) +
                        (preferencesScore * PREFERENCES_WEIGHT) +
                        (locationScore * LOCATION_WEIGHT);
        return totalScore * 100; // Convert to percentage
    }
    private Dictionary<string, float> CalculateFeatureScores(Lander.src.Modules.Roommates.Models.Roommate user, Lander.src.Modules.Roommates.Models.Roommate candidate)
    {
        return new Dictionary<string, float>
        {
            { "Budget", CalculateBudgetCompatibility(user, candidate) * 100 },
            { "Lifestyle", CalculateLifestyleCompatibility(user, candidate) * 100 },
            { "Preferences", CalculatePreferencesCompatibility(user, candidate) * 100 },
            { "Location", CalculateLocationCompatibility(user, candidate) * 100 }
        };
    }
    private float CalculateBudgetCompatibility(Lander.src.Modules.Roommates.Models.Roommate user, Lander.src.Modules.Roommates.Models.Roommate candidate)
    {
        if (!user.BudgetMin.HasValue || !user.BudgetMax.HasValue ||
            !candidate.BudgetMin.HasValue || !candidate.BudgetMax.HasValue)
        {
            return 0.5f; // Neutral score if budget not specified
        }
        var userMin = (float)user.BudgetMin.Value;
        var userMax = (float)user.BudgetMax.Value;
        var candMin = (float)candidate.BudgetMin.Value;
        var candMax = (float)candidate.BudgetMax.Value;
        var overlapMin = Math.Max(userMin, candMin);
        var overlapMax = Math.Min(userMax, candMax);
        if (overlapMax < overlapMin)
        {
            var distance = Math.Min(Math.Abs(userMax - candMin), Math.Abs(candMax - userMin));
            var maxBudget = Math.Max(userMax, candMax);
            return Math.Max(0, 1 - (distance / maxBudget));
        }
        var overlapRange = overlapMax - overlapMin;
        var userRange = userMax - userMin;
        var candRange = candMax - candMin;
        var avgRange = (userRange + candRange) / 2;
        return Math.Min(1.0f, overlapRange / avgRange);
    }
    private float CalculateLifestyleCompatibility(Lander.src.Modules.Roommates.Models.Roommate user, Lander.src.Modules.Roommates.Models.Roommate candidate)
    {
        float score = 0;
        int factors = 0;
        if (!string.IsNullOrEmpty(user.Lifestyle) && !string.IsNullOrEmpty(candidate.Lifestyle))
        {
            score += LifestyleSimilarity(user.Lifestyle, candidate.Lifestyle);
            factors++;
        }
        if (!string.IsNullOrEmpty(user.Cleanliness) && !string.IsNullOrEmpty(candidate.Cleanliness))
        {
            score += CleanlinessSimilarity(user.Cleanliness, candidate.Cleanliness);
            factors++;
        }
        // The same profession is a small plus; a different one says nothing (neutral), never a minus.
        if (!string.IsNullOrEmpty(user.Profession) && !string.IsNullOrEmpty(candidate.Profession))
        {
            score += Same(user.Profession, candidate.Profession) ? 1.0f : 0.5f;
            factors++;
        }
        return factors > 0 ? score / factors : 0.5f;
    }

    /// <summary>quiet / social / mixed: the same fits, "mixed" gets along with both, quiet and social do not.</summary>
    public static float LifestyleSimilarity(string a, string b)
    {
        if (Same(a, b)) return 1.0f;
        var x = CityNames.Normalize(a);
        var y = CityNames.Normalize(b);
        return x == "mixed" || y == "mixed" ? 0.6f : 0.0f;
    }

    /// <summary>veryClean / clean / moderate are steps: one step apart fits halfway.</summary>
    public static float CleanlinessSimilarity(string a, string b)
    {
        static int? Level(string value) => CityNames.Normalize(value) switch
        {
            "veryclean" => 2,
            "clean" => 1,
            "moderate" => 0,
            _ => null,
        };
        var x = Level(a);
        var y = Level(b);
        if (x is null || y is null) return Same(a, b) ? 1.0f : 0.0f;
        return 1.0f - Math.Abs(x.Value - y.Value) / 2.0f;
    }
    private float CalculatePreferencesCompatibility(Lander.src.Modules.Roommates.Models.Roommate user, Lander.src.Modules.Roommates.Models.Roommate candidate)
    {
        float score = 0;
        int factors = 0;
        if (user.SmokingAllowed.HasValue && candidate.SmokingAllowed.HasValue)
        {
            score += user.SmokingAllowed == candidate.SmokingAllowed ? 1.0f : 0.0f;
            factors++;
        }
        if (user.PetFriendly.HasValue && candidate.PetFriendly.HasValue)
        {
            score += user.PetFriendly == candidate.PetFriendly ? 1.0f : 0.0f;
            factors++;
        }
        if (user.GuestsAllowed.HasValue && candidate.GuestsAllowed.HasValue)
        {
            score += user.GuestsAllowed == candidate.GuestsAllowed ? 1.0f : 0.0f;
            factors++;
        }
        return factors > 0 ? score / factors : 0.5f;
    }
    private float CalculateLocationCompatibility(Lander.src.Modules.Roommates.Models.Roommate user, Lander.src.Modules.Roommates.Models.Roommate candidate)
    {
        if (string.IsNullOrEmpty(user.PreferredLocation) || string.IsNullOrEmpty(candidate.PreferredLocation))
        {
            return 0.5f; // Neutral if location not specified
        }
        return LocationSimilarity(user.PreferredLocation, candidate.PreferredLocation);
    }

    /// <summary>
    /// The same place fits; one inside the other ("Beograd" and "Beograd, Vračar") mostly; different places
    /// not at all. Letters in common mean nothing ("Beograd" and "Novi Sad" are not 40% the same).
    /// </summary>
    public static float LocationSimilarity(string a, string b)
    {
        var x = CityNames.Normalize(a);
        var y = CityNames.Normalize(b);
        if (x.Length == 0 || y.Length == 0) return 0;
        if (x == y) return 1.0f;
        return x.Contains(y) || y.Contains(x) ? 0.7f : 0.0f;
    }

    private static bool Same(string a, string b) => CityNames.Normalize(a) == CityNames.Normalize(b);
    private static RoommateDto MapToRoommateDto(Roommate r, Lander.src.Modules.Users.Domain.Aggregates.RolesAggregate.User u) =>
        new RoommateDto
        {
            RoommateId = r.RoommateId,
            UserId = r.UserId,
            FirstName = u.FirstName,
            LastName = u.LastName,
            ProfilePicture = u.ProfilePicture,
            DateOfBirth = u.DateOfBirth,
            PhoneNumber = u.PhoneNumber,
            Bio = r.Bio,
            Hobbies = r.Hobbies,
            Profession = r.Profession,
            SmokingAllowed = r.SmokingAllowed,
            PetFriendly = r.PetFriendly,
            Lifestyle = r.Lifestyle,
            Cleanliness = r.Cleanliness,
            GuestsAllowed = r.GuestsAllowed,
            BudgetMin = r.BudgetMin,
            BudgetMax = r.BudgetMax,
            BudgetIncludes = r.BudgetIncludes,
            AvailableFrom = r.AvailableFrom,
            AvailableUntil = r.AvailableUntil,
            MinimumStayMonths = r.MinimumStayMonths,
            MaximumStayMonths = r.MaximumStayMonths,
            LookingForRoomType = r.LookingForRoomType,
            LookingForApartmentType = r.LookingForApartmentType,
            PreferredLocation = r.PreferredLocation,
            IsActive = r.IsActive
        };
}
