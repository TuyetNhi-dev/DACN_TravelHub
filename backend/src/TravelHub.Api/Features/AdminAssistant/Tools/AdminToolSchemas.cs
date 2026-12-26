using System.Text.Json;

namespace TravelHub.Api.Features.AdminAssistant.Tools;

/// <summary>Shared pieces of the tools: their JSON schemas and how a list of rule findings becomes a result.</summary>
public static class AdminToolSchemas
{
    public static readonly JsonElement NoParameters =
        JsonSerializer.SerializeToElement(new { type = "object", properties = new { } });

    public static JsonElement Object(object properties, params string[] required) =>
        JsonSerializer.SerializeToElement(new { type = "object", properties, required });

    /// <summary>The model reads priority, title and reason; links stay in the cards built by the server.</summary>
    public static AdminToolResult FromTasks(string label, IReadOnlyList<AdminBriefingTask> tasks)
    {
        var data = JsonSerializer.SerializeToElement(new
        {
            count = tasks.Count,
            tasks = tasks.Select(task => new { task.Priority, task.Title, task.Reason }),
        }, JsonOptions);
        var urgent = tasks.Count(task => task.Priority == BriefingPriority.High);
        var summary = tasks.Count == 0 ? $"{label}: không có." : $"{label}: {tasks.Count} việc ({urgent} gấp).";
        return new AdminToolResult(data, tasks.Select(task => task.Card).DistinctBy(card => card.Url).ToList(),
            summary, tasks);
    }

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
}
