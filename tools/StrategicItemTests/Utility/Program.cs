using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using GameServerCore.Enums;
using GameServerCore.Packets.PacketDefinitions.Requests;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Packets.PacketHandlers;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
if (args.Length < 4) { Console.Error.WriteLine("UtilityTests <config> <result> <port> <zhonya|locket>"); return 2; }
var checks = new Dictionary<string, object>(); var failures = new List<string>(); var errors = new Errors();
_ = LeagueSandbox.GameServer.Logging.LoggerProvider.GetLogger();
foreach (var repo in log4net.LogManager.GetAllRepositories()) if (repo is log4net.Repository.Hierarchy.Hierarchy h) { h.Root.AddAppender(errors); h.Configured = true; }
void Check(string key, bool passed, object observed) { checks[key] = new { passed, observed }; if (!passed) failures.Add(key); Console.WriteLine($"UTILITY {key} {(passed ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed)}"); }
bool Near(float a, float b, float e=.1f) => Math.Abs(a-b) <= e;
string Hash(string p) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p))).ToLowerInvariant();
var reference = JsonNode.Parse(File.ReadAllText("tools/StrategicItemTests/Utility/sources/riot-items-4.20.1-selected.json"))!;
var expectedItemStats = JsonNode.Parse(reference["data"]!.ToJsonString());
var sourceFiles = Directory.GetFiles("tools/StrategicItemTests/Utility/sources").OrderBy(p=>p).Select(p=>new{file=Path.GetFileName(p),sha256=Hash(p)}).ToArray();
var scenario = args[3];
try {
 var config = JsonNode.Parse(File.ReadAllText(args[0]))!;
 var template = config["players"]![0]!.ToJsonString(); var roster = new JsonArray();
 for (int i=0; i<5; i++) { var p = JsonNode.Parse(template)!; p["playerId"]=i+1; p["name"]="Utility"+i; p["champion"]=scenario=="zhonya"?"Annie":"Leona"; p["team"]=i<3?"BLUE":"PURPLE";p["runes"]=new JsonObject();p["talents"]=new JsonObject();roster.Add(p); }
 config["players"]=roster; config["gameInfo"]!["MINION_SPAWNS_ENABLED"]=false;
 var game = new GameServerLauncher(ushort.Parse(args[2]),config.ToJsonString(),420).game;
 game.Start(); game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled=false;
 var ps=game.PlayerManager.GetPlayers().Select(p=>p.Champion).ToArray();var owner=ps[0];var ally=ps[1];var twin=ps[2];var enemy=ps[3];
 var cast=new HandleCastSpell(game);var buy=new HandleBuyItem(game);var sell=new HandleSellItem(game);
 int Client(Champion c) => game.PlayerManager.GetClientInfoByChampion(c).ClientId;
 void Step(float ms) { while(ms>0) { float dt=Math.Min(25,ms);foreach(var p in ps)p.Stats.IsGeneratingGold=false;game.Update(dt);ms-=dt; } }
 void Set(Stat s,float v) { s.BaseValue=v;s.BaseBonus=0;s.FlatBonus=0;s.PercentBonus=0;s.PercentBaseBonus=0; }
 foreach(var p in ps) { p.PauseAI(true);p.Stats.HealthPerLevel=0;p.Stats.ManaPerLevel=0;p.Stats.ArmorPerLevel=0;p.Stats.MagicResistPerLevel=0;p.Stats.HealthRegenerationPerLevel=0;p.Stats.ManaRegenerationPerLevel=0;Set(p.Stats.HealthPoints,10000);Set(p.Stats.ManaPoints,10000);Set(p.Stats.Armor,0);Set(p.Stats.MagicResist,0);Set(p.Stats.HealthRegeneration,0);Set(p.Stats.ManaRegeneration,0);Set(p.Stats.AbilityPower,0);Set(p.Stats.CooldownReduction,0);p.Stats.CurrentHealth=10000;p.Stats.CurrentMana=10000;p.Stats.Gold=100000;p.Stats.Level=1; }
 void Hold(Champion p) { p.SetSpellToCast(null,Vector2.Zero);p.SetTargetUnit(null,true);p.UpdateMoveOrder(OrderType.Hold,false);p.CancelAutoAttack(true,true); }
 void Field() { foreach(var p in ps)Hold(p);owner.TeleportTo(new Vector2(7000,7000));ally.TeleportTo(new Vector2(7250,7000));twin.TeleportTo(new Vector2(7900,7000));enemy.TeleportTo(new Vector2(7250,7250));ps[4].TeleportTo(new Vector2(9500,9500));Step(50); }
 bool Buy(int id,Champion? c=null) { c??=owner;Hold(c);c.TeleportTo(game.Map.MapScript.GetFountainPosition(c.Team));return buy.HandlePacket(Client(c),new BuyItemRequest((uint)id)); }
 bool Sell(int id,Champion? c=null) { c??=owner;Hold(c);c.TeleportTo(game.Map.MapScript.GetFountainPosition(c.Team));var i=c.Inventory.GetAllItems().First(x=>x.ItemData.ItemId==id);return sell.HandlePacket(Client(c),new SellItemRequest(c.Inventory.GetItemSlot(i),true)); }
 byte Slot(int id,Champion? c=null) { c??=owner;var i=c.Inventory.GetAllItems().First(x=>x.ItemData.ItemId==id);return (byte)(6+c.Inventory.GetItemSlot(i)); }
 bool Cast(int id,Champion? c=null) { c??=owner;Hold(c);return cast.HandlePacket(Client(c),new CastSpellRequest(Slot(id,c),false,true,c.Position,c.Position,0)); }
 void Hit(Champion target,float damage,DamageType type=DamageType.DAMAGE_TYPE_TRUE) => target.TakeDamage(enemy,damage,type,DamageSource.DAMAGE_SOURCE_SPELL,false);
 if(scenario=="zhonya") {
  var gold=owner.Stats.Gold;Check("3157_shop_buy3300",Buy(3157)&&Near(gold-owner.Stats.Gold,3300),new{spent=gold-owner.Stats.Gold});
  Check("3157_stats120ap50armor",Near(owner.Stats.AbilityPower.Total,120)&&Near(owner.Stats.Armor.Total,50),new{ap=owner.Stats.AbilityPower.Total,armor=owner.Stats.Armor.Total});
  Check("3157_second_copy",Buy(3157),owner.Inventory.GetAllItems().Count);Check("3157_flat_stats_stack",Near(owner.Stats.AbilityPower.Total,240)&&Near(owner.Stats.Armor.Total,100),new{ap=owner.Stats.AbilityPower.Total,armor=owner.Stats.Armor.Total});
  Check("other_item_for_stasis_lock",Buy(3142),owner.Inventory.GetAllItems().Count);Field();
  var mana=owner.Stats.CurrentMana;Check("zhonya_real_handler_cast",Cast(3157),new{});Step(25);
  Check("zhonya_stasis_invulnerable_untargetable",owner.Status.HasFlag(StatusFlags.Stasis)&&owner.Status.HasFlag(StatusFlags.Invulnerable)&&!owner.GetIsTargetableToTeam(enemy.Team),owner.Status);
  Check("zhonya_no_mana",Near(owner.Stats.CurrentMana,mana),owner.Stats.CurrentMana);
  var hp=owner.Stats.CurrentHealth;Hit(owner,500);Hit(owner,500,DamageType.DAMAGE_TYPE_PHYSICAL);Hit(owner,500,DamageType.DAMAGE_TYPE_MAGICAL);
  Check("zhonya_real_damage_all_types_blocked",Near(owner.Stats.CurrentHealth,hp),new{before=hp,after=owner.Stats.CurrentHealth});
  Check("zhonya_move_attack_cast_predicates_locked",!owner.CanMove()&&!owner.CanAttack()&&!owner.CanCast(),owner.Status);
  owner.Spells[0].SetLevel(1);owner.Spells[0].SetCooldown(0,true);
  Check("zhonya_champion_spell_handler_rejected",!cast.HandlePacket(Client(owner),new CastSpellRequest(0,false,false,enemy.Position,enemy.Position,enemy.NetId)),owner.Spells[0].CurrentCooldown);
  Check("zhonya_summoner_handler_rejected",!cast.HandlePacket(Client(owner),new CastSpellRequest(5,false,false,owner.Position+new Vector2(300,0),owner.Position+new Vector2(300,0),0)),owner.Spells[5].CurrentCooldown);
  Check("zhonya_other_item_handler_rejected",!Cast(3142)&&Near(owner.Spells[Slot(3142)].CurrentCooldown,0),owner.Spells[Slot(3142)].CurrentCooldown);
  var pos=owner.Position;owner.SetWaypoints(new List<Vector2>{pos,pos+new Vector2(300,0)});Step(500);Check("zhonya_actual_move_stays_stationary",owner.Position==pos,new{before=pos,after=owner.Position});
  Check("zhonya_second_copy_recast_locked",!Cast(3157),owner.Spells[Slot(3157)].CurrentCooldown);
  Step(1900);Check("zhonya_still_present_before2500ms",owner.Status.HasFlag(StatusFlags.Stasis),owner.Status);Step(100);Hold(owner);
  Check("zhonya_expiry_restores_actions_targeting",!owner.Status.HasFlag(StatusFlags.Stasis)&&!owner.Status.HasFlag(StatusFlags.Invulnerable)&&owner.GetIsTargetableToTeam(enemy.Team)&&owner.CanMove()&&owner.CanAttack()&&owner.CanCast(),owner.Status);
  Hit(owner,100);Check("zhonya_real_damage_after_expiry",Near(owner.Stats.CurrentHealth,hp-100),owner.Stats.CurrentHealth);
  Check("zhonya90sec_cooldown_no_cdr",owner.Spells[Slot(3157)].CurrentCooldown>87&&owner.Spells[Slot(3157)].CurrentCooldown<88,owner.Spells[Slot(3157)].CurrentCooldown);
  Check("zhonya_duplicate_slot_cooldown_rejected",!cast.HandlePacket(Client(owner),new CastSpellRequest(7,false,true,owner.Position,owner.Position,0))&&owner.Spells[7].CurrentCooldown>87,owner.Spells[7].CurrentCooldown);
  Check("zhonya_recast_cooldown_rejected",!Cast(3157),owner.Spells[Slot(3157)].CurrentCooldown);
  Step(88000);Check("zhonya_cooldown_recovers",Cast(3157),owner.Spells[Slot(3157)].CurrentCooldown);owner.SetStatus(StatusFlags.Rooted,true);Step(2600);Hold(owner);Check("zhonya_expiry_preserves_independent_root",owner.Status.HasFlag(StatusFlags.Rooted)&&!owner.CanMove()&&!owner.Status.HasFlag(StatusFlags.Stasis),owner.Status);owner.SetStatus(StatusFlags.Rooted,false);
  var before=owner.Stats.Gold;Check("zhonya_first_sale2310",Sell(3157)&&Near(owner.Stats.Gold-before,2310),owner.Stats.Gold);Check("zhonya_first_sale_leaves_one_stats",Near(owner.Stats.AbilityPower.Total,120)&&Near(owner.Stats.Armor.Total,50),owner.Stats.AbilityPower.Total);
  Check("zhonya_last_sale_removes_stats",Sell(3157)&&Near(owner.Stats.AbilityPower.Total,0)&&Near(owner.Stats.Armor.Total,0),owner.Stats.AbilityPower.Total);
 } else if(scenario=="locket") {
  foreach(var p in ps)Set(p.Stats.HealthRegeneration,4);
  var gold=owner.Stats.Gold;Check("3190_shop_buy2800",Buy(3190)&&Near(gold-owner.Stats.Gold,2800),new{spent=gold-owner.Stats.Gold});Field();
  Check("3190_stats400hp20mr10cdr_plus_self_aura",Near(owner.Stats.HealthPoints.Total,10400)&&Near(owner.Stats.MagicResist.Total,40)&&Near(owner.Stats.CooldownReduction.Total,.1f)&&Near(owner.Stats.HealthRegeneration.Total,7),new{hp=owner.Stats.HealthPoints.Total,mr=owner.Stats.MagicResist.Total,cdr=owner.Stats.CooldownReduction.Total,regen=owner.Stats.HealthRegeneration.Total});
  Check("legion_ally20mr75percent_base_regen",Near(ally.Stats.MagicResist.Total,20)&&Near(ally.Stats.HealthRegeneration.Total,7),new{mr=ally.Stats.MagicResist.Total,regen=ally.Stats.HealthRegeneration.Total});
  var minion=new Minion(game,null,owner.Position+new Vector2(100,50),"SRU_OrderMinionMelee","legion_probe",team:owner.Team);game.ObjectManager.AddObject(minion);minion.PauseAI(true);Set(minion.Stats.MagicResist,0);Set(minion.Stats.HealthRegeneration,4);Step(50);Check("legion_allied_minion_aura",Near(minion.Stats.MagicResist.Total,20)&&Near(minion.Stats.HealthRegeneration.Total,7),new{mr=minion.Stats.MagicResist.Total,regen=minion.Stats.HealthRegeneration.Total});
  Check("legion_enemy_excluded",Near(enemy.Stats.MagicResist.Total,0)&&Near(enemy.Stats.HealthRegeneration.Total,4),enemy.Stats.MagicResist.Total);
  ally.SetPosition(new Vector2(8201,7000));Step(50);Check("legion_outside1200_removed",Near(ally.Stats.MagicResist.Total,0)&&Near(ally.Stats.HealthRegeneration.Total,4),ally.Stats.MagicResist.Total);
  ally.SetPosition(new Vector2(8190,7000));Step(50);Check("legion_reentry_restores",Near(ally.Stats.MagicResist.Total,20),ally.Stats.MagicResist.Total);
  Check("legion_second_owner_buy",Buy(3190,twin),new{});Field();Check("legion_unique_across_sources",Near(ally.Stats.MagicResist.Total,20)&&Near(owner.Stats.MagicResist.Total,40),new{ally=ally.Stats.MagicResist.Total,owner=owner.Stats.MagicResist.Total});
  Check("legion_duplicate_item_buy",Buy(3190),new{});Field();Check("legion_duplicate_flat_stats_stack_unique_passive",Near(owner.Stats.MagicResist.Total,60)&&Near(owner.Stats.HealthPoints.Total,10800)&&Near(owner.Stats.CooldownReduction.Total,.2f),new{mr=owner.Stats.MagicResist.Total,hp=owner.Stats.HealthPoints.Total,cdr=owner.Stats.CooldownReduction.Total});
  Check("legion_one_copy_sale_keeps_aura",Sell(3190)&&Near(owner.Stats.MagicResist.Total,40),owner.Stats.MagicResist.Total);Field();
  owner.Stats.Level=6;ally.Stats.Level=12;twin.Stats.Level=1;
  Check("locket_real_cast",Cast(3190),new{});Step(25);
  Check("locket_owner_level6_shield110",Near(owner.GetShieldAmount(),110),owner.GetShieldAmount());
  Check("locket_higher_recipient_level12_shield170",Near(ally.GetShieldAmount(),170),ally.GetShieldAmount());
  Check("locket_outside600_not_shielded",Near(twin.GetShieldAmount(),0),twin.GetShieldAmount());Check("locket_enemy_not_shielded",Near(enemy.GetShieldAmount(),0),enemy.GetShieldAmount());
  Check("locket60sec_cooldown_ignores_cdr",owner.Spells[Slot(3190)].CurrentCooldown>59.9f&&owner.Spells[Slot(3190)].CurrentCooldown<=60,owner.Spells[Slot(3190)].CurrentCooldown);
  Check("locket_cooldown_recast_rejected",!Cast(3190),owner.Spells[Slot(3190)].CurrentCooldown);
  ally.Stats.CurrentHealth=9000;Hit(ally,70);Check("locket_real_true_damage_absorbed",Near(ally.Stats.CurrentHealth,9000)&&Near(ally.GetShieldAmount(),100),new{ally.Stats.CurrentHealth,shield=ally.GetShieldAmount()});
  Hit(ally,125);Check("locket_overflow25_reaches_health",Near(ally.Stats.CurrentHealth,8975)&&Near(ally.GetShieldAmount(),0),new{ally.Stats.CurrentHealth,shield=ally.GetShieldAmount()});
  Step(4800);Check("locket_shield_persists_before5sec",Near(owner.GetShieldAmount(),110),owner.GetShieldAmount());Step(200);Check("locket_shield_expires_after5sec",Near(owner.GetShieldAmount(),0),owner.GetShieldAmount());
  twin.SetPosition(owner.Position+new Vector2(300,0));Check("locket_independent_owner_active",Cast(3190,twin),new{});Step(25);Check("locket_lower_caster_uses_recipient_level",Near(owner.GetShieldAmount(),110)&&Near(ally.GetShieldAmount(),170),new{owner=owner.GetShieldAmount(),ally=ally.GetShieldAmount()});
  var unrelated=ally.AddShield(33,30);Step(5100);Check("locket_expiry_preserves_unrelated_shield",Near(ally.GetShieldAmount(),33),ally.GetShieldAmount());ally.RemoveShield(unrelated);
  Check("legion_one_source_sale_other_source_preserved",Sell(3190,twin)&&Near(ally.Stats.MagicResist.Total,20),ally.Stats.MagicResist.Total);Field();
  var before=owner.Stats.Gold;Check("3190_last_sale1960",Sell(3190)&&Near(owner.Stats.Gold-before,1960),owner.Stats.Gold);Step(50);Check("legion_last_sale_cleans_all_aura_and_stats",Near(owner.Stats.MagicResist.Total,0)&&Near(ally.Stats.MagicResist.Total,0)&&Near(owner.Stats.CooldownReduction.Total,0)&&Near(owner.Stats.HealthPoints.Total,10000),new{mr=owner.Stats.MagicResist.Total,ally=ally.Stats.MagicResist.Total,cdr=owner.Stats.CooldownReduction.Total,hp=owner.Stats.HealthPoints.Total});
  Check("legion_source_death_purchase",Buy(3190),new{});Field();owner.Stats.HealthRegeneration.BaseValue=0;Hit(owner,20000);Step(50);Check("legion_source_death_removes_aura",owner.IsDead&&Near(ally.Stats.MagicResist.Total,0),new{owner.IsDead,ally=ally.Stats.MagicResist.Total});Check("locket_dead_active_rejected",!Cast(3190)&&Near(owner.Spells[Slot(3190)].CurrentCooldown,0),owner.Spells[Slot(3190)].CurrentCooldown);Step(120000);Field();Check("legion_respawn_restores_aura",!owner.IsDead&&Near(ally.Stats.MagicResist.Total,20),new{owner.IsDead,ally=ally.Stats.MagicResist.Total});
 } else throw new ArgumentException(scenario);
 game.Stop();
} catch(Exception e) { Check("exception",false,e.ToString()); }
Check("no_script_errors",errors.Messages.Count==0,errors.Messages);
var engineAssemblyPath=typeof(Game).Assembly.Location;
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
File.WriteAllText(args[1],JsonSerializer.Serialize(new{scenario,passed_all=failures.Count==0,engineAssemblyPath,engineSha256=Hash(engineAssemblyPath),expectedItemStats,sourceFiles,sourceSha256=Hash("tools/StrategicItemTests/Utility/sources/riot-items-4.20.1-selected.json"),failures,checks},new JsonSerializerOptions{WriteIndented=true}));
return failures.Count==0?0:1;
sealed class Errors : log4net.Appender.AppenderSkeleton { public List<string> Messages {get;}=new();protected override void Append(log4net.Core.LoggingEvent e) { if(e.Level>=log4net.Core.Level.Error)Messages.Add(e.RenderedMessage+" "+e.GetExceptionString()); } }





