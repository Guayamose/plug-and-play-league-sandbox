// Adapted from Chronobreak Converted StaticField and CharScriptBlitzcrank.
// Damage/range from local LeagueSandbox-Default StaticField (4.20).
using System.Linq;
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Spells
{
    public class StaticField : ISpellScript
    {
        private ObjAIBase _owner;
        private Spell _spell;
        private float _boltTimer;
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, NotSingleTargetSpell = true };
        public void OnActivate(ObjAIBase owner, Spell spell) { _owner = owner; _spell = spell; }
        public void OnDeactivate(ObjAIBase owner, Spell spell) { _owner = null; _spell = null; }
        private bool Valid(AttackableUnit target, float radius) => target != null && !target.IsDead && target.Stats.CurrentHealth > 0 && target.Team != _owner.Team && target.Status.HasFlag(StatusFlags.Targetable) && !(target is Minion ward && ward.IsWard) && (target is Champion || target is Minion) && target.GetIsTargetableToTeam(_owner.Team) && Vector2.DistanceSquared(target.Position, _owner.Position) <= radius * radius;
        public void OnUpdate(float diff)
        {
            if (_owner == null || _owner.IsDead || _spell.CastInfo.SpellLevel == 0 || _spell.CurrentCooldown > 0) { _boltTimer = 0; return; }
            _boltTimer += diff / 1000f;
            if (_boltTimer < 2.5f) return;
            _boltTimer %= 2.5f;
            var targets = GetUnitsInRange(_owner.Position, 425f, true).Where(x => Valid(x, 425f) && x.IsVisibleByTeam(_owner.Team)).OrderBy(x => x.NetId).ToArray();
            if (targets.Length == 0) return;
            var target = targets[RandomInt(0, targets.Length)];
            target.TakeDamage(_owner, 100 * _spell.CastInfo.SpellLevel + 0.2f * _owner.Stats.AbilityPower.Total, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
            AddParticleTarget(_owner, target, "StaticField_tar.troy", target, 0.5f);
        }
        public void OnSpellPostCast(Spell spell)
        {
            if (_owner.IsDead || spell.CastInfo.SpellLevel < 1 || spell.CastInfo.SpellLevel > 3) return;
            _boltTimer = 0;
            var damage = 125 + 125 * spell.CastInfo.SpellLevel + _owner.Stats.AbilityPower.Total;
            AddParticleTarget(_owner, _owner, "StaticField_nova.troy", _owner, 1f);
            foreach (var target in GetUnitsInRange(_owner.Position, 600f, true).Where(x => Valid(x, 600f)).Distinct().ToArray())
            {
                target.TakeDamage(_owner, damage, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELLAOE, false);
                if (!target.IsDead && target.Stats.CurrentHealth > 0) AddBuff("BlitzcrankStaticSilence", 0.5f, 1, spell, target, _owner);
            }
        }
    }
}
