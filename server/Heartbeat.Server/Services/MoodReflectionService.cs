using System.Text.Json;
using Heartbeat.Core.DTOs.Reflections;
using Heartbeat.Server.Data;
using Heartbeat.Server.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Heartbeat.Server.Services;

public sealed class MoodOptions
{
    public const string Section = "Mood";
    public bool Enabled { get; set; } = true;
    public string TimeZoneId { get; set; } = "Asia/Shanghai";
    public int GenerationGraceMinutes { get; set; } = 10;
}

public sealed class MoodReflectionService(
    AppDbContext db,
    ChatCompletionClient client,
    IOptions<MoodOptions> options,
    TimeProvider? clock = null)
{
    public static readonly int[] SlotHours = [16, 20, 24];
    private readonly MoodOptions _options = options.Value;
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public async Task<DailyMoodReflectionResponse?> GetDailyAsync(
        string ownerId, long deviceId, DateOnly date, bool includeUnselected, CancellationToken ct)
    {
        if (!await db.Devices.AnyAsync(d => d.Id == deviceId && d.OwnerId == ownerId, ct))
            return null;

        var query = db.Set<MoodReflection>().AsNoTracking()
            .Where(r => r.OwnerId == ownerId && r.DeviceId == deviceId && r.ReflectionDate == date);
        if (!includeUnselected)
            query = query.Where(r => r.SelectedWord != null || r.SelectedThought != null);

        var rows = await query.OrderBy(r => r.SlotHour == 1 ? 25 : r.SlotHour).ToListAsync(ct);
        return new DailyMoodReflectionResponse
        {
            Date = date.ToString("yyyy-MM-dd"),
            Items = rows.Select(ToDto).ToList(),
        };
    }

    public async Task<MoodReflectionItem?> SaveAsync(
        string ownerId, long id, SaveMoodReflectionRequest request, CancellationToken ct)
    {
        var row = await db.Set<MoodReflection>()
            .FirstOrDefaultAsync(r => r.Id == id && r.OwnerId == ownerId, ct);
        if (row == null) return null;

        var word = Clean(request.Word, 32);
        var thought = Clean(request.Thought, 500);
        if (word == null && thought == null)
            throw new ArgumentException("至少选择或填写一个心情词/感想");

        row.SelectedWord = word;
        row.SelectedThought = thought;
        row.SelectedAt = _clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return ToDto(row);
    }

    public async Task<MoodReflectionItem?> GenerateAsync(
        string ownerId, long deviceId, DateOnly reflectionDate, int slotHour, CancellationToken ct)
    {
        if (!_options.Enabled || !client.IsConfigured || !SlotHours.Contains(slotHour)) return null;

        var hasSavedReflection = await db.Set<MoodReflection>().AsNoTracking().AnyAsync(
            r => r.OwnerId == ownerId && r.DeviceId == deviceId
                && r.ReflectionDate == reflectionDate
                && (r.SelectedWord != null || r.SelectedThought != null), ct);
        if (hasSavedReflection) return null;

        var existing = await db.Set<MoodReflection>().AsNoTracking().FirstOrDefaultAsync(
            r => r.OwnerId == ownerId && r.DeviceId == deviceId
                && r.ReflectionDate == reflectionDate && r.SlotHour == slotHour, ct);
        if (existing != null) return ToDto(existing);

        var device = await db.Devices.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == deviceId && d.OwnerId == ownerId, ct);
        if (device == null) return null;

        var zone = ResolveTimeZone(_options.TimeZoneId);
        var (start, end) = GetWindow(reflectionDate, slotHour, zone);

        var segments = await db.ActivitySegments.AsNoTracking()
            .Include(s => s.App)
            .Where(s => s.DeviceId == deviceId && s.Source == "system"
                && s.EndTime > start && s.StartTime < end)
            .OrderBy(s => s.StartTime)
            .ToListAsync(ct);
        if (segments.Count == 0) return null;

        var digest = BuildDigest(device.DeviceName, start, end, segments);
        var raw = await client.CompleteAsync(SystemPrompt, digest, ct);
        var generated = Parse(raw);

        hasSavedReflection = await db.Set<MoodReflection>().AsNoTracking().AnyAsync(
            r => r.OwnerId == ownerId && r.DeviceId == deviceId
                && r.ReflectionDate == reflectionDate
                && (r.SelectedWord != null || r.SelectedThought != null), ct);
        if (hasSavedReflection) return null;

        var row = new MoodReflection
        {
            OwnerId = ownerId,
            DeviceId = deviceId,
            ReflectionDate = reflectionDate,
            SlotHour = (short)slotHour,
            Summary = generated.Summary,
            CandidateWordsJson = JsonSerializer.Serialize(generated.Words),
            CandidateThoughtsJson = JsonSerializer.Serialize(generated.Thoughts),
            GeneratedAt = _clock.GetUtcNow(),
            Model = client.Model,
        };
        db.Set<MoodReflection>().Add(row);
        try
        {
            await db.SaveChangesAsync(ct);
            return ToDto(row);
        }
        catch (DbUpdateException)
        {
            db.Entry(row).State = EntityState.Detached;
            existing = await db.Set<MoodReflection>().AsNoTracking().FirstOrDefaultAsync(
                r => r.OwnerId == ownerId && r.DeviceId == deviceId
                    && r.ReflectionDate == reflectionDate && r.SlotHour == slotHour, ct);
            return existing == null ? null : ToDto(existing);
        }
    }

    public (DateOnly Date, int Slot)? CurrentDueSlot(DateTimeOffset utcNow)
    {
        return GetDueSlot(
            utcNow,
            ResolveTimeZone(_options.TimeZoneId),
            _options.GenerationGraceMinutes);
    }

    public static (DateOnly Date, int Slot)? GetDueSlot(
        DateTimeOffset utcNow, TimeZoneInfo zone, int graceMinutes)
    {
        var local = TimeZoneInfo.ConvertTime(utcNow, zone);
        foreach (var slot in SlotHours)
        {
            var date = slot == 24
                ? DateOnly.FromDateTime(local.DateTime.AddDays(-1))
                : DateOnly.FromDateTime(local.DateTime);
            var scheduledLocal = slot == 24
                ? date.AddDays(1).ToDateTime(TimeOnly.MinValue)
                : date.ToDateTime(new TimeOnly(slot, 0));
            var elapsed = local.DateTime - scheduledLocal;
            if (elapsed >= TimeSpan.Zero && elapsed < TimeSpan.FromMinutes(graceMinutes))
                return (date, slot);
        }
        return null;
    }

    public static (DateTimeOffset Start, DateTimeOffset End) GetWindow(
        DateOnly reflectionDate, int slotHour, TimeZoneInfo zone)
    {
        if (!SlotHours.Contains(slotHour))
            throw new ArgumentOutOfRangeException(nameof(slotHour), slotHour, "Unsupported mood reflection slot");

        var startLocal = reflectionDate.ToDateTime(new TimeOnly(6, 0));
        var endLocal = slotHour == 24
            ? reflectionDate.AddDays(1).ToDateTime(TimeOnly.MinValue)
            : reflectionDate.ToDateTime(new TimeOnly(slotHour, 0));
        return (
            new DateTimeOffset(startLocal, zone.GetUtcOffset(startLocal)).ToUniversalTime(),
            new DateTimeOffset(endLocal, zone.GetUtcOffset(endLocal)).ToUniversalTime());
    }

    private static string BuildDigest(string deviceName, DateTimeOffset start, DateTimeOffset end, List<ActivitySegment> segments)
    {
        var apps = segments.GroupBy(s => s.App?.Name ?? "未知应用")
            .Select(g => new
            {
                Name = g.Key,
                Seconds = (int)g.Sum(s => Math.Max(0,
                    (s.EndTime < end ? s.EndTime : end).Subtract(s.StartTime > start ? s.StartTime : start).TotalSeconds)),
            })
            .OrderByDescending(x => x.Seconds)
            .Take(6)
            .Select(x => $"- {x.Name}: {Math.Max(1, x.Seconds / 60)} 分钟");
        var titles = segments.Select(s => s.Title?.Trim()).Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(t => t!).Distinct().TakeLast(8).Select(t => $"- {t[..Math.Min(t.Length, 120)]}");
        return $"设备：{deviceName}\n观察窗口：{start:u} 至 {end:u}\n应用：\n{string.Join('\n', apps)}\n近期窗口标题：\n{string.Join('\n', titles)}";
    }

    private const string SystemPrompt = """
        你是 Heartbeat 的心情回顾助手。仅依据给出的电脑活动摘要做温和、克制的猜测，不诊断、不评价效率。
        严格返回一个 JSON 对象，不要 Markdown：
        {"summary":"一到两句客观总结","words":["词1","词2","词3","词4"],"thoughts":["句子1","句子2","句子3","句子4"]}
        words 必须恰好四个简短中文心情词，thoughts 必须恰好四句第一人称中文感想；四个选项要有差异，并允许用户认为都不准确。
        """;

    private static GeneratedMood Parse(string raw)
    {
        var text = raw.Trim();
        if (text.StartsWith("```"))
        {
            var firstNewline = text.IndexOf('\n');
            var lastFence = text.LastIndexOf("```", StringComparison.Ordinal);
            if (firstNewline >= 0 && lastFence > firstNewline) text = text[(firstNewline + 1)..lastFence].Trim();
        }
        try
        {
            var result = JsonSerializer.Deserialize<GeneratedMood>(text, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
            });
            if (result == null || string.IsNullOrWhiteSpace(result.Summary)
                || result.Words.Count != 4 || result.Thoughts.Count != 4
                || result.Words.Any(string.IsNullOrWhiteSpace)
                || result.Thoughts.Any(string.IsNullOrWhiteSpace))
                throw new JsonException("心情候选数量不正确");
            return result;
        }
        catch (JsonException ex)
        {
            throw new ChatCompletionException("LLM 心情响应无法解析", ex);
        }
    }

    private static MoodReflectionItem ToDto(MoodReflection row) => new()
    {
        Id = row.Id,
        Date = row.ReflectionDate.ToString("yyyy-MM-dd"),
        SlotHour = row.SlotHour,
        Summary = row.Summary,
        CandidateWords = DeserializeList(row.CandidateWordsJson),
        CandidateThoughts = DeserializeList(row.CandidateThoughtsJson),
        GeneratedAt = row.GeneratedAt,
        SelectedWord = row.SelectedWord,
        SelectedThought = row.SelectedThought,
    };

    private static List<string> DeserializeList(string json) =>
        JsonSerializer.Deserialize<List<string>>(json) ?? [];

    private static string? Clean(string? value, int maxLength)
    {
        value = value?.Trim();
        if (string.IsNullOrWhiteSpace(value)) return null;
        return value[..Math.Min(value.Length, maxLength)];
    }

    private static TimeZoneInfo ResolveTimeZone(string id)
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch (TimeZoneNotFoundException) when (id == "Asia/Shanghai")
        {
            return TimeZoneInfo.FindSystemTimeZoneById("China Standard Time");
        }
    }

    private sealed class GeneratedMood
    {
        public string Summary { get; set; } = string.Empty;
        public List<string> Words { get; set; } = [];
        public List<string> Thoughts { get; set; } = [];
    }
}
