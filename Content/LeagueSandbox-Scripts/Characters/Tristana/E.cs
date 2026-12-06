// Riot 4.20.0.315 / DDragon 4.20.1. Detonating Shot, before Explosive Charge.
// Chronobreak 6dcac298 / Spells/DetonatingShot.cs (AGPL v3) behavior consulted;
// rewritten for ApiEventManager. Exact source differences: adc-tristana.md.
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
    public class DetonatingShot : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, IsDamagingSpell = true };
        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            ApiEventManager.OnSpellHit.AddListener(this, spell, Hit);
            ApiEventManager.OnCanCast.AddListener(this, owner, (unit, candidate) => candidate != spell || TristanaRules.Ready(owner, spell));
        }
        public void OnSpellPostCast(Spell spell)
        {
            if (TristanaRules.Ready(spell.CastInfo.Owner, spell) && spell.CastInfo.Targets.Count > 0
                && TristanaRules.Enemy(spell.CastInfo.Owner, spell.CastInfo.Targets[0].Unit))
                spell.CreateSpellMissile(new MissileParameters { Type = MissileType.Target });
        }
        private void Hit(Spell spell, AttackableUnit target, SpellMissile missile, SpellSector sector)
        {
            if (missile == null || missile.IsToRemove()) return;
            missile.SetToRemove();
            if (TristanaRules.Enemy(spell.CastInfo.Owner, target))
                AddBuff("ExplosiveShotDebuff", 5, 1, spell, target, spell.CastInfo.Owner);
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell) => ApiEventManager.RemoveAllListenersForOwner(this);
    }
}
