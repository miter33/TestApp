namespace WorldCup26.Models;

public record TeamDto(int Id, string Name, string Flag, string Group);
public record PlayerDto(int Id, string Name, int? Age, int? Number, string Position, string Photo);
public record SquadMetricsDto(int SquadSize, double? AverageAge, int? YoungestAge, int? OldestAge,
    Dictionary<string, int> PositionCounts);
public record SquadResponse(IReadOnlyList<PlayerDto> Players, SquadMetricsDto Metrics);
public record SideDto(int Id, string Name, string Flag, int? Goals);
public record FixtureDto(long Id, DateTimeOffset KickoffUtc, string Status, string Round, string Venue,
    SideDto Home, SideDto Away);
public record NewsItemDto(string Title, string Link, string Source, DateTimeOffset Published);
