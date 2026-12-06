using System.Globalization;
using System.Numerics;
using System.Text.Json;
using GameServerCore.Enums;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using static LeagueSandbox.GameServer.API.ApiFunctionManager;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
if (args.Length < 3) { Console.Error.WriteLine("AmumuTests <config> <results> <port> [case=kit]"); return 2; }
var errors = new AmumuErrorCounter();
_ = LeagueSandbox.GameServer.Logging.LoggerProvider.GetLogger();
foreach (var repository in log4net.LogManager.GetAllRepositories())
    if (repository is log4net.Repository.Hierarchy.Hierarchy hierarchy) { hierarchy.Root.AddAppender(errors); hierarchy.Configured = true; }
var checks = new Dictionary<string, object?>();
var failures = new List<string>();
var scenario = args.Length > 3 ? args[3] : "kit";
void Check(string key, bool ok, object observed)
{
    checks[key] = new { passed = ok, observed };
    if (!ok) failures.Add(key);
    Console.WriteLine($"AMUMU {key} {(ok ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed)}");
}
bool Near(float a, float b, float tolerance = .05f) => Math.Abs(a - b) <= tolerance;
try
{
    var launcher = new GameServerLauncher(ushort.Parse(args[2]), File.ReadAllText(args[0]));
    var game = launcher.game;
    game.Start();
    var players = game.PlayerManager.GetPlayers().ToArray();
    var owner = players.First(p => p.Team == TeamId.TEAM_BLUE).Champion;
    var target = players.First(p => p.Team == TeamId.TEAM_PURPLE).Champion;
    if (owner.Model != "Amumu") throw new InvalidOperationException("Blue player must be Amumu.");
    // Explicit fixtures, independent of player runes and natural champion regeneration.
    void Set(Stat stat, float value) { stat.BaseValue = value; stat.BaseBonus = 0; stat.FlatBonus = 0; stat.PercentBonus = 0; stat.PercentBaseBonus = 0; }
    foreach (var champion in new[] { owner, target })
    {
        Set(champion.Stats.HealthPoints, 10000); Set(champion.Stats.ManaPoints, 10000);
        Set(champion.Stats.Armor, 0); Set(champion.Stats.MagicResist, 0);
        Set(champion.Stats.HealthRegeneration, 0); Set(champion.Stats.ManaRegeneration, 0);
        Set(champion.Stats.AttackDamage, 100); Set(champion.Stats.AbilityPower, champion == owner ? 100 : 0);
        Set(champion.Stats.CriticalChance, 0); Set(champion.Stats.CooldownReduction, 0);
        champion.Stats.CurrentHealth = 10000; champion.Stats.CurrentMana = 10000;
        champion.Stats.Level = 1; champion.SetTargetUnit(null); champion.UpdateMoveOrder(OrderType.Hold, true);
        champion.PauseAI(true);
    }
    owner.TeleportTo(new Vector2(7000, 7000)); target.TeleportTo(new Vector2(7200, 7000));
    foreach (var s in owner.Spells.Where(kv => kv.Key < 4).Select(kv => kv.Value)) s.SetLevel(1);
    void Advance(float milliseconds) { var end = game.GameTime + milliseconds; while (game.GameTime < end) game.Update(Math.Min(25, end - game.GameTime)); }
    // Let spatial/vision state catch up with fixture teleports before the first attack.
    Advance(50);
    game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled = false;
    bool Cast(int slot, Champion? onto = null) => owner.Spells[(short)slot].Cast((onto ?? owner).Position, (onto ?? owner).Position, onto);
    void Attack(Champion attacker, AttackableUnit victim)
    {
        attacker.UpdateMoveOrder(OrderType.Hold, true); attacker.SetTargetUnit(null);
        attacker.AutoAttackSpell.ResetSpellCast();
        var impacts = 0;
        ApiEventManager.OnHitUnit.AddListener(checks, attacker, (GameServerLib.GameObjects.AttackableUnits.DamageData _) => impacts++, true);
        Check("attack_accepted_" + checks.Count, attacker.AutoAttackSpell.Cast(victim.Position, victim.Position, victim), attacker.AutoAttackSpell.SpellName);
        for (var i = 0; i < 60 && impacts == 0; i++) Advance(25);
        Check("attack_impacted_" + checks.Count, impacts == 1, impacts);
        attacker.SetTargetUnit(null); attacker.UpdateMoveOrder(OrderType.Hold, true);
        attacker.CancelAutoAttack(true, true);
    }

    if (scenario == "kit" || scenario == "q")
    {
        var q = owner.Spells[0]; var health = target.Stats.CurrentHealth; var mana = owner.Stats.CurrentMana;
        Check("q_cast", q.Cast(target.Position, target.Position), q.SpellName);
        Check("q_cost", Near(mana - owner.Stats.CurrentMana, 80), new { before = mana, after = owner.Stats.CurrentMana });
        Advance(600);
        Check("q_damage", Near(health - target.Stats.CurrentHealth, 150), new { dealt = health - target.Stats.CurrentHealth, expected = 150 });
        Check("q_stun", !target.CanMove() && !target.CanAttack(), new { target.Status, move = target.CanMove() });
        Check("q_dash", Vector2.Distance(owner.Position, target.Position) < 125, new { owner = owner.Position.ToString(), target = target.Position.ToString() });
        Check("q_cooldown", q.CurrentCooldown > 15 && !q.Cast(target.Position, target.Position), q.CurrentCooldown);
        Advance(1100); Check("q_stun_expired", target.CanMove() && target.CanAttack(), target.Status);
    }
    else if (scenario == "qmiss")
    {
        target.SetPosition(new Vector2(7200, 7500));
        var health = target.Stats.CurrentHealth; var start = owner.Position;
        Check("q_cast", owner.Spells[0].Cast(new Vector2(8000, 7000), new Vector2(8000, 7000)), true);
        Advance(1200);
        Check("q_miss_no_damage_or_dash", Near(health, target.Stats.CurrentHealth) && Vector2.Distance(start, owner.Position) < 1 && !target.HasBuff("Stun"), new { health = target.Stats.CurrentHealth, distance = Vector2.Distance(start, owner.Position) });
    }
    else if (scenario == "passive")
    {
        target.SetPosition(owner.Position + new Vector2(100, 0));
        Attack(owner, target);
        Check("passive_tier1", Near(target.Stats.MagicResist.Total, -15), target.Stats.MagicResist.Total);
        owner.Stats.Level = 7; Attack(owner, target);
        Check("passive_tier7_replaces", Near(target.Stats.MagicResist.Total, -25), target.Stats.MagicResist.Total);
        owner.Stats.Level = 13; Attack(owner, target);
        Check("passive_tier13_replaces", Near(target.Stats.MagicResist.Total, -35), target.Stats.MagicResist.Total);
        Advance(3100); Check("passive_expired", Near(target.Stats.MagicResist.Total, 0) && !target.HasBuff("CursedTouch"), target.Stats.MagicResist.Total);
    }
    else if (scenario == "w")
    {
        var health = target.Stats.CurrentHealth; var mana = owner.Stats.CurrentMana;
        Check("w_on", Cast(1), true); Advance(1000);
        Check("w_damage_two_half_ticks", Near(health - target.Stats.CurrentHealth, 208), new { dealt = health - target.Stats.CurrentHealth, expected = 208 });
        Check("w_drain8_per_second", Near(mana - owner.Stats.CurrentMana, 16), new { spent = mana - owner.Stats.CurrentMana, expected = 16 });
        Advance(40); var offMana = owner.Stats.CurrentMana;
        Check("w_off", Cast(1), true); Advance(20);
        Check("w_off_free", Near(owner.Stats.CurrentMana, offMana), new { before = offMana, after = owner.Stats.CurrentMana });
        health = target.Stats.CurrentHealth; Advance(600);
        Check("w_off_stops_damage", Near(target.Stats.CurrentHealth, health) && !owner.Spells[1].Toggle, target.Stats.CurrentHealth);
        Advance(500); owner.Spells[1].SetCooldown(0); owner.Stats.CurrentMana = 8;
        Check("w_last_mana_on", Cast(1), true); Advance(500);
        Check("w_exhaustion_stops", !owner.HasBuff("AuraofDespair") && !owner.Spells[1].Toggle && owner.Stats.CurrentMana >= 0, new { owner.Stats.CurrentMana, owner.Spells[1].Toggle });
    }
    else if (scenario == "e")
    {
        var health = target.Stats.CurrentHealth; var mana = owner.Stats.CurrentMana;
        Check("e_cast", Cast(2), true); Advance(300);
        Check("e_damage", Near(health - target.Stats.CurrentHealth, 125), health - target.Stats.CurrentHealth);
        Check("e_cost", Near(mana - owner.Stats.CurrentMana, 35), mana - owner.Stats.CurrentMana);
        var cd = owner.Spells[2].CurrentCooldown; var hp = owner.Stats.CurrentHealth; var attackTime = game.GameTime;
        target.SetPosition(owner.Position + new Vector2(100, 0)); Attack(target, owner);
        Check("e_physical_reduction", Near(hp - owner.Stats.CurrentHealth, 98), hp - owner.Stats.CurrentHealth);
        Check("e_cooldown_reduced", Near(cd - owner.Spells[2].CurrentCooldown, .5f + (game.GameTime - attackTime) / 1000f), new { before = cd, after = owner.Spells[2].CurrentCooldown });
        var magicHp = owner.Stats.CurrentHealth;
        var expectedMagic = owner.Stats.GetPostMitigationDamage(10, DamageType.DAMAGE_TYPE_MAGICAL, target);
        owner.TakeDamage(target, 10, DamageType.DAMAGE_TYPE_MAGICAL, DamageSource.DAMAGE_SOURCE_SPELL, false);
        Check("e_does_not_reduce_magic", Near(magicHp - owner.Stats.CurrentHealth, expectedMagic), new { dealt = magicHp - owner.Stats.CurrentHealth, expectedMagic });
    }
    else if (scenario == "r")
    {
        var health = target.Stats.CurrentHealth; var mana = owner.Stats.CurrentMana;
        Check("r_cast", Cast(3), true); Advance(300);
        Check("r_damage", Near(health - target.Stats.CurrentHealth, 230), health - target.Stats.CurrentHealth);
        Check("r_cost", Near(mana - owner.Stats.CurrentMana, 100), mana - owner.Stats.CurrentMana);
        Check("r_root_disarm_allows_cast", !target.CanMove() && !target.CanAttack() && !target.Status.HasFlag(StatusFlags.Stunned) && target.Status.HasFlag(StatusFlags.CanCast), target.Status);
        AddBuff("Stun", 3, 1, owner.Spells[3], target, owner);
        Advance(2100);
        Check("r_expiry_keeps_other_stun", !target.HasBuff("CurseoftheSadMummyCastEffects") && !target.CanMove() && !target.CanAttack(), target.Status);
        Advance(1000); Check("r_and_stun_expire", target.CanMove() && target.CanAttack(), target.Status);
    }
    else if (scenario == "rank5")
    {
        owner.Spells[0].SetLevel(5); owner.Spells[1].SetLevel(5); owner.Spells[2].SetLevel(5); owner.Spells[3].SetLevel(3);
        var hp = target.Stats.CurrentHealth; var mana = owner.Stats.CurrentMana;
        Check("q5_cast", owner.Spells[0].Cast(target.Position, target.Position), true); Advance(600);
        Check("q5_damage_cost_cd", Near(hp - target.Stats.CurrentHealth, 350) && Near(mana - owner.Stats.CurrentMana, 120) && owner.Spells[0].CurrentCooldown > 7,
            new { damage = hp - target.Stats.CurrentHealth, cost = mana - owner.Stats.CurrentMana, cd = owner.Spells[0].CurrentCooldown });
        Advance(1200); owner.SetPosition(new Vector2(7000, 7000)); target.SetPosition(new Vector2(7200, 7000));
        hp = target.Stats.CurrentHealth; mana = owner.Stats.CurrentMana;
        Check("w5_on", Cast(1), true); Advance(1000);
        Check("w5_damage_drain", Near(hp - target.Stats.CurrentHealth, 424) && Near(mana - owner.Stats.CurrentMana, 16), new { damage = hp - target.Stats.CurrentHealth, spent = mana - owner.Stats.CurrentMana });
        Advance(25); Check("w5_off", Cast(1), true);
        hp = target.Stats.CurrentHealth; mana = owner.Stats.CurrentMana;
        Check("e5_cast", Cast(2), true); Advance(300);
        Check("e5_damage_cost", Near(hp - target.Stats.CurrentHealth, 225) && Near(mana - owner.Stats.CurrentMana, 35), new { damage = hp - target.Stats.CurrentHealth, spent = mana - owner.Stats.CurrentMana });
        hp = target.Stats.CurrentHealth; mana = owner.Stats.CurrentMana;
        Check("r3_cast", Cast(3), true); Advance(300);
        Check("r3_damage_cost_cd", Near(hp - target.Stats.CurrentHealth, 430) && Near(mana - owner.Stats.CurrentMana, 200) && owner.Spells[3].CurrentCooldown > 109,
            new { damage = hp - target.Stats.CurrentHealth, spent = mana - owner.Stats.CurrentMana, cd = owner.Spells[3].CurrentCooldown });
    }
    else if (scenario == "negative")
    {
        owner.Stats.CurrentMana = 0;
        Check("no_mana_cast_rejected", !Cast(2), owner.Stats.CurrentMana);
        owner.Stats.CurrentMana = 100;
        owner.Spells[0].SetLevel(0);
        Check("unlearned_cast_rejected", !owner.Spells[0].Cast(target.Position, target.Position), owner.Stats.CurrentMana);
        var hp = target.Stats.CurrentHealth;
        owner.AutoAttackSpell.Cast(target.Position, target.Position, target);
        owner.CancelAutoAttack(true, true); owner.SetTargetUnit(null, true); owner.UpdateMoveOrder(OrderType.Hold, false); Advance(600);
        Check("cancelled_attack_no_passive", Near(target.Stats.CurrentHealth, hp) && !target.HasBuff("CursedTouch"), target.Stats.CurrentHealth);
        owner.TakeDamage(target, 20000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false); Advance(20);
        Check("dead_cast_rejected", owner.IsDead && !Cast(2), owner.IsDead);
    }
    else if (scenario == "structures")
    {
        var turret = game.ObjectManager.GetObjects().Values.OfType<BaseTurret>().First(t => t.Team != owner.Team);
        turret.PauseAI(true); turret.SetTargetUnit(null); turret.UpdateMoveOrder(OrderType.Hold, false);
        owner.SetStatus(StatusFlags.Invulnerable, true);
        owner.TeleportTo(turret.Position + new Vector2(150, 0)); target.TeleportTo(new Vector2(9000, 9000)); Advance(100);
        var hp = turret.Stats.CurrentHealth;
        Check("e_cast_near_turret", Cast(2), true); Advance(300);
        Check("e_excludes_turret", Near(turret.Stats.CurrentHealth, hp), turret.Stats.CurrentHealth);
        Check("w_cast_near_turret", Cast(1), true); Advance(1000);
        Check("w_excludes_turret", Near(turret.Stats.CurrentHealth, hp), turret.Stats.CurrentHealth);
        Check("r_cast_near_turret", Cast(3), true); Advance(300);
        Check("r_excludes_turret_damage_and_cc", Near(turret.Stats.CurrentHealth, hp) && !turret.HasBuff("CurseoftheSadMummyCastEffects"), new { turret.Stats.CurrentHealth, turret.Status });
        var mr = turret.Stats.MagicResist.Total; Attack(owner, turret);
        Check("passive_excludes_turret", Near(turret.Stats.MagicResist.Total, mr) && !turret.HasBuff("CursedTouch"), turret.Stats.MagicResist.Total);
    }
    else if (scenario == "death")
    {
        Check("w_on", Cast(1), true); Advance(500);
        var health = target.Stats.CurrentHealth;
        owner.TakeDamage(target, 20000, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false); Advance(1000);
        Check("death_stops_w", owner.IsDead && !owner.Spells[1].Toggle && !owner.HasBuff("AuraofDespair") && Near(health, target.Stats.CurrentHealth), new { owner.IsDead, owner.Spells[1].Toggle, target.Stats.CurrentHealth });
    }
    else throw new ArgumentException("Unknown scenario: " + scenario);
}
catch (Exception e) { failures.Add("exception"); checks["exception"] = new { passed = false, observed = e.ToString() }; }
Check("no_script_runtime_errors", errors.Messages.Count == 0, errors.Messages);
var result = new { champion = "Amumu", scenario, passed_all = failures.Count == 0, checks, failures };
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
File.WriteAllText(args[1], JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
return failures.Count == 0 ? 0 : 1;

sealed class AmumuErrorCounter : log4net.Appender.AppenderSkeleton
{
    public List<string> Messages { get; } = new();
    protected override void Append(log4net.Core.LoggingEvent log)
    { if (log.Level >= log4net.Core.Level.Error) Messages.Add(log.RenderedMessage + " " + log.GetExceptionString()); }
}
