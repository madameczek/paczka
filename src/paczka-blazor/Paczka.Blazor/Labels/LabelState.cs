using System.Text.Json;
using Paczka.Blazor.Core;
using Paczka.Contracts;

namespace Paczka.Blazor.Labels;

/// <summary>The new label in the browser's history entry: no second download, and still there after a reload.</summary>
public static class LabelState
{
    public static string Write(LabelResponse label) => JsonSerializer.Serialize(label, ApiJson.Default.LabelResponse);

    /// <summary>The label of the parcel, if the entry holds it.</summary>
    public static LabelResponse? Read(string? state, string parcelNumber)
    {
        if (string.IsNullOrEmpty(state)) return null;
        try
        {
            return JsonSerializer.Deserialize(state, ApiJson.Default.LabelResponse) is { } label && label.ParcelNumber == parcelNumber ? label : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
