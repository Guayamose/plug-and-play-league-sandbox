using System.Globalization;
using System.Numerics;
using System.Text.Json;
using GameServerCore.Enums;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
if (args.Length < 3) { Console.Error.WriteLine("WarwickTests <config> <results> <port> [q|passive|w|e|r|r2|r3|r_interrupt|r_death|r_targetdeath|negative]"); return 2; }
var errors = new WarwickErrorCounter();
_ = LeagueSandbox.GameServer.Logging.LoggerProvider.GetLogger();
foreach (var repository in log4net.LogManager.GetAllRepositories())
    if (repository is log4net.Repository.Hierarchy.Hierarchy hierarchy) { hierarchy.Root.AddAppender(errors); hierarchy.Configured = true; }
var checks = new Dictionary<string, object>();
var failed = new List<string>();
void Check(string key, bool passed, object observed)
{ checks[key] = new { passed, observed }; if (!passed) failed.Add(key); Console.WriteLine($"WARWICK {key}: {passed} {JsonSerializer.Serialize(observed)}"); }
bool Near(float actual, float expected, float tolerance = .03f) => Math.Abs(actual - expected) <= tolerance;
try
{
    var launcher = new GameServerLauncher(ushort.Parse(args[2]), File.ReadAllText(args[0]));
    var game = launcher.game;
    var players = game.PlayerManager.GetPlayers().Select(x => x.Champion).ToArray();
    var ww = players.First(x => x.Model == "Warwick" && x.Team == TeamId.TEAM_BLUE);
    var enemy = players.First(x => x.Team == TeamId.TEAM_PURPLE);
    var ally = players.First(x => x != ww && x.Team == ww.Team);
    game.Start();
    // Fixtures only: high HP/mana, zero regeneration/resists, idle AI, fixed positions.
    foreach (var champion in players)
    {
        champion.PauseAI(true);
        champion.UpdateMoveOrder(OrderType.Hold, true);
        champion.Stats.HealthPoints.BaseValue = 10000;
        champion.Stats.ManaPoints.BaseValue = 10000;
        champion.Stats.HealthRegeneration.BaseValue = 0;
        champion.Stats.HealthRegeneration.FlatBonus = 0;
        champion.Stats.ManaRegeneration.BaseValue = 0;
        champion.Stats.MagicResist.BaseValue = 0;
        champion.Stats.Armor.BaseValue = 0;
        champion.Stats.LifeSteal.BaseValue = 0;
        champion.Stats.CurrentHealth = 10000;
        champion.Stats.CurrentMana = 10000;
    }
    ww.SetPosition(new Vector2(7000, 7000)); enemy.SetPosition(new Vector2(7200, 7000)); ally.SetPosition(new Vector2(7100, 7100));
    void Advance(float milliseconds)
    { for (float elapsed = 0; elapsed < milliseconds; elapsed += 25) game.Update(Math.Min(25, milliseconds - elapsed)); }
    void Rank(Spell spell, int rank) { while (spell.CastInfo.SpellLevel < rank) spell.LevelUp(); }
    bool Cast(int slot, AttackableUnit? target = null)
    {
        var s = ww.Spells[(byte)slot];
        return ww.CanCast(s) && s.Cast(target?.Position ?? ww.Position, target?.Position ?? ww.Position, target);
    }
    void Reset(Spell spell) { spell.SetCooldown(0, true); ww.Stats.CurrentMana = 10000; ww.SetTargetUnit(null, true); ww.UpdateMoveOrder(OrderType.Hold, true); }
    Monster MonsterFixture()
    {
        var position = ww.Position + new Vector2(250, 0);
        var camp = ApiMapFunctionManager.CreateJungleCamp(new Vector3(position.X, 0, position.Y), 99, TeamId.TEAM_NEUTRAL, "Camp", 999999);
        var monster = ApiMapFunctionManager.CreateJungleMonster("WarwickTestMonster", "SRU_Blue", position, Vector3.UnitX, camp);
        game.ObjectManager.AddObject(monster);
        monster.PauseAI(true);
        return monster;
    }
    Advance(100);
    var testCase = args.Length > 3 ? args[3] : "q";
    if (testCase == "q")
    {
        ww.Stats.AbilityPower.BaseValue = 100;
        for (int rank = 1; rank <= 5; rank++)
        {
            var q = ww.Spells[0]; Rank(q, rank); Reset(q);
            enemy.Stats.CurrentHealth = 10000; ww.Stats.CurrentHealth = 1000;
            var accepted = Cast(0, enemy); var mana = ww.Stats.CurrentMana;
            Advance(350);
            var expected = 10000 * (.06f + .02f * rank) + 100;
            Check($"q_rank{rank}_damage_heal_cost", accepted && Near(10000 - enemy.Stats.CurrentHealth, expected)
                && Near(ww.Stats.CurrentHealth - 1000, expected * .8f) && Near(10000 - mana, 60 + 10 * rank),
                new { accepted, damage = 10000 - enemy.Stats.CurrentHealth, heal = ww.Stats.CurrentHealth - 1000, mana = 10000 - mana, expected });
            Check($"q_rank{rank}_cooldown", q.State == SpellState.STATE_COOLDOWN && q.CurrentCooldown > 10 - rank - .5f, new { q.State, q.CurrentCooldown });
            Check($"q_rank{rank}_blocks_repeat", !Cast(0, enemy), q.CurrentCooldown);
        }
        var monster = MonsterFixture();
        Check("monster_fixture_exists", monster != null, new { exists = monster != null });
        if (monster != null)
        {
            monster.PauseAI(true); monster.SetPosition(ww.Position + new Vector2(200, 0)); monster.Stats.HealthPoints.BaseValue = 20000;
            monster.Stats.CurrentHealth = 20000; monster.Stats.MagicResist.BaseValue = 0; Reset(ww.Spells[0]);
            var accepted = Cast(0, monster); Advance(350);
            Check("q_monster_flat_only", accepted && Near(20000 - monster.Stats.CurrentHealth, 375), new { accepted, damage = 20000 - monster.Stats.CurrentHealth });
        }
    }
    else if (testCase == "passive")
    {
        // Real basic-attack cast and impact; stop target acquisition after the impact.
        int impacts = 0; float magic = 0;
        ApiEventManager.OnHitUnit.AddListener(checks, ww, (DamageData _) => impacts++);
        ApiEventManager.OnTakeDamage.AddListener(checks, enemy, (DamageData data) => { if (data.DamageType == DamageType.DAMAGE_TYPE_MAGICAL) magic += data.HealthDamage; });
        void Attack(AttackableUnit? victim = null)
        {
            victim ??= enemy;
            ww.AutoAttackSpell.SetSpellState(SpellState.STATE_READY);
            ww.AutoAttackSpell.Cast(victim.Position, victim.Position, victim);
            var before = impacts;
            for (int i = 0; i < 100 && impacts == before; i++) Advance(25);
            ww.SetTargetUnit(null, true); ww.UpdateMoveOrder(OrderType.Hold, true); ww.CancelAutoAttack(true, true);
        }
        enemy.SetPosition(ww.Position + new Vector2(100, 0)); ww.Stats.CurrentHealth = 1000;
        for (int i = 1; i <= 4; i++) { var before = magic; Attack(); Check($"passive_stack{i}", Near(magic - before, 3 * Math.Min(i, 3)), new { damage = magic - before, impacts }); }
        Advance(4100); var old = magic; Attack(); Check("passive_expires_4sec", Near(magic - old, 3), magic - old);
        ww.Stats.Level = 18; Advance(4100); old = magic; Attack(); Check("passive_level18", Near(magic - old, 16), magic - old);
        Advance(4100); enemy.Stats.MagicResist.BaseValue = 100; ww.Stats.CurrentHealth = 1000; old = magic;
        Attack(); Check("passive_mr_damage_and_heal", Near(magic - old, 8) && Near(ww.Stats.CurrentHealth - 1000, 8), new { damage = magic - old, heal = ww.Stats.CurrentHealth - 1000 });
        var turret = game.ObjectManager.GetObjects().Values.OfType<BaseTurret>().First(x => x.Team != ww.Team && x.Team != TeamId.TEAM_NEUTRAL && !game.ProtectionManager.IsProtectionActive(x));
        turret.PauseAI(true); ww.SetPosition(turret.Position + new Vector2(100, 0)); Advance(100); ww.Stats.CurrentHealth = 1000;
        float turretMagic = 0;
        ApiEventManager.OnTakeDamage.AddListener(checks, turret, (DamageData d) => { if (d.DamageType == DamageType.DAMAGE_TYPE_MAGICAL) turretMagic += d.HealthDamage; });
        var beforeTurretHit = impacts; Attack(turret);
        Check("passive_excludes_turret", impacts == beforeTurretHit + 1 && Near(turretMagic, 0) && Near(ww.Stats.CurrentHealth, 1000), new { impacts, beforeTurretHit, turretMagic, ww.Stats.CurrentHealth });
    }
    else if (testCase == "w")
    {
        // Real level growth and item-style additive AS modifiers must compose with W.
        for (int i = 0; i < 17; i++) { ww.LevelUp(true); ally.LevelUp(true); }
        var selfItem = new StatsModifier(); selfItem.AttackSpeed.PercentBaseBonus = .3f; ww.AddStatModifier(selfItem);
        var allyItem = new StatsModifier(); allyItem.AttackSpeed.PercentBaseBonus = .2f; ally.AddStatModifier(allyItem);
        var baseline = ww.Stats.AttackSpeedMultiplier.Total; var allyBase = ally.Stats.AttackSpeedMultiplier.Total;
        Check("w_growth_item_fixture", baseline > 1.3f && allyBase > 1.2f, new { baseline, allyBase, level = ww.Stats.Level });
        var w = ww.Spells[1]; Rank(w, 1); Check("w_accepted", Cast(1), new { w.State }); Advance(100);
        Check("w_self_40_ally20", Near(ww.Stats.AttackSpeedMultiplier.Total - baseline, .4f) && Near(ally.Stats.AttackSpeedMultiplier.Total - allyBase, .2f),
            new { self = ww.Stats.AttackSpeedMultiplier.Total - baseline, ally = ally.Stats.AttackSpeedMultiplier.Total - allyBase });
        Advance(9800); Check("w_present_until10s", ww.HasBuff("WarwickHuntersCall"), new { active = ww.HasBuff("WarwickHuntersCall") });
        Advance(200); Check("w_expires_without_residual", !ww.HasBuff("WarwickHuntersCall") && Near(ww.Stats.AttackSpeedMultiplier.Total, baseline) && Near(ally.Stats.AttackSpeedMultiplier.Total, allyBase), new { ww.Stats.AttackSpeedMultiplier.Total, baseline });
        for (int rank = 2; rank <= 5; rank++)
        {
            Rank(w, rank); Reset(w); Cast(1); Advance(100);
            var expected = .3f + .1f * rank;
            Check($"w_rank{rank}", Near(ww.Stats.AttackSpeedMultiplier.Total - baseline, expected) && Near(ally.Stats.AttackSpeedMultiplier.Total - allyBase, expected * .5f), new { self = ww.Stats.AttackSpeedMultiplier.Total - baseline, ally = ally.Stats.AttackSpeedMultiplier.Total - allyBase, expected });
            Advance(10000);
        }
    }
    else if (testCase == "e")
    {
        var e = ww.Spells[2]; Rank(e, 1); enemy.SetPosition(ww.Position + new Vector2(1400, 0)); enemy.Stats.CurrentHealth = 4999; Advance(100);
        Check("e_default_enabled_under50", ww.HasBuff("WarwickBloodScentSpeed"), ww.Stats.MoveSpeed.PercentBonus);
        enemy.Stats.CurrentHealth = 5000; Advance(2100); Check("e_exact50_excluded", !ww.HasBuff("WarwickBloodScentSpeed"), new { enemy.Stats.CurrentHealth });
        enemy.Stats.CurrentHealth = 4999; enemy.SetPosition(ww.Position + new Vector2(1600, 0)); Advance(2100);
        Check("e_rank1_outside1500", !ww.HasBuff("WarwickBloodScentSpeed"), new { enemy.Position });
        Rank(e, 2); Advance(2100); Check("e_rank2_range2300", ww.HasBuff("WarwickBloodScentSpeed"), ww.Stats.MoveSpeed.PercentBonus);
        Check("e_toggleoff_accepted", Cast(2), e.State); Advance(100); Check("e_toggleoff_cleans", !ww.HasBuff("WarwickBloodScentSpeed"), new { active = ww.HasBuff("WarwickBloodScentSpeed") });
        Advance(600); Cast(2); enemy.Stats.CurrentHealth = 10000; ally.Stats.CurrentHealth = 1;
        var monster = MonsterFixture(); monster.SetPosition(ww.Position + new Vector2(300, 0)); monster.Stats.CurrentHealth = 1;
        Advance(2100); Check("e_ignores_ally_and_monster", !ww.HasBuff("WarwickBloodScentSpeed"), new { active = ww.HasBuff("WarwickBloodScentSpeed") });
        Rank(e, 5); enemy.SetPosition(ww.Position + new Vector2(4600, 0)); enemy.Stats.CurrentHealth = 4999; Advance(2100);
        Check("e_rank5_range_and_speed", ww.HasBuff("WarwickBloodScentSpeed") && Near(ww.Stats.MoveSpeed.PercentBonus, .4f), ww.Stats.MoveSpeed.PercentBonus);
    }
    else if (testCase.StartsWith("r"))
    {
        var rank = testCase == "r2" ? 2 : testCase == "r3" ? 3 : 1;
        var r = ww.Spells[3]; Rank(r, rank); ww.Stats.AttackDamage.FlatBonus = 100; ww.Stats.CurrentHealth = 1000;
        int hits = 0; float magicDamage = 0;
        ApiEventManager.OnHitUnit.AddListener(checks, ww, (DamageData d) => { if (d.Target == enemy) hits++; });
        ApiEventManager.OnTakeDamage.AddListener(checks, enemy, (DamageData d) => { if (d.Attacker == ww) magicDamage += d.HealthDamage; });
        var accepted = Cast(3, enemy); Advance(50);
        Check("r_enters_channel_and_suppression", accepted && r.State == SpellState.STATE_CHANNELING && enemy.Status.HasFlag(StatusFlags.Suppressed), new { accepted, r.State, enemy.Status, hits });
        Check("r_lifesteal_bonus", Near(ww.Stats.LifeSteal.Total, .3f), ww.Stats.LifeSteal.Total);
        if (testCase == "r_interrupt")
        {
            ApiFunctionManager.AddBuff("Stun", 3, 1, r, ww, enemy);
            Advance(100); var before = hits; Advance(2200);
            Check("r_interrupt_stops_hits_cleans", before == hits && hits < 5 && !enemy.HasBuff("WarwickDuressSuppression") && Near(ww.Stats.LifeSteal.Total, 0), new { before, hits, enemy.Status, ww.Stats.LifeSteal.Total });
            Check("r_interrupt_preserves_cooldown", r.State == SpellState.STATE_COOLDOWN && r.CurrentCooldown > 100, new { r.State, r.CurrentCooldown });
        }
        else if (testCase == "r_death" || testCase == "r_targetdeath")
        {
            var victim = testCase == "r_death" ? ww : enemy;
            victim.TakeDamage(victim == ww ? enemy : ww, 999999, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_SPELL, false);
            Advance(100); var before = hits; Advance(2200);
            Check("r_death_stops_hits_cleans", hits == before && hits < 5 && !enemy.HasBuff("WarwickDuressSuppression") && Near(ww.Stats.LifeSteal.Total, 0), new { hits, before, enemy.Status, ww.Stats.LifeSteal.Total });
        }
        else
        {
            ApiFunctionManager.AddBuff("Stun", 3, 1, r, enemy, ally);
            Advance(1800);
            // Main R plus passive3+6+9+9+9, zero resists; five real OnHitUnit dispatches.
            var expectedMain = 165 + 85 * rank + 200;
            Check("r_five_hits_damage_passive", hits == 5 && Near(magicDamage, expectedMain + 36), new { hits, magicDamage, expectedMain });
            Check("r_cleanup_and_cooldown", !enemy.HasBuff("WarwickDuressSuppression") && Near(ww.Stats.LifeSteal.Total, 0) && r.State == SpellState.STATE_COOLDOWN, new { enemy.Status, ww.Stats.LifeSteal.Total, r.State, r.CurrentCooldown });
            Check("r_cleanup_preserves_other_cc", enemy.Status.HasFlag(StatusFlags.Stunned) && !enemy.CanMove(), enemy.Status);
            Check("r_heals_lifesteal_plus_passive", Near(ww.Stats.CurrentHealth - 1000, expectedMain * .3f + 36), new { heal = ww.Stats.CurrentHealth - 1000 });
        }
    }
    else if (testCase == "negative")
    {
        Rank(ww.Spells[0], 1); Rank(ww.Spells[3], 1);
        var health = ally.Stats.CurrentHealth;
        var mana = ww.Stats.CurrentMana;
        var q = Cast(0, ally); Advance(350); Check("q_ally_rejected_without_cost", !q && Near(ally.Stats.CurrentHealth, health) && Near(ww.Stats.CurrentMana, mana), new { accepted = q, damage = health - ally.Stats.CurrentHealth, manaCost = mana - ww.Stats.CurrentMana });
        var r = Cast(3, ally); Advance(350); Check("r_ally_rejected_without_cost", !r && !ally.HasBuff("WarwickDuressSuppression") && Near(ally.Stats.CurrentHealth, health) && Near(ww.Stats.CurrentMana, mana), new { accepted = r, damage = health - ally.Stats.CurrentHealth, manaCost = mana - ww.Stats.CurrentMana });
        Reset(ww.Spells[0]); ww.Stats.CurrentMana = 0; Check("q_zero_mana_rejected", !Cast(0, enemy), ww.Stats.CurrentMana);
    }
    else throw new ArgumentException("Unknown case: " + testCase);
    game.Stop();
}
catch (Exception ex) { Check("exception", false, ex.ToString()); }
Check("no_script_runtime_errors", errors.Messages.Count == 0, errors.Messages);
File.WriteAllText(args[1], JsonSerializer.Serialize(new { passed_all = failed.Count == 0, checks, failed }, new JsonSerializerOptions { WriteIndented = true }));
return failed.Count == 0 ? 0 : 1;

sealed class WarwickErrorCounter : log4net.Appender.AppenderSkeleton
{
    public List<string> Messages { get; } = new();
    protected override void Append(log4net.Core.LoggingEvent log)
    { if (log.Level >= log4net.Core.Level.Error) Messages.Add(log.RenderedMessage + " " + log.GetExceptionString()); }
}
