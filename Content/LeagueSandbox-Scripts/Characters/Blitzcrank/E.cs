// Adapted from Jorge/Chronobreak PowerFist; real OnHitUnit replaces donor's commented callbacks.
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Spells
{
    public class PowerFist : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true };
        public void OnSpellPostCast(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            if (owner.IsDead || spell.CastInfo.SpellLevel == 0) return;
            spell.SetCooldown(0);
            AddBuff("PowerFist", 10f, 1, spell, owner, owner);
        }
    }
    // PowerFist's real attack remains the engine's normal basic attack. Its
    // damage and CC are attached once through the consumed PowerFist buff.
    public class PowerFistAttack : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata();
    }
}
