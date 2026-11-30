namespace Phase03.VectorSearch.Core;

public static class RetrievalMetrics
{
    // 1-based rank of the first hit from the expected file and section; null when it isn't in the results
    public static int? RankOf(IReadOnlyList<SearchHit> hits, ExpectedLocation expected)
    {
        for (var i = 0; i < hits.Count; i++)
        {
            if (hits[i].Record.File == expected.File && hits[i].Record.Section == expected.Section)
            {
                return i + 1;
            }
        }

        return null;
    }

    public static double HitRate(IEnumerable<int?> ranks) =>
        ranks.Average(rank => rank is null ? 0.0 : 1.0);

    public static double MeanReciprocalRank(IEnumerable<int?> ranks) =>
        ranks.Average(rank => rank is null ? 0.0 : 1.0 / rank.Value);
}