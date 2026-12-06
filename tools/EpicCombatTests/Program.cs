using System.Collections;
using System.Numerics;
using System.Text.Json;
using GameServerCore.Enums;
using GameServerLib.GameObjects;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.Logging;
using log4net;
using log4net.Repository.Hierarchy;

if (args.Length != 3) { Console.Error.WriteLine("EpicCombatTests <config> <results> <port>"); return 2; }
var checks = new Dictionary<string, object>(); var failed = new List<string>(); var errors = new ErrorCounter();
void Check(string name, bool pass, object observed) { checks[name] = new { passed = pass, observed }; if (!pass) failed.Add(name); Console.WriteLine($"EPIC {name}: {(pass ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed)}"); }
try
{
    _ = LoggerProvider.GetLogger(); errors.ActivateOptions();
    foreach (var repository in LogManager.GetAllRepositories()) if (repository is Hierarchy h) { h.Root.AddAppender(errors); h.Configured = true; }
    var launcher = new GameServerLauncher(ushort.Parse(args[2]), File.ReadAllText(args[0])); var game = launcher.game; game.Start();
    game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled = false;
    var players = game.PlayerManager.GetPlayers().Select(x => x.Champion).ToArray();
    var blue = players.First(x => x.Team == TeamId.TEAM_BLUE); var ally = players.First(x => x.Team == TeamId.TEAM_BLUE && x != blue); var purple = players.First(x => x.Team == TeamId.TEAM_PURPLE);
    foreach (var player in players) { player.SetPosition(game.Map.MapScript.GetFountainPosition(player.Team)); player.Stats.HealthPoints.BaseValue = 100000; player.Stats.CurrentHealth = 100000; player.Stats.HealthRegeneration.BaseValue = 0; }
    var scripts = game.Map.MapScript.GetType().Assembly; var neutral = scripts.GetType("MapScripts.Map11.NeutralMinionSpawn", true)!; var rewards = scripts.GetType("MapScripts.Map11.ObjectiveRewards", true)!;
    var camps = ((IDictionary)neutral.GetField("MonsterCamps")!.GetValue(null)!).Keys.Cast<MonsterCamp>().ToArray();
    var baronCamp = camps.Single(x => x.CampIndex == 12); var dragonCamp = camps.Single(x => x.CampIndex == 6);
    void Spawn(MonsterCamp camp) => neutral.GetMethod("SpawnCamp")!.Invoke(null, new object[] { camp });
    void Step(float duration) { for (float left = duration; left > 0; left -= Math.Min(left, 50)) game.Update(Math.Min(left, 50)); }
    bool Active(AttackableUnit unit, string name) => unit.GetBuffWithName(name) is Buff buff && !buff.Elapsed();
    Vector2 front = Vector2.Normalize(new Vector2(-271.065f, -363.462f));
    Spawn(baronCamp); var baron = baronCamp.Monsters.Single(x => x.Model == "SRU_Baron");
    Check("boss_uses_dedicated_ai", baron.AIScript.GetType().Name == "EpicMonsterAI420", baron.AIScript.GetType().Name);
    var statTable = scripts.GetType("MapScripts.Map11.MonsterDataTable", true)!;
    statTable.GetMethod("UpdateBaronStats")!.Invoke(null, new object[] { baron, 1200000f });
    Check("baron_pre51_stats_at20", baron.Stats.HealthPoints.Total == 11600 && baron.Stats.AttackDamage.Total == 500, new { hp = baron.Stats.HealthPoints.Total, ad = baron.Stats.AttackDamage.Total });
    blue.SetPosition(baron.Position + front * 200); ally.SetPosition(baron.Position + front * 300);
    var hp = blue.Stats.CurrentHealth; var areaHp = ally.Stats.CurrentHealth;
    baron.AutoAttackHit(blue, false);
    var meleeExpected = blue.Stats.GetPostMitigationDamage(650, DamageType.DAMAGE_TYPE_PHYSICAL, baron);
    Check("baron_pre51_melee130percent", Math.Abs(hp - blue.Stats.CurrentHealth - meleeExpected) < .1, new { actual = hp - blue.Stats.CurrentHealth, expected = meleeExpected });
    Check("baron_melee_splashes_350", ally.Stats.CurrentHealth < areaHp, new { before = areaHp, after = ally.Stats.CurrentHealth });
    Check("baron_tank_resistance_corrosion", Active(blue, "BaronCorrosion420") && blue.GetBuffWithName("BaronCorrosion420").StackCount == 2, new { stacks = blue.GetBuffWithName("BaronCorrosion420")?.StackCount });
    var reduced = baron.TakeDamage(blue, 100, DamageType.DAMAGE_TYPE_PHYSICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
    var full = baron.TakeDamage(ally, 100, DamageType.DAMAGE_TYPE_PHYSICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
    Check("baron_voracious_affects_only_damage_to_baron", Math.Abs(reduced.Damage - 50) < .01 && Math.Abs(full.Damage - 100) < .01, new { tank = reduced.Damage, other = full.Damage });
    var trueHit = baron.TakeDamage(blue, 100, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
    Check("baron_voracious_preserves_true_damage", trueHit.PostMitigationDamage == 100, trueHit.PostMitigationDamage);
    purple.SetPosition(blue.Position + new Vector2(30, 0));
    var pvp = purple.TakeDamage(blue, 100, DamageType.DAMAGE_TYPE_PHYSICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
    Check("baron_voracious_does_not_weaken_pvp", pvp.Damage == 100, pvp.Damage);
    purple.SetPosition(game.Map.MapScript.GetFountainPosition(purple.Team));
    blue.SetPosition(baron.Position - front * 400); hp = blue.Stats.CurrentHealth;
    baron.AutoAttackHit(blue, false);
    Check("baron_pre51_rear115percent", Math.Abs(hp - blue.Stats.CurrentHealth - blue.Stats.GetPostMitigationDamage(575, DamageType.DAMAGE_TYPE_PHYSICAL, baron)) < .1, new { actual = hp - blue.Stats.CurrentHealth });
    blue.SetPosition(baron.Position + front * 600); hp = blue.Stats.CurrentHealth;
    var rangedExpected = blue.Stats.GetPostMitigationDamage(500, DamageType.DAMAGE_TYPE_PHYSICAL, baron);
    baron.AutoAttackHit(blue, false);
    Check("baron_ranged100percent", Math.Abs(hp - blue.Stats.CurrentHealth - rangedExpected) < .1, new { actual = hp - blue.Stats.CurrentHealth, expected = rangedExpected });
    blue.SetPosition(baron.Position + front * 200); ally.SetPosition(game.Map.MapScript.GetFountainPosition(ally.Team));
    baron.TakeDamage(blue, 1, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
    // Fourth attack queues a ground-targeted tentacle. This update runs the
    // actual script, knockup, damage and regeneration, without invoking Special.
    baron.AutoAttackHit(blue, false); baron.CharScript.OnUpdate(750);
    Check("baron_fourth_attack_special_knockup", blue.IsAirborne, new { blue.IsAirborne });
    var damageBefore = baron.Stats.CurrentHealth;
    baron.CharScript.OnUpdate(500);
    Check("baron_corruption_ticks_in_real_combat", blue.GetBuffWithName("BaronCorrosion420")?.StackCount >= 3, new { stacks = blue.GetBuffWithName("BaronCorrosion420")?.StackCount });
    blue.SetPosition(game.Map.MapScript.GetFountainPosition(blue.Team));
    Step(1500);
    var reset = (bool)baron.AIScript.GetType().GetProperty("IsResetting")!.GetValue(baron.AIScript)!;
    Check("anchored_baron_resets_when_targets_leave", baron.TargetUnit == null && (reset || baron.Stats.CurrentHealth == baron.Stats.HealthPoints.Total), new { target = baron.TargetUnit?.NetId, reset });
    Check("baron_does_not_instantly_heal_on_reset", baron.Stats.CurrentHealth > damageBefore && baron.Stats.CurrentHealth < baron.Stats.HealthPoints.Total, new { before = damageBefore, after = baron.Stats.CurrentHealth });
    Spawn(dragonCamp); var dragon = dragonCamp.Monsters.Single();
    Check("dragon_uses_dedicated_ai", dragon.AIScript.GetType().Name == "EpicMonsterAI420", dragon.AIScript.GetType().Name);
    Check("dragon_has_implemented_fireball", !dragon.AutoAttackSpell.HasEmptyScript, new { dragon.AutoAttackSpell.SpellName, script = dragon.AutoAttackSpell.Script.GetType().FullName });
    foreach (var item in new[] { (6,75f), (10,155f), (15,255f) })
        Check($"dragon_xp_pool_level{item.Item1}", (float)rewards.GetMethod("DragonExperiencePool")!.Invoke(null, new object[] { item.Item1 })! == item.Item2, item.Item2);
    var catchup = (float)rewards.GetMethod("DragonExperienceMultiplier")!.Invoke(null, new object[] { 10, 8, 8f, 9f })!;
    Check("dragon_xp_catchup_314_rule_halved420_pool", Math.Abs(catchup - 1.85f) < .001, catchup);
    blue.Stats.Level = ally.Stats.Level = purple.Stats.Level = 6;
    // Re-establish an ordinary combat defender after the deliberately durable
    // Baron rule fixtures and fountain updates.
    blue.Stats.HealthPoints.BaseValue = 3000; blue.Stats.CurrentHealth = 3000;
    blue.Stats.Armor.BaseValue = 50; blue.Stats.Armor.FlatBonus = 0; blue.Stats.Armor.BaseBonus = 0;
    blue.SetPosition(dragon.Position + new Vector2(200, 0)); ally.SetPosition(dragon.Position + new Vector2(300, 0));
    var beforeEngage = blue.Stats.CurrentHealth;
    var dragonHits = new List<float>(); var dragonRaw = new List<object>(); var dragonHitOwner = new object();
    ApiEventManager.OnDealDamage.AddListener(dragonHitOwner, dragon, damage => { if (damage.Target == blue) { dragonHits.Add(damage.PostMitigationDamage); dragonRaw.Add(new { damage.Damage, damage.IsAutoAttack, source = damage.DamageSource.ToString(), armor = blue.Stats.Armor.Total, attack = dragon.Stats.AttackDamage.Total }); } });
    dragon.TakeDamage(blue, 1, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
    Check("dragon_legal_damage_engages", (bool)dragon.AIScript.GetType().GetProperty("IsInCombat")!.GetValue(dragon.AIScript)!, new { vision = ApiFunctionManager.UnitHasVision(dragon,blue), target = dragon.TargetUnit?.NetId, dragon.Position, championPosition = blue.Position, hp = dragon.Stats.CurrentHealth });
    Step(700);
    var takeoffs = (int)dragon.CharScript.GetType().GetProperty("Takeoffs")!.GetValue(dragon.CharScript)!;
    Check("dragon_takeoff_channel_has_real_cc", takeoffs == 1 && blue.IsAirborne, new { takeoffs, blue.IsAirborne });
    Step(3500);
    Check("dragon_live_encounter_deals_damage", dragonHits.Any(hit => hit > 100), new { beforeEngage, after = blue.Stats.CurrentHealth, dragonHits, dragonRaw });
    Check("dragon_takeoff_only_once_per_engagement", (int)dragon.CharScript.GetType().GetProperty("Takeoffs")!.GetValue(dragon.CharScript)! == 1, takeoffs);
    var xpBlue = blue.Stats.Experience; var xpAlly = ally.Stats.Experience; var xpEnemy = purple.Stats.Experience;
    dragon.Stats.Level = 6; var gold = blue.Stats.Gold;
    dragon.TakeDamage(blue, 1000000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
    Step(100);
    Check("dragon_real_death_shares_local_xp", blue.Stats.Experience > xpBlue && ally.Stats.Experience > xpAlly && Math.Abs((blue.Stats.Experience-xpBlue)-(ally.Stats.Experience-xpAlly)) < .01, new { killer = blue.Stats.Experience-xpBlue, ally = ally.Stats.Experience-xpAlly });
    Check("dragon_real_death_no_enemy_xp", purple.Stats.Experience == xpEnemy, purple.Stats.Experience-xpEnemy);
    Check("dragon_real_death_reward_buff_and_25gold", Active(blue, "S5Test_DragonSlayerBuff") && blue.Stats.Gold-gold == 25, new { buff = Active(blue,"S5Test_DragonSlayerBuff"), gold = blue.Stats.Gold-gold });
    Check("dragon_camp_real_death_starts_360s_respawn", !dragonCamp.IsAlive && (float)neutral.GetMethod("GetRespawnTimer")!.Invoke(null,new object[]{dragonCamp})! == 360000, new { dragonCamp.IsAlive });
    Spawn(dragonCamp); dragon = dragonCamp.Monsters.Single();
    blue.Stats.HealthPoints.BaseValue = 1500; blue.Stats.CurrentHealth = 1500;
    blue.Stats.Armor.BaseValue = 30; blue.Stats.Armor.FlatBonus = 0;
    blue.Stats.AttackDamage.BaseValue = 70; blue.Stats.AttackDamage.FlatBonus = 0;
    blue.SetPosition(dragon.Position + new Vector2(200, 0));
    ally.SetPosition(game.Map.MapScript.GetFountainPosition(ally.Team));
    for (int tick = 0; tick < 30 && !blue.IsDead && !dragon.IsDead; tick++)
    { if (tick % 2 == 0) blue.AutoAttackHit(dragon, false); Step(1000); }
    Check("unitemized_solo_cannot_ignore_dragon_combat", blue.IsDead && !dragon.IsDead,
        new { championDead = blue.IsDead, dragonDead = dragon.IsDead, dragonHealth = dragon.Stats.CurrentHealth });
    dragon.SetTargetUnit(null); dragon.PauseAI(true); Step(2000);
    var dodgeOwner = new object(); int aimed = 0;
    purple.Stats.HealthPoints.BaseValue = 3000; purple.Stats.CurrentHealth = 3000;
    purple.Stats.Armor.BaseValue = 50; purple.Stats.Armor.FlatBonus = 0;
    purple.SetPosition(dragon.Position + new Vector2(200, 0));
    Step(50);
    foreach (var attack in dragon.Spells.Values.Distinct())
        ApiEventManager.OnLaunchMissile.AddListener(dodgeOwner, attack, (spell, missile) => {
            aimed++; purple.SetPosition(purple.Position + new Vector2(500, 0));
        });
    var purpleHp = purple.Stats.CurrentHealth;
    dragon.SetTargetUnit(purple, true); Step(2000);
    Check("dragon_420_fireball_can_be_dodged", aimed > 0 && Math.Abs(purple.Stats.CurrentHealth - purpleHp) < .1,
        new { aimed, before = purpleHp, after = purple.Stats.CurrentHealth });
    game.Stop();
}
catch (Exception error) { failed.Add("exception"); checks["exception"] = error.ToString(); Console.Error.WriteLine(error); }
Check("no_script_errors", errors.Messages.Count == 0, errors.Messages);
checks["failed_checks"] = failed; checks["passed_all"] = failed.Count == 0;
File.WriteAllText(args[1], JsonSerializer.Serialize(checks, new JsonSerializerOptions { WriteIndented = true })); return failed.Count == 0 ? 0 : 1;

sealed class ErrorCounter : log4net.Appender.AppenderSkeleton
{
    public List<string> Messages { get; } = new();
    protected override void Append(log4net.Core.LoggingEvent entry) { if (entry.Level >= log4net.Core.Level.Error) Messages.Add(entry.RenderedMessage + " " + entry.GetExceptionString()); }
}
