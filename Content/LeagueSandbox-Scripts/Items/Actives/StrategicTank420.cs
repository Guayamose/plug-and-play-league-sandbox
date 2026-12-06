using System;
using System.Numerics;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using GameServerCore.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace ItemSpells
{
    public class RanduinsOmen : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata
        { TriggersSpellCasts = true, CooldownIsAffectedByCDR = false };
        public void OnSpellPostCast(Spell spell)
        {
            var owner = spell.CastInfo.Owner;
            if (owner.IsDead) return;
            var duration = 2 + (owner.Stats.Armor.Total + owner.Stats.MagicResist.Total) / 200f;
            foreach (var target in GetUnitsInRange(owner.Position, 500, true))
                if (target is ObjAIBase && !(target is BaseTurret) && !target.IsDead && target.Team != owner.Team
                    && Vector2.DistanceSquared(owner.Position, target.Position) <= 500 * 500)
                    AddBuff("RanduinActiveSlow420", duration, 1, spell, target, owner);
            // The old client explicitly puts every Randuin inventory slot on cooldown.
            foreach (var entry in owner.Spells)
                if (entry.Key >= 6 && entry.Key < 12 && String.Equals(entry.Value.SpellName, spell.SpellName, StringComparison.OrdinalIgnoreCase))
                    entry.Value.SetCooldown(entry.Value.GetCooldown(), true);
        }
    }
}
