// Adapted from Jorge 74f9720dd1873385ecf3cf56cfaedad516b180f7, Characters/Darius/R.cs.
using System.Numerics;
using CharScripts;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace Spells
{
    public class DariusExecute : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, IsDamagingSpell = true };
        public void OnSpellPostCast(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            var rank = spell.CastInfo.SpellLevel;
            var target = spell.CastInfo.Targets.Count > 0 ? spell.CastInfo.Targets[0].Unit as Champion : null;
            if (owner.IsDead || rank < 1 || rank > 3 || !CharScriptDarius.ValidVictim(owner, target)
                || Vector2.DistanceSquared(owner.Position, target.Position) > 475 * 475) return;
            var passive = owner.CharScript as CharScriptDarius;
            var stacks = passive?.GetHemorrhageStacks(target) ?? 0;
            var previousReset = owner.GetBuffWithName("DariusExecuteMulticast");
            if (previousReset != null) previousReset.DeactivateBuff();
            var delta = target.Position - owner.Position;
            if (delta.LengthSquared() > 125 * 125)
                ForceMovement(owner, "Spell4", target.Position - Vector2.Normalize(delta) * 125,
                    1200, 0, 0, 0, false);
            var damage = (70 + 90 * rank + 0.75f * owner.Stats.AttackDamage.FlatBonus) * (1 + 0.2f * stacks);
            target.TakeDamage(owner, damage, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
            AddParticleTarget(owner, target, "darius_Base_R_tar", target, 1);
            if (target.IsDead) AddBuff("DariusExecuteMulticast", 20, 1, spell, owner, owner);
            else passive?.ApplyHemorrhage(target, spell);
        }
    }
}
