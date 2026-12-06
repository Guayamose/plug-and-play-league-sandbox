// Adapted historical formula: Chronobreak 6dcac298 CBProject-Converted/
// Spells/VeigarPrimordialBurst.cs (GNU AGPL v3 at root). API port.
// Rank mana/cooldown/range: pinned4.20 package and official DD4.20.1.
using System.Collections.Generic;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Sector;
using LeagueSandbox.GameServer.Scripting.CSharp;

namespace Spells
{
    public class VeigarPrimordialBurst : ISpellScript
    {
        private readonly Dictionary<SpellMissile, byte> _ranks = new Dictionary<SpellMissile, byte>();
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata
        {
            TriggersSpellCasts = true, IsDamagingSpell = true,
            MissileParameters = new MissileParameters { Type = MissileType.Target, MaximumHits = 1 }
        };
        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            ApiEventManager.OnLaunchMissile.AddListener(this, spell, OnLaunch);
            ApiEventManager.OnSpellHit.AddListener(this, spell, OnHit);
        }
        private void OnLaunch(Spell spell, SpellMissile missile)
        {
            _ranks[missile] = spell.CastInfo.SpellLevel;
            ApiEventManager.OnSpellMissileEnd.AddListener(this, missile, OnMissileEnd, true);
        }
        private void OnMissileEnd(SpellMissile missile) { _ranks.Remove(missile); }
        private void OnHit(Spell spell, AttackableUnit target, SpellMissile missile, SpellSector sector)
        {
            if (missile == null || !_ranks.TryGetValue(missile, out var rank)) return;
            _ranks.Remove(missile);
            var owner = spell.CastInfo.Owner;
            if (rank < 1 || rank > 3 || !(target is Champion) || !spell.SpellData.IsValidTarget(owner, target)) return;
            float damage = 125f + 125f * rank + 1.2f * owner.Stats.AbilityPower.Total + .8f * target.Stats.AbilityPower.Total;
            target.TakeDamage(owner, damage, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
            ApiFunctionManager.AddParticleTarget(owner, target, "Veigar_Base_R_tar.troy", target, 1f);
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell)
        {
            ApiEventManager.RemoveAllListenersForOwner(this);
            _ranks.Clear();
        }
    }
}
