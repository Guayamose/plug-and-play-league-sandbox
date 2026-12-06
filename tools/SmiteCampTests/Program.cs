using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using GameServerCore.Enums;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
if (args.Length < 3) { Console.Error.WriteLine("SmiteCampTests <config> <results> <port> [rewards|map|krug|gromp|raptor|wolf|death] [Amumu|Warwick|XinZhao]"); return 2; }
var checks = new Dictionary<string, object>(); var failures = new List<string>();
var errors = new SmiteCampErrorCounter();
_ = LeagueSandbox.GameServer.Logging.LoggerProvider.GetLogger();
foreach (var repo in log4net.LogManager.GetAllRepositories())
    if (repo is log4net.Repository.Hierarchy.Hierarchy hierarchy) { hierarchy.Root.AddAppender(errors); hierarchy.Configured = true; }
void Check(string key, bool ok, object observed) { checks[key] = new { passed = ok, observed }; if (!ok) failures.Add(key); Console.WriteLine($"SMITECAMP {key} {(ok ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed,new JsonSerializerOptions{IncludeFields=true})}"); }
bool Near(float a, float b, float tolerance = .05f) => Math.Abs(a - b) <= tolerance;
var scenario = args.Length > 3 ? args[3] : "rewards";
var model = args.Length > 4 ? args[4] : "XinZhao";
try
{
    var config = JsonNode.Parse(File.ReadAllText(args[0]), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip })!;
    var template = config["players"]![0]!.ToJsonString(); var roster = new JsonArray();
    foreach (var (id, champion, team) in new[] { (1, model, "BLUE"), (2, "Ashe", "PURPLE"), (3, "Janna", "BLUE") })
    {
        var player = JsonNode.Parse(template)!; player["playerId"] = id; player["name"] = "JungleItem" + id;
        player["champion"] = champion; player["team"] = team; player["runes"] = new JsonObject(); player["talents"] = new JsonObject();
        player["summoner1"] = "SummonerSmite"; player["summoner2"] = "SummonerFlash";
        roster.Add(player);
    }
    config["players"] = roster; config["gameInfo"]!["MINION_SPAWNS_ENABLED"] = false;
    var launcher = new GameServerLauncher(ushort.Parse(args[2]), config.ToJsonString(), 420); var game = launcher.game; game.Start();
    // These are active simulated players. Disconnected clients receive the
    // ordinary fountain AFK protection, which would invalidate combat fixtures.
    foreach (var player in game.PlayerManager.GetPlayers()) player.IsDisconnected = false;
    game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled = false;
    var champions = game.PlayerManager.GetPlayers().Select(p => p.Champion).ToArray();
    var owner = champions[0]; var enemy = champions[1]; var ally = champions[2];
    void Set(Stat stat, float value) { stat.BaseValue = value; stat.BaseBonus = 0; stat.FlatBonus = 0; stat.PercentBonus = 0; stat.PercentBaseBonus = 0; }
    void Fixture(ObjAIBase unit)
    {
        unit.PauseAI(true); unit.SetTargetUnit(null, true); unit.UpdateMoveOrder(OrderType.Hold, false);
        Set(unit.Stats.HealthPoints, 10000); Set(unit.Stats.ManaPoints, 10000); Set(unit.Stats.HealthRegeneration, 0); Set(unit.Stats.ManaRegeneration, 0);
        Set(unit.Stats.Armor, 0); Set(unit.Stats.MagicResist, 0); Set(unit.Stats.AttackDamage, 100); Set(unit.Stats.AbilityPower, 0); Set(unit.Stats.CriticalChance, 0);
        Set(unit.Stats.ArmorPenetration, 0); Set(unit.Stats.CooldownReduction, 0); Set(unit.Stats.AttackSpeedMultiplier, 1); Set(unit.Stats.Tenacity, 0);
        unit.Stats.CurrentHealth = 10000; unit.Stats.CurrentMana = 10000;
        foreach (var s in unit.Spells.Where(kv => kv.Key < 4).Select(kv => kv.Value)) s.SetLevel(0);
    }
    foreach (var c in champions) { Fixture(c); c.Stats.Gold = 30000; }
    void Advance(float ms) { var until = game.GameTime + ms; while (game.GameTime < until) game.Update(Math.Min(25, until - game.GameTime)); }
    void Hold(ObjAIBase unit) { unit.SetSpellToCast(null, Vector2.Zero); unit.SetTargetUnit(null, true); unit.UpdateMoveOrder(OrderType.Hold, false); unit.CancelAutoAttack(true, true); }
    void Field() { owner.TeleportTo(new Vector2(7000, 7000)); enemy.TeleportTo(new Vector2(7200, 7000)); ally.TeleportTo(new Vector2(7100, 7100)); Advance(100); }
    bool Buy(int id, Champion? purchaser = null)
    {
        var who = purchaser ?? owner; Hold(who); who.TeleportTo(game.Map.MapScript.GetFountainPosition(who.Team));
        return who.Shop.HandleItemBuyRequest(id);
    }
    bool Sell(int id)
    {
        Hold(owner); owner.TeleportTo(game.Map.MapScript.GetFountainPosition(owner.Team));
        var item = owner.Inventory.GetAllItems().First(i => i.ItemData.ItemId == id);
        return owner.Shop.HandleItemSellRequest(owner.Inventory.GetItemSlot(item));
    }
    void Attack(ObjAIBase attacker, AttackableUnit victim)
    {
        Hold(attacker); var hits = 0; var listener = new object();
        ApiEventManager.OnHitUnit.AddListener(listener, attacker, (DamageData hit) => { if (hit.Target == victim) hits++; }, true);
        attacker.SetTargetUnit(victim, true); attacker.UpdateMoveOrder(OrderType.AttackTo, false);
        for (var i = 0; i < 500 && hits == 0; i++) game.Update(10);
        Hold(attacker); ApiEventManager.RemoveAllListenersForOwner(listener);
        // Death rewards/events are processed on the victim's next update.
        // This is especially visible when the ranged attacker updates last.
        Advance(50);
        Check("real_attack_" + checks.Count, hits == 1, hits);
    }
    byte campNumber = 90;
    Monster Monster(string monsterModel = "SRU_Gromp")
    {
        var at = owner.Position + new Vector2(100, 0);
        var camp = ApiMapFunctionManager.CreateJungleCamp(new Vector3(at.X, 0, at.Y), campNumber++, TeamId.TEAM_NEUTRAL, "Camp", 999999);
        var monster = ApiMapFunctionManager.CreateJungleMonster("JungleItemFixture" + campNumber, monsterModel, at, Vector3.UnitX, camp);
        game.ObjectManager.AddObject(monster); Fixture(monster); monster.SetPosition(at); Advance(100); return monster;
    }

    Field();
    bool Active(AttackableUnit unit, string name) => unit.GetBuffWithName(name) is Buff b && !b.Elapsed();
    void Smite(Champion caster, AttackableUnit target)
    {
        Hold(caster); caster.TeleportTo(target.Position + new Vector2(-100,0));
        var spell = caster.Spells[4]; spell.SetCooldown(0,true);
        Check("real_smite_"+checks.Count, caster.CanCast(spell) && spell.Cast(target.Position,target.Position,target), new { target = target.Model, caster = caster.Model });
        Advance(50);
    }
    void Kill(AttackableUnit victim, ObjAIBase killer) { victim.TakeDamage(killer,1000000,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false); Advance(100); }
    Minion Ward(Champion caster, Vector2 position)
    {
        var w=ApiFunctionManager.AddMinion(caster,"SightWard","SmiteWard",position,caster.Team,ignoreCollision:true,isWard:true);
        w.SetVisionRadius(1100); w.SetStatus(StatusFlags.Stealthed,true); return w;
    }
    if(scenario=="rewards")
    {
        foreach(var (modelName,buffName) in new[]{("SRU_Krug","KrugStoneFist420"),("SRU_Razorbeak","RazorSharp420"),("SRU_Gromp","Toadstool420")})
        {
            var m=Monster(modelName); var hp=m.Stats.CurrentHealth; Smite(owner,m);
            var b=owner.GetBuffWithName(buffName);
            Check("nonlethal_harvest_"+modelName,!m.IsDead&&Near(hp-m.Stats.CurrentHealth,390)&&b!=null&&!b.Elapsed()&&Near(b.Duration,90),new{hp=m.Stats.CurrentHealth,buff=b?.Duration});
            b!.Update(1000); var elapsed=b.TimeElapsed; Smite(owner,m);
            Check("repeat_does_not_refresh_"+modelName,b.TimeElapsed>=elapsed&&ReferenceEquals(b,owner.GetBuffWithName(buffName)),b.TimeElapsed);
            Smite(enemy,m); Check("shared_spawn_not_two_rewards_"+modelName,!Active(enemy,buffName),enemy.GetBuffWithName(buffName)?.Duration??0);
            Kill(m,ally); Check("kill_does_not_steal_smite_reward_"+modelName,!Active(ally,buffName)&&Active(owner,buffName),ally.HasBuff(buffName));
            var m2=Monster(modelName); Smite(enemy,m2); Check("new_spawn_new_harvest_"+modelName,Active(enemy,buffName),m2.NetId);
            b.Update((b.Duration-b.TimeElapsed)*1000-1); Check("active_before_90_"+modelName,!b.Elapsed(),b.TimeElapsed);
            b.Update(2); Check("expires_at_90_"+modelName,b.Elapsed(),b.TimeElapsed);
            enemy.RemoveBuffsWithName(buffName); Advance(10);
        }
        foreach(var modelName in new[]{"SRU_KrugMini","SRU_RazorbeakMini","SRU_MurkwolfMini","SRU_BlueMini","SRU_RedMini"})
        {
            var m=Monster(modelName); var s=owner.Spells[4]; s.SetCooldown(0,true); var hp=m.Stats.CurrentHealth;
            Check("small_monster_rejected_"+modelName,!s.Cast(m.Position,m.Position,m)&&Near(hp,m.Stats.CurrentHealth)&&Near(s.CurrentCooldown,0),m.Model);
        }
        foreach(var modelName in new[]{"SRU_Red","SRU_Blue"})
        {
            var m=Monster(modelName); owner.Stats.CurrentHealth=1000; owner.Stats.CurrentMana=1000;
            Smite(owner,m);
            Check("primary_sustain_"+modelName,Near(owner.Stats.CurrentHealth,modelName=="SRU_Red"?3000:1000)&&Near(owner.Stats.CurrentMana,modelName=="SRU_Blue"?3500:1000),new{hp=owner.Stats.CurrentHealth,mana=owner.Stats.CurrentMana});
            Check("nonlethal_no_kill_buff_"+modelName,!Active(owner,modelName=="SRU_Red"?"BlessingoftheLizardElder":"CrestoftheAncientGolem"),m.IsDead);
            var hp=owner.Stats.CurrentHealth; var mana=owner.Stats.CurrentMana; Smite(owner,m);
            Check("sustain_once_per_spawn_"+modelName,Near(hp,owner.Stats.CurrentHealth)&&Near(mana,owner.Stats.CurrentMana),new{hp=owner.Stats.CurrentHealth,mana=owner.Stats.CurrentMana});
            Kill(m,ally); Check("ordinary_kill_reward_separate_"+modelName,Active(ally,modelName=="SRU_Red"?"BlessingoftheLizardElder":"CrestoftheAncientGolem"),ally.GetBuffs().Count);
            owner.Stats.CurrentHealth=9999; owner.Stats.CurrentMana=9999; m=Monster(modelName); m.Stats.CurrentHealth=100; Smite(owner,m);
            Check("lethal_harvest_and_resource_cap_"+modelName,m.IsDead&&owner.Stats.CurrentHealth<=10000&&owner.Stats.CurrentMana<=10000,new{m.IsDead,owner.Stats.CurrentHealth,owner.Stats.CurrentMana});
            owner.RemoveBuffsWithName("BlessingoftheLizardElder"); owner.RemoveBuffsWithName("CrestoftheAncientGolem"); Advance(10);
        }
        Check("smite_single_charge_90_seconds",owner.Spells[4].SpellData.MaxAmmo==1&&Near(owner.Spells[4].SpellData.Cooldown[1],90)&&owner.Spells[4].CurrentCooldown>89,new{owner.Spells[4].SpellData.MaxAmmo,owner.Spells[4].CurrentAmmo,owner.Spells[4].CurrentCooldown});
        var repeat=Monster("SRU_Gromp"); var repeatHp=repeat.Stats.CurrentHealth;
        Check("live_cooldown_rejects_second_smite",!owner.Spells[4].Cast(repeat.Position,repeat.Position,repeat)&&Near(repeatHp,repeat.Stats.CurrentHealth),owner.Spells[4].CurrentCooldown);
    }
    else if(scenario=="map")
    {
        var type=game.Map.MapScript.GetType().Assembly.GetType("MapScripts.Map11.NeutralMinionSpawn",true)!;
        var camps=((System.Collections.IDictionary)type.GetField("MonsterCamps")!.GetValue(null)!).Keys.Cast<GameServerLib.GameObjects.MonsterCamp>().ToArray();
        foreach(var (index,modelName,buffName) in new[]{(5,"SRU_Krug","KrugStoneFist420"),(3,"SRU_Razorbeak","RazorSharp420"),(13,"SRU_Gromp","Toadstool420")})
        {
            var camp=camps.Single(c=>c.CampIndex==index); type.GetMethod("SpawnCamp")!.Invoke(null,new object[]{camp});
            foreach(var monster in camp.Monsters) Fixture(monster);
            var m=camp.Monsters.Single(c=>c.Model==modelName); Smite(owner,m);
            Check("map_spawn_real_cast_"+modelName,Active(owner,buffName)&&!m.IsDead,new{camp.CampIndex,m.NetId});
            foreach(var monster in camp.Monsters.ToArray()) Kill(monster,ally);
            Check("map_camp_death_real_"+modelName,!camp.IsAlive&&camp.Monsters.Count==0,camp.Monsters.Count);
            owner.RemoveBuffsWithName(buffName); camp.RespawnTimer=10; Advance(100);
            m=camp.Monsters.Single(c=>c.Model==modelName); foreach(var monster in camp.Monsters) Fixture(monster);
            Smite(enemy,m); Check("map_scheduler_respawn_new_harvest_"+modelName,Active(enemy,buffName),new{camp.CampIndex,m.NetId});
            owner.RemoveBuffsWithName(buffName); enemy.RemoveBuffsWithName(buffName); Advance(10);
        }
    }
    else if(scenario=="krug")
    {
        var m=Monster("SRU_Krug"); Smite(owner,m);
        var victim=Monster("SRU_RedMini");
        for(var i=1;i<=11;i++)
        {
            victim.RemoveBuffsWithName("Stun"); Advance(10); Attack(owner,victim);
            Check("heavy_hands_hit_"+i,Active(victim,"Stun")== (i==1||i==5||i==9),new{hit=i,stun=Active(victim,"Stun"),duration=victim.GetBuffWithName("Stun")?.Duration});
        }
        var tower=game.ObjectManager.GetObjects().Values.OfType<BaseTurret>().First(t=>t.Team!=owner.Team);
        tower.PauseAI(true); tower.SetTargetUnit(null,true); Set(tower.Stats.Armor,0); Set(tower.Stats.HealthPoints,10000); tower.Stats.CurrentHealth=10000;
        tower.SetStatus(StatusFlags.Invulnerable,false); tower.SetStatus(StatusFlags.Targetable,true); tower.SetIsTargetableToTeam(owner.Team,true);
        owner.Stats.Level=18; owner.TeleportTo(tower.Position+new Vector2(100,0));
        var health=tower.Stats.CurrentHealth; Attack(owner,tower);
        Check("tower_consumes_heavy_hands",!Active(owner,"KrugStoneFist420"),tower.Stats.CurrentHealth);
        Check("tower_bonus_true320_at18",Near(health-tower.Stats.CurrentHealth,420),health-tower.Stats.CurrentHealth);
        health=tower.Stats.CurrentHealth; Attack(owner,tower); Check("tower_second_attack_no_bonus",Near(health-tower.Stats.CurrentHealth,100),health-tower.Stats.CurrentHealth);
    }
    else if(scenario=="gromp")
    {
        var m=Monster(); Smite(owner,m);
        foreach(var level in new byte[]{1,18})
        {
            owner.Stats.Level=level; enemy.RemoveBuffsWithName("ToadstoolPoison420"); Set(enemy.Stats.MagicResist,0); Advance(10);
            enemy.TeleportTo(owner.Position+new Vector2(100,0)); Attack(enemy,owner);
            var poison=enemy.GetBuffWithName("ToadstoolPoison420"); var hp=enemy.Stats.CurrentHealth;
            Check("attack_poisons_"+level,poison!=null&&!poison.Elapsed(),poison?.Duration??0);
            poison!.Update(3000-poison.TimeElapsed*1000); Check("primary_poison_total_"+level,Near(hp-enemy.Stats.CurrentHealth,level==1?12:114),hp-enemy.Stats.CurrentHealth);
        }
        enemy.RemoveBuffsWithName("ToadstoolPoison420"); Advance(10); owner.TakeDamage(enemy,10,DamageType.DAMAGE_TYPE_MAGICAL,DamageSource.DAMAGE_SOURCE_SPELL,false);
        Check("spell_damage_does_not_poison",!Active(enemy,"ToadstoolPoison420"),enemy.HasBuff("ToadstoolPoison420"));
        owner.Stats.Level=1; enemy.TeleportTo(owner.Position+new Vector2(100,0)); Attack(enemy,owner); var p=enemy.GetBuffWithName("ToadstoolPoison420")!;
        var before=enemy.Stats.CurrentHealth; p.Update(450); Attack(enemy,owner); p.Update(3000-p.TimeElapsed*1000);
        Check("refresh_does_not_stack_or_starve_ticks",enemy.Stats.CurrentHealth<before&&!Active(enemy,"ToadstoolPoison420"),before-enemy.Stats.CurrentHealth);
        var buff=owner.GetBuffWithName("Toadstool420")!; buff.Update(90000); enemy.RemoveBuffsWithName("ToadstoolPoison420"); Advance(10); Attack(enemy,owner);
        Check("expired_toadstool_listener_removed",!Active(enemy,"ToadstoolPoison420"),owner.HasBuff("Toadstool420"));
    }
    else if(scenario=="raptor")
    {
        Smite(owner,Monster("SRU_Razorbeak")); Advance(100);
        Check("enemy_champion_vision_no_oracle",Active(owner,"RazorSharp420")&&!Active(owner,"RazorSharpSight420"),game.ObjectManager.TeamHasVisionOn(enemy.Team,owner));
        var friendly=Ward(ally,owner.Position+new Vector2(100,0)); Advance(100);
        Check("friendly_ward_no_oracle",Active(owner,"RazorSharp420")&&!Active(owner,"RazorSharpSight420"),friendly.NetId);
        var ward=Ward(enemy,owner.Position+new Vector2(100,0)); ward.SetVisionRadius(0); Advance(100);
        Check("disabled_enemy_ward_no_oracle",Active(owner,"RazorSharp420")&&!Active(owner,"RazorSharpSight420"),ward.VisionRadius);
        ward.SetVisionRadius(1100); Advance(100);
        Check("enemy_ward_spends_one_charge",!Active(owner,"RazorSharp420")&&Active(owner,"RazorSharpSight420"),ward.NetId);
        Check("oracle_reveals_stealthed_ward",game.ObjectManager.TeamHasVisionOn(owner.Team,ward),ward.Status.ToString());
        var sight=owner.GetBuffWithName("RazorSharpSight420")!; sight.Update(10000); Advance(100);
        Check("oracle_expires_and_no_retrigger",!Active(owner,"RazorSharpSight420")&&!game.ObjectManager.TeamHasVisionOn(owner.Team,ward),game.ObjectManager.TeamHasVisionOn(owner.Team,ward));
        ward.SetToRemove(); friendly.SetToRemove(); Advance(100);
        Smite(owner,Monster("SRU_Razorbeak")); var ready=owner.GetBuffWithName("RazorSharp420")!; ready.Update(90000); Ward(enemy,owner.Position); Advance(100);
        Check("unspent_charge_expires_90",!Active(owner,"RazorSharp420")&&!Active(owner,"RazorSharpSight420"),ready.TimeElapsed);
    }
    else if(scenario=="raptorrange")
    {
        enemy.TeleportTo(new Vector2(10000,10000)); ally.TeleportTo(new Vector2(10000,10000)); Smite(owner,Monster("SRU_Razorbeak"));
        var ward=Ward(enemy,owner.Position+new Vector2(1300,0)); Advance(100);
        Check("outside_old_1250_no_activation",Active(owner,"RazorSharp420")&&!Active(owner,"RazorSharpSight420"),Vector2.Distance(ward.Position,owner.Position));
        ward.TeleportTo(owner.Position+new Vector2(1200,0)); Advance(100);
        Check("historical_1250_not_modern_ward_sight",!Active(owner,"RazorSharp420")&&Active(owner,"RazorSharpSight420")&&!game.ObjectManager.UnitHasVisionOn(ward,owner,false),new{distance=Vector2.Distance(ward.Position,owner.Position),ward.VisionRadius});
        owner.TeleportTo(ward.Position+new Vector2(-500,0)); Advance(100);
        Check("mobile_true_sight_follows_owner",game.ObjectManager.TeamHasVisionOn(owner.Team,ward),owner.Position);
    }
    else if(scenario=="champion")
    {
        var s=owner.Spells[4]; s.SetCooldown(0,true); var hp=enemy.Stats.CurrentHealth;
        Check("base_cannot_smite_champion",!s.Cast(enemy.Position,enemy.Position,enemy)&&Near(hp,enemy.Stats.CurrentHealth)&&Near(s.CurrentCooldown,0),s.CurrentCooldown);
        Check("buy_stalkers_blade",Buy(3706),owner.Inventory.HasItemWithID(3706)); Field();
        foreach(var level in new byte[]{1,18})
        {
            owner.Stats.Level=level; enemy.Stats.CurrentHealth=10000; Smite(owner,enemy);
            Check("chilling_true_damage_"+level,Near(10000-enemy.Stats.CurrentHealth,level==1?28:164),10000-enemy.Stats.CurrentHealth);
            var slow=enemy.GetBuffWithName("Jungle420ChillingSmite"); Check("chilling_50_percent_2_seconds_"+level,slow!=null&&Near(slow.Duration,2)&&Near(slow.GetStatsModifier().MoveSpeed.PercentBonus,-.5f),slow?.Duration??0);
            Check("champion_cast_has_no_camp_harvest_"+level,!Active(owner,"KrugStoneFist420")&&!Active(owner,"Toadstool420")&&!Active(owner,"RazorSharp420"),owner.GetBuffs().Count);
            Check("champion_cast_still_90_seconds_"+level,s.CurrentCooldown>89&&s.SpellData.MaxAmmo==1,s.CurrentCooldown);
        }
    }
    else if(scenario=="wolf")
    {
        enemy.TeleportTo(new Vector2(10000,10000)); ally.TeleportTo(new Vector2(10000,10000));
        var m=Monster("SRU_Murkwolf"); Smite(owner,m);
        Minion Spirit()=>game.ObjectManager.GetObjects().Values.OfType<Minion>().Last(w=>w.Model=="SRU_Spiritwolf");
        var spirit=Spirit(); Check("spirit_owned_by_smiter_and_data_sight",spirit.Owner==owner&&spirit.Team==owner.Team&&Near(spirit.VisionRadius,450),new{spirit.Team,spirit.VisionRadius,spirit.Position});
        var ward=Ward(enemy,spirit.Position+new Vector2(100,0));
        Check("spirit_is_ordinary_not_true_sight",!game.ObjectManager.UnitHasVisionOn(spirit,ward,false),ward.Status.ToString());
        owner.TeleportTo(new Vector2(4000,4000)); enemy.TeleportTo(spirit.Position+new Vector2(200,0)); Advance(100);
        Check("spirit_reveals_enemy_to_team",game.ObjectManager.TeamHasVisionOn(owner.Team,enemy),new{enemy=enemy.Position,spirit=spirit.Position});
        var origin=spirit.Position; enemy.TeleportTo(enemy.Position+new Vector2(1000,0)); Advance(2000);
        Check("spirit_chases_and_retains_reveal",Vector2.Distance(origin,spirit.Position)>100&&game.ObjectManager.TeamHasVisionOn(owner.Team,enemy),new{origin,spirit=spirit.Position,enemy=enemy.Position});
        Advance(8100); Check("chase_consumes_spirit_and_reveal",spirit.IsToRemove()&&!game.ObjectManager.TeamHasVisionOn(owner.Team,enemy),spirit.IsToRemove());
        Field(); enemy.TeleportTo(new Vector2(10000,10000)); Smite(owner,Monster("SRU_Murkwolf")); spirit=Spirit(); var buff=spirit.GetBuffWithName("RiftSpirit420")!;
        buff.Update(89900); Check("idle_spirit_before90",!spirit.IsToRemove(),buff.TimeElapsed); buff.Update(200); Check("idle_spirit_expires90",spirit.IsToRemove(),buff.TimeElapsed);
        Field(); enemy.TeleportTo(new Vector2(10000,10000)); Smite(owner,Monster("SRU_Murkwolf")); spirit=Spirit(); Kill(spirit,enemy); Check("spirit_kill_cleans_vision",spirit.IsDead&&spirit.IsToRemove(),spirit.IsDead);
    }
    else if(scenario=="death")
    {
        foreach(var modelName in new[]{"SRU_Krug","SRU_Razorbeak","SRU_Gromp"}) Smite(owner,Monster(modelName));
        var names=new[]{"KrugStoneFist420","RazorSharp420","Toadstool420"};
        Kill(owner,enemy);
        foreach(var name in names) Check("historic_buff_persists_death_"+name,Active(owner,name),owner.GetBuffWithName(name)?.TimeElapsed??-1);
        Check("death_does_not_transfer_camp_rewards",names.All(n=>!Active(enemy,n)),names.Select(n=>enemy.HasBuff(n)).ToArray());
        foreach(var name in names) owner.GetBuffWithName(name)!.Update(90000);
        owner.Respawn(); Field(); Attack(enemy,owner); Check("death_expiry_no_zombie_poison",!Active(enemy,"ToadstoolPoison420"),owner.IsDead);
    }
    else throw new ArgumentException("Unknown scenario "+scenario);
}
catch(Exception e) { failures.Add("exception"); checks["exception"]=new{passed=false,observed=e.ToString()}; }
Check("no_script_errors",errors.Messages.Count==0,errors.Messages);
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
var engineSha256=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(typeof(Game).Assembly.Location))).ToLowerInvariant();
File.WriteAllText(args[1],JsonSerializer.Serialize(new{scenario,engineSha256,passed_all=failures.Count==0,failures,checks},new JsonSerializerOptions{WriteIndented=true,IncludeFields=true}));
return failures.Count==0?0:1;
sealed class SmiteCampErrorCounter:log4net.Appender.AppenderSkeleton
{
    public List<string> Messages { get; }=new();
    protected override void Append(log4net.Core.LoggingEvent log) { if(log.Level>=log4net.Core.Level.Error) Messages.Add(log.RenderedMessage+" "+log.GetExceptionString()); }
}



