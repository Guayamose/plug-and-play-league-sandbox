// Adapted historical formulas: Chronobreak 6dcac298, CBProject-Converted/
// Spells/VeigarBalefulStrike.cs (GNU AGPL v3 at root). Current API port.
// Rank damage/mana/cooldown/range: pinned 4.20 package + official DD 4.20.1.
using System.Collections.Generic;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Sector;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;

namespace Spells
{
    public class VeigarBalefulStrike : ISpellScript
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
            if (rank < 1 || rank > 5 || target == null || target.IsDead ||
                !(target is Champion || target is Minion) || !spell.SpellData.IsValidTarget(owner, target)) return;
            float damage = 35f + 45f * rank + .6f * owner.Stats.AbilityPower.Total;
            target.TakeDamage(owner, damage, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
            if (target.IsDead)
            {
                var permanent = new StatsModifier();
                // Official4.20.1 tooltip doubles the active last-hit reward for
                // champions, large minions and large monsters (older donor omitted it).
                permanent.AbilityPower.FlatBonus = IsLargeTarget(target) ? 2f : 1f;
                owner.AddStatModifier(permanent);
            }
            ApiFunctionManager.AddParticleTarget(owner, target, "Veigar_Base_Q_tar.troy", target, 1f);
        }

        private bool IsLargeTarget(AttackableUnit target)
        {
            if (target is Champion) return true;
            if (target is LaneMinion lane)
                return lane.MinionSpawnType == MinionSpawnType.MINION_TYPE_CANNON || lane.MinionSpawnType == MinionSpawnType.MINION_TYPE_SUPER;
            // UnitTag now has independent flags; use the pinned package's
            // classification instead of maintaining a second model inventory.
            var large = UnitTag.Minion_Lane_Siege | UnitTag.Minion_Lane_Super
                | UnitTag.Monster_Large | UnitTag.Monster_Epic;
            return (target.CharData.UnitTags & large) != UnitTag.None;
        }

        public void OnDeactivate(ObjAIBase owner, Spell spell)
        {
            ApiEventManager.RemoveAllListenersForOwner(this);
            _ranks.Clear();
        }
    }
}
