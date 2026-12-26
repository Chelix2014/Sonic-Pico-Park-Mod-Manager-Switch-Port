namespace SppModManager.UI;

public sealed class L10n
{
    public bool IsRussian { get; private set; }
    public event Action? Changed;

    public L10n(string? language) => SetLanguage(language, notify: false);

    public void SetLanguage(string? language, bool notify = true)
    {
        IsRussian = string.Equals(language, "ru", StringComparison.OrdinalIgnoreCase);
        if (notify)
            Changed?.Invoke();
    }

    public string T(string ru, string en) => IsRussian ? ru : en;

    public string Code => IsRussian ? "ru" : "en";
    public string NotSpecified => T("Не указано", "Not specified");
}
