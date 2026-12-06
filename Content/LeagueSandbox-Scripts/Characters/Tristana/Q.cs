// Data: Riot 4.20.0.315 / DDragon 4.20.1. New event-contract implementation.
// Donor discrepancies and provenance: docs/champions/adc-tristana.md.
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Spells
{
    public class RapidFire : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true };
        public void OnActivate(ObjAIBase owner, Spell spell) => ApiEventManager.OnCanCast.AddListener(this, owner,
            (unit, candidate) => candidate != spell || TristanaRules.Ready(owner, spell));
        public void OnSpellPostCast(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            if (TristanaRules.Ready(owner, spell)) AddBuff("RapidFire", 5, 1, spell, owner, owner);
        }
        public void OnDeactivate(ObjAIBase owner, Spell spell) => ApiEventManager.RemoveAllListenersForOwner(this);
    }
}
