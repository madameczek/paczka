using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Paczka.Blazor.Core;

/// <summary>A text not translated yet – kept as key + values, so it follows a later change of language.</summary>
public sealed record Message(string Key, string? Name = null, string? Value = null);

/// <summary>Texts in Polish or English, switchable while the app runs; the choice is kept in localStorage.</summary>
public sealed class I18n(IJSRuntime js)
{
    private const string StorageKey = "paczka.lang";
    private readonly IJSInProcessRuntime js = (IJSInProcessRuntime)js;

    public string Lang { get; private set; } = "pl";

    public event Action? Changed;

    /// <summary>At start, before the first page is drawn.</summary>
    public void Load() => Set(js.Invoke<string?>("paczka.load", StorageKey) == "en" ? "en" : "pl");

    public void Use(string lang)
    {
        Set(lang);
        js.InvokeVoid("paczka.save", StorageKey, lang);
        Changed?.Invoke();
    }

    /// <summary>The text of a key; <c>{name}</c> is replaced by the value.</summary>
    public string T(string key, params ReadOnlySpan<(string Name, object? Value)> values)
    {
        var text = (Lang == "en" ? Texts.En : Texts.Pl)[key];
        foreach (var (name, value) in values)
        {
            text = text.Replace($"{{{name}}}", Convert.ToString(value, CultureInfo.InvariantCulture), StringComparison.Ordinal);
        }
        return text;
    }

    public string T(Message m) => m.Name is null ? T(m.Key) : T(m.Key, (m.Name, m.Value));

    /// <summary>13.9 → "13,90 zł" / "13.90 PLN".</summary>
    public string Money(decimal amount)
    {
        var text = amount.ToString("F2", CultureInfo.InvariantCulture);
        return Lang == "pl" ? $"{text.Replace('.', ',')} zł" : $"{text} PLN";
    }

    private void Set(string lang)
    {
        Lang = lang;
        js.InvokeVoid("paczka.setLang", lang);   // <html lang>: screen readers
    }
}

/// <summary>A component with texts: drawn again when the language changes.</summary>
public abstract class LocalizedComponent : ComponentBase, IDisposable
{
    [Inject] protected I18n I18n { get; set; } = default!;

    protected string T(string key, params ReadOnlySpan<(string Name, object? Value)> values) => I18n.T(key, values);
    protected string Money(decimal amount) => I18n.Money(amount);

    protected override void OnInitialized() => I18n.Changed += LanguageChanged;

    protected virtual void LanguageChanged() => StateHasChanged();

    public void Dispose()
    {
        I18n.Changed -= LanguageChanged;
        OnDispose();
        GC.SuppressFinalize(this);
    }

    protected virtual void OnDispose() { }
}
