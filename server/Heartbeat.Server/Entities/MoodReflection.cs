namespace Heartbeat.Server.Entities;

/// <summary>
/// A generated reflection prompt is a cache until the owner chooses a word or
/// thought. Historical APIs treat rows without a selection as empty.
/// </summary>
public sealed class MoodReflection
{
    public long Id { get; set; }
    public string OwnerId { get; set; } = string.Empty;
    public long DeviceId { get; set; }
    public DateOnly ReflectionDate { get; set; }
    public short SlotHour { get; set; }
    public string Summary { get; set; } = string.Empty;
    public string CandidateWordsJson { get; set; } = "[]";
    public string CandidateThoughtsJson { get; set; } = "[]";
    public DateTimeOffset GeneratedAt { get; set; }
    public string Model { get; set; } = string.Empty;
    public string? SelectedWord { get; set; }
    public string? SelectedThought { get; set; }
    public DateTimeOffset? SelectedAt { get; set; }

    public Device Device { get; set; } = null!;
}
