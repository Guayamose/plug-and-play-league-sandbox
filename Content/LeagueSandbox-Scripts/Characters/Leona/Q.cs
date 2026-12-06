// Adapted from LeagueSandbox/Jorge Q and Chronobreak Converted Leona (AGPL-3.0).
using System.Numerics;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Spells
{
    public class LeonaShieldOfDaybreak : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true };
        public void OnSpellPostCast(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            if (owner.IsDead || spell.CastInfo.SpellLevel < 1) return;
            AddBuff("LeonaShieldOfDaybreak", 6f, 1, spell, owner, owner);
            spell.SetCooldown(0);
        }
    }
    // Q normally uses the normal attack pipeline, preserving crit, blind and physical damage.
    public class LeonaShieldOfDaybreakAttack : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true };
        public void OnSpellPostCast(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            var target = spell.CastInfo.Targets.Count > 0 ? spell.CastInfo.Targets[0].Unit : null;
            if (owner.IsDead || target == null || target.IsDead || target.Team == owner.Team ||
                !owner.HasBuff("LeonaShieldOfDaybreak") ||
                Vector2.Distance(owner.Position, target.Position) > owner.Stats.Range.Total + target.CollisionRadius) return;
            owner.AutoAttackHit(target, false);
        }
    }
}
