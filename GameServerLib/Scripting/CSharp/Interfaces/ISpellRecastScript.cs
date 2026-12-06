using System.Numerics;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.SpellNS;

namespace GameServerCore.Scripting.CSharp
{
    /// <summary>
    /// Explicit recast path for a live script state such as canceling Teleport.
    /// CanRecast must be a pure predicate. OnRecast owns its transition and must
    /// not assume a second ordinary cast, target or mana payment has occurred.
    /// </summary>
    public interface ISpellRecastScript
    {
        bool CanRecast(Spell spell);
        bool OnRecast(Spell spell, AttackableUnit target, Vector2 start, Vector2 end);
    }
}
