namespace WorldCup26.Models;

public static class SquadMetrics
{
    public static SquadMetricsDto Compute(IReadOnlyList<PlayerDto> players)
    {
        var ages = players.Where(p => p.Age.HasValue).Select(p => p.Age!.Value).ToList();
        return new SquadMetricsDto(
            players.Count,
            ages.Count > 0 ? Math.Round(ages.Average(), 1) : null,
            ages.Count > 0 ? ages.Min() : null,
            ages.Count > 0 ? ages.Max() : null,
            players.GroupBy(p => p.Position).ToDictionary(g => g.Key, g => g.Count()));
    }
}
