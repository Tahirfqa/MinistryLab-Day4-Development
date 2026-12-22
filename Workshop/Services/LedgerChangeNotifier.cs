namespace MinistryLab.Services;

public sealed class LedgerChangeNotifier
{
    public event Action? Changed;

    public void NotifyChanged() => Changed?.Invoke();
}
