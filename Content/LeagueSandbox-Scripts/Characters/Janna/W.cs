// Chronobreak SowTheWind adaptation (AGPL-3.0), reconciled to 4.20 values.
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Sector;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace Spells
{
    public class SowTheWind : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata
        { TriggersSpellCasts = true, MissileParameters = new MissileParameters { Type = MissileType.Target } };
        private ObjAIBase _owner;
        private Spell _spell;
        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            _owner = owner;
            _spell = spell;
            ApiEventManager.OnSpellHit.AddListener(this, spell, Hit);
        }
        public void OnUpdate(float diff)
        {
            if (!_owner.IsDead && _spell.CastInfo.SpellLevel > 0 && _spell.State == SpellState.STATE_READY)
            {
                if (!_owner.HasBuff("JannaZephyrPassive")) AddBuff("JannaZephyrPassive", 25000, 1, _spell, _owner, _owner);
            }
            else if (_owner.HasBuff("JannaZephyrPassive")) RemoveBuff(_owner, "JannaZephyrPassive");
        }
        public void OnSpellCast(Spell spell) { RemoveBuff(_owner, "JannaZephyrPassive"); }
        private void Hit(Spell spell, AttackableUnit target, SpellMissile missile, SpellSector sector)
        {
            if (target.IsDead || target.Team == _owner.Team || spell.CastInfo.SpellLevel == 0) return;
            var rank = spell.CastInfo.SpellLevel;
            target.TakeDamage(_owner, 5 + 55 * rank + .5f * _owner.Stats.AbilityPower.Total,
                DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
            if (!target.IsDead) AddBuff("JannaZephyrSlow", 3, 1, spell, target, _owner);
            missile?.SetToRemove();
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell)
        {
            RemoveBuff(owner, "JannaZephyrPassive");
            ApiEventManager.RemoveAllListenersForOwner(this);
        }
    }
}
