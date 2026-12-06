using System.Collections;
using System.Numerics;
using GameServerCore.Enums;
using GameServerCore.Packets.PacketDefinitions.Requests;
using GameServerLib.GameObjects;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.Packets.PacketHandlers;

internal static class ScuttleProbe
{
    public static void RunCrossKit(Game game,Action<string,bool,object> check)
    {
        var players=game.PlayerManager.GetPlayers().ToArray();
        var leona=players.Single(p=>p.Champion.Model=="Leona").Champion;
        var janna=players.Single(p=>p.Champion.Model=="Janna").Champion;
        var handler=new HandleMove(game); var casts=new HandleCastSpell(game);
        void Advance(float ms) { while(ms>0) { var step=Math.Min(ms,10); game.Update(step); ms-=step; } }
        bool Until(Func<bool> done,float limit) { while(!done()&&limit>0) { Advance(10); limit-=10; } return done(); }
        int User(Champion c)=>players.Single(p=>p.Champion==c).ClientId;
        void Park(Champion actor) { actor.SetTargetUnit(null); actor.UpdateMoveOrder(OrderType.Stop); actor.CancelAutoAttack(true,true); var pos=game.Map.MapScript.GetFountainPosition(actor.Team); actor.TeleportTo(pos.X,pos.Y); }
        bool Cast(Champion actor,byte slot,Vector2 point,AttackableUnit? target=null)=>casts.HandlePacket(User(actor),new CastSpellRequest(slot,slot is 4 or 5,false,point,point,target?.NetId??0));
        foreach(var player in players) { player.IsDisconnected=false; player.Champion.PauseAI(true); Park(player.Champion); }
        foreach(var actor in new[]{leona,janna}) { actor.Spells[0].SetLevel(1); actor.Stats.AttackDamage.BaseValue=50; actor.Stats.CriticalChance.BaseValue=0; actor.Stats.AbilityPower.BaseValue=0; }
        var neutral=game.Map.MapScript.GetType().Assembly.GetType("MapScripts.Map11.NeutralMinionSpawn",true)!;
        var camps=((IDictionary)neutral.GetField("MonsterCamps")!.GetValue(null)!).Keys.Cast<MonsterCamp>().ToArray();
        Monster Spawn(int index)
        {
            var camp=camps.Single(c=>c.CampIndex==index);
            neutral.GetMethod("SpawnCamp")!.Invoke(null,new object[]{camp});
            camp.RespawnTimer=(float)neutral.GetMethod("GetRespawnTimer")!.Invoke(null,new object[]{camp})!;
            return camp.Monsters.Single();
        }
        var crab=Spawn(15);
        leona.TeleportTo(crab.Position.X+150,crab.Position.Y); Advance(100);
        var aaDamage=0f;
        LeagueSandbox.GameServer.API.ApiEventManager.OnTakeDamage.AddListener(players,crab,data=>{if(data.IsAutoAttack&&data.Attacker==leona) aaDamage=data.HealthDamage;},false);
        check("legal_leona_q_cast",Cast(leona,0,leona.Position),leona.Stats.CurrentMana);
        Advance(50);
        var mid=game.Map.NavigationGrid.MiddleOfMap;
        var ordered=handler.HandlePacket(User(leona),new MovementRequest(OrderType.AttackTo,crab.Position,crab.NetId,0,false,new List<Vector2>{(leona.Position-mid)/2,(crab.Position-mid)/2}));
        check("actual_leona_q_stuns_scuttle",ordered&&Until(()=>crab.HasBuff("LeonaDaybreakStun"),1500),new{aaDamage,stun=crab.GetBuffWithName("LeonaDaybreakStun")?.Duration});
        check("leona_q_cc_doubles_to_2_5_seconds",Math.Abs((crab.GetBuffWithName("LeonaDaybreakStun")?.Duration??0)-2.5f)<.001f,crab.GetBuffWithName("LeonaDaybreakStun")?.Duration??0);
        check("q_enclosing_attack_uses_broken_shell_immediately",Math.Abs(aaDamage-50/1.1f*1.25f)<.01f,new{aaDamage,crab.Stats.Armor.Total});
        leona.SetTargetUnit(null); leona.UpdateMoveOrder(OrderType.Stop); leona.CancelAutoAttack(true,true);
        var hp=crab.Stats.CurrentHealth;
        check("legal_smite_on_stunned_scuttle",Cast(leona,4,crab.Position,crab),leona.Spells[4].State);
        check("stunned_scuttle_smite_390_to_487_5",Math.Abs(hp-crab.Stats.CurrentHealth-487.5f)<.01f,new{hp,now=crab.Stats.CurrentHealth});
        Park(leona);
        var north=Spawn(16);
        janna.TeleportTo(north.Position.X+300,north.Position.Y); Advance(100);
        check("legal_janna_q_charge",Cast(janna,0,north.Position),janna.Spells[0].State); Advance(20);
        check("legal_janna_q_release",Cast(janna,0,north.Position),janna.Spells[0].State);
        check("actual_janna_q_applies_native_airborne",Until(()=>north.IsAirborne,1500),new{north.IsAirborne,north.AirborneHeight});
        check("native_airborne_breaks_shell_before_next_hit",Math.Abs(north.Stats.Armor.Total-10)<.01f&&Math.Abs(north.Stats.MagicResist.Total-10)<.01f,new{armor=north.Stats.Armor.Total,mr=north.Stats.MagicResist.Total});
        var physical=north.TakeDamage(janna,100,DamageType.DAMAGE_TYPE_PHYSICAL,DamageSource.DAMAGE_SOURCE_SPELL,false);
        check("native_airborne_amplifies_physical",Math.Abs(physical.HealthDamage-100/1.1f*1.25f)<.01f,physical.HealthDamage);
        hp=north.Stats.CurrentHealth;
        check("legal_smite_on_airborne_scuttle",Cast(janna,4,north.Position,north),janna.Spells[4].State);
        check("airborne_scuttle_smite_390_to_487_5",Math.Abs(hp-north.Stats.CurrentHealth-487.5f)<.01f,new{hp,now=north.Stats.CurrentHealth});
        Advance(650);
        check("native_airborne_remains_tenacity_exempt",!north.IsAirborne,new{north.IsAirborne,north.AirborneHeight});
    }
    public static void Run(Game game,Action<string,bool,object> check)
    {
        var players=game.PlayerManager.GetPlayers().ToArray();
        var a=players[0].Champion; var ally=players[1].Champion; var enemy=players[2].Champion;
        var handler=new HandleMove(game);
        void Advance(float ms) { while(ms>0) { var step=Math.Min(ms,25); game.Update(step); ms-=step; } }
        void Park(Champion actor) { actor.SetTargetUnit(null); actor.UpdateMoveOrder(OrderType.Stop); actor.CancelAutoAttack(true,true); var pos=game.Map.MapScript.GetFountainPosition(actor.Team); actor.TeleportTo(pos.X,pos.Y); }
        foreach(var player in players) { player.IsDisconnected=false; player.Champion.PauseAI(true); Park(player.Champion); }
        var neutral=game.Map.MapScript.GetType().Assembly.GetType("MapScripts.Map11.NeutralMinionSpawn",true)!;
        var camps=((IDictionary)neutral.GetField("MonsterCamps")!.GetValue(null)!).Keys.Cast<MonsterCamp>().ToArray();
        var camp=camps.Single(c=>c.CampIndex==15);
        neutral.GetMethod("SpawnCamp")!.Invoke(null,new object[]{camp});
        camp.RespawnTimer=(float)neutral.GetMethod("GetRespawnTimer")!.Invoke(null,new object[]{camp})!; // Normal OnUpdate does this immediately after SpawnCamp.
        var crab=camp.Monsters.Single(); var start=crab.Position;
        check("actual_camp_binds_crab_ai_and_char",crab.AIScript.GetType().Name=="RiverCrabAI420"&&crab.CharScript.GetType().Name=="CharScriptSru_Crab",new{ai=crab.AIScript.GetType().Name,character=crab.CharScript.GetType().Name});
        Advance(6000);
        check("crab_wanders_without_attackers",Vector2.Distance(crab.Position,start)>200,new{start,crab.Position});
        var before=crab.Position;
        a.Stats.HealthPoints.BaseValue=10000; a.Stats.CurrentHealth=10000;
        a.Stats.AttackDamage.BaseValue=50;
        a.TeleportTo(before.X-300,before.Y); Advance(100);
        var middle=game.Map.NavigationGrid.MiddleOfMap;
        var accepted=handler.HandlePacket(players[0].ClientId,new MovementRequest(OrderType.AttackTo,crab.Position,crab.NetId,0,false,new List<Vector2>{(a.Position-middle)/2,(crab.Position-middle)/2}));
        var health=crab.Stats.CurrentHealth; var actorHealth=a.Stats.CurrentHealth;
        var limit=game.GameTime+2500;
        while(crab.Stats.CurrentHealth>=health&&game.GameTime<limit) Advance(25);
        check("crab_takes_actual_legal_attack",accepted&&crab.Stats.CurrentHealth<health,new{health,now=crab.Stats.CurrentHealth});
        a.SetTargetUnit(null); a.UpdateMoveOrder(OrderType.Stop); a.CancelAutoAttack(true,true);
        var distanceBefore=Vector2.Distance(crab.Position,a.Position); var fleeStart=crab.Position;
        Advance(1500);
        check("crab_flees_real_attacker",Vector2.Distance(crab.Position,a.Position)>distanceBefore+100,new{fleeStart,crab.Position,distanceBefore,distanceNow=Vector2.Distance(crab.Position,a.Position)});
        check("crab_does_not_retaliate",Math.Abs(a.Stats.CurrentHealth-actorHealth)<.1f&&crab.TargetUnit==null&&!crab.CanAttack(),new{actorHealth,now=a.Stats.CurrentHealth,target=crab.TargetUnit?.NetId});
        var clamp=crab.AIScript.GetType().GetMethod("ClampToRiver")!;
        var samples=new List<Vector2>(); var bounded=true;
        for(var i=0;i<80;i++) { Advance(250); samples.Add(crab.Position); var within=(Vector2)clamp.Invoke(crab.AIScript,new object[]{crab.Position})!; bounded&=Vector2.Distance(within,crab.Position)<110; }
        check("flee_and_wander_stay_in_historical_river",bounded,new{maxX=samples.Max(v=>v.X),minX=samples.Min(v=>v.X),maxY=samples.Max(v=>v.Y),minY=samples.Min(v=>v.Y)});
        crab.TeleportTo(11850,4050); a.TeleportTo(11550,4100); Advance(25);
        crab.TakeDamage(a,1,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false);
        for(var i=0;i<20&&crab.MovementParameters==null;i++) Advance(25);
        check("historical_corner_uses_collision_crossing_escape",crab.MovementParameters!=null
            &&!crab.MovementParameters.SetStatus.HasFlag(StatusFlags.CanMove),new{crab.Position,destination=crab.Waypoints.LastOrDefault(),speed=crab.MovementParameters?.PathSpeedOverride});
        var ownDashHit=crab.TakeDamage(a,100,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false);
        check("own_escape_does_not_count_as_hostile_cc",Math.Abs(ownDashHit.HealthDamage-100)<.01f&&Math.Abs(crab.Stats.Armor.Total-60)<.01f,new{ownDashHit.HealthDamage,armor=crab.Stats.Armor.Total});
        Advance(7000);
        // Controlled CC boundaries use the engine's real buff/damage pipeline.
        var oldArmor=crab.Stats.Armor.Total; var oldMr=crab.Stats.MagicResist.Total;
        var stun=LeagueSandbox.GameServer.API.ApiFunctionManager.AddBuff("Stun",.5f,1,a.Spells[0],crab,a);
        check("scuttle_doubles_stun_duration",stun!=null&&Math.Abs(stun.Duration-1)<.001f,stun?.Duration??0);
        check("first_hard_cc_breaks_fifty_resistances",Math.Abs(crab.Stats.Armor.Total-oldArmor+50)<.001f&&Math.Abs(crab.Stats.MagicResist.Total-oldMr+50)<.001f,new{oldArmor,oldMr,armor=crab.Stats.Armor.Total,mr=crab.Stats.MagicResist.Total});
        var physical=crab.TakeDamage(a,100,DamageType.DAMAGE_TYPE_PHYSICAL,DamageSource.DAMAGE_SOURCE_SPELL,false);
        var trueHit=crab.TakeDamage(a,100,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false);
        check("immobilized_scuttle_amplifies_physical_and_true",Math.Abs(physical.HealthDamage-10000/(100+crab.Stats.Armor.Total)*1.25f)<.01f&&Math.Abs(trueHit.HealthDamage-125)<.01f,new{physical=physical.HealthDamage,trueDamage=trueHit.HealthDamage});
        Advance(1100);
        var recovered=crab.TakeDamage(a,100,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false);
        check("damage_amplification_ends_with_cc",Math.Abs(recovered.HealthDamage-100)<.01f,recovered.HealthDamage);
        var secondStun=LeagueSandbox.GameServer.API.ApiFunctionManager.AddBuff("Stun",.25f,1,a.Spells[0],crab,a);
        check("shell_break_does_not_stack_on_repeated_cc",Math.Abs(crab.Stats.Armor.Total-oldArmor+50)<.001f&&Math.Abs(crab.Stats.MagicResist.Total-oldMr+50)<.001f,new{armor=crab.Stats.Armor.Total,mr=crab.Stats.MagicResist.Total});
        Advance(600);
        Park(a); Advance(100);
        var shrine=new Vector2(10500,5170);
        a.TeleportTo(crab.Position.X+250,crab.Position.Y); Advance(100);
        crab.TakeDamage(a,100000,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false); Advance(25);
        check("real_crab_death_grants_75s_shrine",crab.IsDead&&a.GetBuffWithName("Sru_CrabSpeedShrine")?.Duration==75,new{crab.IsDead,duration=a.GetBuffWithName("Sru_CrabSpeedShrine")?.Duration});
        var baseMs=a.Stats.MoveSpeed.Total;
        a.TeleportTo(shrine.X,shrine.Y); ally.TeleportTo(shrine.X+100,shrine.Y); enemy.TeleportTo(shrine.X+150,shrine.Y); Advance(200);
        check("capturing_damage_blocks_immediate_speed",!a.HasBuff("Sru_CrabSpeedBoost")&&ally.HasBuff("Sru_CrabSpeedBoost"),new{capturer=a.HasBuff("Sru_CrabSpeedBoost"),ally=ally.HasBuff("Sru_CrabSpeedBoost")});
        Advance(5100);
        check("shrine_allied_speed_30percent_2seconds",a.HasBuff("Sru_CrabSpeedBoost")&&ally.HasBuff("Sru_CrabSpeedBoost")&&!enemy.HasBuff("Sru_CrabSpeedBoost")&&Math.Abs(a.GetBuffWithName("Sru_CrabSpeedBoost")!.GetStatsModifier().MoveSpeed.PercentBonus-.3f)<.001f&&a.GetBuffWithName("Sru_CrabSpeedBoost")!.Duration==2,new{baseMs,now=a.Stats.MoveSpeed.Total,allied=ally.HasBuff("Sru_CrabSpeedBoost"),enemy=enemy.HasBuff("Sru_CrabSpeedBoost")});
        a.TakeDamage(enemy,1,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false); Advance(200);
        check("combat_revokes_speed_and_prevents_immediate_regrant",!a.HasBuff("Sru_CrabSpeedBoost"),a.HasBuff("Sru_CrabSpeedBoost"));
        Advance(5100);
        check("quiet_champion_reacquires_speed",a.HasBuff("Sru_CrabSpeedBoost"),a.HasBuff("Sru_CrabSpeedBoost"));
        var region=game.ObjectManager.GetObjects().Values.OfType<Region>().Single(r=>r.Team==a.Team&&r.Lifetime==75&&Vector2.Distance(r.Position,shrine)<1);
        check("historical_1350_vision_region",region.VisionRadius==1350&&!region.RevealsStealth,new{region.VisionRadius,region.Lifetime,region.Team});
        // A champion inside the historical1350 circle but outside a champion's
        // own1100 sight remains visible after all allied champions leave.
        var sightPoint=shrine+new Vector2(0,800);
        enemy.TeleportTo(sightPoint.X,sightPoint.Y); foreach(var player in players.Where(p=>p.Team==a.Team)) Park(player.Champion); Advance(100);
        check("shrine_grants_actual_team_vision",game.ObjectManager.TeamHasVisionOn(a.Team,enemy),new{enemy.Position,shrine});
        enemy.SetStatus(StatusFlags.Stealthed,true); Advance(100);
        check("shrine_is_sight_not_true_sight",!game.ObjectManager.TeamHasVisionOn(a.Team,enemy),game.ObjectManager.TeamHasVisionOn(a.Team,enemy));
        enemy.SetStatus(StatusFlags.Stealthed,false); Advance(100);
        Advance(2100);
        check("speed_expires_two_seconds_after_exit",!a.HasBuff("Sru_CrabSpeedBoost")&&!ally.HasBuff("Sru_CrabSpeedBoost"),new{a=a.HasBuff("Sru_CrabSpeedBoost"),ally=ally.HasBuff("Sru_CrabSpeedBoost")});
        // Death of the capturing champion must not remove the team's shrine.
        a.TakeDamage(enemy,1000000,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false); Advance(100);
        check("capturer_death_preserves_shrine",a.IsDead&&!region.IsToRemove()&&game.ObjectManager.TeamHasVisionOn(a.Team,enemy),new{a.IsDead,removed=region.IsToRemove()});
        var remaining=(75-region.GetTimeAlive())*1000;
        Advance(Math.Max(0,remaining-100)); check("shrine_present_before_75s",!region.IsToRemove(),region.GetTimeAlive());
        Advance(200); check("shrine_expires_at_75s",region.IsToRemove()&&!game.ObjectManager.TeamHasVisionOn(a.Team,enemy),new{elapsed=region.GetTimeAlive(),removed=region.IsToRemove(),vision=game.ObjectManager.TeamHasVisionOn(a.Team,enemy)});
        check("crab_not_respawned_when_shrine_expires",camp.Monsters.Count==0,new{count=camp.Monsters.Count,camp.RespawnTimer});
        Advance(105100);
        check("crab_respawns_after_180s",camp.Monsters.Count==1&&!camp.Monsters[0].IsDead,new{count=camp.Monsters.Count,camp.RespawnTimer});
    }
}


