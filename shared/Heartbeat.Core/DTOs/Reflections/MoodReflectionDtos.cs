namespace Heartbeat.Core.DTOs.Reflections;

public sealed class MoodReflectionItem
{
    public long Id { get; set; }
    public string Date { get; set; } = string.Empty;
    public int SlotHour { get; set; }
    public string Summary { get; set; } = string.Empty;
    public List<string> CandidateWords { get; set; } = [];
    public List<string> CandidateThoughts { get; set; } = [];
    public DateTimeOffset GeneratedAt { get; set; }
    public string? SelectedWord { get; set; }
    public string? SelectedThought { get; set; }
}

public sealed class DailyMoodReflectionResponse
{
    public string Date { get; set; } = string.Empty;
    public List<MoodReflectionItem> Items { get; set; } = [];
}

public sealed class SaveMoodReflectionRequest
{
    public string? Word { get; set; }
    public string? Thought { get; set; }
}
