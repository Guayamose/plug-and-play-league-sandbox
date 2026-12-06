// 4.20 Smite harvests. Numeric provenance and remaining historical uncertainty:
// tools/SmiteCampTests/SMITE_4_20.md. These are separate from red/blue kill buffs.
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using GameServerCore.Enums;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace JungleSmite420
{
    public static class Rewards
    {
        // A Monster instance is one spawn, shared by both teams and all casters.
        // Weak keys avoid retaining dead camps or state across game instances.
        private sealed class Harvested { }
        private static readonly ConditionalWeakTable<Monster, Harvested> Used = new ConditionalWeakTable<Monster, Harvested>();
        public static void Harvest(ObjAIBase owner, Spell spell, AttackableUnit target)
        {
            if (!(owner is Champion) || !(target is Monster monster) || monster.IsDead
                || monster.Team != TeamId.TEAM_NEUTRAL || Used.TryGetValue(monster, out _)) return;
            var name = monster.Model;
            if (name != "SRU_Krug" && name != "SRU_Razorbeak" && name != "SRU_Murkwolf"
                && name != "SRU_Gromp" && name != "SRU_Red" && name != "SRU_Blue") return;
            Used.Add(monster, new Harvested());
            switch (name)
            {
                case "SRU_Krug": AddBuff("KrugStoneFist420", 90, 1, spell, owner, owner); break;
                case "SRU_Razorbeak": AddBuff("RazorSharp420", 90, 1, spell, owner, owner); break;
                case "SRU_Gromp": AddBuff("Toadstool420", 90, 1, spell, owner, owner); break;
                case "SRU_Red": owner.Stats.CurrentHealth = Math.Min(owner.Stats.HealthPoints.Total, owner.Stats.CurrentHealth + .2f * owner.Stats.HealthPoints.Total); break;
                case "SRU_Blue": owner.Stats.CurrentMana = Math.Min(owner.Stats.ManaPoints.Total, owner.Stats.CurrentMana + .25f * owner.Stats.ManaPoints.Total); break;
                case "SRU_Murkwolf":
                    // The spirit belongs to the smiter, including an enemy-side camp.
                    var spirit = AddMinion(owner, "SRU_Spiritwolf", "RiftSpirit420", monster.Position,
                        owner.Team, ignoreCollision: true, targetable: true);
                    spirit.SetVisionRadius(450);
                    AddBuff("RiftSpirit420", 90, 1, spell, spirit, owner);
                    break;
            }
        }
    }
}
