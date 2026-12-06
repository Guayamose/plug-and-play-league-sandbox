using System;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace ItemSpells
{
    public class ZhonyasHourglass : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, CooldownIsAffectedByCDR = false };
        public void OnSpellPostCast(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            if (owner.IsDead) return;
            foreach (var other in owner.Spells.Values)
                if (other != spell && other.SpellName == spell.SpellName) other.SetCooldown(90, true);
            AddBuff("StasisUtility420", 2.5f, 1, spell, owner, owner);
        }
    }
    public class IronStylus : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata { TriggersSpellCasts = true, CooldownIsAffectedByCDR = false };
        public void OnSpellPostCast(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            if (owner.IsDead) return;
            foreach (var other in owner.Spells.Values)
                if (other != spell && other.SpellName == spell.SpellName) other.SetCooldown(60, true);
            foreach (var ally in GetChampionsInRange(owner.Position, 600, true))
                if (ally.Team == owner.Team) AddBuff("LocketShieldUtility420", 5, 1, spell, ally, owner);
        }
    }
}



