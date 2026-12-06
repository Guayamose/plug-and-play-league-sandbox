// Chronobreak EyeOfTheStorm adaptation (AGPL-3.0), real shield and 4.20 scaling.
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace Spells
{
    public class EyeOfTheStorm : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true };
        public void OnSpellPostCast(Spell spell)
        {
            var target = spell.CastInfo.Targets[0].Unit;
            var owner = spell.CastInfo.Owner;
            if (owner.IsDead || target == null || target.IsDead || target.Team != owner.Team || spell.CastInfo.SpellLevel == 0
                || !(target is Champion || target is BaseTurret)) return;
            AddBuff("JannaEyeOfTheStorm", 5, 1, spell, target, owner);
        }
    }
}
