// Adapted from Jorge 74f9720dd1873385ecf3cf56cfaedad516b180f7, Characters/Darius/Q.cs.
// Provenance and corrections: docs/champions/top-darius.md.
using System.Numerics;
using CharScripts;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace Spells
{
    public class DariusCleave : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata
        { TriggersSpellCasts = true, IsDamagingSpell = true, NotSingleTargetSpell = true };
        public void OnSpellPostCast(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            var rank = spell.CastInfo.SpellLevel;
            if (owner.IsDead || rank < 1 || rank > 5) return;
            var damage = 35 + 35 * rank + 0.7f * owner.Stats.AttackDamage.FlatBonus;
            AddParticleTarget(owner, owner, "darius_Base_Q_aoe_cast.troy", owner, 0.5f);
            foreach (var target in GetUnitsInRange(owner.Position, 425, true))
            {
                if (!CharScriptDarius.ValidVictim(owner, target)) continue;
                var distance = Vector2.Distance(owner.Position, target.Position);
                if (distance > 425) continue;
                target.TakeDamage(owner, damage * (distance > 270 ? 1.5f : 1), DamageType.DAMAGE_TYPE_PHYSICAL,
                    DamageSource.DAMAGE_SOURCE_SPELLAOE, false);
                (owner.CharScript as CharScriptDarius)?.ApplyHemorrhage(target, spell);
            }
        }
    }
}
