using System.Collections;
using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;

// Diagnostic observer ONLY. All actions and clock updates remain inside the
// unchanged Worker.Run JSONL loop. No gameplay setter/action/timer is invoked.
// Post-resolution event observers append facts; they never modify DamageData.
// Privileged data goes only to a separate file, never to the policy protocol.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
if (args.Length < 4 || args[0] != "--worker-dll" || args[2] != "--audit")
    throw new ArgumentException("--worker-dll path --audit file [normal worker arguments]");
var workerPath = Path.GetFullPath(args[1]);
var workerDirectory = Path.GetDirectoryName(workerPath)!;
AssemblyLoadContext.Default.Resolving += (_, name) => {
    var file = Path.Combine(workerDirectory, name.Name + ".dll");
    return File.Exists(file) ? AssemblyLoadContext.Default.LoadFromAssemblyPath(file) : null;
};
var protocol = Console.Out;
Console.SetOut(Console.Error);
var assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(workerPath);
var type = assembly.GetType("Worker", true)!;
#if SCENARIO_LAYOUT
if (args.Length < 6 || args[4] != "--layout") throw new ArgumentException("Seeded fixture requires --layout file.");
var layout = JsonDocument.Parse(File.ReadAllText(args[5])).RootElement.Clone();
bool placed = false;
void PlaceOnce(object game) {
    if (placed) return;
    if (Convert.ToSingle(game.GetType().GetProperty("GameTime")!.GetValue(game)) != 0 || (bool)game.GetType().GetProperty("IsRunning")!.GetValue(game)!)
        throw new InvalidOperationException("Seeded placement must precede all game updates.");
    var manager = game.GetType().GetProperty("PlayerManager")!.GetValue(game)!;
    var players = (IEnumerable)manager.GetType().GetMethod("GetPlayers")!.Invoke(manager,new object[]{true})!;
    foreach(var player in players.Cast<object>()) {
        var id = Convert.ToInt32(player.GetType().GetProperty("ClientId")!.GetValue(player));
        if (!layout.TryGetProperty(id.ToString(),out var position)) continue;
        var champion = player.GetType().GetProperty("Champion")!.GetValue(player)!;
        var x = position.GetProperty("x").GetSingle(); var y = position.GetProperty("y").GetSingle();
        if (!float.IsFinite(x) || !float.IsFinite(y) || x < 0 || y < 0 || x > 16000 || y > 16000) throw new ArgumentException("Invalid fixture coordinate.");
        var vector = new System.Numerics.Vector2(x,y);
        var nav = game.GetType().GetProperty("Map")!.GetValue(game)!.GetType().GetProperty("NavigationGrid")!.GetValue(game.GetType().GetProperty("Map")!.GetValue(game))!;
        var radius = champion.GetType().GetProperty("PathfindingRadius")!.GetValue(champion);
        if (!(bool)nav.GetType().GetMethod("IsWalkable",new[]{typeof(System.Numerics.Vector2),typeof(float),typeof(bool)})!.Invoke(nav,new object?[]{vector,radius,true})!)
            throw new ArgumentException($"Seeded position is terrain blocked for actor {id}.");
        champion.GetType().GetMethod("SetPosition",new[]{typeof(float),typeof(float)})!.Invoke(champion,new object[]{x,y});
    }
    placed = true;
}
#endif
using var audit = new StreamWriter(Path.GetFullPath(args[3])) { AutoFlush = true };
object? worker = null;
var retained = new Dictionary<uint, object>();
var damageObserved = new HashSet<uint>();
var observerOwner = new object();
object? auditGame = null, damageDispatcher = null;
Delegate? damageCallback = null;
object? Get(object? value, string name) => value?.GetType().GetProperty(name)?.GetValue(value);
object? Call(object? value, string name) => value?.GetType().GetMethod(name, Type.EmptyTypes)?.Invoke(value, null);
object? Stat(object? stats, string name) => Get(stats, name);
object? XY(object? unit) {
    var position=Get(unit,"Position");
    return position == null ? null : new { x=position.GetType().GetField("X")?.GetValue(position), y=position.GetType().GetField("Y")?.GetValue(position) };
}
float Distance(object left, object right) => System.Numerics.Vector2.Distance((System.Numerics.Vector2)Get(left,"Position")!, (System.Numerics.Vector2)Get(right,"Position")!);
bool IsBoss(object? unit) => Get(unit,"Model")?.ToString() is "SRU_Dragon" or "SRU_Baron";
object? Source(object? unit) => unit == null ? null : new { netId=Get(unit,"NetId"),model=Get(unit,"Model"),kind=unit.GetType().Name,team=Convert.ToInt32(Get(unit,"Team")),position=XY(unit) };
void RecordDamage(object data) {
    try {
        var attacker=Get(data,"Attacker");var target=Get(data,"Target");
        if(attacker==null || target==null) return;
        var pvp=attacker.GetType().Name=="Champion" && target.GetType().Name=="Champion" && !Equals(Get(attacker,"Team"),Get(target,"Team"));
        if(!pvp && !IsBoss(attacker) && !IsBoss(target)) return;
        var health=Convert.ToSingle(Get(data,"HealthDamage"));var absorbed=Convert.ToSingle(Get(data,"AbsorbedDamage"));
        if(health+absorbed<=0) return;
        var nearby=retained!.Values.Where(u=>IsBoss(u) && !(bool)Get(u,"IsDead")! && Convert.ToSingle(Get(Get(u,"Stats"),"CurrentHealth"))>0 && Distance(attacker,u)<=1600 && Distance(target,u)<=1600)
            .Select(u=>new { netId=Get(u,"NetId"),model=Get(u,"Model"),position=XY(u),health=Get(Get(u,"Stats"),"CurrentHealth"),maxHealth=Get(Get(Get(u,"Stats"),"HealthPoints"),"Total"),attackerDistance=Distance(attacker,u),targetDistance=Distance(target,u) }).ToArray();
        audit!.WriteLine(JsonSerializer.Serialize(new {
            schemaVersion=1,kind="resolved_damage",privileged=true,readOnly=true,gameTimeMs=Get(auditGame,"GameTime"),
            championVsChampion=pvp,attacker=Source(attacker),target=Source(target),
            rawDamage=Get(data,"Damage"),postMitigationDamage=Get(data,"PostMitigationDamage"),healthDamage=health,absorbedDamage=absorbed,
            damageSource=Get(data,"DamageSource")?.ToString(),damageType=Get(data,"DamageType")?.ToString(),nearbyBosses=nearby
        }));
    }catch(Exception ex){audit!.WriteLine(JsonSerializer.Serialize(new {privileged=true,readOnly=true,auditError=ex.ToString()}));}
}
void RegisterDamageObserver(object game, object unit) {
    var id=Convert.ToUInt32(Get(unit,"NetId"));
    if(damageObserved.Contains(id)) return;
    if(damageDispatcher==null) {
        var events=game.GetType().Assembly.GetType("LeagueSandbox.GameServer.API.ApiEventManager",true)!;
        damageDispatcher=events.GetField("OnTakeDamage")!.GetValue(null)!;
        var callbackType=damageDispatcher.GetType().GetMethod("AddListener")!.GetParameters()[2].ParameterType;
        var dataType=callbackType.GetGenericArguments()[0];var parameter=Expression.Parameter(dataType,"resolvedDamage");
        Action<object> callback=RecordDamage;
        damageCallback=Expression.Lambda(callbackType,Expression.Invoke(Expression.Constant(callback),Expression.Convert(parameter,typeof(object))),parameter).Compile();
    }
    // This observes the void post-resolution event. It cannot veto, amplify,
    // redirect, apply damage or consume any gameplay resource.
    damageDispatcher.GetType().GetMethod("AddListener")!.Invoke(damageDispatcher,new object[]{observerOwner,unit,damageCallback!,false});
    damageObserved.Add(id);
}
Dictionary<string, object?> SnapshotUnit(object unit) {
    var stats = Get(unit, "Stats");
    var position = Get(unit, "Position");
    var target = Get(unit, "TargetUnit");
    var spells = Get(unit,"Spells") as IDictionary;
    var buffs = (Call(unit, "GetBuffs") as IEnumerable)?.Cast<object>().Select(buff => new {
        name = Get(buff,"Name"), type = Get(buff,"BuffType")?.ToString(), duration = Get(buff,"Duration"), elapsed = Get(buff,"TimeElapsed"), stacks = Get(buff,"StackCount")
    }).ToArray();
    return new() {
        ["netId"] = Get(unit,"NetId"), ["model"] = Get(unit,"Model"), ["kind"] = unit.GetType().Name,
        ["team"] = Convert.ToInt32(Get(unit,"Team")), ["dead"] = Get(unit,"IsDead"),
        ["turretType"] = Get(unit,"Type")?.ToString(), ["lane"] = Get(unit,"Lane")?.ToString(),
        ["position"] = new { x = position?.GetType().GetField("X")?.GetValue(position), y = position?.GetType().GetField("Y")?.GetValue(position) },
        ["health"] = Stat(stats,"CurrentHealth"), ["maxHealth"] = Get(Stat(stats,"HealthPoints"),"Total"),
        ["status"] = Get(unit,"Status")?.ToString(), ["targetNetId"] = Get(target,"NetId"),
        ["tenacity"] = Get(Stat(stats,"Tenacity"),"Total"), ["buffs"] = buffs,
        ["isTargetable"] = Stat(stats,"IsTargetable"), ["level"] = Stat(stats,"Level"),
        ["castSpell"] = Get(Call(unit,"GetCastSpell"),"SpellName")
        , ["forcedMovementActive"] = Get(unit,"MovementParameters") != null
        , ["spells"] = spells?.Keys.Cast<object>().Where(k=>Convert.ToInt32(k)<=3).Select(k=>new {
            slotKey = Convert.ToInt32(k), name = Get(spells[k],"SpellName"),
            internalSlot = Get(Get(spells[k],"CastInfo"),"SpellSlot"), rank = Get(Get(spells[k],"CastInfo"),"SpellLevel"),
            cooldown = Get(spells[k],"CurrentCooldown"), state = Get(spells[k],"State")?.ToString(),
            targetCount = Get(Get(Get(spells[k],"CastInfo"),"Targets"),"Count")
        }).ToArray()
    };
}
void Observe(string responseLine) {
    try {
        using var doc = JsonDocument.Parse(responseLine);
        if (!doc.RootElement.TryGetProperty("status", out _)) return;
        var game = type.GetField("game",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(worker);
        if (game == null) return;
        auditGame=game;
#if SCENARIO_LAYOUT
        if (doc.RootElement.TryGetProperty("type",out var responseType) && responseType.GetString() == "ready") PlaceOnce(game);
#endif
        var objects = Call(Get(game,"ObjectManager"),"GetObjects") as IDictionary;
        if (objects == null) return;
        foreach (DictionaryEntry pair in objects) {
            var unit = pair.Value!; var kind = unit.GetType().Name; var model = Get(unit,"Model")?.ToString();
            if (kind is "Champion" or "LaneTurret" or "Inhibitor" or "Nexus" || model is "SRU_Dragon" or "SRU_Baron")
                retained[Convert.ToUInt32(Get(unit,"NetId"))] = unit;
            if(kind=="Champion" || model is "SRU_Dragon" or "SRU_Baron") RegisterDamageObserver(game,unit);
        }
        audit.WriteLine(JsonSerializer.Serialize(new {
            schemaVersion = 1, privileged = true, readOnly = true,
#if SCENARIO_LAYOUT
            fixture = "seeded_initial_placement_only", startedFromNormalSpawn = false,
#endif
            responseId = doc.RootElement.TryGetProperty("id",out var id) ? (object)id.Clone() : null,
            gameTimeMs = Get(game,"GameTime"), matchEnded = Get(game,"IsMatchEnded"),
            winner = Get(game,"WinningTeam") is object winner ? Convert.ToInt32(winner) : (int?)null,
            units = retained.OrderBy(p=>p.Key).Select(p=>SnapshotUnit(p.Value)).ToArray()
        }));
    } catch (Exception ex) {
        audit.WriteLine(JsonSerializer.Serialize(new { privileged = true, readOnly = true, auditError = ex.ToString() }));
    }
}
var writer = new AuditingWriter(protocol, Observe);
worker = Activator.CreateInstance(type, writer)!;
try { return (int)type.GetMethod("Run")!.Invoke(worker,new object[] { args.Skip(
#if SCENARIO_LAYOUT
    6
#else
    4
#endif
).ToArray() })!; }
catch (TargetInvocationException ex) { Console.Error.WriteLine(ex.InnerException ?? ex); return 99; }

sealed class AuditingWriter : TextWriter {
    readonly TextWriter inner;
    readonly Action<string> observe;
    public AuditingWriter(TextWriter inner, Action<string> observe) { this.inner=inner; this.observe=observe; }
    public override System.Text.Encoding Encoding => inner.Encoding;
    public override void WriteLine(string? value) {
        if (value != null) observe(value);
        inner.WriteLine(value);
    }
    public override void Flush() => inner.Flush();
}
