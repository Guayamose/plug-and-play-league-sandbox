using System.Globalization;
using System.Numerics;
using System.Text.Json;
using GameServerCore.Enums;
using GameServerLib.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.API;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
if (args.Length < 2) return 2;
var errors = new DariusErrorCounter();
_ = LeagueSandbox.GameServer.Logging.LoggerProvider.GetLogger();
foreach (var repository in log4net.LogManager.GetAllRepositories())
    if (repository is log4net.Repository.Hierarchy.Hierarchy hierarchy) { hierarchy.Root.AddAppender(errors); hierarchy.Configured = true; }
var results = new Dictionary<string, object?>();
var failures = new List<string>();
void Check(string key, bool passed, object observed) {
    results[key] = new { passed, observed };
    if (!passed) failures.Add(key);
    Console.WriteLine($"DARIUS {key}: {(passed ? "PASS" : "FAIL")} {JsonSerializer.Serialize(observed)}");
}
try {
    var scenario = args.Length > 3 ? args[3] : "q1";
    var rank = scenario.Length > 1 && char.IsDigit(scenario[^1]) ? scenario[^1] - '0' : 1;
    var launcher = new GameServerLauncher(args.Length > 2 ? ushort.Parse(args[2]) : (ushort)55281, File.ReadAllText(args[0]));
    var game = launcher.game;
    game.Start();
    game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled = false;
    var champions = game.PlayerManager.GetPlayers().Select(x => x.Champion).ToArray();
    var owner = champions.First(x => x.Model == "Darius" && x.Team == TeamId.TEAM_BLUE);
    var targets = champions.Where(x => x.Team == TeamId.TEAM_PURPLE).ToArray();
    var target = targets[0];
    var origin = new Vector2(7500, 7500);
    foreach (var c in champions) {
        c.SetPosition(origin + new Vector2(1500 + Array.IndexOf(champions, c)*100, 0));
        c.Stats.HealthPoints.BaseValue = 10000;
        c.Stats.CurrentHealth = 10000;
        c.Stats.ManaPoints.BaseValue = 10000;
        c.Stats.CurrentMana = 10000;
        c.Stats.HealthRegeneration.BaseValue = 0;
        c.Stats.ManaRegeneration.BaseValue = 0;
        c.Stats.Armor.BaseValue = 0;
        c.Stats.MagicResist.BaseValue = 0;
        c.Stats.CooldownReduction.FlatBonus = 0;
        c.Stats.AttackDamage.BaseValue = 100;
        c.Stats.AttackDamage.FlatBonus = 50;
        c.Stats.CriticalChance.BaseValue = 0;
        c.SetTargetUnit(null);
        c.UpdateMoveOrder(OrderType.Hold, true);
    }
    owner.SetPosition(origin);
    var damage = new List<(float time, DamageData data)>();
    var observer = new object();
    foreach (var t in targets) ApiEventManager.OnTakeDamage.AddListener(observer, t, data => {
        damage.Add((game.GameTime, new DamageData { Attacker=data.Attacker, Target=data.Target, Damage=data.Damage,
            PostMitigationDamage=data.PostMitigationDamage, DamageType=data.DamageType, DamageSource=data.DamageSource, IsAutoAttack=data.IsAutoAttack }));
    });
    void Advance(float duration) { var until=game.GameTime+duration; while(game.GameTime<until) game.Update(Math.Min(25,until-game.GameTime)); }
    void Stop(Champion c) { c.CancelAutoAttack(true, true); c.SetTargetUnit(null); c.SetSpellToCast(null, Vector2.Zero); c.StopMovement(); c.UpdateMoveOrder(OrderType.Hold,true); }
    bool Cast(Spell spell, AttackableUnit? victim=null, Vector2? point=null) {
        var p=point??victim?.Position??owner.Position;
        return owner.CanCast(spell) && spell.Cast(p,p,victim);
    }
    int Stacks(AttackableUnit t) => Convert.ToInt32(owner.CharScript.GetType().GetMethod("GetHemorrhageStacks")!.Invoke(owner.CharScript,new object[]{t}));
    void Attack(Champion victim) {
        Stop(owner); owner.AutoAttackSpell.SetSpellState(SpellState.STATE_READY);
        var before=damage.Count(x=>x.data.IsAutoAttack && x.data.Attacker==owner);
        var accepted=owner.AutoAttackSpell.Cast(victim.Position,victim.Position,victim);
        for(int i=0;i<80 && damage.Count(x=>x.data.IsAutoAttack && x.data.Attacker==owner)==before;i++) Advance(25);
        Stop(owner);
        if(!accepted) throw new InvalidOperationException("Attack rejected");
    }
    Advance(25);
    if (scenario.StartsWith("q")) {
        var q=owner.Spells[0]; q.SetLevel((byte)rank);
        owner.Stats.CurrentHealth=9000;
        target.SetPosition(origin+new Vector2(200,0)); targets[1].SetPosition(origin+new Vector2(350,0)); Advance(25);
        var mana=owner.Stats.CurrentMana;
        var accepted=Cast(q); Advance(500);
        var hits=damage.Where(x=>x.data.DamageType==DamageType.DAMAGE_TYPE_PHYSICAL).ToArray();
        var expected=35+35*rank+35;
        Check("q_cast_cost_cd",accepted && Math.Abs(mana-owner.Stats.CurrentMana-40)<.01f && Math.Abs(q.GetCooldown()-(10-rank))<.01f && q.CurrentCooldown>0,new{accepted,manaSpent=mana-owner.Stats.CurrentMana,q.CurrentCooldown});
        Check("q_inner_outer_once",hits.Length==2 && Math.Abs(hits[0].data.Damage-expected)<.01f && Math.Abs(hits[1].data.Damage-expected*1.5f)<.01f,
            new{rank,expected,actual=hits.Select(x=>new{x.data.Target.NetId,x.data.Damage})});
        Check("q_one_bleed_each",Stacks(target)==1 && Stacks(targets[1])==1,new{inner=Stacks(target),outer=Stacks(targets[1])});
        Check("q_cooldown_blocks",!Cast(q),new{q.State,q.CurrentCooldown});
        Check("q_no_modern_heal",Math.Abs(owner.Stats.CurrentHealth-9000)<.01f,new{owner.Stats.CurrentHealth});
    } else if(scenario.StartsWith("w")) {
        var w=owner.Spells[1];w.SetLevel((byte)rank); target.SetPosition(origin+new Vector2(100,0));
        Attack(target);Attack(target); // two prior stacks, through real attack casts
        var prior=Stacks(target); var move=target.GetMoveSpeed();var attack=target.Stats.AttackSpeedMultiplier.PercentBonus;
        var mana=owner.Stats.CurrentMana;var count=damage.Count;var accepted=Cast(w);Advance(400);
        Check("w_armed",accepted && Math.Abs(mana-owner.Stats.CurrentMana-(25+5*rank))<.01f && owner.HasBuff("DariusNoxianTacticsONH") && Math.Abs(owner.Stats.Range.FlatBonus-50)<.01f,
            new{accepted,range=owner.Stats.Range.Total,manaSpent=mana-owner.Stats.CurrentMana});
        Attack(target);
        var hit=damage.Skip(count).LastOrDefault(x=>x.data.IsAutoAttack).data;
        var slow=.15f+.05f*rank;
        Check("w_damage",hit!=null && Math.Abs(hit.Damage-150*(1+.2f*rank))<.01f,new{rank,actual=hit?.Damage,expected=150*(1+.2f*rank)});
        Check("w_cooldown_per_prior_stack",prior==2 && w.CurrentCooldown>5.8f && w.CurrentCooldown<=6.01f,new{prior,w.CurrentCooldown});
        Check("w_slow_attack_speed",Math.Abs(target.GetMoveSpeed()-move*(1-slow))<.01f && Math.Abs(target.Stats.AttackSpeedMultiplier.PercentBonus-attack+slow)<.001f,
            new{expected=-slow,moveRatio=target.GetMoveSpeed()/move,attackDelta=target.Stats.AttackSpeedMultiplier.PercentBonus-attack});
        Advance(2100);
        Check("w_slow_expires",!target.HasBuff("DariusNoxianTacticsSlow") && Math.Abs(target.Stats.AttackSpeedMultiplier.PercentBonus-attack)<.001f,new{buff=target.HasBuff("DariusNoxianTacticsSlow"),target.Stats.AttackSpeedMultiplier.PercentBonus});
    } else if(scenario.StartsWith("e")) {
        var e=owner.Spells[2];e.SetLevel((byte)rank);Advance(25);
        target.SetPosition(origin+new Vector2(400,0));targets[1].SetPosition(origin+new Vector2(0,400));
        var off=targets[1].Position;var mana=owner.Stats.CurrentMana;var accepted=Cast(e,point:origin+new Vector2(500,0));Advance(900);
        Check("e_passive",Math.Abs(owner.Stats.ArmorPenetration.PercentBonus-.05f*rank)<.001f,new{rank,owner.Stats.ArmorPenetration.PercentBonus});
        Check("e_pull_and_exclusion",accepted && Math.Abs(mana-owner.Stats.CurrentMana-45)<.01f && Math.Abs(e.GetCooldown()-(27-3*rank))<.01f && Vector2.Distance(owner.Position,target.Position)<=160 && Vector2.Distance(off,targets[1].Position)<1,
            new{accepted,pulledDistance=Vector2.Distance(owner.Position,target.Position),offConeMovement=Vector2.Distance(off,targets[1].Position),manaSpent=mana-owner.Stats.CurrentMana});
        Check("e_no_damage_or_bleed",damage.Count==0 && Stacks(target)==0,new{damage=damage.Count,stacks=Stacks(target)});
        target.Stats.Armor.BaseValue=100; Attack(target);
        var hit=damage.LastOrDefault(x=>x.data.IsAutoAttack).data;
        var expected=150*100/(100+100*(1-.05f*rank));
        Check("e_penetration_changes_damage",hit!=null && Math.Abs(hit.PostMitigationDamage-expected)<.01f,new{rank,expected,actual=hit?.PostMitigationDamage});
    } else if(scenario.Length==2 && scenario[0]=='r' && char.IsDigit(scenario[1])) {
        var r=owner.Spells[3];r.SetLevel((byte)rank);target.SetPosition(origin+new Vector2(100,0));
        for(int i=0;i<5;i++)Attack(target);
        var stacks=Stacks(target);var mana=owner.Stats.CurrentMana;var accepted=Cast(r,target);Advance(500);
        var hits=damage.Where(x=>x.data.DamageType==DamageType.DAMAGE_TYPE_TRUE).ToArray();
        var expected=(70+90*rank+37.5f)*2;
        Check("r_stacked_true_damage",accepted && stacks==5 && hits.Length==1 && Math.Abs(hits[0].data.Damage-expected)<.01f,
            new{rank,accepted,stacks,expected,actual=hits.Select(x=>x.data.Damage)});
        Check("r_cost_and_cooldown",Math.Abs(mana-owner.Stats.CurrentMana-100)<.01f && Math.Abs(r.GetCooldown()-(140-20*rank))<.01f && r.CurrentCooldown>70,new{manaSpent=mana-owner.Stats.CurrentMana,r.CurrentCooldown});
    } else if(scenario.StartsWith("resetmana")) {
        // Expected costs come from Riot 4.20 data plus the archived 5.7/5.16 change history.
        // These are ordinary real casts: no refund or free-recast helper is invoked.
        owner.Stats.Level=18; // prevent kill XP level-up mana growth from contaminating the cost measurement
        var r=owner.Spells[3];r.SetLevel((byte)rank);
        target.SetPosition(origin+new Vector2(300,0));target.Stats.CurrentHealth=100;
        owner.Stats.CurrentMana=100;
        var first=Cast(r,target);Advance(500);
        Check("r_first_kill_cost_no_refund",first && target.IsDead && Math.Abs(owner.Stats.CurrentMana)<.01f,
            new{rank,first,target.IsDead,owner.Stats.CurrentMana});
        var second=targets[1];second.SetPosition(owner.Position+new Vector2(250,0));second.Stats.CurrentHealth=100;
        owner.Stats.CurrentMana=99;
        var rejected=Cast(r,second);Advance(25);
        Check("r_recast_requires_100_mana",!rejected && !second.IsDead && Math.Abs(owner.Stats.CurrentMana-99)<.01f && owner.HasBuff("DariusExecuteMulticast"),
            new{rank,accepted=rejected,second.IsDead,owner.Stats.CurrentMana});
        Advance(5000); // distinguish a refreshed window from the first kill's original expiry
        owner.Stats.CurrentMana=100;
        var recast=Cast(r,second);Advance(500);
        Check("r_recast_kill_cost_no_refund",recast && second.IsDead && Math.Abs(owner.Stats.CurrentMana)<.01f && owner.HasBuff("DariusExecuteMulticast"),
            new{rank,recast,second.IsDead,owner.Stats.CurrentMana,r.CurrentCooldown});
        Advance(19000);
        Check("r_recast_refreshes_20_second_window",owner.HasBuff("DariusExecuteMulticast"),new{rank,buff=owner.HasBuff("DariusExecuteMulticast")});
        Advance(1500);
        Check("r_all_ranks_temporary_reset",!owner.HasBuff("DariusExecuteMulticast") && r.CurrentCooldown>0,
            new{rank,buff=owner.HasBuff("DariusExecuteMulticast"),r.CurrentCooldown,historicalCooldownAnchor="unresolved"});
    } else if(scenario=="resetdeath") {
        var r=owner.Spells[3];r.SetLevel(1);target.SetPosition(origin+new Vector2(300,0));target.Stats.CurrentHealth=100;
        var accepted=Cast(r,target);Advance(500);
        var killer=targets[1];killer.SetPosition(owner.Position+new Vector2(100,0));owner.Stats.CurrentHealth=50;
        Advance(25);
        var q=killer.Spells[0];q.SetLevel(1);
        var attack=killer.CanCast(q) && q.Cast(owner.Position,owner.Position,owner);
        for(int i=0;i<80 && !owner.IsDead;i++)Advance(25);
        Stop(killer);
        Check("r_window_persists_through_death",accepted && attack && owner.IsDead && owner.HasBuff("DariusExecuteMulticast"),
            new{accepted,enemyQ=attack,owner.IsDead,owner.Stats.CurrentHealth,buff=owner.HasBuff("DariusExecuteMulticast")});
    } else if(scenario=="reset") {
        var r=owner.Spells[3];r.SetLevel(1);target.SetPosition(origin+new Vector2(300,0));target.Stats.CurrentHealth=100;
        var accepted=Cast(r,target);Advance(500);
        Check("r_kill_resets_for_window",accepted && target.IsDead && owner.HasBuff("DariusExecuteMulticast") && r.State==SpellState.STATE_READY,
            new{accepted,target.IsDead,buff=owner.HasBuff("DariusExecuteMulticast"),r.State,r.CurrentCooldown});
        Advance(20100);
        Check("r_window_expires",!owner.HasBuff("DariusExecuteMulticast") && r.CurrentCooldown>0,
            new{buff=owner.HasBuff("DariusExecuteMulticast"),r.CurrentCooldown,historicalCooldownAnchor="unresolved"});
    } else if(scenario=="negative") {
        var q=owner.Spells[0];
        Check("unlearned_rejected",!Cast(q),new{q.CastInfo.SpellLevel});
        q.SetLevel(1);owner.Stats.CurrentMana=0;
        Check("no_mana_rejected",!Cast(q),new{owner.Stats.CurrentMana});
        owner.Stats.CurrentMana=1000;target.SetPosition(origin+new Vector2(800,0));var r=owner.Spells[3];r.SetLevel(1);
        var accepted=Cast(r,target);Stop(owner);Advance(500);
        Check("r_range_rejected",!accepted && damage.Count==0,new{accepted,damage=damage.Count});
        var ally=champions.First(c=>c!=owner && c.Team==owner.Team);ally.SetPosition(origin+new Vector2(100,0));
        Check("r_ally_rejected",!Cast(r,ally),new{ally.Model,ally.Team});
        owner.SetStatus(StatusFlags.Silenced,true);
        Check("silenced_rejected",!Cast(q),new{owner.Status});
        owner.SetStatus(StatusFlags.Silenced,false);
        target.SetPosition(origin+new Vector2(800,0));q.SetCooldown(0,true);Cast(q);Advance(500);
        Check("q_outside_unchanged",damage.Count==0 && Stacks(target)==0,new{damage=damage.Count,stacks=Stacks(target)});
    } else if(scenario=="isolation") {
        target.SetPosition(origin+new Vector2(100,0));
        Attack(target);Attack(target);
        var other=champions.First(c=>c!=owner && c.Model=="Darius");
        other.SetPosition(origin+new Vector2(0,100));Stop(other);
        var accepted=other.AutoAttackSpell.Cast(target.Position,target.Position,target);
        for(int i=0;i<80 && !damage.Any(x=>x.data.IsAutoAttack && x.data.Attacker==other);i++) Advance(25);
        Stop(other);
        var otherStacks=Convert.ToInt32(other.CharScript.GetType().GetMethod("GetHemorrhageStacks")!.Invoke(other.CharScript,new object[]{target}));
        Check("passive_sources_isolated",accepted && Stacks(target)==2 && otherStacks==1,
            new{accepted,firstStacks=Stacks(target),secondStacks=otherStacks});
        target.GetBuffWithName("DariusHemo").DeactivateBuff();Advance(25);
        otherStacks=Convert.ToInt32(other.CharScript.GetType().GetMethod("GetHemorrhageStacks")!.Invoke(other.CharScript,new object[]{target}));
        Check("passive_dispel_cleans_sources",Stacks(target)==0 && otherStacks==0,new{firstStacks=Stacks(target),secondStacks=otherStacks});
    } else if(scenario=="passivelevels") {
        // Literal independent expected totals from historical-evidence.json, not the script formula.
        var expectedBase=new[]{12,12,15,15,18,18,21,21,24,24,27,27,30,30,33,33,36,36};
        owner.Stats.AttackDamage.FlatBonus=0; // isolate the evidenced base level curve
        target.SetPosition(origin+new Vector2(100,0));
        for(int i=0;i<expectedBase.Length;i++) {
            owner.Stats.Level=(byte)(i+1); // explicit preparation; does not test level-up stat growth
            var before=damage.Count;
            Attack(target);Advance(5100);
            var ticks=damage.Skip(before).Where(x=>x.data.DamageType==DamageType.DAMAGE_TYPE_MAGICAL).ToArray();
            var total=ticks.Sum(x=>x.data.Damage);
            var expected=expectedBase[i];
            Check("passive_total_level_"+(i+1),Math.Abs(total-expected)<.01f && Stacks(target)==0,
                new{level=i+1,expected,actual=total,tickCount=ticks.Length});
        }
    } else if(scenario=="passive") {
        target.SetPosition(origin+new Vector2(100,0));var move=owner.Stats.MoveSpeed.PercentBonus;
        Attack(target);var time=game.GameTime;
        Check("passive_on_impact",Stacks(target)==1 && Math.Abs(owner.Stats.MoveSpeed.PercentBonus-move-.05f)<.001f,new{stacks=Stacks(target),speedBonus=owner.Stats.MoveSpeed.PercentBonus-move});
        Advance(5100);
        var ticks=damage.Where(x=>x.data.DamageType==DamageType.DAMAGE_TYPE_MAGICAL).ToArray();
        // Verify evidenced total only. Record cadence without endorsing its historical accuracy.
        Check("passive_magic_total",Math.Abs(ticks.Sum(x=>x.data.Damage)-27)<.01f,
            new{expectedTotal=27,cadenceHistoricalEvidence="unresolved",ticks=ticks.Select(x=>new{elapsed=x.time-time,x.data.Damage})});
        Check("passive_expiry",Stacks(target)==0 && Math.Abs(owner.Stats.MoveSpeed.PercentBonus-move)<.001f,new{stacks=Stacks(target),speedBonus=owner.Stats.MoveSpeed.PercentBonus-move});
    } else throw new ArgumentException("Unknown case "+scenario);
    results["case"]=scenario;
} catch(Exception e) { failures.Add("exception");results["exception"]=e.ToString();Console.Error.WriteLine(e); }
Check("no_script_runtime_errors", errors.Messages.Count == 0, errors.Messages);
results["failed_checks"]=failures;results["passed_all"]=failures.Count==0;
File.WriteAllText(args[1],JsonSerializer.Serialize(results,new JsonSerializerOptions{WriteIndented=true}));
return failures.Count==0?0:1;

sealed class DariusErrorCounter : log4net.Appender.AppenderSkeleton
{
    public List<string> Messages { get; } = new();
    protected override void Append(log4net.Core.LoggingEvent loggingEvent)
    {
        if (loggingEvent.Level >= log4net.Core.Level.Error)
            Messages.Add(loggingEvent.RenderedMessage + " " + loggingEvent.GetExceptionString());
    }
}






