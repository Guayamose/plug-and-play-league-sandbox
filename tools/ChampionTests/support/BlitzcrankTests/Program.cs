using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using GameServerCore.Enums;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
if (args.Length < 2) return 2;
var testCase = args.Length > 3 ? args[3] : "q";
var checks = new Dictionary<string, object>();
var failures = new List<string>();
void Check(string key, bool ok, object observed) { checks[key] = new { passed = ok, observed }; if (!ok) failures.Add(key); Console.WriteLine($"BLITZ {key} {(ok ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed)}"); }
bool Near(float a, float b, float tolerance = .1f) => Math.Abs(a - b) <= tolerance;
try
{
 var cfg = JsonNode.Parse(File.ReadAllText(args[0]))!;
 var roster = cfg["players"]!.AsArray();
 roster[0]!["champion"] = "Blitzcrank"; roster[1]!["champion"] = "Blitzcrank";
 var launcher = new GameServerLauncher(args.Length > 2 ? ushort.Parse(args[2]) : (ushort)55164, cfg.ToJsonString());
 var game = launcher.game; game.Start(); game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled = false;
 var players = game.PlayerManager.GetPlayers().ToArray();
 var blitz = players[0].Champion; var other = players[1].Champion;
 var enemy = players.First(x => x.Team != players[0].Team).Champion;
 var enemy2 = players.Where(x => x.Team != players[0].Team).Skip(1).First().Champion;
 foreach (var p in players) { var c = p.Champion; c.SetPosition(new Vector2(5000 + p.PlayerId * 30, 5000)); c.Stats.HealthPoints.BaseValue = 10000; c.Stats.CurrentHealth = 10000; c.Stats.HealthRegeneration.BaseValue = 0; c.Stats.ManaPoints.BaseValue = 1000; c.Stats.CurrentMana = 1000; c.Stats.ManaRegeneration.BaseValue = 0; c.Stats.Armor.BaseValue = 0; c.Stats.MagicResist.BaseValue = 0; }
 var origin = new Vector2(7000, 7000); blitz.SetPosition(origin); other.SetPosition(new Vector2(5000, 5500)); enemy.SetPosition(origin + new Vector2(450, 0)); enemy2.SetPosition(origin + new Vector2(800, 0));
 blitz.Stats.AttackDamage.BaseValue = 100; blitz.Stats.AbilityPower.BaseValue = 100;
 void Advance(float ms) { while (ms > 0) { var step = Math.Min(25, ms); game.Update(step); ms -= step; } }
 void Rank(int slot, int rank) { var spell = blitz.Spells[(short)slot]; while (spell.CastInfo.SpellLevel < rank) spell.LevelUp(); spell.SetCooldown(0); }
 bool Cast(int slot, Vector2? position = null) { var spell = blitz.Spells[(short)slot]; var p = position ?? blitz.Position; return blitz.CanCast(spell) && spell.Cast(p, p); }
 Advance(50);
 float hp, mana;
 if (testCase is "q" or "q_rank5")
 {
  Rank(0, testCase == "q_rank5" ? 5 : 1); hp = enemy.Stats.CurrentHealth; var backHp = enemy2.Stats.CurrentHealth; mana = blitz.Stats.CurrentMana;
  Check("q_cast", Cast(0, enemy.Position), new { spell = blitz.Spells[0].SpellName }); for (var elapsed = 0; elapsed < 1500 && Near(hp, enemy.Stats.CurrentHealth); elapsed += 25) Advance(25);
  Check("q_damage_cost_pull_cc", Near(hp - enemy.Stats.CurrentHealth, testCase == "q_rank5" ? 400 : 180) && Near(mana - blitz.Stats.CurrentMana, 100) && !enemy.CanCast() && enemy.Position.X < 7450, new { damage = hp - enemy.Stats.CurrentHealth, cost = mana - blitz.Stats.CurrentMana, position = enemy.Position, status = enemy.Status.ToString() });
  Advance(900); blitz.CancelAutoAttack(true, true); blitz.SetTargetUnit(null, true);
  Check("q_first_collision_only", Near(enemy2.Stats.CurrentHealth, backHp), new { backDamage = backHp - enemy2.Stats.CurrentHealth });
  Check("q_pull_and_cc_expire", Vector2.Distance(blitz.Position, enemy.Position) < 140 && enemy.CanMove() && enemy.CanCast(), new { distance = Vector2.Distance(blitz.Position, enemy.Position), status = enemy.Status.ToString() });
  Check("q_cooldown_rejected", !Cast(0, enemy.Position), new { blitz.Spells[0].CurrentCooldown });
 }
 else if (testCase is "w" or "w_rank5")
 {
  Rank(1, testCase == "w_rank5" ? 5 : 1); var speed = blitz.Stats.MoveSpeed.Total; var attackSpeed = blitz.Stats.AttackSpeedMultiplier.Total; mana = blitz.Stats.CurrentMana;
  Check("w_cast", Cast(1), new { }); Advance(500);
  Check("w_stats_cost", Near(blitz.Stats.MoveSpeed.Total, speed * (testCase == "w_rank5" ? 1.32f : 1.16f)) && Near(blitz.Stats.AttackSpeedMultiplier.Total, attackSpeed + (testCase == "w_rank5" ? .62f : .30f)) && Near(mana - blitz.Stats.CurrentMana, 75), new { speed = blitz.Stats.MoveSpeed.Total, attackSpeed = blitz.Stats.AttackSpeedMultiplier.Total, cost = mana - blitz.Stats.CurrentMana });
  Check("w_instance_isolation", !other.HasBuff("Overdrive"), new { otherSpeed = other.Stats.MoveSpeed.Total });
  Advance(8100); Check("w_expiry_no_later_patch_slow", Near(blitz.Stats.MoveSpeed.Total, speed) && Near(blitz.Stats.AttackSpeedMultiplier.Total, attackSpeed), new { speed = blitz.Stats.MoveSpeed.Total, attackSpeed = blitz.Stats.AttackSpeedMultiplier.Total });
 }
 else if (testCase == "e")
 {
  Rank(2, 1); enemy.SetPosition(origin + new Vector2(100, 0)); mana = blitz.Stats.CurrentMana;
  Check("e_cast", Cast(2), new { }); Advance(500);
  Check("e_armed_cost_recast_reject", blitz.HasBuff("PowerFist") && Near(mana - blitz.Stats.CurrentMana, 25) && !Cast(2), new { armed = blitz.HasBuff("PowerFist"), cost = mana - blitz.Stats.CurrentMana });
  hp = enemy.Stats.CurrentHealth; var positionBeforeE = enemy.Position; var attack = blitz.AutoAttackSpell; Check("e_real_attack_cast", attack.Cast(enemy.Position, enemy.Position, enemy), new { attack.SpellName }); for (var elapsed = 0; elapsed < 1000 && Near(hp, enemy.Stats.CurrentHealth); elapsed += 25) Advance(25);
  Check("e_double_ad_knockup_consumed", Near(hp - enemy.Stats.CurrentHealth, 200) && (blitz.GetBuffWithName("PowerFist") == null || blitz.GetBuffWithName("PowerFist").Elapsed()) && !enemy.CanMove() && blitz.Spells[2].CurrentCooldown > 0, new { damage = hp - enemy.Stats.CurrentHealth, status = enemy.Status.ToString(), blitz.Spells[2].CurrentCooldown });
  Check("e_preserves_xy", Vector2.Distance(enemy.Position, positionBeforeE) < .01f, new { before = positionBeforeE, after = enemy.Position });
  blitz.CancelAutoAttack(true, true); blitz.SetTargetUnit(null, true); Advance(925); Check("e_airborne_until1s", !enemy.CanMove() && Vector2.Distance(enemy.Position, positionBeforeE) < .01f, new { status = enemy.Status.ToString(), position = enemy.Position });
  blitz.CancelAutoAttack(true, true); blitz.SetTargetUnit(null, true); Advance(100); Check("e_cc_expires", enemy.CanMove() && enemy.CanCast(), new { status = enemy.Status.ToString() });
  hp = enemy.Stats.CurrentHealth; blitz.AutoAttackHit(enemy, false); Check("e_next_attack_normal", Near(hp - enemy.Stats.CurrentHealth, 100), new { damage = hp - enemy.Stats.CurrentHealth });
  Advance(9000); Check("e_rearm_after_cd", Cast(2), new { }); Advance(10500); Check("e_unused_expiry_cooldown", !blitz.HasBuff("PowerFist") && blitz.Spells[2].CurrentCooldown > 7, new { blitz.Spells[2].CurrentCooldown });
 }
 else if (testCase is "r" or "r_rank3")
 {
  Rank(3, testCase == "r_rank3" ? 3 : 1); enemy.SetPosition(origin + new Vector2(300, 0)); hp = enemy.Stats.CurrentHealth; Advance(2400);
  Check("r_passive_waits", Near(enemy.Stats.CurrentHealth, hp), new { damage = hp - enemy.Stats.CurrentHealth }); Advance(150);
  Check("r_passive_damage", Near(hp - enemy.Stats.CurrentHealth, testCase == "r_rank3" ? 320 : 120), new { damage = hp - enemy.Stats.CurrentHealth });
  enemy2.SetPosition(origin + new Vector2(580, 0)); hp = enemy.Stats.CurrentHealth; var hp2 = enemy2.Stats.CurrentHealth; mana = blitz.Stats.CurrentMana;
  Check("r_active_cast", Cast(3), new { }); for (var elapsed = 0; elapsed < 1000 && Near(hp, enemy.Stats.CurrentHealth); elapsed += 25) Advance(25);
  Check("r_active_aoe_silence_cost", Near(hp - enemy.Stats.CurrentHealth, testCase == "r_rank3" ? 600 : 350) && Near(hp2 - enemy2.Stats.CurrentHealth, testCase == "r_rank3" ? 600 : 350) && !enemy.CanCast() && Near(mana - blitz.Stats.CurrentMana, 100), new { damage = hp - enemy.Stats.CurrentHealth, damage2 = hp2 - enemy2.Stats.CurrentHealth, status = enemy.Status.ToString(), cost = mana - blitz.Stats.CurrentMana });
  Advance(550); Check("r_silence_expires", enemy.CanCast(), new { status = enemy.Status.ToString() }); hp = enemy.Stats.CurrentHealth; Advance(2800); Check("r_passive_disabled_on_cd", Near(hp, enemy.Stats.CurrentHealth), new { damage = hp - enemy.Stats.CurrentHealth });
 }
 else if (testCase is "passive" or "multi")
 {
  blitz.Stats.HealthPoints.BaseValue = 1000; blitz.Stats.CurrentHealth = 300; blitz.Stats.CurrentMana = 400;
  var damage = blitz.TakeDamage(enemy, 150, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
  Check("passive_threshold_current_mana_shield", Near(blitz.Stats.CurrentHealth, 200) && Near(blitz.GetShieldAmount(), 150) && Near(damage.AbsorbedDamage, 50), new { hp = blitz.Stats.CurrentHealth, shield = blitz.GetShieldAmount(), damage.AbsorbedDamage });
  blitz.TakeDamage(enemy, 100, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false); Check("passive_real_absorption", Near(blitz.Stats.CurrentHealth, 200) && Near(blitz.GetShieldAmount(), 50), new { hp = blitz.Stats.CurrentHealth, shield = blitz.GetShieldAmount() });
  other.Stats.HealthPoints.BaseValue = 1000; other.Stats.CurrentHealth = 200; other.Stats.CurrentMana = 600; other.TakeDamage(enemy, 1, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
  Check("passive_instance_isolation", Near(other.GetShieldAmount(), 299) && Near(blitz.GetShieldAmount(), 50), new { first = blitz.GetShieldAmount(), second = other.GetShieldAmount() });
  Advance(10100); Check("passive_expires10s", Near(blitz.GetShieldAmount(), 0) && Near(other.GetShieldAmount(), 0), new { first = blitz.GetShieldAmount(), second = other.GetShieldAmount() });
  blitz.TakeDamage(enemy, 1, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false); Check("passive_no_retrigger_on_cd", Near(blitz.GetShieldAmount(), 0), new { shield = blitz.GetShieldAmount() });
  Advance(80000); blitz.Stats.CurrentHealth = 200; blitz.TakeDamage(enemy, 1, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false); Check("passive_returns90s", Near(blitz.GetShieldAmount(), 199), new { shield = blitz.GetShieldAmount() });
 }
 else if (testCase == "death")
 {
  Rank(1, 1); Rank(2, 1); Check("w_before_death", Cast(1), new { }); Advance(500); Check("e_before_death", Cast(2), new { }); Advance(500);
  blitz.Stats.CurrentMana = 0; blitz.TakeDamage(enemy, 20000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false); Advance(100);
  Check("death_cleans_buffs_and_casts", blitz.IsDead && !blitz.HasBuff("Overdrive") && !blitz.HasBuff("PowerFist") && !Cast(1), new { blitz.IsDead, w = blitz.HasBuff("Overdrive"), e = blitz.HasBuff("PowerFist") });
 }
 else if (testCase == "death_flight")
 {
  Rank(0, 1); hp = enemy.Stats.CurrentHealth; Check("q_before_death", Cast(0, enemy.Position), new { });
  blitz.Stats.CurrentMana = 0; blitz.TakeDamage(enemy, 20000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false); Advance(1200);
  Check("dead_owner_cancels_pending_hook", blitz.IsDead && Near(hp, enemy.Stats.CurrentHealth) && !enemy.HasBuff("RocketGrab2"), new { blitz.IsDead, damage = hp - enemy.Stats.CurrentHealth, status = enemy.Status.ToString() });
 }
 else if (testCase == "negative_ally")
 {
  Rank(0, 1); other.SetPosition(origin + new Vector2(200, 0)); var allyHp = other.Stats.CurrentHealth; hp = enemy.Stats.CurrentHealth;
  Check("q_cast_past_ally", Cast(0, enemy.Position), new { }); for (var elapsed = 0; elapsed < 1500 && Near(hp, enemy.Stats.CurrentHealth); elapsed += 25) Advance(25);
  Check("hook_ignores_ally", Near(allyHp, other.Stats.CurrentHealth) && !other.HasBuff("RocketGrab2") && Near(hp - enemy.Stats.CurrentHealth, 180), new { allyDamage = allyHp - other.Stats.CurrentHealth, enemyDamage = hp - enemy.Stats.CurrentHealth });
 }
 else if (testCase is "negative" or "negative_unlearned" or "negative_mana" or "negative_silence" or "negative_range")
 {
  if (testCase is "negative" or "negative_unlearned") Check("unlearned_rejected", !Cast(0, enemy.Position), new { level = blitz.Spells[0].CastInfo.SpellLevel });
  Rank(0, 1);
  if (testCase is "negative" or "negative_mana") { blitz.Stats.CurrentMana = 0; Check("no_mana_rejected", !Cast(0, enemy.Position), new { }); blitz.Stats.CurrentMana = 1000; }
  if (testCase is "negative" or "negative_silence") { blitz.SetStatus(StatusFlags.Silenced, true); Check("silenced_rejected", !Cast(0, enemy.Position), new { }); blitz.SetStatus(StatusFlags.Silenced, false); }
  if (testCase is "negative" or "negative_range") { enemy.SetPosition(origin + new Vector2(1200, 0)); enemy2.SetPosition(origin + new Vector2(800, 500)); hp = enemy.Stats.CurrentHealth; Check("q_miss_cast", Cast(0, enemy.Position), new { }); Advance(1400); Check("q_distant_untouched", Near(hp, enemy.Stats.CurrentHealth), new { damage = hp - enemy.Stats.CurrentHealth }); }
 }
 else throw new ArgumentException("Unknown test case: " + testCase);
 game.Stop();
}
catch (Exception ex) { failures.Add("exception"); checks["exception"] = ex.ToString(); Console.Error.WriteLine(ex); }
var passed = failures.Count == 0 && checks.Count > 0;
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
File.WriteAllText(args[1], JsonSerializer.Serialize(new { champion = "Blitzcrank", testCase, checks, failures, passed_all = passed }, new JsonSerializerOptions { WriteIndented = true, IncludeFields = true }));
return passed ? 0 : 1;
