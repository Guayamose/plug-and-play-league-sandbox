using System.Numerics;
using System.Reflection;
using System.Text.Json;
using GameServerCore.Enums;
using GameServerCore.Scripting.CSharp;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;
using LeagueSandbox.GameServer.GameObjects.StatsNS;
using LeagueSandbox.GameServer.Scripting.CSharp;

if (args.Length < 2 || args.Length > 3)
{
    Console.Error.WriteLine("Usage: ChampionLifecycleTests <map11-config.json> <results.json> [port]");
    return 2;
}
var results = new Dictionary<string, object?>();
var failures = new List<string>();
void Check(string name, bool passed, object? observed)
{
    results[name] = new { passed, observed };
    if (!passed) failures.Add(name);
    Console.WriteLine($"LIFECYCLE {name}: {(passed ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed)}");
}
try
{
    var game = new GameServerLauncher(args.Length > 2 ? ushort.Parse(args[2]) : (ushort)55136, File.ReadAllText(args[0]), 17).game;
    if (game.Map?.Id != 11) throw new InvalidOperationException("Map11 required.");
    var blue = game.PlayerManager.GetPlayers().Where(p => p.Team == TeamId.TEAM_BLUE).Select(p => p.Champion).ToArray();
    var victim = game.PlayerManager.GetPlayers().First(p => p.Team == TeamId.TEAM_PURPLE).Champion;
    if (blue.Length < 3) throw new InvalidOperationException("Requires three blue champions and one purple champion.");
    var killer = blue[0];
    var assistant = blue[1];
    var secondAssistant = blue[2];
    game.Start();
    void Time(float ms) => typeof(Game).GetProperty(nameof(Game.GameTime))!.SetValue(game, ms);
    void Prepare()
    {
        victim.Respawn();
        killer.Respawn();
        assistant.Respawn();
        secondAssistant.Respawn();
        victim.KillSpree = victim.DeathSpree = 0;
        victim.Stats.CurrentHealth = victim.Stats.HealthPoints.Total;
        killer.Stats.Experience = assistant.Stats.Experience = 0;
        killer.Stats.Level = assistant.Stats.Level = victim.Stats.Level = 1;
        killer.ChampStats.Assists = assistant.ChampStats.Assists = 0;
        killer.ChampStats.Kills = assistant.ChampStats.Kills = 0;
        secondAssistant.ChampStats.Kills = secondAssistant.ChampStats.Assists = 0;
        secondAssistant.Stats.Experience = 0;
        secondAssistant.Stats.Level = 1;
        killer.SetPosition(new Vector2(7000, 7000), false);
        assistant.SetPosition(new Vector2(7100, 7000), false);
        victim.SetPosition(new Vector2(7200, 7000), false);
        game.Map.MapScript.HasFirstBloodHappened = true;
    }
    void Damage(Champion attacker, float amount) => victim.TakeDamage(attacker, amount,
        DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_ATTACK, false);
    void Kill(Champion attacker)
    {
        Damage(attacker, victim.Stats.CurrentHealth + victim.Shields.Sum(s => s.RemainingAmount) + 1);
        victim.Update(0); // Production death processing, without advancing unrelated world systems.
    }
    var assistEvents = 0;
    var killEvents = 0;
    ApiEventManager.OnAssist.AddListener(results, assistant, _ => assistEvents++);
    ApiEventManager.OnKill.AddListener(results, killer, _ => killEvents++);
    Prepare(); Time(300000);
    var goldKiller = killer.Stats.Gold;
    var goldAssistant = assistant.Stats.Gold;
    Damage(assistant, 1);
    Kill(killer);
    Check("damage_assist_reward_and_event", assistant.ChampStats.Assists == 1 && assistEvents == 1
        && Math.Abs(assistant.Stats.Gold - goldAssistant - 150) < 0.01f,
        new { assistant.ChampStats.Assists, assistEvents, gold = assistant.Stats.Gold - goldAssistant });
    Check("killer_reward_and_shared_local_xp", killer.ChampStats.Kills == 1 && killEvents == 1
        && Math.Abs(killer.Stats.Gold - goldKiller - 300) < 0.01f
        && Math.Abs(killer.Stats.Experience - 77) < 0.01f && Math.Abs(assistant.Stats.Experience - 77) < 0.01f,
        new { killer.ChampStats.Kills, killEvents, gold = killer.Stats.Gold - goldKiller, killerXp = killer.Stats.Experience, assistantXp = assistant.Stats.Experience });
    var deaths = victim.ChampStats.Deaths;
    victim.Die(new DeathData { Unit = victim, Killer = killer });
    Check("death_processing_once", victim.ChampStats.Deaths == deaths && assistEvents == 1 && killEvents == 1, new { victim.ChampStats.Deaths, assistEvents, killEvents });
    Check("level_one_respawn_delay", Math.Abs(victim.RespawnTimer - 7500) < 0.01f, victim.RespawnTimer);
    var maxHealth = victim.Stats.HealthPoints.Total;
    victim.Stats.CurrentMana = 0;
    var resurrects = 0;
    ApiEventManager.OnResurrect.AddListener(results, victim, _ =>
    {
        resurrects++;
        if (victim.IsDead || victim.Stats.CurrentHealth != maxHealth) throw new InvalidOperationException("Resurrect event observed incomplete state.");
    });
    victim.Update(7499);
    Check("respawn_waits_until_deadline", victim.IsDead, new { victim.IsDead, victim.RespawnTimer });
    victim.Update(1);
    Check("respawn_restores_health_resource_position", !victim.IsDead && resurrects == 1
        && victim.Stats.CurrentHealth == maxHealth
        && (victim.Stats.ParType != PrimaryAbilityResourceType.MANA || victim.Stats.CurrentMana == victim.Stats.ManaPoints.Total)
        && Vector2.Distance(victim.Position, victim.GetRespawnPosition()) < 1,
        new { victim.IsDead, resurrects, health = victim.Stats.CurrentHealth, mana = victim.Stats.CurrentMana,
            position = new { victim.Position.X, victim.Position.Y },
            fountain = new { X = victim.GetRespawnPosition().X, Y = victim.GetRespawnPosition().Y } });

    Prepare(); Time(300000);
    Damage(assistant, 1);
    Time(310001);
    Kill(killer);
    Check("stale_damage_does_not_assist", assistant.ChampStats.Assists == 0, assistant.ChampStats.Assists);
    Prepare(); Time(300000);
    Damage(assistant, 0);
    Kill(killer);
    Check("zero_damage_does_not_assist", assistant.ChampStats.Assists == 0, assistant.ChampStats.Assists);
    Prepare(); Time(300000);
    victim.SetStatus(StatusFlags.Invulnerable, true);
    Damage(assistant, 1);
    victim.SetStatus(StatusFlags.Invulnerable, false);
    Kill(killer);
    Check("immune_hit_does_not_assist", assistant.ChampStats.Assists == 0, assistant.ChampStats.Assists);
    Prepare(); Time(300000);
    victim.AddShield(100, 30);
    Damage(assistant, 1);
    Kill(killer);
    Check("absorbed_damage_assists", assistant.ChampStats.Assists == 1, assistant.ChampStats.Assists);
    Prepare(); Time(300000);
    killer.Stats.CurrentHealth -= 20;
    killer.TakeHeal(assistant, 20);
    Kill(killer);
    Check("effective_ally_heal_assists", assistant.ChampStats.Assists == 1, assistant.ChampStats.Assists);
    Prepare(); Time(300000);
    killer.TakeHeal(assistant, 20);
    Kill(killer);
    Check("overheal_does_not_assist", assistant.ChampStats.Assists == 0, assistant.ChampStats.Assists);

    Prepare(); Time(300000);
    Damage(killer, 1);
    victim.TakeDamage(null, victim.Stats.CurrentHealth + 1, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_ATTACK, false);
    victim.Update(0);
    Check("execution_credits_last_champion", killer.ChampStats.Kills == 1, killer.ChampStats.Kills);
    Prepare(); Time(300000);
    Damage(killer, 1);
    Time(315000);
    victim.TakeDamage(null, victim.Stats.CurrentHealth + 1, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_ATTACK, false);
    victim.Update(0);
    Check("execution_window_includes_15s_boundary", killer.ChampStats.Kills == 1, killer.ChampStats.Kills);
    Prepare(); Time(300000);
    Damage(killer, 1);
    Time(315001);
    victim.TakeDamage(null, victim.Stats.CurrentHealth + 1, DamageType.DAMAGE_TYPE_TRUE, DamageSource.DAMAGE_SOURCE_ATTACK, false);
    victim.Update(0);
    Check("execution_window_excludes_stale_hit", killer.ChampStats.Kills == 0, killer.ChampStats.Kills);

    Prepare(); Time(0);
    goldAssistant = assistant.Stats.Gold;
    Damage(assistant, 1); Kill(killer);
    Check("early_assist_pool_25_percent", Math.Abs(assistant.Stats.Gold - goldAssistant - 75) < 0.01f, assistant.Stats.Gold - goldAssistant);
    Prepare(); Time(300000);
    game.Map.MapScript.HasFirstBloodHappened = false;
    goldKiller = killer.Stats.Gold; goldAssistant = assistant.Stats.Gold;
    Damage(assistant, 1); Kill(killer);
    Check("first_blood_bonus_excluded_from_assist_pool", Math.Abs(killer.Stats.Gold - goldKiller - 400) < 0.01f
        && Math.Abs(assistant.Stats.Gold - goldAssistant - 150) < 0.01f,
        new { killerGold = killer.Stats.Gold - goldKiller, assistantGold = assistant.Stats.Gold - goldAssistant });

    Prepare(); Time(300000);
    goldAssistant = assistant.Stats.Gold;
    var secondGold = secondAssistant.Stats.Gold;
    Damage(assistant, 1); Damage(assistant, 1); Damage(secondAssistant, 1); Kill(killer);
    Check("two_assistants_share_pool_and_xp_once_each", assistant.ChampStats.Assists == 1 && secondAssistant.ChampStats.Assists == 1
        && Math.Abs(assistant.Stats.Gold - goldAssistant - 75) < 0.01f
        && Math.Abs(secondAssistant.Stats.Gold - secondGold - 75) < 0.01f
        && Math.Abs(killer.Stats.Experience - 154f / 3) < 0.01f
        && Math.Abs(assistant.Stats.Experience - 154f / 3) < 0.01f
        && Math.Abs(secondAssistant.Stats.Experience - 154f / 3) < 0.01f,
        new { assistantGold = assistant.Stats.Gold - goldAssistant, secondAssistantGold = secondAssistant.Stats.Gold - secondGold,
            killerXp = killer.Stats.Experience, assistantXp = assistant.Stats.Experience, secondAssistantXp = secondAssistant.Stats.Experience });
    Prepare(); Time(300000);
    assistant.ChampStats.Assists = 1;
    goldAssistant = assistant.Stats.Gold;
    Damage(assistant, 1); Kill(killer);
    Check("second_assist_without_kills_receives_30_bonus", assistant.ChampStats.Assists == 2
        && Math.Abs(assistant.Stats.Gold - goldAssistant - 180) < 0.01f,
        new { assistant.ChampStats.Assists, gold = assistant.Stats.Gold - goldAssistant });

    Prepare(); Time(300000);
    var temporary = MakeBuff("LifecycleTemporary", false, victim, killer, game);
    var persistent = MakeBuff("LifecyclePersistent", true, victim, killer, game);
    victim.AddBuff(temporary); victim.AddBuff(persistent);
    var armor = victim.Stats.Armor.Total;
    Kill(killer);
    Check("death_respects_buff_persistence_metadata", temporary.Elapsed() && !persistent.Elapsed()
        && Math.Abs(victim.Stats.Armor.Total - armor + 10) < 0.01f,
        new { temporaryEnded = temporary.Elapsed(), persistentEnded = persistent.Elapsed(), armorBefore = armor, armorAfter = victim.Stats.Armor.Total });
    persistent.DeactivateBuff();
    Prepare();
    var points = killer.SkillPoints;
    killer.AddExperience(279, false);
    Check("xp_below_level_two_threshold", killer.Stats.Level == 1, new { killer.Stats.Level, killer.Stats.Experience });
    killer.AddExperience(1, false);
    Check("xp_exact_level_two_threshold", killer.Stats.Level == 2 && killer.SkillPoints == points + 1,
        new { killer.Stats.Level, killer.Stats.Experience, killer.SkillPoints });
    ApiEventManager.RemoveAllListenersForOwner(results);
}
catch (Exception e) { failures.Add("exception"); results["exception"] = e.ToString(); Console.Error.WriteLine(e); }
results["failed_checks"] = failures;
results["passed_all"] = failures.Count == 0;
File.WriteAllText(args[1], JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }));
return failures.Count == 0 ? 0 : 1;

static Buff MakeBuff(string name, bool persistent, Champion victim, Champion source, Game game)
{
    var buff = new Buff(game, name, 30, 1, null, victim, source);
    typeof(Buff).GetProperty(nameof(Buff.BuffScript))!.SetValue(buff, new LifecycleBuff(persistent));
    typeof(Buff).GetField("<IsHidden>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(buff, true);
    return buff;
}
sealed class LifecycleBuff : IBuffGameScript
{
    public BuffScriptMetaData BuffMetaData { get; }
    public StatsModifier StatsModifier { get; } = new StatsModifier();
    public LifecycleBuff(bool persistent)
    {
        BuffMetaData = new BuffScriptMetaData { IsHidden = true, PersistsThroughDeath = persistent };
        StatsModifier.Armor.FlatBonus = 10;
    }
    public void OnActivate(LeagueSandbox.GameServer.GameObjects.AttackableUnits.AttackableUnit target, Buff buff, Spell spell) => target.AddStatModifier(StatsModifier);
}
