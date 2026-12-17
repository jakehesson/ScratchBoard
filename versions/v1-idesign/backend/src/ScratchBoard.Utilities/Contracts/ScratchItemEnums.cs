using System.Text.Json;
using System.Text.Json.Serialization;

namespace ScratchBoard.Utilities.Contracts;

[JsonConverter(typeof(ItemStatusJsonConverter))]
public enum ItemStatus
{
    Open = 0,
    InProgress = 1,
    Done = 2
}

[JsonConverter(typeof(ItemPriorityJsonConverter))]
public enum ItemPriority
{
    Low = 0,
    Medium = 1,
    High = 2
}

public enum ItemSort
{
    UpdatedDesc = 0,
    CreatedDesc = 1,
    PriorityDesc = 2,
    StatusAsc = 3,
    TitleAsc = 4
}

public static class ScratchItemEnumCodec
{
    public static string ToWireString(this ItemStatus status) => status switch
    {
        ItemStatus.Open => "open",
        ItemStatus.InProgress => "in_progress",
        ItemStatus.Done => "done",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported ItemStatus.")
    };

    public static bool TryParseStatus(string? value, out ItemStatus status)
    {
        switch (value)
        {
            case "open":
                status = ItemStatus.Open;
                return true;
            case "in_progress":
                status = ItemStatus.InProgress;
                return true;
            case "done":
                status = ItemStatus.Done;
                return true;
            default:
                status = default;
                return false;
        }
    }

    public static string ToWireString(this ItemPriority priority) => priority switch
    {
        ItemPriority.Low => "low",
        ItemPriority.Medium => "medium",
        ItemPriority.High => "high",
        _ => throw new ArgumentOutOfRangeException(nameof(priority), priority, "Unsupported ItemPriority.")
    };

    public static bool TryParsePriority(string? value, out ItemPriority priority)
    {
        switch (value)
        {
            case "low":
                priority = ItemPriority.Low;
                return true;
            case "medium":
                priority = ItemPriority.Medium;
                return true;
            case "high":
                priority = ItemPriority.High;
                return true;
            default:
                priority = default;
                return false;
        }
    }

    public static string ToWireString(this ItemSort sort) => sort switch
    {
        ItemSort.UpdatedDesc => "updated_desc",
        ItemSort.CreatedDesc => "created_desc",
        ItemSort.PriorityDesc => "priority_desc",
        ItemSort.StatusAsc => "status_asc",
        ItemSort.TitleAsc => "title_asc",
        _ => throw new ArgumentOutOfRangeException(nameof(sort), sort, "Unsupported ItemSort.")
    };

    public static bool TryParseSort(string? value, out ItemSort sort)
    {
        switch (value)
        {
            case "updated_desc":
                sort = ItemSort.UpdatedDesc;
                return true;
            case "created_desc":
                sort = ItemSort.CreatedDesc;
                return true;
            case "priority_desc":
                sort = ItemSort.PriorityDesc;
                return true;
            case "status_asc":
                sort = ItemSort.StatusAsc;
                return true;
            case "title_asc":
                sort = ItemSort.TitleAsc;
                return true;
            default:
                sort = default;
                return false;
        }
    }
}

public sealed class ItemStatusJsonConverter : JsonConverter<ItemStatus>
{
    public override ItemStatus Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException("Status must be a string ('open', 'in_progress', or 'done').");
        }

        var raw = reader.GetString();
        if (!ScratchItemEnumCodec.TryParseStatus(raw, out var status))
        {
            throw new JsonException($"Invalid status value '{raw}'. Allowed values: 'open', 'in_progress', 'done'.");
        }

        return status;
    }

    public override void Write(Utf8JsonWriter writer, ItemStatus value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToWireString());
}

public sealed class ItemPriorityJsonConverter : JsonConverter<ItemPriority>
{
    public override ItemPriority Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException("Priority must be a string ('low', 'medium', or 'high').");
        }

        var raw = reader.GetString();
        if (!ScratchItemEnumCodec.TryParsePriority(raw, out var priority))
        {
            throw new JsonException($"Invalid priority value '{raw}'. Allowed values: 'low', 'medium', 'high'.");
        }

        return priority;
    }

    public override void Write(Utf8JsonWriter writer, ItemPriority value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToWireString());
}
