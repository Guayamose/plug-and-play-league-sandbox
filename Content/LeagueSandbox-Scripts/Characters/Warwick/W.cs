// Adapted from Jorge 74f9720 HuntersCall; 4.20 ranks/duration/targets corrected.
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Spells
{
    public class HuntersCall : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new() { TriggersSpellCasts = true, NotSingleTargetSpell = true };
        public void OnSpellPostCast(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            if (owner.IsDead || spell.CastInfo.SpellLevel < 1 || spell.CastInfo.SpellLevel > 5) return;
            AddBuff("WarwickHuntersCall", 10, 1, spell, owner, owner);
            foreach (var unit in GetUnitsInRange(owner.Position, 1200, true))
                if (unit is Champion && unit != owner && unit.Team == owner.Team)
                    AddBuff("WarwickHuntersCall", 10, 1, spell, unit, owner);
        }
    }
}
