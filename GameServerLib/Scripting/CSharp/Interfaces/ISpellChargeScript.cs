using System.Numerics;
using LeagueSandbox.GameServer.GameObjects.SpellNS;

namespace GameServerCore.Scripting.CSharp
{
    /// <summary>
    /// Optional contract for an already-active charge. The script owns initiation,
    /// cancellation, time/range limits and resource/cooldown accounting. Returning
    /// false rejects the update. Ordinary casts/recasts do not require this contract.
    /// </summary>
    public interface ISpellChargeScript
    {
        bool IsCharging { get; }
        bool OnChargeUpdate(Spell spell, Vector2 position, bool release);
    }
}
