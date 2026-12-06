using static LeagueSandbox.GameServer.API.ApiFunctionManager;
using LeagueSandbox.GameServer.Scripting.CSharp;
using System.Numerics;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;

namespace ItemSpells
{
    public class YoumusBlade : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; private set; } = new SpellScriptMetadata()
        {
            // TODO
        };

        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            // Riot4.20 item reference:45seconds; override only this spell's cloned data.
            for (var rank = 0; rank < spell.SpellData.Cooldown.Length; rank++)
                spell.SpellData.Cooldown[rank] = 45f;
        }

        public void OnSpellPreCast(ObjAIBase owner, Spell spell, AttackableUnit target, Vector2 start, Vector2 end)
        {
            AddBuff("YoumuusGhostblade", 6.0f, 1, spell, owner, owner);
        }
    }
}
