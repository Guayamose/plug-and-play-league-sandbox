// Adapted from Chronobreak Converted SummonerClairvoyance (AGPL-3.0).
// Radius/cooldown: local 4.20 SpellData; duration: Riot 4.20.1 description.
using System.Numerics;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace Spells
{
    public class SummonerClairvoyance : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata
        { CooldownIsAffectedByCDR = false, TriggersSpellCasts = false, NotSingleTargetSpell = true };

        public void OnActivate(ObjAIBase owner, Spell spell)
        {
            // Clairvoyance does not interrupt an existing recall/channel.
            spell.SpellData.DoesntBreakChannels = true;
        }

        public void OnSpellPreCast(ObjAIBase owner, Spell spell, AttackableUnit target, Vector2 start, Vector2 end)
        {
            // A free-standing Region survives its caster's death and exposes
            // ordinary sight, never true sight, to that team for five seconds.
            AddPosPerceptionBubble(start, spell.SpellData.CastRadius[spell.CastInfo.SpellLevel], 5f, owner.Team, false);
            AddParticle(owner, null, "ClairvoyanceEyeLong_green.troy", start, 5f);
        }
    }
}
