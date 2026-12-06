using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;
namespace Buffs
{
    // The carrier remains updated even after death. Position is the fixed shrine
    // location, not the carrier's location; two river shrines may coexist.
    public class Sru_CrabSpeedShrine : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; }=new BuffScriptMetaData
        { BuffType=BuffType.AURA,BuffAddType=BuffAddType.STACKS_AND_OVERLAPS,MaxStacks=254,IsHidden=true,PersistsThroughDeath=true };
        public StatsModifier StatsModifier { get; }=new StatsModifier();
        private Vector2 center;
        private TeamId team;
        private ObjAIBase source;
        private Spell origin;
        private Region vision;
        private Particle marker;
        private Particle enemyMarker;
        private float timer;
        public Vector2 ShrinePosition => center;
        public void OnActivate(AttackableUnit target,Buff buff,Spell spell)
        {
            source=buff.SourceUnit; origin=spell; team=target.Team;
            var monster=source as Monster;
            var position=monster==null?source.Position:new Vector2(monster.Camp.Position.X,monster.Camp.Position.Z);
            center=Vector2.DistanceSquared(position,new Vector2(4200,9800))<Vector2.DistanceSquared(position,new Vector2(10500,5000))
                ?new Vector2(4400,9600):new Vector2(10500,5170);
            // Riot5.6 fixes the prior1350 vision to525; preserve4.20's actual sight.
            vision=AddPosPerceptionBubble(center,1350,75,team);
            marker=AddParticle(source,null,"SRU_Crab_VisionRing_Green.troy",center,75,teamOnly:team);
            enemyMarker=AddParticle(source,null,"SRU_Crab_VisionRing_red.troy",center,75,
                teamOnly:team==TeamId.TEAM_BLUE?TeamId.TEAM_PURPLE:TeamId.TEAM_BLUE);
            Apply();
        }
        private void Apply()
        {
            foreach(var unit in GetUnitsInRangeOld(center,500,true))
                if(unit is Champion && unit.Team==team)
                {
                    var tracker=unit.GetBuffWithName("Sru_CrabCombatTracker")?.BuffScript as Sru_CrabCombatTracker;
                    if(tracker!=null&&tracker.IsOutOfCombat)
                        AddBuff("Sru_CrabSpeedBoost",2,1,origin,unit,source);
                }
        }
        public void OnUpdate(float diff) { timer+=diff; if(timer>=100) { timer%=100; Apply(); } }
        public void OnDeactivate(AttackableUnit target,Buff buff,Spell spell)
        { if(vision!=null) vision.SetToRemove(); if(marker!=null) RemoveParticle(marker); if(enemyMarker!=null) RemoveParticle(enemyMarker); }
    }
    public class Sru_CrabSpeedBoost : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; }=new BuffScriptMetaData
        { BuffType=BuffType.HASTE,BuffAddType=BuffAddType.RENEW_EXISTING };
        public StatsModifier StatsModifier { get; }=new StatsModifier();
        public void OnActivate(AttackableUnit target,Buff buff,Spell spell)
        { StatsModifier.MoveSpeed.PercentBonus=.3f; target.AddStatModifier(StatsModifier); }
    }
    public class Sru_CrabCombatTracker : IBuffGameScript
    {
        public BuffScriptMetaData BuffMetaData { get; }=new BuffScriptMetaData
        { BuffType=BuffType.INTERNAL,BuffAddType=BuffAddType.REPLACE_EXISTING,IsHidden=true,PersistsThroughDeath=true };
        public StatsModifier StatsModifier { get; }=new StatsModifier();
        private AttackableUnit owner;
        private float quietMilliseconds;
        // The 2014 announcement explicitly calls the boost out-of-combat.
        // Five seconds is a documented historical reconstruction, not an
        // extracted 4.20 server timer. Track both dealt and received damage.
        public bool IsOutOfCombat => quietMilliseconds>=5000;
        public void OnActivate(AttackableUnit target,Buff buff,Spell spell)
        {
            owner=target;
            ApiEventManager.OnTakeDamage.AddListener(this,target,Combat);
            ApiEventManager.OnDealDamage.AddListener(this,target,Combat);
        }
        private void Combat(DamageData damage)
        {
            if(damage.HealthDamage+damage.AbsorbedDamage<=0 || damage.Attacker==null
                || damage.Target==null || damage.Attacker.Team==damage.Target.Team) return;
            quietMilliseconds=0;
            owner.RemoveBuffsWithName("Sru_CrabSpeedBoost");
        }
        public void OnUpdate(float diff) { quietMilliseconds=System.Math.Min(5000,quietMilliseconds+diff); }
    }
}
