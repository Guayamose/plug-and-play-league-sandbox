// SPDX-License-Identifier: AGPL-3.0-only
// Riot 4.20.0.315 / DDragon 4.20.1. AoE displacement behavior and speed from
// Chronobreak 6dcac298 Spells/BusterShot.cs (AGPL v3). See adc-tristana.md.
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
    public class BusterShot : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, IsDamagingSpell = true };
        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            ApiEventManager.OnCanCast.AddListener(this, owner, (unit, candidate) => candidate != spell || TristanaRules.Ready(owner, spell, 3));
            ApiEventManager.OnSpellHit.AddListener(this, spell, Hit);
        }
        public void OnSpellPostCast(Spell spell)
        {
            if (TristanaRules.Ready(spell.CastInfo.Owner, spell, 3) && spell.CastInfo.Targets.Count > 0
                && TristanaRules.Enemy(spell.CastInfo.Owner, spell.CastInfo.Targets[0].Unit))
                spell.CreateSpellMissile(new MissileParameters { Type = MissileType.Target });
        }
        private void Hit(Spell spell, AttackableUnit target, SpellMissile missile, SpellSector sector)
        {
            if (missile == null || missile.IsToRemove()) return;
            missile.SetToRemove();
            var owner = spell.CastInfo.Owner;
            if (!TristanaRules.Enemy(owner, target)) return;
            var rank = spell.CastInfo.SpellLevel;
            // Capture the center before the primary target starts moving.
            var neighbors = GetUnitsInRange(target.Position, spell.SpellData.CastRadiusSecondary[0], true);
            foreach (var unit in neighbors)
                if (TristanaRules.Enemy(owner, unit))
                    AddBuff("BusterShot", TristanaRules.RDistance(rank) / 1500 + .05f, 1, spell, unit, owner);
            target.TakeDamage(owner, TristanaRules.RDamage(rank, owner.Stats.AbilityPower.Total),
                DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell) => ApiEventManager.RemoveAllListenersForOwner(this);
    }
}

