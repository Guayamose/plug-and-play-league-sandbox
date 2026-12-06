using System.Collections;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.Scripting.CSharp;
using LeagueSandbox.GameServer.API;
using GameServerLib.GameObjects.AttackableUnits;

internal static class JungleBuffProbe
{
    public static void Run(Game game, Action<string,bool,object> check)
    {
        var blue=game.PlayerManager.GetPlayers().First(p=>p.Team==TeamId.TEAM_BLUE).Champion;
        var purple=game.PlayerManager.GetPlayers().First(p=>p.Team==TeamId.TEAM_PURPLE).Champion;
        game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled=false;
        var neutral=game.Map.MapScript.GetType().Assembly.GetType("MapScripts.Map11.NeutralMinionSpawn",true)!;
        var camps=((IDictionary)neutral.GetField("MonsterCamps")!.GetValue(null)!).Keys.Cast<MonsterCamp>().ToArray();
        Monster Spawn(int index,string model)
        {
            var camp=camps.Single(c=>c.CampIndex==index);
            neutral.GetMethod("SpawnCamp")!.Invoke(null,new object[]{camp});
            return camp.Monsters.Single(m=>m.Model==model);
        }
        void Kill(Monster monster,Champion killer) { monster.TakeDamage(killer,1000000,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false); game.Update(100); }
        bool Near(float a,float b)=>Math.Abs(a-b)<.02f;
        var blueMonster=Spawn(1,"SRU_Blue");
        check("blue_camp_attaches_reward_listener",blueMonster.HasBuff("CrestoftheAncientGolem"),blueMonster.CharScript.GetType().Name);
        var baseCdr=blue.Stats.CooldownReduction.Total; var baseRegen=blue.Stats.ManaRegeneration.Total;
        Kill(blueMonster,blue);
        var buff=blue.GetBuffWithName("CrestoftheAncientGolem");
        check("blue_actual_camp_kill_grants_120_seconds",buff!=null&&!buff.Elapsed()&&Near(buff.Duration,120),new{duration=buff?.Duration,blueMonster.IsDead});
        if(buff==null) throw new Exception("Blue camp reward missing");
        check("blue_grants_ten_percent_cdr",Near(blue.Stats.CooldownReduction.Total-baseCdr,.1f),blue.Stats.CooldownReduction.Total-baseCdr);
        check("blue_mana_regen_not_tenfold",Near(blue.Stats.ManaRegeneration.Total-baseRegen,5+blue.Stats.ManaPoints.Total*.005f),new{bonus=blue.Stats.ManaRegeneration.Total-baseRegen,maxMana=blue.Stats.ManaPoints.Total});
        var spell=new Spell(game,blue,"EzrealMysticShot",0); spell.SetLevel(1);
        check("blue_reduces_actual_ability_cooldown",Near(spell.GetCooldown(),spell.SpellData.Cooldown[1]*(1-blue.Stats.EffectiveCooldownReduction)),spell.GetCooldown());
        buff.Update((buff.Duration-buff.TimeElapsed)*1000-1);
        check("blue_present_before_120_seconds",!buff.Elapsed(),buff.TimeElapsed);
        buff.Update(1);
        check("blue_expires_and_removes_cdr_regen",buff.Elapsed()&&Near(blue.Stats.CooldownReduction.Total,baseCdr)&&Near(blue.Stats.ManaRegeneration.Total,baseRegen),new{buff.TimeElapsed,cdr=blue.Stats.CooldownReduction.Total,regen=blue.Stats.ManaRegeneration.Total});
        blueMonster=Spawn(1,"SRU_Blue"); Kill(blueMonster,blue);
        blueMonster=Spawn(1,"SRU_Blue"); Kill(blueMonster,blue);
        check("blue_reacquisition_refreshes_without_stacking_cdr",Near(blue.Stats.CooldownReduction.Total-baseCdr,.1f),blue.Stats.CooldownReduction.Total-baseCdr);
        var affinity=CSharpScriptEngine.CreateObjectStatic<ITalentScript>("Talents","Talent_4332")!; affinity.OnActivate(purple,1);
        blue.TakeDamage(purple,1000000,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false); game.Update(100);
        var transferred=purple.GetBuffWithName("CrestoftheAncientGolem");
        check("blue_pvp_transfer_uses_receiver_affinity_once",blue.IsDead&&transferred!=null&&!transferred.Elapsed()&&Near(transferred.Duration,144),new{blue.IsDead,duration=transferred?.Duration});
        check("blue_transfer_removes_dead_owners_stats",Near(blue.Stats.CooldownReduction.Total,baseCdr)&&Near(purple.Stats.CooldownReduction.Total,.1f),new{oldCdr=blue.Stats.CooldownReduction.Total,newCdr=purple.Stats.CooldownReduction.Total});
        blue.Respawn(); var redMonster=Spawn(4,"SRU_Red"); var baseHealthRegen=blue.Stats.HealthRegeneration.Total;
        check("red_camp_attaches_reward_listener",redMonster.HasBuff("BlessingoftheLizardElder"),redMonster.CharScript.GetType().Name);
        Kill(redMonster,blue); game.Update(1); var red=blue.GetBuffWithName("BlessingoftheLizardElder");
        check("red_actual_camp_kill_grants_120_seconds",red!=null&&!red.Elapsed()&&Near(red.Duration,120),new{duration=red?.Duration,redMonster.IsDead});
        var redGrantedRegen=red?.GetStatsModifier().HealthRegeneration.FlatBonus??0;
        var redBaseAfterKill=blue.Stats.HealthRegeneration.Total-redGrantedRegen;
        check("red_one_percent_max_health_per_five_seconds",Near(redGrantedRegen,blue.Stats.HealthPoints.Total*.002f),new{bonus=redGrantedRegen,maxHealth=blue.Stats.HealthPoints.Total});
        if(red==null) throw new Exception("Red camp reward missing");
        red.Update((red.Duration-red.TimeElapsed)*1000-1); check("red_present_before_120_seconds",!red.Elapsed(),red.TimeElapsed);
        red.Update(1); check("red_expires_and_removes_regen",red.Elapsed()&&Near(blue.Stats.HealthRegeneration.Total,redBaseAfterKill),new{red.TimeElapsed,regen=blue.Stats.HealthRegeneration.Total});
        redMonster=Spawn(4,"SRU_Red"); Kill(redMonster,blue); game.Update(1); red=blue.GetBuffWithName("BlessingoftheLizardElder");
        redBaseAfterKill=blue.Stats.HealthRegeneration.Total-(red?.GetStatsModifier().HealthRegeneration.FlatBonus??0);
        ApiEventManager.OnPreDealDamage.Publish(blue,new DamageData{Attacker=blue,Target=purple,Damage=100,IsAutoAttack=true,DamageSource=DamageSource.DAMAGE_SOURCE_ATTACK,DamageType=DamageType.DAMAGE_TYPE_PHYSICAL});
        purple.TakeDamage(blue,0,DamageType.DAMAGE_TYPE_PHYSICAL,DamageSource.DAMAGE_SOURCE_ATTACK,false);
        check("red_does_not_proc_before_impact",!purple.HasBuff("Burning")&&!purple.HasBuff("CrestOfCindersSlow420"),new{burn=purple.HasBuff("Burning"),slow=purple.HasBuff("CrestOfCindersSlow420")});
        purple.RemoveBuffsWithName("Burning"); purple.RemoveBuffsWithName("Slow"); purple.RemoveBuffsWithName("CrestOfCindersSlow420");
        game.Update(1);
        var savedLevel=blue.Stats.Level;
        purple.Stats.Tenacity.FlatBonus=.35f;
        foreach(var level in new byte[]{1,18})
        {
            blue.Stats.Level=level; purple.Stats.CurrentHealth=purple.Stats.HealthPoints.Total;
            purple.TakeDamage(blue,1,DamageType.DAMAGE_TYPE_PHYSICAL,DamageSource.DAMAGE_SOURCE_ATTACK,false);
            var cinderSlow=purple.GetBuffWithName("CrestOfCindersSlow420"); var expectedSlow=(level==1?.05f:.1f)*(blue.IsMelee?1:.5f);
            check("red_slow_magnitude_and_tenacity_level_"+level,cinderSlow!=null&&Near(-cinderSlow.GetStatsModifier().MoveSpeed.PercentBonus,expectedSlow)&&Near(cinderSlow.Duration,1.95f),new{level,blue.IsMelee,slow=-cinderSlow?.GetStatsModifier().MoveSpeed.PercentBonus,duration=cinderSlow?.Duration});
            var burning=purple.GetBuffWithName("Burning"); var beforeBurn=purple.Stats.CurrentHealth; burning?.Update(3000);
            check("red_burn_primary_endpoint_level_"+level,burning!=null&&Near(beforeBurn-purple.Stats.CurrentHealth,2+3*level),new{level,damage=beforeBurn-purple.Stats.CurrentHealth});
            purple.RemoveBuffsWithName("Burning"); purple.RemoveBuffsWithName("Slow"); purple.RemoveBuffsWithName("CrestOfCindersSlow420");
            game.Update(1);
        }
        blue.Stats.Level=1; purple.Stats.CurrentHealth=purple.Stats.HealthPoints.Total;
        purple.TakeDamage(blue,1,DamageType.DAMAGE_TYPE_PHYSICAL,DamageSource.DAMAGE_SOURCE_ATTACK,false);
        var refreshedBurn=purple.GetBuffWithName("Burning"); float refreshDamage=0;
        var refreshBefore=purple.Stats.CurrentHealth; refreshedBurn.Update(500); refreshDamage+=refreshBefore-purple.Stats.CurrentHealth;
        purple.TakeDamage(blue,1,DamageType.DAMAGE_TYPE_PHYSICAL,DamageSource.DAMAGE_SOURCE_ATTACK,false);
        refreshBefore=purple.Stats.CurrentHealth; refreshedBurn.Update(500); refreshDamage+=refreshBefore-purple.Stats.CurrentHealth;
        var tickAtOneSecond=refreshDamage;
        refreshBefore=purple.Stats.CurrentHealth; refreshedBurn.Update(2500); refreshDamage+=refreshBefore-purple.Stats.CurrentHealth;
        check("red_refresh_preserves_tick_schedule",Near(tickAtOneSecond,5f/3)&&Near(refreshDamage,5),new{tickAtOneSecond,total=refreshDamage});
        purple.RemoveBuffsWithName("Burning"); purple.RemoveBuffsWithName("CrestOfCindersSlow420"); game.Update(1);
        blue.Stats.Level=savedLevel;
        purple.Stats.Tenacity.FlatBonus=0;
        blue.TakeDamage(purple,1000000,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false); game.Update(100);
        var redTransferred=purple.GetBuffWithName("BlessingoftheLizardElder");
        check("red_pvp_transfer_uses_receiver_affinity_once",blue.IsDead&&redTransferred!=null&&!redTransferred.Elapsed()&&Near(redTransferred.Duration,144),new{blue.IsDead,duration=redTransferred?.Duration});
        check("red_transfer_removes_dead_owners_regen",Near(blue.Stats.HealthRegeneration.Total,redBaseAfterKill),new{current=blue.Stats.HealthRegeneration.Total,baseAfterLevelUp=redBaseAfterKill});
        if(redTransferred==null) throw new Exception("Red transfer missing");
        var purpleBaseRegen=purple.Stats.HealthRegeneration.Total-purple.Stats.HealthPoints.Total*.002f;
        redTransferred.Update((redTransferred.Duration-redTransferred.TimeElapsed)*1000);
        check("red_affinity_buff_expires_at_144_seconds",redTransferred.Elapsed()&&Near(purple.Stats.HealthRegeneration.Total,purpleBaseRegen),new{redTransferred.TimeElapsed,purple.Stats.HealthRegeneration.Total});
    }
}

