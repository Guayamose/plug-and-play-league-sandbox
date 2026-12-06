using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using GameServerCore.Enums;
using GameServerCore.Packets.PacketDefinitions.Requests;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.Inventory;
using LeagueSandbox.GameServer.Packets.PacketHandlers;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Length < 2) { Console.Error.WriteLine("SupportEconomyTests <map11-config> <results.json> [port]"); return 2; }
var checks = new Dictionary<string, object>(); var failures = new List<string>();
var errors = new ProbeErrors();
_ = LeagueSandbox.GameServer.Logging.LoggerProvider.GetLogger();
foreach(var repo in log4net.LogManager.GetAllRepositories()) if(repo is log4net.Repository.Hierarchy.Hierarchy h) { h.Root.AddAppender(errors); h.Configured = true; }
void Check(string key, bool pass, object observed) { checks[key] = new { passed = pass, observed }; if(!pass) failures.Add(key); Console.WriteLine($"SUPPORT {key}: {(pass ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed)}"); }
bool Near(float a, float b, float eps=.1f) => Math.Abs(a-b) < eps;
try {
 var config = JsonNode.Parse(File.ReadAllText(args[0]))!.AsObject();
 var template = config["players"]![0]!.ToJsonString(); var roster = new JsonArray();
 // Leona has no passive self-healing; Garen's independent regeneration would contaminate heal checks.
 for(int i=0;i<5;i++) { var p=JsonNode.Parse(template)!.AsObject(); p["playerId"]=i+1; p["name"]="SupportProbe"+i; p["champion"]="Leona"; p["team"]=i<3?"BLUE":"PURPLE"; p["runes"]=new JsonObject();p["talents"]=new JsonObject();roster.Add(p); }
 config["players"]=roster;
 var game = new GameServerLauncher(args.Length>2?ushort.Parse(args[2]):(ushort)55590,config.ToJsonString(),420).game;
 game.Start(); game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled=false;
 var ps=game.PlayerManager.GetPlayers().Select(x=>x.Champion).ToArray(); var owner=ps[0]; var ally=ps[1];var twin=ps[2];var enemy=ps[3];
 bool freezeGold=true;
 void Step(float ms) { while(ms>0) { float dt=Math.Min(25,ms);if(freezeGold)foreach(var c in ps)c.Stats.IsGeneratingGold=false;game.Update(dt);ms-=dt; } }
 foreach(var c in ps) { c.SetPosition(new Vector2(7000,7000));c.UpdateMoveOrder(OrderType.Hold,true);c.Stats.HealthPoints.BaseValue=10000;c.Stats.CurrentHealth=10000;c.Stats.HealthPerLevel=0;c.Stats.HealthRegeneration.BaseValue=0;c.Stats.HealthRegenerationPerLevel=0;c.Stats.ManaRegeneration.BaseValue=0;c.Stats.ManaRegenerationPerLevel=0;c.Stats.Armor.BaseValue=0;c.Stats.ArmorPerLevel=0;c.Stats.MagicResist.BaseValue=0;c.Stats.MagicResistPerLevel=0;c.Stats.Gold=100000; }
 ally.SetPosition(new Vector2(7100,7000));twin.SetPosition(new Vector2(7900,7000));enemy.SetPosition(new Vector2(7200,7000));
 var buy=new HandleBuyItem(game); var sell=new HandleSellItem(game);var cast=new HandleCastSpell(game);
 int Client(Champion c)=>game.PlayerManager.GetClientInfoByChampion(c).ClientId;
 bool Buy(int id,Champion? actor=null)=>buy.HandlePacket(Client(actor??owner),new BuyItemRequest((uint)id));
 void Reset() { foreach(var c in new[]{owner,twin})foreach(var i in c.Inventory.GetAllItems().ToArray())c.Inventory.RemoveItem(i,c,i.StackCount);owner.Stats.Gold=100000;owner.IsMelee=true;owner.SetPosition(game.Map.MapScript.GetFountainPosition(owner.Team));Step(25); }
 object Passive(Champion c,int id) { var inv=(Inventory)typeof(InventoryManager).GetField("_inventory",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(c.Inventory)!;return inv.ItemScripts[id]; }
 int Charges(Champion c,int id)=>(int)Passive(c,id).GetType().GetProperty("Charges")!.GetValue(Passive(c,id))!;
 float RechargeRemaining(int id)=>(float)Passive(owner,id).GetType().GetProperty("RechargeRemaining")!.GetValue(Passive(owner,id))!;
 float Disabled(int id)=>(float)Passive(owner,id).GetType().GetProperty("TributeDisabledRemaining")!.GetValue(Passive(owner,id))!;
 void Combat() { owner.SetPosition(new Vector2(7000,7000));ally.SetPosition(new Vector2(7100,7000));twin.SetPosition(new Vector2(7900,7000));enemy.SetPosition(new Vector2(7200,7000)); }
 Minion Minion(float hp=190) { var m=new Minion(game,null,new Vector2(7020,7000),"SRU_ChaosMinionMelee","support_economy_probe",team:enemy.Team);game.ObjectManager.AddObject(m);m.PauseAI(true);m.Stats.HealthPoints.BaseValue=1000;m.Stats.CurrentHealth=hp;m.Stats.Armor.BaseValue=0;m.Stats.MagicResist.BaseValue=0;m.Stats.GoldGivenOnDeath.BaseValue=21;m.Stats.ExpGivenOnDeath.BaseValue=60;return m; }
 void Hit(Minion m,float amount=1,DamageSource source=DamageSource.DAMAGE_SOURCE_ATTACK) { m.TakeDamage(owner,amount,DamageType.DAMAGE_TYPE_PHYSICAL,source,false);Step(50); }
 foreach(int id in new[]{3302,3097,3401}) {
   Reset();float gold=owner.Stats.Gold;Check($"{id}_purchase",Buy(id),new {id});Check($"{id}_price",Near(gold-owner.Stats.Gold,game.ItemManager.GetItemType(id).TotalPrice),new{spent=gold-owner.Stats.Gold});Combat();
   Check($"{id}_initial_charge",Charges(owner,id)==1,new{charges=Charges(owner,id)});
   owner.Stats.CurrentHealth=9000;ally.Stats.CurrentHealth=9000;float og=owner.Stats.Gold,ag=ally.Stats.Gold;var ox=owner.Stats.Experience;var ax=ally.Stats.Experience;int cs=ally.ChampStats.MinionsKilled;
   var m=Minion();Hit(m);float heal=id==3302?40:id==3097?50:50+.01f*owner.Stats.HealthPoints.Total;
   Check($"{id}_melee_execute",m.IsDead&&Charges(owner,id)==0,new{m.IsDead,charges=Charges(owner,id)});
   Check($"{id}_kill_gold_shared",Near(owner.Stats.Gold-og,21)&&Near(ally.Stats.Gold-ag,21)&&ally.ChampStats.MinionsKilled==cs+1,new{owner=owner.Stats.Gold-og,ally=ally.Stats.Gold-ag,allyCs=ally.ChampStats.MinionsKilled-cs});
   Check($"{id}_both_heal",Near(owner.Stats.CurrentHealth-9000,heal)&&Near(ally.Stats.CurrentHealth-9000,heal),new{owner=owner.Stats.CurrentHealth-9000,ally=ally.Stats.CurrentHealth-9000,heal});
   Check($"{id}_normal_shared_xp_once",owner.Stats.Experience>ox&&Near(owner.Stats.Experience-ox,ally.Stats.Experience-ax),new{owner=owner.Stats.Experience-ox,ally=ally.Stats.Experience-ax});
   var nocharge=Minion();Hit(nocharge);Check($"{id}_no_charge_no_execute",!nocharge.IsDead&&Near(nocharge.Stats.CurrentHealth,189),new{nocharge.Stats.CurrentHealth});
   Step((id==3302?60:30)*1000);Check($"{id}_recharge",Charges(owner,id)==1,new{charges=Charges(owner,id)});
   owner.IsMelee=false;var ranged=Minion();Hit(ranged);Check($"{id}_ranged_no_execute",!ranged.IsDead&&Charges(owner,id)==1,new{ranged.Stats.CurrentHealth,charges=Charges(owner,id)});owner.IsMelee=true;
   ally.SetPosition(new Vector2(10000,10000));twin.SetPosition(new Vector2(10000,10200));var alone=Minion();Hit(alone);Check($"{id}_ally_gate",!alone.IsDead&&Charges(owner,id)==1,new{alone.Stats.CurrentHealth,charges=Charges(owner,id)});Combat();
   var exactly=Minion(200);Hit(exactly);Check($"{id}_strict_execute_threshold",!exactly.IsDead&&Charges(owner,id)==1,new{exactly.Stats.CurrentHealth});
   var spell=Minion();Hit(spell,1,DamageSource.DAMAGE_SOURCE_SPELL);Check($"{id}_spell_no_execute",!spell.IsDead&&Charges(owner,id)==1,new{spell.Stats.CurrentHealth});
   Step(300000);Check($"{id}_charge_cap",Charges(owner,id)==(id==3302?2:id==3097?3:4),new{charges=Charges(owner,id)});
   int charged=Charges(owner,id);owner.IsMelee=false;var rangedLastHit=Minion();Hit(rangedLastHit,1000);
   Check($"{id}_ranged_last_hit_consumes_charge",rangedLastHit.IsDead&&Charges(owner,id)==charged-1,new{rangedLastHit.IsDead,charges=Charges(owner,id)});
 }
 foreach(int id in new[]{3301,3096,3069}) {
   Reset();Check($"{id}_purchase",Buy(id),new{id});Combat();owner.Stats.CurrentHealth=9000;float g=owner.Stats.Gold;var m=Minion();m.TakeDamage(ally,1000,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false);Step(50);
   Check($"{id}_favor_gold_and_heal",Near(owner.Stats.Gold-g,id==3301?2:3)&&Near(owner.Stats.CurrentHealth-9000,id==3069?10:5),new{gold=owner.Stats.Gold-g,heal=owner.Stats.CurrentHealth-9000});
   g=owner.Stats.Gold;Hit(Minion(),1000,DamageSource.DAMAGE_SOURCE_SPELL);Check($"{id}_own_kill_no_favor",Near(owner.Stats.Gold-g,21),new{gold=owner.Stats.Gold-g});
   // Native death notification also covers last hits by a non-champion and fires once.
   var other=Minion();other.SetTeam(owner.Team);g=owner.Stats.Gold;var byMinion=Minion();byMinion.TakeDamage(other,1000,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_ATTACK,false);Step(50);
   Check($"{id}_minion_killer_favor_once",Near(owner.Stats.Gold-g,id==3301?2:3),new{gold=owner.Stats.Gold-g});other.SetToRemove();
   owner.SetPosition(new Vector2(9000,7000));g=owner.Stats.Gold;var far=Minion();far.TakeDamage(ally,1000,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false);Step(50);Check($"{id}_range_gate",Near(owner.Stats.Gold,g),new{gold=owner.Stats.Gold-g});
 }
 foreach(int id in new[]{3303,3098,3092}) {
   Reset();Check($"{id}_purchase",Buy(id),new{id});Combat();float g=owner.Stats.Gold;enemy.Stats.CurrentHealth=10000;
   enemy.TakeDamage(owner,10,DamageType.DAMAGE_TYPE_PHYSICAL,DamageSource.DAMAGE_SOURCE_ATTACK,false);
   Check($"{id}_tribute_damage_gold_charge",Near(10000-enemy.Stats.CurrentHealth,10+(id==3303?10:15))&&Near(owner.Stats.Gold-g,id==3303?5:10)&&Charges(owner,id)==2,new{damage=10000-enemy.Stats.CurrentHealth,gold=owner.Stats.Gold-g,charges=Charges(owner,id)});
   enemy.TakeDamage(owner,10,DamageType.DAMAGE_TYPE_MAGICAL,DamageSource.DAMAGE_SOURCE_SPELL,false);enemy.TakeDamage(owner,10,DamageType.DAMAGE_TYPE_MAGICAL,DamageSource.DAMAGE_SOURCE_SPELL,false);g=owner.Stats.Gold;enemy.TakeDamage(owner,10,DamageType.DAMAGE_TYPE_MAGICAL,DamageSource.DAMAGE_SOURCE_SPELL,false);
   Check($"{id}_three_charge_limit",Charges(owner,id)==0&&Near(owner.Stats.Gold,g),new{charges=Charges(owner,id),extraGold=owner.Stats.Gold-g});
   Step(9975);Check($"{id}_tribute_not_refilled_early",Charges(owner,id)==0,new{charges=Charges(owner,id),remaining=RechargeRemaining(id)});
   // Seconds are single-precision; allow one 25ms simulation tick at the boundary.
   Step(50);Check($"{id}_tribute_refill",Charges(owner,id)==1,new{charges=Charges(owner,id),remaining=RechargeRemaining(id)});
   Hit(Minion(),1000,DamageSource.DAMAGE_SOURCE_SPELL);g=owner.Stats.Gold;enemy.TakeDamage(owner,10,DamageType.DAMAGE_TYPE_MAGICAL,DamageSource.DAMAGE_SOURCE_SPELL,false);
   Check($"{id}_minion_lockout",id==3092?Near(owner.Stats.Gold-g,10):Near(owner.Stats.Gold,g)&&Disabled(id)>11,new{gold=owner.Stats.Gold-g,disabled=Disabled(id)});
   Step(12000);g=owner.Stats.Gold;enemy.TakeDamage(owner,10,DamageType.DAMAGE_TYPE_MAGICAL,DamageSource.DAMAGE_SOURCE_SPELL,false);Check($"{id}_lockout_expires",owner.Stats.Gold>g,new{gold=owner.Stats.Gold-g});
 }
 foreach(int id in new[]{3303,3098,3092,3096,3069}) {
   Reset();Buy(id);float baseline=owner.Stats.GoldPerGoldTick.BaseValue;owner.Stats.GoldPerGoldTick.BaseValue=0;
   owner.Stats.Gold=1000;freezeGold=false;owner.Stats.IsGeneratingGold=true;float g=owner.Stats.Gold;Step(10000);freezeGold=true;
   Check($"{id}_actual_2gp10",Near(owner.Stats.Gold-g,2,.15f),new{gold=owner.Stats.Gold-g,tick=owner.Stats.GoldPerGoldTick.Total});owner.Stats.GoldPerGoldTick.BaseValue=baseline;
 }
 foreach(int id in new[]{3301,3096,3069,3302,3097,3401,3303,3098,3092}) {
   Reset();Buy(id);var item=owner.Inventory.GetAllItems().Single(x=>x.ItemData.ItemId==id);float g=owner.Stats.Gold;Check($"{id}_sale_refund_and_passive_cleanup",sell.HandlePacket(Client(owner),new SellItemRequest(owner.Inventory.GetItemSlot(item),true))&&Near(owner.Stats.Gold-g,game.ItemManager.GetItemType(id).TotalPrice*.4f)&&Near(owner.Stats.GoldPerGoldTick.FlatBonus,0)&&Near(owner.Stats.CooldownReduction.FlatBonus,0),new{refund=owner.Stats.Gold-g,goldBonus=owner.Stats.GoldPerGoldTick.FlatBonus,cdr=owner.Stats.CooldownReduction.FlatBonus});
 }
 Reset();Buy(3302);float blockedGold=owner.Stats.Gold;var before=owner.Inventory.GetAllItems().Count;Check("goldbase_limit_blocks_second",!Buy(3301)&&owner.Inventory.GetAllItems().Count==before&&Near(owner.Stats.Gold,blockedGold),new{count=owner.Inventory.GetAllItems().Count,goldSpent=blockedGold-owner.Stats.Gold});
 Combat();Hit(Minion());owner.SetPosition(game.Map.MapScript.GetFountainPosition(owner.Team));
 Check("goldbase_upgrade_allowed",Buy(3097)&&owner.Inventory.GetAllItems().Count(x=>x.ItemData.ItemGroup=="GoldBase")==1&&!owner.Inventory.GetAllItems().Any(x=>x.ItemData.ItemId==3302),new{items=owner.Inventory.GetAllItems().Select(x=>x.ItemData.ItemId).ToArray()});
 Check("upgrade_preserves_consumed_charge",Charges(owner,3097)==0,new{charges=Charges(owner,3097)});
 Check("upgrade_clamps_to_faster_interval",Near(RechargeRemaining(3097),30),new{remaining=RechargeRemaining(3097)});
 Reset();Buy(3302);Combat();Hit(Minion());Step(45000);float oldRecharge=RechargeRemaining(3302);owner.SetPosition(game.Map.MapScript.GetFountainPosition(owner.Team));Buy(3097);
 Check("upgrade_preserves_partial_recharge",Charges(owner,3097)==0&&Near(RechargeRemaining(3097),oldRecharge),new{oldRecharge,newRecharge=RechargeRemaining(3097)});Step(15100);
 Check("upgrade_recharges_at_preserved_deadline",Charges(owner,3097)==1,new{charges=Charges(owner,3097)});
 Reset();Buy(3303);Combat();Hit(Minion(),1000,DamageSource.DAMAGE_SOURCE_SPELL);Step(3000);float oldDisabled=Disabled(3303);owner.SetPosition(game.Map.MapScript.GetFountainPosition(owner.Team));Buy(3098);
 Check("upgrade_preserves_tribute_lockout",Disabled(3098)>8&&Near(Disabled(3098),oldDisabled),new{oldDisabled,newDisabled=Disabled(3098)});
 Reset();Buy(3069);Combat();var active=owner.Spells[6];float mana=owner.Stats.CurrentMana;float baseSpeed=ally.Stats.MoveSpeed.Total;Check("talisman_cast",cast.HandlePacket(Client(owner),new CastSpellRequest(6,false,true,owner.Position,owner.Position,0)),new{});Step(100);
 Check("talisman_buffs_self_and_near_ally",owner.HasBuff("SupportTalismanHaste420")&&ally.HasBuff("SupportTalismanHaste420")&&!twin.HasBuff("SupportTalismanHaste420")&&Near(ally.Stats.MoveSpeed.Total,baseSpeed*1.4f),new{self=owner.HasBuff("SupportTalismanHaste420"),ally=ally.HasBuff("SupportTalismanHaste420"),far=twin.HasBuff("SupportTalismanHaste420"),speed=ally.Stats.MoveSpeed.Total});
 var cd=active.CurrentCooldown;Check("talisman_recast_during_cooldown_rejected",!cast.HandlePacket(Client(owner),new CastSpellRequest(6,false,true,owner.Position,owner.Position,0))&&Near(active.CurrentCooldown,cd),new{active.CurrentCooldown});
 Check("talisman_cooldown_no_mana_cost",active.CurrentCooldown>59&&Near(owner.Stats.CurrentMana,mana),new{active.CurrentCooldown,manaSpent=mana-owner.Stats.CurrentMana});Step(3100);Check("talisman_expires",!owner.HasBuff("SupportTalismanHaste420")&&!ally.HasBuff("SupportTalismanHaste420")&&Near(ally.Stats.MoveSpeed.Total,baseSpeed),new{speed=ally.Stats.MoveSpeed.Total});
 Reset();Buy(3302);twin.SetPosition(game.Map.MapScript.GetFountainPosition(twin.Team));Check("parallel_owner_purchase",Buy(3302,twin),new{});Combat();Hit(Minion());Check("charges_independent_between_owners",Charges(owner,3302)==0&&Charges(twin,3302)==1,new{owner=Charges(owner,3302),twin=Charges(twin,3302)});
 Reset();Buy(3301);Combat();owner.TakeDamage(enemy,20000,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false);Step(50);float deadGold=owner.Stats.Gold;var deadMinion=Minion();deadMinion.TakeDamage(ally,1000,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false);Step(50);Check("dead_owner_no_favor",owner.IsDead&&Near(owner.Stats.Gold,deadGold),new{owner.IsDead,gold=owner.Stats.Gold-deadGold});
 foreach(var i in owner.Inventory.GetAllItems().ToArray())owner.Inventory.RemoveItem(i,owner,i.StackCount);owner.Stats.Gold=100000;Check("dead_purchase_talisman",Buy(3069),new{});var deadActive=owner.Spells[6];Check("dead_active_rejected_before_cooldown",!cast.HandlePacket(Client(owner),new CastSpellRequest(6,false,true,owner.Position,owner.Position,0))&&Near(deadActive.CurrentCooldown,0)&&!owner.HasBuff("SupportTalismanHaste420"),new{deadActive.CurrentCooldown,buff=owner.HasBuff("SupportTalismanHaste420")});
 Check("script_errors_zero",errors.Messages.Count==0,new{errors=errors.Messages});game.Stop();
} catch(Exception e) { failures.Add("exception"); checks["exception"]=e.ToString();Console.Error.WriteLine(e); }
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
File.WriteAllText(args[1],JsonSerializer.Serialize(new{passed_all=failures.Count==0,failures,checks,scope=new{patch="4.20.1",eligibleIds=new[]{3301,3096,3069,3302,3097,3303,3098},diagnosticPassiveOnlyIds=new[]{3401,3092},excludedFinalActives=new[]{3401,3092},historicalExactnessCertified=false},engine=new{path=typeof(Game).Assembly.Location,sha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(Game).Assembly.Location)))},errors=errors.Messages},new JsonSerializerOptions{WriteIndented=true}));return failures.Count==0?0:1;
sealed class ProbeErrors:log4net.Appender.AppenderSkeleton { public List<string> Messages{get;}=new();protected override void Append(log4net.Core.LoggingEvent e){if(e.Level>=log4net.Core.Level.Error)Messages.Add(e.RenderedMessage+(e.ExceptionObject==null?"":" "+e.ExceptionObject));} }





