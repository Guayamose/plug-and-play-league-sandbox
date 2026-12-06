using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using GameServerCore.Enums;
using GameServerCore.Packets.PacketDefinitions.Requests;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.Packets.PacketHandlers;

// Observation only: this harness does not assert an unverified historical rule.
if (args.Length != 4) return 2;
var itemId = int.Parse(args[0]);
var game = new GameServerLauncher(ushort.Parse(args[1]), File.ReadAllText(args[2]), 420).game;
game.Start();
game.Map.MapScript.MapScriptMetadata.MinionSpawnEnabled = false;
var champions = game.PlayerManager.GetPlayers().Select(p => p.Champion).ToArray();
var owner = champions[0]; var target = champions[1];
foreach (var champion in champions) { champion.PauseAI(true); champion.Stats.Gold = 100000; champion.Stats.HealthPoints.BaseValue = 10000; champion.Stats.CurrentHealth = 10000; }
int client = game.PlayerManager.GetClientInfoByChampion(owner).ClientId;
var buy = new HandleBuyItem(game); var sell = new HandleSellItem(game); var cast = new HandleCastSpell(game);
void Step(float ms) { while(ms > 0) { var dt = Math.Min(25, ms); foreach(var champion in champions) champion.Stats.IsGeneratingGold = false; game.Update(dt); ms -= dt; } }
owner.SetPosition(game.Map.MapScript.GetFountainPosition(owner.Team));
var bought = buy.HandlePacket(client, new BuyItemRequest((uint)itemId));
if (!bought) throw new Exception("Initial purchase rejected");
var item = owner.Inventory.GetAllItems().Single(i => i.ItemData.ItemId == itemId);
byte slot = owner.Inventory.GetItemSlot(item);
var original = owner.Spells[(short)(slot + 6)];
var cooldownBeforeCast = original.CurrentCooldown;
owner.SetPosition(new Vector2(7000, 7000)); target.SetPosition(new Vector2(7200, 7000)); Step(50);
var castAccepted = cast.HandlePacket(client, new CastSpellRequest((byte)(slot + 6), false, true, target.Position, target.Position, itemId == 3153 ? target.NetId : 0));
Step(itemId == 3157 ? 2600 : 100);
var cooldownBeforeSale = original.CurrentCooldown;
owner.SetSpellToCast(null, Vector2.Zero); owner.SetTargetUnit(null, true); owner.UpdateMoveOrder(OrderType.Hold, false); owner.CancelAutoAttack(true, true);
owner.SetPosition(game.Map.MapScript.GetFountainPosition(owner.Team));
var sold = sell.HandlePacket(client, new SellItemRequest(slot, true));
var emptySpell = owner.Spells[(short)(slot + 6)].SpellName;
Step(1000);
var rebought = buy.HandlePacket(client, new BuyItemRequest((uint)itemId));
var replacementItem = owner.Inventory.GetAllItems().Single(i => i.ItemData.ItemId == itemId);
var replacement = owner.Spells[(short)(owner.Inventory.GetItemSlot(replacementItem) + 6)];
var result = new { auditType = "observation-only-no-historical-retention-assertion", itemId, processId = Environment.ProcessId, bought, castAccepted, cooldownBeforeCast, cooldownBeforeSale, sold, emptySpell, offInventoryMilliseconds = 1000, rebought, sameInstance = ReferenceEquals(original, replacement), cooldownAfterRebuy = replacement.CurrentCooldown, cooldownRetainedObserved = replacement.CurrentCooldown > 0, enginePath = typeof(Game).Assembly.Location, engineSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(Game).Assembly.Location))) };
File.WriteAllText(args[3], JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
game.Stop();
return bought && castAccepted && cooldownBeforeCast == 0 && cooldownBeforeSale > 0 && sold && rebought ? 0 : 1;
