namespace GameServerCore.Scripting.CSharp
{
    /// <summary>
    /// Optional state handoff from a consumed recipe component to the activated
    /// upgraded item. Implementations accept only compatible item families.
    /// Called synchronously after OnActivate, without advancing simulated time.
    /// The source has already received OnDeactivate; it must retain transferable
    /// values until handoff. Each distinct consumed component script is passed once.
    /// </summary>
    public interface IItemUpgradeState
    {
        void TransferUpgradeFrom(IItemScript previous);
    }
}
