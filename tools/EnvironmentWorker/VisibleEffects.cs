using System.Numerics;
using LeagueSandbox.GameServer;
using LeagueSandbox.GameServer.GameObjects;
using LeagueSandbox.GameServer.GameObjects.AttackableUnits.AI;
using LeagueSandbox.GameServer.GameObjects.SpellNS.Missile;

// Observation data only: never expose a missile's destination, launch point,
// cast internals, or the position/state of an unseen caster or target.
internal static class VisibleEffects
{
    public static VisibleProjectile[] Snapshot(Game game, Champion observer, IEnumerable<SpellMissile>? snapshot = null) =>
        (snapshot ?? game.ObjectManager.GetObjects().Values.OfType<SpellMissile>())
            // The engine also sets IsServerOnly when MissileEffect names a
            // client visual. Project that explicit visual, but never a pure
            // server-only hitbox. Per-observer vision remains mandatory.
            .Where(m => (!m.IsServerOnly || !string.IsNullOrWhiteSpace(m.SpellOrigin.SpellData.MissileEffect)) && !m.IsToRemove()
                && game.ObjectManager.PlayerHasVisionOn(observer, m))
            .OrderBy(m => m.NetId)
            .Select(m =>
            {
                var caster = m.CastInfo.Owner;
                var casterKnown = caster != null && (caster == observer || caster.Team == observer.Team
                    || game.ObjectManager.PlayerHasVisionOn(observer, caster));
                var target = m.TargetUnit;
                var direction = new Vector2(m.Direction.X, m.Direction.Z);
                // A just-created or stationary missile can have no direction yet.
                // Use only its current heading, never infer it from hidden endpoints.
                direction = float.IsFinite(direction.X) && float.IsFinite(direction.Y) && direction.LengthSquared() > 0
                    ? Vector2.Normalize(direction) : Vector2.Zero;
                return new VisibleProjectile(m.NetId, (int)m.Team, new(m.Position.X, m.Position.Y),
                    new(direction.X, direction.Y), m.GetSpeed(), m.CollisionRadius, m.Type.ToString(),
                    m.SpellOrigin.SpellName, string.IsNullOrWhiteSpace(m.SpellOrigin.SpellData.MissileEffect) ? null : m.SpellOrigin.SpellData.MissileEffect,
                    caster == observer, casterKnown ? caster!.NetId : null,
                    target != null && game.ObjectManager.PlayerHasVisionOn(observer, target) ? target.NetId : null);
            }).ToArray();

    // Particles already have a public, per-player visibility contract. Sectors
    // are server hitboxes and deliberately have no observation projection.
    public static VisibleParticle[] ParticleSnapshot(Game game, Champion observer, IEnumerable<Particle>? snapshot = null) =>
        (snapshot ?? game.ObjectManager.GetObjects().Values.OfType<Particle>())
            .Where(p => !p.IsToRemove() && game.ObjectManager.PlayerHasVisionOn(observer, p))
            .OrderBy(p => p.NetId)
            .Select(p =>
            {
                var bind = p.BindObject;
                var bindVisible = bind != null && game.ObjectManager.PlayerHasVisionOn(observer, bind);
                var position = bindVisible ? bind!.Position : p.Position;
                var direction = bindVisible ? bind!.Direction : p.Direction;
                return new VisibleParticle(p.NetId, p.Name, new(position.X, position.Y), p.Scale,
                    new(direction.X, direction.Y, direction.Z),
                    p.Caster != null && game.ObjectManager.PlayerHasVisionOn(observer, p.Caster) ? p.Caster.NetId : null,
                    bindVisible ? bind!.NetId : null);
            })
            .ToArray();
}

internal sealed record VisibleProjectile(uint NetId, int Team, VisibleEffectPoint Position,
    VisibleEffectPoint Direction, float Speed, float Radius, string Type, string SpellName, string? VisualEffect,
    bool Own, uint? CasterNetId, uint? TargetNetId);
internal sealed record VisibleEffectPoint(float X, float Y);
internal sealed record VisibleParticle(uint NetId, string Name, VisibleEffectPoint Position,
    float Scale, VisibleEffectDirection Direction, uint? CasterNetId, uint? BindNetId);
internal sealed record VisibleEffectDirection(float X, float Y, float Z);
