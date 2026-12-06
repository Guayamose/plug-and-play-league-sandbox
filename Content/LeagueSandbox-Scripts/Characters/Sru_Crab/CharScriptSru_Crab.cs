using System.Linq;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using MapScripts.Map11;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace CharScripts
{
    public class CharScriptSru_Crab : ICharScript
    {
        private ObjAIBase owner;
        private bool shellBroken;
        private StatsModifier shell;
        public void OnActivate(ObjAIBase unit, Spell spell=null)
        {
            owner=unit;
            foreach(var team in new[]{TeamId.TEAM_BLUE,TeamId.TEAM_PURPLE})
                foreach(var champion in GetAllPlayersFromTeam(team))
                    if(!champion.HasBuff("Sru_CrabCombatTracker"))
                        AddBuff("Sru_CrabCombatTracker",0,1,null,champion,champion,true);
            ApiEventManager.OnDeath.AddListener(this,unit,Death,true);
            ApiEventManager.OnAllowAddBuff.AddListener(this,unit,IncomingBuff);
            ApiEventManager.OnPreTakeDamage.AddListener(this,unit,IncomingDamage);
            ApiEventManager.OnUnitCrowdControlled.AddListener(this,unit,NativeCrowdControl);
        }
        private static bool HardDisable(BuffType type)
        {
            // 5.14 explicitly fixes charm/taunt/fear/flee weakening. Do not
            // import that later expansion into the 4.20 reconstruction.
            return type==BuffType.STUN || type==BuffType.SNARE || type==BuffType.KNOCKUP
                || type==BuffType.KNOCKBACK || type==BuffType.SUPPRESSION || type==BuffType.POLYMORPH;
        }
        private static bool TenacityAffected(BuffType type)
        {
            return type==BuffType.STUN || type==BuffType.SNARE || type==BuffType.SLOW
                || type==BuffType.SILENCE || type==BuffType.POLYMORPH || type==BuffType.TAUNT
                || type==BuffType.FEAR || type==BuffType.CHARM || type==BuffType.BLIND
                || type==BuffType.FLEE || type==BuffType.DISARM;
        }
        private bool IncomingBuff(AttackableUnit target,AttackableUnit source,Buff buff)
        {
            if(buff.Duration>0)
            {
                if(TenacityAffected(buff.BuffType)) buff.ResetTimeElapsed(buff.Duration*2);
                if(HardDisable(buff.BuffType)) BreakShell();
            }
            return true;
        }
        private void BreakShell()
        {
            if(shellBroken) return;
            shellBroken=true;
            shell=new StatsModifier(); shell.Armor.FlatBonus=-50; shell.MagicResist.FlatBonus=-50;
            owner.AddStatModifier(shell);
        }
        private void NativeCrowdControl(AttackableUnit unit)
        {
            if(unit.IsAirborne || unit.Status.HasFlag(StatusFlags.Stunned) || unit.Status.HasFlag(StatusFlags.Rooted)
                || unit.Status.HasFlag(StatusFlags.Suppressed)
                || (unit.MovementParameters!=null&&unit.MovementParameters.SetStatus.HasFlag(StatusFlags.CanMove)))
                BreakShell();
        }
        private void IncomingDamage(DamageData damage)
        {
            var hardNative=owner.IsAirborne || owner.Status.HasFlag(StatusFlags.Stunned)
                || owner.Status.HasFlag(StatusFlags.Rooted) || owner.Status.HasFlag(StatusFlags.Netted)
                || owner.Status.HasFlag(StatusFlags.Suppressed)
                || (owner.MovementParameters!=null&&owner.MovementParameters.SetStatus.HasFlag(StatusFlags.CanMove));
            var hardBuff=owner.GetBuffs().Any(b=>!b.Elapsed()&&HardDisable(b.BuffType));
            if((hardNative||hardBuff)&&!shellBroken)
            {
                // Native knockup/knockback normally breaks the shell in its CC
                // callback. Also settle a direct native root before this hit's
                // mitigation; only this monster's first shell break recomputes.
                BreakShell();
                damage.PostMitigationDamage=owner.Stats.GetPostMitigationDamage(damage.Damage,damage.DamageType,damage.Attacker);
            }
            // Leona Q applies its stun from OnHitUnit after the engine prepared
            // the enclosing attack's DamageData. Resolve that attack against
            // the now-broken shell as well. This neutral owns no item defenses.
            if(shellBroken&&(hardNative||hardBuff)&&damage.DamageType!=DamageType.DAMAGE_TYPE_TRUE)
                damage.PostMitigationDamage=owner.Stats.GetPostMitigationDamage(damage.Damage,damage.DamageType,damage.Attacker);
            var impaired=hardNative || hardBuff
                || owner.GetBuffs().Any(b=>!b.Elapsed()&&b.BuffType==BuffType.SLOW);
            if(impaired) damage.PostMitigationDamage*=1.25f;
        }
        private void Death(DeathData death)
        {
            var killer=ObjectiveRewards.GetKillerChampion(death.Killer);
            if(killer!=null) AddBuff("Sru_CrabSpeedShrine",75,1,owner.Spells[2],killer,owner);
            ApiEventManager.RemoveAllListenersForOwner(this);
        }
    }
}
