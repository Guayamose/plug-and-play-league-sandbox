// Adapted from Chronobreak AGPL-3.0 SeismicShard/SeismicShardBuff (6dcac298); see top-malphite.md.
using System.Collections.Generic;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Sector;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Spells
{
    public class SeismicShard : ISpellScript
    {
        private readonly HashSet<uint> _resolved = new HashSet<uint>();
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata
        {
            TriggersSpellCasts = true, IsDamagingSpell = true,
            MissileParameters = new MissileParameters { Type = MissileType.Target, MaximumHits = 1 }
        };
        public void OnActivate(ObjAIBase owner, Spell spell) => ApiEventManager.OnSpellHit.AddListener(this, spell, Hit, false);
        private void Hit(Spell spell, AttackableUnit target, SpellMissile missile, SpellSector sector)
        {
            var owner = spell.CastInfo.Owner;
            if (spell.CastInfo.SpellLevel < 1 || spell.CastInfo.SpellLevel > 5 || !MalphiteRules.Enemy(owner, target)
                || !_resolved.Add(missile == null ? spell.CastInfo.SpellNetID : missile.NetId)) return;
            target.TakeDamage(owner, 20 + 50 * spell.CastInfo.SpellLevel + .6f * owner.Stats.AbilityPower.Total,
                DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
            AddBuff("SeismicShardBuff", 4, 1, spell, target, owner);
            if (missile != null) missile.SetToRemove();
        }
        public void OnSpellCast(Spell spell) => _resolved.Clear();
        public void OnDeactivate(ObjAIBase owner, Spell spell) => ApiEventManager.RemoveAllListenersForOwner(this);
    }
    // Passive SpellData is instantiated by the engine; CharScript owns all shield state.
    public class MalphiteShield : ISpellScript { public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata(); }
    // Extra slot is the data-driven physical attack; cleave is resolved once by OnHitUnit.
    public class ObduracyAttack : ISpellScript { public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata(); }
}

