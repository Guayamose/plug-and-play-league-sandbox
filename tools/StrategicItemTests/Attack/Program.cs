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
if (args.Length < 3) { Console.Error.WriteLine("StrategicAttackItemTests <config> <results> <port> [pd|sheen|q|bt]"); return 2; }
var checks = new Dictionary<string, object>(); var failures = new List<string>();
var errors = new StrategicAttackErrorCounter();
_ = LeagueSandbox.GameServer.Logging.LoggerProvider.GetLogger();
foreach (var repo in log4net.LogManager.GetAllRepositories())
    if (repo is log4net.Repository.Hierarchy.Hierarchy hierarchy) { hierarchy.Root.AddAppender(errors); hierarchy.Configured = true; }
void Check(string key, bool ok, object observed) { checks[key] = new { passed = ok, observed }; if (!ok) failures.Add(key); Console.WriteLine($"FINISHEDATTACK {key} {(ok ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed)}"); }
bool Near(float a, float b, float tolerance = .05f) => Math.Abs(a - b) <= tolerance;
var scenario = args.Length > 3 ? args[3] : "pd";
var model = args.Length > 4 ? args[4] : "Ezreal";
try
{
    var config = JsonNode.Parse(File.ReadAllText(args[0]), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip })!;
    var template = config["players"]![0]!.ToJsonString(); var roster = new JsonArray();
    foreach (var (id, champion, team) in new[] { (1, model, "BLUE"), (2, "Ashe", "PURPLE"), (3, "Garen", "BLUE") })
    {
        var player = JsonNode.Parse(template)!; player["playerId"] = id; player["name"] = "JungleItem" + id;
        player["champion"] = champion; player["team"] = team; player["runes"] = new JsonObject(); player["talents"] = new JsonObject();
        player["summoner1"] = id == 1 ? "SummonerSmite" : "SummonerHeal"; player["summoner2"] = "SummonerFlash";
        roster.Add(player);
    }
    config["players"] = roster; config["gameInfo"]!["MINION_SPAWNS_ENABLED"] = false;
    var launcher = new GameServerLauncher(ushort.Parse(args[2]), config.ToJsonString(), 420); var game = launcher.game; game.Start();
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
        Check("real_attack_" + checks.Count, hits == 1, hits);
    }
    bool Ready() => owner.GetBuffsWithName("Trinity420Ready").Any(buff => !buff.Elapsed());
    void CastW()
    {
        Hold(owner); var spell = owner.Spells[1]; spell.SetLevel(1); spell.SetCooldown(0, true);
        var at = owner.Position + new Vector2(0, 900);
        Check("real_w_" + checks.Count, spell.Cast(at, at, null), spell.SpellName); Advance(300); Hold(owner);
    }
    float DamageFromAttack()
    {
        var hp = enemy.Stats.CurrentHealth; Attack(owner, enemy); return hp - enemy.Stats.CurrentHealth;
    }
    Minion SpawnMinion(float hp=10000)
    {
        var m=new Minion(game,null,new Vector2(7150,7000),"SRU_ChaosMinionMelee","AttackFixture",team:enemy.Team);
        game.ObjectManager.AddObject(m);Fixture(m);m.Stats.CurrentHealth=hp;return m;
    }
    if (scenario == "trinity")
    {
        var gold=owner.Stats.Gold; Check("trinity_buy3703",Buy(3078)&&Near(gold-owner.Stats.Gold,3703),owner.Stats.Gold);
        Check("trinity_stats",Near(owner.Stats.AttackDamage.Total,130)&&Near(owner.Stats.AbilityPower.Total,30)&&Near(owner.Stats.AttackSpeedMultiplier.Total,1.3f)&&Near(owner.Stats.CriticalChance.Total,.1f)&&Near(owner.Stats.HealthPoints.Total,10250)&&Near(owner.Stats.ManaPoints.Total,10200)&&Near(owner.Stats.MoveSpeed.PercentBonus,.08f),owner.Stats.AttackDamage.Total);
        Set(owner.Stats.CriticalChance,0); Field();
        Check("unprimed130",Near(DamageFromAttack(),130),enemy.Stats.CurrentHealth);
        Check("ranged_hit_rage10",Near(owner.Stats.MoveSpeed.FlatBonus,10),owner.Stats.MoveSpeed.FlatBonus);
        Advance(2100); Check("rage_expires",Near(owner.Stats.MoveSpeed.FlatBonus,0),owner.Stats.MoveSpeed.FlatBonus);
        CastW();Check("spellblade_armed",Ready(),Ready());
        Check("spellblade330",Near(DamageFromAttack(),330)&&!Ready(),enemy.Stats.CurrentHealth);
        CastW(); Check("cooldown_prevents_priming",!Ready(),Ready());Advance(1600);Set(owner.Stats.CriticalChance,1);CastW();
        Check("spellblade_not_critical460",Near(DamageFromAttack(),460),enemy.Stats.CurrentHealth);Set(owner.Stats.CriticalChance,0);
        Advance(1600);CastW();Advance(10100);
        Check("ten_second_expiry",!Ready()&&Near(DamageFromAttack(),130),Ready());
        Check("two_copies",Buy(3078),owner.Stats.AttackDamage.Total);Set(owner.Stats.CriticalChance,0);Field();Advance(1600);CastW();
        Check("unique_spellblade360",Near(DamageFromAttack(),360),enemy.Stats.CurrentHealth);
        Advance(1600);CastW();Check("first_sale_keeps_primed",Sell(3078)&&Ready(),Ready());
        var sale=owner.Stats.Gold;Check("last_sale_removes_primed",Sell(3078)&&!Ready()&&Near(owner.Stats.Gold-sale,2592.1f),owner.Stats.Gold);
        Check("sheen_for_upgrade",Buy(3057),owner.Stats.AbilityPower.Total);Field();CastW();
        Check("upgrade_consumes_sheen",Buy(3078)&&!owner.Inventory.HasItemWithID(3057),owner.Inventory.GetAllItems().Count);
        Set(owner.Stats.CriticalChance,0);Field();Advance(1600);CastW();Check("upgrade_proc330",Near(DamageFromAttack(),330),enemy.Stats.CurrentHealth);
        Check("extra_sheen",Buy(3057),owner.Stats.AbilityPower.Total);Field();Advance(1600);CastW();
        Check("spellblade_named_priority330",Near(DamageFromAttack(),330),enemy.Stats.CurrentHealth);
        Advance(1600);CastW();Check("selling_trinity_cleans_proc",Sell(3078)&&!Ready(),Ready());Field();
        CastW();Check("remaining_sheen_proc200",Near(DamageFromAttack(),200),enemy.Stats.CurrentHealth);
        Check("shared_cd_upgrade",Buy(3078),owner.Stats.Gold);Set(owner.Stats.CriticalChance,0);Field();CastW();
        Check("upgrade_during_shared_cooldown_does_not_arm",!Ready(),Ready());Advance(1600);CastW();
        Check("shared_cd_recovery330",Near(DamageFromAttack(),330),enemy.Stats.CurrentHealth);
        Advance(1600);var minion=SpawnMinion(1);Attack(owner,minion);Advance(100);
        Check("ranged_kill_rage30",Near(owner.Stats.MoveSpeed.FlatBonus,30),owner.Stats.MoveSpeed.FlatBonus);
        Advance(2100);Check("kill_rage_expires",Near(owner.Stats.MoveSpeed.FlatBonus,0),owner.Stats.MoveSpeed.FlatBonus);
    }
    else if(scenario=="priority")
    {
        Check("two_sheen_purchase",Buy(3057)&&Buy(3057),owner.Stats.Gold);Field();CastW();
        Check("sheen_primed_before_upgrade",owner.GetBuffsWithName("Sheen420Ready").Any(b=>!b.Elapsed()),owner.Stats.AbilityPower.Total);
        Check("upgrade_retains_second_sheen",Buy(3078)&&owner.Inventory.HasItemWithID(3057),owner.Inventory.GetAllItems().Count);
        Set(owner.Stats.CriticalChance,0);Field();Check("upgrade_clears_stale_sheen",!owner.GetBuffsWithName("Sheen420Ready").Any(b=>!b.Elapsed()),owner.Stats.AbilityPower.Total);
        Check("upgrade_unprimed130",Near(DamageFromAttack(),130),enemy.Stats.CurrentHealth);CastW();Check("priority330",Near(DamageFromAttack(),330),enemy.Stats.CurrentHealth);
        Check("sell_trinity",Sell(3078),owner.Stats.Gold);Field();Advance(1600);
        Check("no_stale_sheen_after_trinity_sale",Near(DamageFromAttack(),100),enemy.Stats.CurrentHealth);
        CastW();Check("fresh_sheen200",Near(DamageFromAttack(),200),enemy.Stats.CurrentHealth);
    }
    else if(scenario=="ww")
    {
        Check("warwick_botrk_purchase",Buy(3153)&&owner.Model=="Warwick",owner.Model);Field();Set(enemy.Stats.Armor,100);
        var packets=new List<DamageData>();var observer=new object();
        ApiEventManager.OnDealDamage.AddListener(observer,owner,(DamageData hit)=>{if(hit.Target==enemy&&hit.DamageType==DamageType.DAMAGE_TYPE_PHYSICAL)packets.Add(hit);});
        var r=owner.Spells[3];r.SetLevel(1);r.SetCooldown(0,true);
        Check("warwick_r_real_cast",r.Cast(enemy.Position,enemy.Position,enemy),r.SpellName);Advance(2200);Hold(owner);
        Check("warwick_r_five_physical_onhits",packets.Count==5,packets.Select(h=>new{h.Damage,h.PostMitigationDamage}).ToArray());
        Check("warwick_first_onhit_currenthp",packets.Count>0&&Near(packets[0].Damage,800f)&&Near(packets[0].PostMitigationDamage,400f),packets.Count>0?packets[0].Damage:0);
        Check("warwick_botrk_sale",Sell(3153),owner.Stats.Gold);Check("warwick_trinity_purchase",Buy(3078),owner.Stats.Gold);Field();Advance(5000);enemy.Stats.CurrentHealth=10000;
        packets.Clear();r.SetCooldown(0,true);Check("warwick_trinity_r_cast",r.Cast(enemy.Position,enemy.Position,enemy),r.SpellName);Advance(2200);Hold(owner);
        Check("warwick_trinity_single_physical_spellblade",packets.Count==1&&Near(packets[0].Damage,200)&&Near(packets[0].PostMitigationDamage,100),packets.Select(h=>new{h.Damage,h.PostMitigationDamage}).ToArray());
        ApiEventManager.RemoveAllListenersForOwner(observer);
    }
    else if(scenario=="rage")
    {
        Check("trinity_purchase",Buy(3078),owner.Stats.Gold);Set(owner.Stats.CriticalChance,0);Field();Attack(owner,enemy);
        Check("melee_attack_rage20",owner.IsMelee&&Near(owner.Stats.MoveSpeed.FlatBonus,20),owner.Stats.MoveSpeed.FlatBonus);
        var minion=SpawnMinion(1);Attack(owner,minion);Advance(100);
        Check("melee_kill_rage60",Near(owner.Stats.MoveSpeed.FlatBonus,60),owner.Stats.MoveSpeed.FlatBonus);
        Attack(owner,enemy);Check("attack_does_not_replace_kill_rage",Near(owner.Stats.MoveSpeed.FlatBonus,60),owner.Stats.MoveSpeed.FlatBonus);
        Advance(2100);Check("melee_rage_expiry",Near(owner.Stats.MoveSpeed.FlatBonus,0),owner.Stats.MoveSpeed.FlatBonus);
        Check("sale_cleans_rage",Sell(3078)&&Near(owner.Stats.MoveSpeed.FlatBonus,0),owner.Stats.MoveSpeed.FlatBonus);
    }
    else if(scenario=="q")
    {
        Check("trinity_purchase",Buy(3078),owner.Stats.Gold);Set(owner.Stats.CriticalChance,0);Field();
        var q=owner.Spells[0];q.SetLevel(1);q.SetCooldown(0,true);var hp=enemy.Stats.CurrentHealth;
        Check("q_real_cast",q.Cast(enemy.Position,enemy.Position,null),q.SpellName);Advance(1200);Hold(owner);
        // Rank1 35 + 1.1 total AD + .4 AP + 200 Spellblade =390.
        Check("q_applies_spellblade390",Near(hp-enemy.Stats.CurrentHealth,390)&&!Ready(),hp-enemy.Stats.CurrentHealth);
        Check("q_followup130",Near(DamageFromAttack(),130),enemy.Stats.CurrentHealth);
    }
    else if(scenario=="botrk")
    {
        var gold=owner.Stats.Gold;Check("botrk_buy3200",Buy(3153)&&Near(gold-owner.Stats.Gold,3200),owner.Stats.Gold);
        Check("botrk_stats",Near(owner.Stats.AttackDamage.Total,125)&&Near(owner.Stats.AttackSpeedMultiplier.Total,1.4f)&&Near(owner.Stats.LifeSteal.Total,.1f),new{ad=owner.Stats.AttackDamage.Total,ls=owner.Stats.LifeSteal.Total});Field();
        var minion=SpawnMinion();var mhp=minion.Stats.CurrentHealth;Attack(owner,minion);
        Check("minion_cap60",Near(mhp-minion.Stats.CurrentHealth,185),mhp-minion.Stats.CurrentHealth);minion.SetToRemove();
        var low=SpawnMinion(250);var lowhp=low.Stats.CurrentHealth;Attack(owner,low);
        Check("minion_below_cap20",Near(lowhp-low.Stats.CurrentHealth,145),lowhp-low.Stats.CurrentHealth);low.SetToRemove();
        owner.Stats.CurrentHealth=5000;Check("current_health_925",Near(DamageFromAttack(),925),enemy.Stats.CurrentHealth);
        Check("bonus_lifesteal92_5",Near(owner.Stats.CurrentHealth,5092.5f),owner.Stats.CurrentHealth);
        enemy.Stats.CurrentHealth=5000;Set(enemy.Stats.Armor,100);
        Check("current_health_armor262_5",Near(DamageFromAttack(),262.5f),enemy.Stats.CurrentHealth);
        Set(enemy.Stats.Armor,0);Set(owner.Stats.CriticalChance,1);enemy.Stats.CurrentHealth=5000;
        Check("onhit_not_critical650",Near(DamageFromAttack(),650),enemy.Stats.CurrentHealth);Set(owner.Stats.CriticalChance,0);
        Check("duplicate_botrk",Buy(3153),owner.Stats.AttackDamage.Total);Field();enemy.Stats.CurrentHealth=5000;
        Check("unique_onhit550",Near(DamageFromAttack(),550),enemy.Stats.CurrentHealth);
        Check("first_sale_retains",Sell(3153),owner.Stats.LifeSteal.Total);Field();enemy.Stats.CurrentHealth=5000;
        Check("retained525",Near(DamageFromAttack(),525),enemy.Stats.CurrentHealth);
        Check("duplicate_for_active_lock",Buy(3153),owner.Stats.Gold);Check("sheen_for_active_no_proc",Buy(3057),owner.Stats.Gold);Field();Set(owner.Stats.CooldownReduction,.4f);
        var active=owner.Spells.Values.First(s=>s.SpellName=="ItemSwordOfFeastAndFamine");
        owner.Stats.CurrentHealth=5000;enemy.Stats.CurrentHealth=10000;Set(enemy.Stats.Armor,100);Set(enemy.Stats.MoveSpeed,300);enemy.Stats.CalculateTrueMoveSpeed();var baseSpeed=owner.Stats.MoveSpeed.Total;
        Check("active_real_cast",active.Cast(enemy.Position,enemy.Position,enemy),active.SpellName);Advance(100);
        var otherActive=owner.Spells.Values.First(s=>s!=active&&s.SpellName==active.SpellName);
        Check("duplicate_active_shared_cooldown",!otherActive.Cast(enemy.Position,enemy.Position,enemy)&&otherActive.CurrentCooldown>89,otherActive.CurrentCooldown);
        Check("active_physical500_heal500",Near(enemy.Stats.CurrentHealth,9500)&&Near(owner.Stats.CurrentHealth,5500),new{enemyHp=enemy.Stats.CurrentHealth,ownerHp=owner.Stats.CurrentHealth});
        Check("active_speed_steal",Near(enemy.Stats.GetTrueMoveSpeed(),225)&&Near(owner.Stats.MoveSpeed.FlatBonus,75),new{enemyMs=enemy.Stats.GetTrueMoveSpeed(),ownerFlat=owner.Stats.MoveSpeed.FlatBonus});
        Check("active_no_sheen_trigger",!owner.GetBuffsWithName("Sheen420Ready").Any(b=>!b.Elapsed()),owner.GetBuffsWithName("Sheen420Ready").Count);Check("active_cooldown90",!active.Cast(enemy.Position,enemy.Position,enemy)&&active.CurrentCooldown>89,active.CurrentCooldown);
        Check("active_rejects_ally",!active.Cast(ally.Position,ally.Position,ally),active.CurrentCooldown);
        Advance(3100);Check("active_expiry",Near(enemy.Stats.GetTrueMoveSpeed(),300)&&Near(owner.Stats.MoveSpeed.FlatBonus,0),owner.Stats.MoveSpeed.Total);
        Check("remove_duplicate_after_active",Sell(3153),owner.Stats.Gold);
        active=owner.Spells.Values.First(s=>s.SpellName=="ItemSwordOfFeastAndFamine");
        Advance(87100);Check("active_90second_recovers",Near(active.CurrentCooldown,0),active.CurrentCooldown);
        Set(enemy.Stats.HealthPoints,500);enemy.Stats.CurrentHealth=500;Set(enemy.Stats.Armor,0);enemy.TeleportTo(new Vector2(9000,9000));
        Check("active_out_of_range_reject",!active.Cast(enemy.Position,enemy.Position,enemy),active.CurrentCooldown);
        enemy.TeleportTo(owner.Position+new Vector2(200,0));
        Check("active_minimum_real_cast",active.Cast(enemy.Position,enemy.Position,enemy),active.CurrentCooldown);Advance(100);
        Check("active_minimum100",Near(enemy.Stats.CurrentHealth,400),enemy.Stats.CurrentHealth);
        var sale=owner.Stats.Gold;Check("botrk_last_sale2240",Sell(3153)&&Near(owner.Stats.Gold-sale,2240)&&Near(owner.Stats.LifeSteal.Total,0),owner.Stats.Gold);
        Field();Set(enemy.Stats.Armor,0);Check("sale_no_onhit100",Near(DamageFromAttack(),100),enemy.Stats.CurrentHealth);
    }
    else throw new ArgumentException("Unknown case " + scenario);
}
catch (Exception e) { failures.Add("exception"); checks["exception"] = new { passed = false, observed = e.ToString() }; }
Check("no_script_errors", errors.Messages.Count == 0, errors.Messages);
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
File.WriteAllText(args[1], JsonSerializer.Serialize(new { engineAssemblyPath=typeof(Game).Assembly.Location, engineSha256=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(typeof(Game).Assembly.Location))), expectedItemStats=JsonNode.Parse(File.ReadAllText("tools/StrategicItemTests/Attack/sources/riot-items-4.20.1-selected.json")), champion = model, scenario, passed_all = failures.Count == 0, failures, checks }, new JsonSerializerOptions { WriteIndented = true }));
return failures.Count == 0 ? 0 : 1;
sealed class StrategicAttackErrorCounter : log4net.Appender.AppenderSkeleton
{
    public List<string> Messages { get; } = new();
    protected override void Append(log4net.Core.LoggingEvent log) { if (log.Level >= log4net.Core.Level.Error) Messages.Add(log.RenderedMessage + " " + log.GetExceptionString()); }
}
