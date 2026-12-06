// Original server adaptation. FrostShot values from local SpellData / Riot DDragon 4.20.1.
// Donor Jorge 74f9720 toggle design reviewed; no extra damage from donor retained. See adc-ashe.md.
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.Scripting.CSharp;

namespace Spells
{
    public class FrostShot : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true };
        public void OnActivate(ObjAIBase owner, Spell spell) => ApiEventManager.OnCanCast.AddListener(this, owner,
            (unit, requested) => requested != spell || AsheRules.ReadyCaster(spell, 5), false);
        public void OnDeactivate(ObjAIBase owner, Spell spell) => ApiEventManager.RemoveAllListenersForOwner(this);
        public void OnSpellCast(Spell spell)
        {
            if (AsheRules.ReadyCaster(spell, 5)) spell.SetSpellToggle(!spell.Toggle);
        }
    }
    public class FrostArrow : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata();
    }
}
