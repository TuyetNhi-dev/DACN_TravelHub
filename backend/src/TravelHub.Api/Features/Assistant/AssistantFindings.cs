using TravelHub.Api.Features.Tours;

namespace TravelHub.Api.Features.Assistant;

/// <summary>What the tools found in one chat turn; the reply's cards, links and follow-ups come from here only.
/// </summary>
public sealed class AssistantFindings
{
    private readonly List<TourSummaryDto> tours = [];
    private readonly List<AssistantSourceDto> sources = [];
    private readonly List<string> tools = [];

    public IReadOnlyList<TourSummaryDto> Tours => tours;
    public IReadOnlyList<AssistantSourceDto> Sources => sources;
    /// <summary>Allowed tools the model called, in first-call order (refused names are not listed).</summary>
    public IReadOnlyList<string> Tools => tools;

    public void AddTours(IEnumerable<TourSummaryDto> found)
    {
        foreach (var tour in found)
            if (tours.Count < AssistantRules.MaxTourCards && tours.All(t => t.Id != tour.Id)) tours.Add(tour);
    }

    public void AddSource(string title, string url)
    {
        if (sources.All(s => s.Url != url)) sources.Add(new AssistantSourceDto(title, url));
    }

    public void AddTool(string name)
    {
        if (!tools.Contains(name)) tools.Add(name);
    }
}
