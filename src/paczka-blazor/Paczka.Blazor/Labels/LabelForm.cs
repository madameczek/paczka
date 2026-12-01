using System.ComponentModel.DataAnnotations;
using Paczka.Blazor.Core;
using Paczka.Contracts;

namespace Paczka.Blazor.Labels;

/// <summary>What the user types about the sender or recipient. No rules here: those are on the contract records.</summary>
public sealed class PartyForm
{
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? CompanyName { get; set; }
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public string? StreetName { get; set; }
    public string? BuildingNumber { get; set; }
    public string? FlatNumber { get; set; }
    public string? City { get; set; }
    public string? PostCode { get; set; }

    public SenderParty ToSender() => new()
    {
        FirstName = LabelForm.Text(FirstName), LastName = LabelForm.Text(LastName), CompanyName = LabelForm.Text(CompanyName),
        Email = LabelForm.Text(Email), PhoneNumber = LabelForm.Text(PhoneNumber),
        StreetName = LabelForm.Text(StreetName), BuildingNumber = LabelForm.Text(BuildingNumber), FlatNumber = LabelForm.Text(FlatNumber),
        City = LabelForm.Text(City), PostCode = LabelForm.Text(PostCode),
    };

    public RecipientParty ToRecipient() => new()
    {
        FirstName = LabelForm.Text(FirstName), LastName = LabelForm.Text(LastName), CompanyName = LabelForm.Text(CompanyName),
        Email = LabelForm.Text(Email), PhoneNumber = LabelForm.Text(PhoneNumber),
        StreetName = LabelForm.Text(StreetName), BuildingNumber = LabelForm.Text(BuildingNumber), FlatNumber = LabelForm.Text(FlatNumber),
        City = LabelForm.Text(City), PostCode = LabelForm.Text(PostCode),
    };
}

/// <summary>
/// The typed data, and its errors as text keys. The contract records are immutable, so the inputs bind to this class; to check it,
/// a <see cref="LabelRequest"/> is made and its own attributes run – the rules are the server's, not copies.
/// </summary>
public sealed class LabelForm
{
    private static readonly string[] PartyFields =
        ["firstName", "lastName", "companyName", "email", "phoneNumber", "streetName", "buildingNumber", "flatNumber", "city", "postCode"];

    /// <summary>Every field that can show an error of its own.</summary>
    public static IReadOnlySet<string> Paths { get; } = new HashSet<string>(
        [
            "pointCode", "packValue", "cashOnDeliveryAmount", "transferDescription", "orderReference", "terms", "privacy",
            .. PartyFields.Select(f => $"sender.{f}"), .. PartyFields.Select(f => $"recipient.{f}"),
        ]);

    public PartyForm Sender { get; } = new();
    public PartyForm Recipient { get; } = new();
    public Point? Point { get; set; }
    public BoxSize BoxSize { get; set; } = BoxSize.M;
    public string? PackValue { get; set; } = "0";
    public string? CashOnDeliveryAmount { get; set; }
    public string? TransferDescription { get; set; }
    public bool Insurance { get; set; }
    public string? OrderReference { get; set; }

    /// <summary>Consents: only checked here, never sent or stored.</summary>
    public bool Terms { get; set; }
    public bool Privacy { get; set; }

    internal static string? Text(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    public LabelRequest ToRequest()
    {
        Amounts.TryParse(PackValue, out var packValue);
        Amounts.TryParse(CashOnDeliveryAmount, out var cod);
        return new()
        {
            PointCode = Point?.PointCode ?? "",
            Sender = Sender.ToSender(),
            Recipient = Recipient.ToRecipient(),
            BoxSize = BoxSize,
            PackValue = packValue ?? 0,
            CashOnDeliveryAmount = cod,
            TransferDescription = Text(TransferDescription),
            Insurance = Insurance,
            OrderReference = Text(OrderReference),
        };
    }

    /// <summary>First error of every wrong field.</summary>
    public Dictionary<string, Message> Validate()
    {
        var errors = new Dictionary<string, Message>();
        var request = ToRequest();

        // what the request cannot show: text that is not a number, the chosen point, the consents
        if (!Amounts.TryParse(PackValue, out var packValue)) errors.TryAdd("packValue", new(Key.ErrorNumber));
        else if (packValue is null) errors.TryAdd("packValue", new(Key.ErrorRequired));
        else if (!MaxTwoDecimalsAttribute.HasAtMostTwoDecimals(packValue.Value)) errors.TryAdd("packValue", new(Key.ErrorDecimals));

        if (Point is { CashOnDelivery: false } && Text(CashOnDeliveryAmount) is not null) errors.TryAdd("cashOnDeliveryAmount", new(Key.ErrorCodUnavailable));
        else if (!Amounts.TryParse(CashOnDeliveryAmount, out _)) errors.TryAdd("cashOnDeliveryAmount", new(Key.ErrorNumber));

        if (!Terms) errors.TryAdd("terms", new(Key.ErrorRequired));
        if (!Privacy) errors.TryAdd("privacy", new(Key.ErrorRequired));

        AddContractErrors(errors, "", request);
        AddContractErrors(errors, "sender.", request.Sender);
        AddContractErrors(errors, "recipient.", request.Recipient);
        return errors;
    }

    private static void AddContractErrors(Dictionary<string, Message> errors, string prefix, object contract)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(contract, new ValidationContext(contract), results, validateAllProperties: true);
        foreach (var result in results)
        {
            foreach (var member in result.MemberNames)
            {
                errors.TryAdd(prefix + ApiErrors.ToPath(member), ApiErrors.ToMessage(result.ErrorMessage ?? ""));
            }
        }
    }
}

/// <summary>Which errors are shown: those of fields the user has left, all of them after "Next", and the server's.</summary>
public sealed class LabelFormState
{
    private readonly HashSet<string> touched = [];
    private readonly Dictionary<string, Message> server = [];
    private Dictionary<string, Message>? errors;
    private bool showAll;

    public LabelForm Form { get; } = new();

    /// <summary>Errors may have changed: the page and its fields draw themselves again.</summary>
    public event Action? Updated;

    /// <summary>The data changed: something confirmed in step 2 is no longer valid.</summary>
    public event Action? Edited;

    public bool IsValid => Errors.Count == 0;

    private Dictionary<string, Message> Errors => errors ??= Form.Validate();

    public Message? Error(string path) =>
        server.GetValueOrDefault(path) ?? (showAll || touched.Contains(path) ? Errors.GetValueOrDefault(path) : null);

    /// <summary>After every change of the form; with no path: several fields.</summary>
    public void Changed(string? path = null)
    {
        errors = null;
        if (path is not null) server.Remove(path);
        Edited?.Invoke();
        Updated?.Invoke();
    }

    public void Touch(string path)
    {
        if (touched.Add(path)) Updated?.Invoke();
    }

    public void ShowAll()
    {
        showAll = true;
        Updated?.Invoke();
    }

    public void ClearServerErrors()
    {
        server.Clear();
        Updated?.Invoke();
    }

    public void SetServerError(string path, Message message)
    {
        server.TryAdd(path, message);
        Updated?.Invoke();
    }
}
