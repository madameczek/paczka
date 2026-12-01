namespace Paczka.Contracts;

/// <summary>A created label. <c>pdf</c> is base64 in JSON.</summary>
/// <param name="ParcelNumber">Parcel number: PA + 10 digits + check digit, e.g. PA00000010016.</param>
/// <param name="Token">Secret that opens the label again (header <c>Label-Token</c> of GET).</param>
/// <param name="Price">Price in PLN.</param>
/// <param name="Pdf">The label PDF.</param>
/// <param name="PointCode">Code of the pickup point.</param>
/// <param name="PointId">Number of the pickup point.</param>
public sealed record LabelResponse(string ParcelNumber, string Token, decimal Price, byte[] Pdf, string PointCode, int PointId);
