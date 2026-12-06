// Adapted from Chronobreak Converted SummonerBoost (AGPL-3.0).
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;

namespace Buffs
{
    public class SummonerBoost : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffType = BuffType.COMBAT_ENCHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING };
        public StatsModifier StatsModifier => null;

        public static bool RemovableType(BuffType type)
        {
            switch (type)
            {
                case BuffType.BLIND: case BuffType.CHARM: case BuffType.FEAR: case BuffType.FLEE:
                case BuffType.DISARM: case BuffType.POLYMORPH: case BuffType.SILENCE: case BuffType.SLOW:
                case BuffType.SNARE: case BuffType.SLEEP: case BuffType.STUN: case BuffType.TAUNT:
                    return true;
                default: return false;
            }
        }

        public void OnActivate(AttackableUnit unit, Buff buff, Spell ownerSpell)
        { ApiEventManager.OnAllowAddBuff.AddListener(this, unit, Incoming); }

        private bool Incoming(AttackableUnit target, AttackableUnit source, Buff incoming)
        {
            if (source != null && source.Team != target.Team && RemovableType(incoming.BuffType))
                incoming.ResetTimeElapsed(incoming.Duration * .35f);
            return true;
        }

        public void OnDeactivate(AttackableUnit unit, Buff buff, Spell ownerSpell)
        { ApiEventManager.OnAllowAddBuff.RemoveListener(this); }
    }

    public class SummonerBoostIgniteWound : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; } = new BuffScriptMetaData
        { BuffType = BuffType.COMBAT_DEHANCER, BuffAddType = BuffAddType.REPLACE_EXISTING, IsHidden = true };
        public StatsModifier StatsModifier { get; } = new StatsModifier();
        public void OnActivate(AttackableUnit unit, Buff buff, Spell ownerSpell)
        { StatsModifier.HealingReductionPercent = .5f; unit.AddStatModifier(StatsModifier); }
    }
}
