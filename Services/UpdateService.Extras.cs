namespace KillerScan.Services
{
    /// <summary>APP-OWNED: KillerScan's choices for the shared UpdateService.</summary>
    internal static partial class UpdateService
    {
        /// <summary>The new version puts itself in place and reopens (FinishUpdate), so updating starts no PowerShell.</summary>
        static partial void ChooseUpdateTarget(UpdateTarget target) => target.FinishesItself = true;
    }
}
