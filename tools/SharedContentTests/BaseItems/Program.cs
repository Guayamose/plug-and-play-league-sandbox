using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using GameServerCore.Enums;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Logging;
using log4net;
using log4net.Repository.Hierarchy;

if(args.Length!=4)return 2;
var results=new Dictionary<string,object>();var errors=new ErrorSink();var completed=false;
string Hash(string p)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p))).ToLowerInvariant();
var effective=Path.GetFullPath(args[2])+".profile.json";
Directory.CreateDirectory(Path.GetDirectoryName(effective)!);
try{
 _=LoggerProvider.GetLogger();errors.ActivateOptions();foreach(var repository in LogManager.GetAllRepositories())if(repository is Hierarchy h){h.Root.AddAppender(errors);h.Configured=true;}
 var cfg=JsonNode.Parse(File.ReadAllText(args[0]))!;
 var player=JsonNode.Parse(cfg["players"]![0]!.ToJsonString())!;player["champion"]="Annie";player["runes"]=new JsonObject();player["talents"]=new JsonObject();player["summoner1"]="SummonerSmite";
 cfg["players"]=new JsonArray(player);cfg["gameInfo"]!["MINION_SPAWNS_ENABLED"]=false;cfg["forcedStart"]=0;
 File.WriteAllText(effective,cfg.ToJsonString(new JsonSerializerOptions{WriteIndented=true}));
 var game=new GameServerLauncher(ushort.Parse(args[3]),cfg.ToJsonString(),420).game;
 if(!game.IsInitialized)throw new Exception(game.InitializationFailure);
 game.Start();var owner=game.PlayerManager.GetPlayers()[0].Champion;owner.PauseAI(true);owner.SetPosition(new Vector2(7000,7000));
 using var cat=JsonDocument.Parse(File.ReadAllText(args[1]));
 double Value(string path){object? value=owner.Stats;foreach(var field in path.Split('.'))value=value!.GetType().GetProperty(field)!.GetValue(value);return Convert.ToDouble(value);}
 void Step(int ms){for(int i=0;i<ms;i+=50)game.Update(Math.Min(50,ms-i));}
 void Clear(){foreach(var item in owner.Inventory.GetAllItems().ToArray())owner.Inventory.RemoveItem(item,owner,item.StackCount);}
 foreach(var item in cat.RootElement.GetProperty("items").EnumerateArray()){
  var id=item.GetProperty("id").GetInt32();var checks=new Dictionary<string,object>();var pass=true;
  void Check(string name,bool ok,object observed){checks[name]=new{passed=ok,observed};pass&=ok;}
  bool Near(double a,double b)=>Math.Abs(a-b)<.025;
  Clear();owner.SetPosition(game.Map.MapScript.GetFountainPosition(owner.Team));owner.Stats.Gold=100000;
  var expected=item.GetProperty("expectedStatDelta").EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value.GetDouble());var before=expected.Keys.ToDictionary(k=>k,k=>Value(k));
  var gold=owner.Stats.Gold;var bought=owner.Shop.HandleItemBuyRequest(id);
  Check("real_shop_purchase",bought&&owner.Inventory.HasItemWithID(id),bought);
  Check("purchase_total_price",Near(gold-owner.Stats.Gold,item.GetProperty("officialGold").GetInt32()),new{spent=gold-owner.Stats.Gold,expected=item.GetProperty("officialGold").GetInt32()});
  foreach(var pair in expected)Check("stat_"+pair.Key,Near(Value(pair.Key)-before[pair.Key],pair.Value),new{expected=pair.Value,actual=Value(pair.Key)-before[pair.Key]});
  var entry=owner.Inventory.GetAllItems().Single(x=>x.ItemData.ItemId==id);var slot=owner.Inventory.GetItemSlot(entry);var saleGold=owner.Stats.Gold;
  Check("real_shop_sale",owner.Shop.HandleItemSellRequest(slot),slot);
  Check("sale_official_presentation_tolerance",Math.Abs(owner.Stats.Gold-saleGold-item.GetProperty("officialSellGold").GetInt32())<=.51,new{refund=owner.Stats.Gold-saleGold,officialIntegerPresentation=item.GetProperty("officialSellGold").GetInt32(),maxRoundingDifference=.51});
  foreach(var pair in expected)Check("sale_restores_"+pair.Key,Near(Value(pair.Key),before[pair.Key]),new{expected=before[pair.Key],actual=Value(pair.Key)});
  if(id==1056){
   owner.Shop.HandleItemBuyRequest(id);owner.SetPosition(new Vector2(7000,7000));owner.Stats.CurrentMana=0;
   var victim=new Minion(game,null!,owner.Position+new Vector2(60,0),"Blue_Minion_Basic","CatalogRingKill",team:TeamId.TEAM_PURPLE);victim.Stats.HealthPoints.BaseValue=100;victim.Stats.CurrentHealth=100;game.ObjectManager.AddObject(victim);
   victim.TakeDamage(owner,1000,DamageType.DAMAGE_TYPE_TRUE,DamageSource.DAMAGE_SOURCE_SPELL,false);Step(50);
   Check("ring_real_kill_restores4mana",victim.IsDead&&Near(owner.Stats.CurrentMana,4),new{mana=owner.Stats.CurrentMana,max=owner.Stats.ManaPoints.Total,victim.IsDead,health=victim.Stats.CurrentHealth,kills=owner.ChampStats.MinionsKilled,items=owner.Inventory.GetAllItems().Select(x=>x.ItemData.ItemId).ToArray()});Clear();
  }
  if(id==3031){
   var baseline=owner.Stats.CriticalDamage.Total;owner.Inventory.AddItem(game.ItemManager.GetItemType(id),owner);owner.Inventory.AddItem(game.ItemManager.GetItemType(id),owner);
   Check("infinity_unique_copies",Near(owner.Stats.CriticalDamage.Total-baseline,.5),owner.Stats.CriticalDamage.Total-baseline);owner.Inventory.RemoveItem((byte)0,owner);
   Check("infinity_unique_survives_remove",Near(owner.Stats.CriticalDamage.Total-baseline,.5),owner.Stats.CriticalDamage.Total-baseline);Clear();
  }
  if(id==3089){owner.Stats.AbilityPower.BaseValue=50;owner.Shop.HandleItemBuyRequest(id);Check("rabadon_amplifies_base_plus_item",Near(owner.Stats.AbilityPower.Total,221),owner.Stats.AbilityPower.Total);Clear();owner.Stats.AbilityPower.BaseValue=0;}
  if(id==3142){
   owner.Shop.HandleItemBuyRequest(id);owner.SetPosition(new Vector2(7000,7000));var spell=owner.Spells[(byte)(6+owner.Inventory.GetItemSlot(owner.Inventory.GetAllItems().Single()))];var ms=owner.Stats.MoveSpeed.PercentBonus;var attack=owner.Stats.AttackSpeedMultiplier.Total;
   Check("youmuu_cast",spell.Cast(owner.Position,owner.Position,owner),spell.CurrentCooldown);Check("youmuu_haste",Near(owner.Stats.MoveSpeed.PercentBonus-ms,.2)&&Near(owner.Stats.AttackSpeedMultiplier.Total-attack,.4),new{move=owner.Stats.MoveSpeed.PercentBonus-ms,attack=owner.Stats.AttackSpeedMultiplier.Total-attack});
   Check("youmuu_cooldown45",Near(spell.CurrentCooldown,45),spell.CurrentCooldown);Step(6000);Check("youmuu_expires",Near(owner.Stats.MoveSpeed.PercentBonus,ms)&&Near(owner.Stats.AttackSpeedMultiplier.Total,attack),owner.Stats.MoveSpeed.PercentBonus);Clear();
  }
  if(id==2003||id==2004){
   var toOffset50=(int)((550-game.GameTime%500)%500);if(toOffset50>0)Step(toOffset50);
   owner.Shop.HandleItemBuyRequest(id);owner.SetPosition(new Vector2(7000,7000));owner.Stats.HealthRegeneration.BaseValue=0;owner.Stats.ManaRegeneration.BaseValue=0;owner.Stats.HealthPoints.BaseValue=5000;owner.Stats.ManaPoints.BaseValue=5000;owner.Stats.CurrentHealth=1000;owner.Stats.CurrentMana=1000;
   var spell=owner.Spells[6];Check("potion_real_cast",spell.Cast(owner.Position,owner.Position,owner),spell.SpellName);Check("potion_consumed",!owner.Inventory.HasItemWithID(id),owner.Inventory.GetAllItems().Count);Step(15000);
   var restored=id==2003?owner.Stats.CurrentHealth-1000:owner.Stats.CurrentMana-1000;Check("potion_restores_over15s",Math.Abs(restored-(id==2003?150:100))<1,new{restored,expected=id==2003?150:100});Step(500);Check("potion_regen_removed",Near(id==2003?owner.Stats.HealthRegeneration.FlatBonus:owner.Stats.ManaRegeneration.FlatBonus,0),id==2003?owner.Stats.HealthRegeneration.FlatBonus:owner.Stats.ManaRegeneration.FlatBonus);
   var toBoundary=(int)((500-game.GameTime%500)%500);if(toBoundary>0)Step(toBoundary);
   owner.SetPosition(game.Map.MapScript.GetFountainPosition(owner.Team));owner.Stats.Gold=100000;Check("aligned_potion_purchase",owner.Shop.HandleItemBuyRequest(id),id);owner.SetPosition(new Vector2(7000,7000));owner.Stats.CurrentHealth=1000;owner.Stats.CurrentMana=1000;
   var aligned=owner.Spells[6];Check("aligned_potion_cast",aligned.Cast(owner.Position,owner.Position,owner),game.GameTime);Step(15000);
   var sampled=id==2003?owner.Stats.CurrentHealth-1000:owner.Stats.CurrentMana-1000;var exact=id==2003?150:100;var quantum=id==2003?5:100f/30;
   Check("aligned_potion_bounded500ms_quantization",sampled>=exact-quantum-.1&&sampled<=exact+.1,new{restored=sampled,officialTotal=exact,maxSamplingShortfall=quantum,resourceTickMs=500});Step(500);

  }
  results[id.ToString()]=new{passed=pass,checks,testedItem=new{expectedStatDelta=expected,officialGold=item.GetProperty("officialGold").GetInt32(),officialSellGold=item.GetProperty("officialSellGold").GetInt32()}};Clear();Console.WriteLine($"CATALOG {id} {(pass?"PASS":"FAIL")}");
 }
 game.Stop();completed=true;
}catch(Exception e){errors.Messages.Add(e.ToString());Console.Error.WriteLine(e);}
File.WriteAllText(args[2],JsonSerializer.Serialize(new{completed,passed=completed&&errors.Messages.Count==0&&results.Values.All(v=>(bool)v.GetType().GetProperty("passed")!.GetValue(v)!),items=results,scriptErrors=errors.Messages,engineSha256=Hash(typeof(Game).Assembly.Location),effectiveProfilePath=effective,effectiveProfileSha256=Hash(effective),candidateSha256=Hash(args[1])},new JsonSerializerOptions{WriteIndented=true}));
return completed&&errors.Messages.Count==0&&results.Values.All(v=>(bool)v.GetType().GetProperty("passed")!.GetValue(v)!)?0:1;
sealed class ErrorSink:log4net.Appender.AppenderSkeleton{public List<string> Messages{get;}=new();protected override void Append(log4net.Core.LoggingEvent entry){if(entry.Level>=log4net.Core.Level.Error)Messages.Add(entry.RenderedMessage+" "+entry.GetExceptionString());}}




