// Adapted from Chronobreak Converted SummonerBoost (AGPL-3.0).
// 4.20: 210s cooldown, removable CC/summoner debuffs and 65% relief for 3s.
using System;
using System.Linq;
using System.Numerics;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

namespace Spells
{
    public class SummonerBoost : ISpellScript
    {
        public SpellScriptMetadata ScriptMetadata { get; } = new SpellScriptMetadata
        { CooldownIsAffectedByCDR = false, TriggersSpellCasts = false, DoesntBreakShields = true, NotSingleTargetSpell = true };

        public void OnActivate(ObjAIBase owner, Spell spell) { spell.SpellData.DoesntBreakChannels = true; }

        public void OnSpellPreCast(ObjAIBase owner, Spell spell, AttackableUnit target, Vector2 start, Vector2 end)
        {
            foreach (var buff in owner.GetBuffs().ToArray())
            {
                if (buff.Elapsed()) continue;
                bool ignite = buff.Name == "SummonerDot";
                bool summonerDebuff = ignite || buff.Name == "SummonerExhaustDebuff"
                    || buff.Name == "SummonerExhaust" || buff.Name == "ExhaustSlow" || buff.Name == "ExhaustDebuff";
                if (!summonerDebuff && !Buffs.SummonerBoost.RemovableType(buff.BuffType)) continue;
                if (ignite && buff.GetStatsModifier()?.HealingReductionPercent > 0)
                {
                    // The converted source applies GrievousWound separately
                    // from SummonerDot, and Cleanse removes only the latter.
                    // Preserve that component of this base's combined buff.
                    float remaining = Math.Max(0, buff.Duration - buff.TimeElapsed);
                    if (remaining > 0)
                        AddBuff("SummonerBoostIgniteWound", remaining, 1, buff.OriginSpell, owner, buff.SourceUnit);
                }
                buff.DeactivateBuff();
                owner.RemoveBuff(buff);
            }
            owner.RefreshBuffStatusEffects();
            AddBuff("SummonerBoost", 3f, 1, spell, owner, owner);
            AddParticleTarget(owner, owner, "Summoner_Boost.troy", owner, 1f);
        }
    }
}
