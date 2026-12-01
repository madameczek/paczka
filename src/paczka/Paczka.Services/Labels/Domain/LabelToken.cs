using System.Buffers.Text;
using System.Security.Cryptography;

namespace Paczka.Services.Labels.Domain;

/// <summary>
/// The secret that opens a label: 128 random bits as 22 base64url characters. Parcel numbers are sequential, so the
/// number alone must not show names and addresses.
/// </summary>
public static class LabelToken
{
    public const int Length = 22;
    private const int Bytes = 16;

    public static string New() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(Bytes));

    public static bool IsWellFormed(string? token) =>
        token is { Length: Length } && token.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
}
