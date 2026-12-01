using ZXing;
using ZXing.OneD;

namespace Paczka.Services.Labels.Infrastructure;

/// <summary>Code 128 bars (ZXing.Net): one bool per module, <c>true</c> = black, without the quiet zone.</summary>
internal static class Code128
{
    public static bool[] Encode(string text)
    {
        var matrix = new Code128Writer().encode(text, BarcodeFormat.CODE_128, 1, 1,
            new Dictionary<EncodeHintType, object> { [EncodeHintType.MARGIN] = 0 });
        return [.. Enumerable.Range(0, matrix.Width).Select(x => matrix[x, 0])];
    }
}
