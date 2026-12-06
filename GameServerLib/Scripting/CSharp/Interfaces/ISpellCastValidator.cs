using System.Numerics;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.SpellNS;

namespace GameServerCore.Scripting.CSharp
{
    /// <summary>Optional pure validation performed before an ordinary cast mutates state or spends resources.</summary>
    public interface ISpellCastValidator
    {
        bool CanCast(Spell spell, AttackableUnit target, Vector2 start, Vector2 end);
    }
}
