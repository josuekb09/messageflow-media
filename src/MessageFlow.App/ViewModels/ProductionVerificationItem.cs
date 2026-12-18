namespace MessageFlow.App.ViewModels;

public sealed record ProductionVerificationItem(
    string Name,
    bool Passed,
    string Message)
{
    public string StatusText => MessageFlow.App.Localization.Loc.T(Passed ? "Verify_Pass" : "Verify_Review");
}
