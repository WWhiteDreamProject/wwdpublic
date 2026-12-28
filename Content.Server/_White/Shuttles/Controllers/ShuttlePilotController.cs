using System.Numerics;
using Content.Server.Shuttles;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Systems;
using Content.Shared._White.Shuttles;
using Content.Shared.Input;
using Content.Shared.Shuttles.Components;
using Robust.Server.GameObjects;
using Robust.Shared.Input;
using Robust.Shared.Input.Binding;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Controllers;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server._White.Shuttles.Controllers;

/// <summary>
/// Handles shuttle piloting.
/// </summary>
public sealed class ShuttlePilotController : VirtualController
{
    [Dependency] private readonly IGameTiming _gameTiming = default!;

    [Dependency] private readonly ThrusterSystem _thruster = default!;
    [Dependency] private readonly TransformSystem _transform = default!;

    private EntityQuery<PhysicsComponent> _physicsQuery;
    private EntityQuery<PilotComponent> _pilotQuery;
    private EntityQuery<ShuttleComponent> _shuttleQuery;
    private EntityQuery<TransformComponent> _transformQuery;

    /// <summary>
    /// Minimum brake velocity for a direction to show its thrust appearance.
    /// </summary>
    private const float BrakeAppearanceThreshold = 0.1f;

    private static readonly DirectionFlag[] CardinalDirections =
    [
        DirectionFlag.South,
        DirectionFlag.East,
        DirectionFlag.North,
        DirectionFlag.West
    ];

    private Dictionary<EntityUid, (ShuttleComponent Shuttle, List<(PilotComponent Pilot, TransformComponent ConsoleXform)> Pilots)> _shuttlePilots = new();

    public override void Initialize()
    {
        base.Initialize();

        _physicsQuery = GetEntityQuery<PhysicsComponent>();
        _pilotQuery = GetEntityQuery<PilotComponent>();
        _shuttleQuery = GetEntityQuery<ShuttleComponent>();
        _transformQuery = GetEntityQuery<TransformComponent>();

        CommandBinds.Builder
            .Bind(ContentKeyFunctions.ShuttleStrafeUp, new ShuttleInputCmdHandler(this, ShuttleButtons.StrafeUp))
            .Bind(ContentKeyFunctions.ShuttleStrafeLeft, new ShuttleInputCmdHandler(this, ShuttleButtons.StrafeLeft))
            .Bind(ContentKeyFunctions.ShuttleStrafeRight, new ShuttleInputCmdHandler(this, ShuttleButtons.StrafeRight))
            .Bind(ContentKeyFunctions.ShuttleStrafeDown, new ShuttleInputCmdHandler(this, ShuttleButtons.StrafeDown))
            .Bind(ContentKeyFunctions.ShuttleRotateLeft, new ShuttleInputCmdHandler(this, ShuttleButtons.RotateLeft))
            .Bind(ContentKeyFunctions.ShuttleRotateRight, new ShuttleInputCmdHandler(this, ShuttleButtons.RotateRight))
            .Bind(ContentKeyFunctions.ShuttleBrake, new ShuttleInputCmdHandler(this, ShuttleButtons.Brake))
            .Register<ShuttlePilotController>();
    }

    public override void Shutdown()
    {
        base.Shutdown();

        CommandBinds.Unregister<ShuttlePilotController>();
    }

    public override void UpdateBeforeSolve(bool prediction, float frameTime)
    {
        base.UpdateBeforeSolve(prediction, frameTime);

        var newPilots = new Dictionary<EntityUid, (ShuttleComponent Shuttle, List<(PilotComponent Pilot, TransformComponent ConsoleXform)> Pilots)>();

        // We just mark off their movement and the shuttle itself does its own movement
        var pilotQuery = EntityQueryEnumerator<PilotComponent>();
        while (pilotQuery.MoveNext(out var pilot))
        {
            var console = pilot.Console;

            // TODO: This is terrible. Just make a new mover and also make it remote piloting + device networks
            if (TryComp<DroneConsoleComponent>(console, out var droneComp))
                console = droneComp.Entity;

            if (!_transformQuery.TryComp(console, out var consoleTransform))
                continue;

            // This tries to see if the grid is a shuttle and if the console should work.
            if (consoleTransform.GridUid is not { } gridUid || !_shuttleQuery.TryComp(gridUid, out var shuttle) || !shuttle.Enabled)
                continue;

            if (!newPilots.TryGetValue(gridUid, out var pilots))
            {
                pilots = (shuttle, new List<(PilotComponent, TransformComponent)>());
                newPilots[gridUid] = pilots;
            }

            pilots.Pilots.Add((pilot, consoleTransform));
        }

        // Reset inputs for non-piloted shuttles.
        foreach (var (shuttleUid, (shuttle, _)) in _shuttlePilots)
        {
            if (shuttle.CanPiloting)
                continue;

            if (newPilots.ContainsKey(shuttleUid))
                continue;

            _thruster.DisableLinearThrusters(shuttle);
        }

        _shuttlePilots = newPilots;

        // Collate all the linear / angular velocities for a shuttle
        // then do the movement input once for it.
        foreach (var (shuttleUid, (shuttle, pilots)) in _shuttlePilots)
        {
            if (!shuttle.CanPiloting)
                continue;

            if (Paused(shuttleUid))
                continue;

            if (!_physicsQuery.TryComp(shuttleUid, out var body))
                continue;

            var (linearInput, angularInput, brakeInput) = CollateInput(pilots);
            var shuttleNorthAngle = _transform.GetWorldRotation(shuttleUid);

            if (brakeInput > 0f)
                ApplyBrakes((shuttleUid, shuttle, body), shuttleNorthAngle, brakeInput, frameTime);

            if (linearInput == Vector2.Zero)
            {
                PhysicsSystem.SetSleepingAllowed(shuttleUid, body, true);

                if (brakeInput == 0f)
                    _thruster.DisableLinearThrusters(shuttle);
            }
            else
            {
                PhysicsSystem.SetSleepingAllowed(shuttleUid, body, false);
                ApplyLinearThrust((shuttleUid, shuttle, body), shuttleNorthAngle, linearInput, frameTime);
            }

            if (!MathHelper.CloseTo(angularInput, 0f))
            {
                PhysicsSystem.SetSleepingAllowed(shuttleUid, body, false);
                ApplyAngularThrust((shuttleUid, shuttle, body), angularInput, frameTime);
                return;
            }

            PhysicsSystem.SetSleepingAllowed(shuttleUid, body, true);

            if (brakeInput > 0f)
                return;

            _thruster.SetAngularThrust(shuttle, false);
        }
    }

    #region Command Handling

    private sealed class ShuttleInputCmdHandler(ShuttlePilotController controller, ShuttleButtons button) : InputCmdHandler
    {
        public override bool HandleCmdMessage(IEntityManager entityManager, ICommonSession? session, IFullInputCmdMessage message)
        {
            if (session?.AttachedEntity is not { } uid)
                return false;

            controller.HandleShuttleInput(uid, button, message.SubTick, message.State == BoundKeyState.Down);
            return false;
        }
    }

    #endregion

    #region Public API

    /// <summary>
    /// Recalculates <see cref="ShuttleComponent.CanPiloting"/> by raising <see cref="UpdateCanPilotingEvent"/>.
    /// </summary>
    public void RefreshCanPiloting(Entity<ShuttleComponent?> ent)
    {
        if (!_shuttleQuery.Resolve(ent, ref ent.Comp, false))
            return;

        var ev = new UpdateCanPilotingEvent(true);
        RaiseLocalEvent(ent, ref ev);

        ent.Comp.CanPiloting = ev.CanPiloting;
    }

    #endregion

    #region Private API

    /// <summary>
    /// Returns the thrust along one axis that slows the shuttle down, and toggles the thrusters of that axis.
    /// </summary>
    /// <param name="ent">The shuttle entity.</param>
    /// <param name="velocity">The velocity of the shuttle along the axis, relative to the shuttle.</param>
    /// <param name="positive">The thrusters that push the shuttle towards the positive end of the axis.</param>
    /// <param name="negative">The thrusters that push the shuttle towards the negative end of the axis.</param>
    private float GetBrakeThrust(Entity<ShuttleComponent> ent, float velocity, DirectionFlag positive, DirectionFlag negative)
    {
        if (velocity == 0f)
            return 0f;

        var (push, opposite, sign) = velocity < 0f ? (positive, negative, 1f) : (negative, positive, -1f);

        _thruster.DisableLinearThrustDirection(ent.Comp, opposite);

        if (MathF.Abs(velocity) > BrakeAppearanceThreshold)
            _thruster.EnableLinearThrustDirection(ent.Comp, push);

        return sign * ent.Comp.LinearThrust[GetThrustIndex(push)];
    }

    /// <summary>
    /// Averages the inputs of all the pilots of a shuttle.
    /// Pilots that don't press anything are left out, so someone just looking at the console doesn't slow the shuttle down.
    /// </summary>
    private (Vector2 Linear, float Angular, float Brake) CollateInput(List<(PilotComponent Pilot, TransformComponent ConsoleXform)> pilots)
    {
        var linearInput = Vector2.Zero;
        var angularInput = 0f;
        var brakeInput = 0f;
        var linearCount = 0;
        var angularCount = 0;
        var brakeCount = 0;

        foreach (var (pilot, consoleXform) in pilots)
        {
            var (strafe, rotation, brakes) = GetPilotVelocityInput(pilot);

            if (brakes > 0f)
            {
                brakeInput += brakes;
                brakeCount++;
            }

            if (strafe != Vector2.Zero)
            {
                linearInput += consoleXform.LocalRotation.RotateVec(strafe);
                linearCount++;
            }

            if (rotation == 0f)
                continue;

            angularInput += rotation;
            angularCount++;
        }

        return (linearInput / Math.Max(1, linearCount), angularInput / Math.Max(1, angularCount), brakeInput / Math.Max(1, brakeCount));
    }

    /// <summary>
    /// Returns the piloting input of the tick, with the inputs that came in during it weighted by how long they were held.
    /// </summary>
    private (Vector2 Strafe, float Rotation, float Brakes) GetPilotVelocityInput(PilotComponent pilot)
    {
        float remainingFraction;

        if (_gameTiming.CurTick > pilot.LastInputTick)
        {
            pilot.CurTickStrafeMovement = Vector2.Zero;
            pilot.CurTickRotationMovement = 0f;
            pilot.CurTickBraking = 0f;
            remainingFraction = 1f;
        }
        else
        {
            remainingFraction = (ushort.MaxValue - pilot.LastInputSubTick) / (float) ushort.MaxValue;
        }

        ApplyTick(pilot, remainingFraction);

        return (pilot.CurTickStrafeMovement, pilot.CurTickRotationMovement, pilot.CurTickBraking);
    }

    private void ApplyAngularThrust(Entity<ShuttleComponent, PhysicsComponent> ent, float angularInput, float frameTime)
    {
        var torqueMul = ent.Comp2.InvI * frameTime;
        var torque = Math.Clamp(
            ent.Comp1.AngularThrust * -angularInput,
            (-ShuttleComponent.MaxAngularVelocity - ent.Comp2.AngularVelocity) / torqueMul,
            (ShuttleComponent.MaxAngularVelocity - ent.Comp2.AngularVelocity) / torqueMul);

        if (torque == 0f)
            return;

        PhysicsSystem.ApplyTorque(ent, torque, body: ent.Comp2);
        _thruster.SetAngularThrust(ent.Comp1, true);
    }

    private void ApplyBrakes(Entity<ShuttleComponent, PhysicsComponent> ent, Angle shuttleNorthAngle, float brakeInput, float frameTime)
    {
        if (ent.Comp2.LinearVelocity != Vector2.Zero)
        {
            // Get velocity relative to the shuttle so we know which thrusters to fire
            var shuttleVelocity = (-shuttleNorthAngle).RotateVec(ent.Comp2.LinearVelocity);
            var force = new Vector2(
                GetBrakeThrust(ent, shuttleVelocity.X, DirectionFlag.East, DirectionFlag.West),
                GetBrakeThrust(ent, shuttleVelocity.Y, DirectionFlag.North, DirectionFlag.South));

            var impulse = shuttleNorthAngle.RotateVec(force * brakeInput * ShuttleComponent.BrakeCoefficient);
            var maxImpulse = ent.Comp2.LinearVelocity.Length() / (frameTime * ent.Comp2.InvMass);

            // Don't overshoot
            if (impulse.Length() > maxImpulse)
                impulse = impulse.Normalized() * maxImpulse;

            PhysicsSystem.ApplyForce(ent, impulse, body: ent.Comp2);
        }
        else
        {
            _thruster.DisableLinearThrusters(ent.Comp1);
        }

        if (ent.Comp2.AngularVelocity == 0f)
        {
            _thruster.SetAngularThrust(ent.Comp1, false);
            return;
        }

        var torque = ent.Comp1.AngularThrust * brakeInput * -MathF.Sign(ent.Comp2.AngularVelocity) * ShuttleComponent.BrakeCoefficient;
        var maxTorque = -ent.Comp2.AngularVelocity / (ent.Comp2.InvI * frameTime);

        torque = ent.Comp2.AngularVelocity > 0f ? MathF.Max(maxTorque, torque) : MathF.Min(maxTorque, torque);
        if (torque == 0f)
            return;

        PhysicsSystem.ApplyTorque(ent, torque, body: ent.Comp2);
        _thruster.SetAngularThrust(ent.Comp1, true);
    }

    private void ApplyLinearThrust(Entity<ShuttleComponent, PhysicsComponent> ent, Angle shuttleNorthAngle, Vector2 linearInput, float frameTime)
    {
        var dockFlag = linearInput.ToWorldAngle().GetDir().AsFlag();
        var totalForce = Vector2.Zero;

        foreach (var dir in CardinalDirections)
        {
            if ((dir & dockFlag) == 0x0)
            {
                _thruster.DisableLinearThrustDirection(ent.Comp1, dir);
                continue;
            }

            _thruster.EnableLinearThrustDirection(ent.Comp1, dir);
            totalForce += dir.AsDir().ToVec() * ent.Comp1.LinearThrust[GetThrustIndex(dir)] * linearInput.Length();
        }

        if (totalForce == Vector2.Zero)
            return;

        var forceMul = frameTime * ent.Comp2.InvMass;
        var localVel = (-shuttleNorthAngle).RotateVec(ent.Comp2.LinearVelocity);
        var maxWishVelocity = totalForce.Normalized() * ent.Comp1.BaseMaxLinearVelocity;
        var properAccel = (maxWishVelocity - localVel) / forceMul;

        var finalForce = Vector2.Dot(totalForce, properAccel.Normalized()) * properAccel.Normalized();

        // Burn would be faster if used as such
        if (localVel.Length() >= ent.Comp1.BaseMaxLinearVelocity && Vector2.Dot(totalForce, localVel) > 0f)
            finalForce = Vector2.Zero;

        // Don't overshoot
        if (finalForce.Length() > properAccel.Length())
            finalForce = properAccel;

        finalForce = shuttleNorthAngle.RotateVec(finalForce);

        if (finalForce == Vector2.Zero)
            return;

        PhysicsSystem.ApplyForce(ent, finalForce, body: ent.Comp2);
    }

    private static void ApplyTick(PilotComponent pilot, float fraction)
    {
        var buttons = pilot.HeldButtons;

        pilot.CurTickStrafeMovement.X += (GetAxis(buttons, ShuttleButtons.StrafeRight) - GetAxis(buttons, ShuttleButtons.StrafeLeft)) * fraction;
        pilot.CurTickStrafeMovement.Y += (GetAxis(buttons, ShuttleButtons.StrafeUp) - GetAxis(buttons, ShuttleButtons.StrafeDown)) * fraction;
        pilot.CurTickRotationMovement += (GetAxis(buttons, ShuttleButtons.RotateRight) - GetAxis(buttons, ShuttleButtons.RotateLeft)) * fraction;
        pilot.CurTickBraking += GetAxis(buttons, ShuttleButtons.Brake) * fraction;
    }

    private void HandleShuttleInput(Entity<PilotComponent?> ent, ShuttleButtons button, ushort subTick, bool state)
    {
        if (!_pilotQuery.Resolve(ent, ref ent.Comp) || ent.Comp.Console == null)
            return;

        ResetSubtick(ent.Comp);

        if (subTick >= ent.Comp.LastInputSubTick)
        {
            var fraction = (subTick - ent.Comp.LastInputSubTick) / (float) ushort.MaxValue;

            ApplyTick(ent.Comp, fraction);
            ent.Comp.LastInputSubTick = subTick;
        }

        if (state)
        {
            ent.Comp.HeldButtons |= button;
            return;
        }

        ent.Comp.HeldButtons &= ~button;
    }

    private void ResetSubtick(PilotComponent pilot)
    {
        if (_gameTiming.CurTick <= pilot.LastInputTick)
            return;

        pilot.CurTickStrafeMovement = Vector2.Zero;
        pilot.CurTickRotationMovement = 0f;
        pilot.CurTickBraking = 0f;
        pilot.LastInputTick = _gameTiming.CurTick;
        pilot.LastInputSubTick = 0;
    }

    private static float GetAxis(ShuttleButtons buttons, ShuttleButtons button)
    {
        return (buttons & button) != 0 ? 1f : 0f;
    }

    private static int GetThrustIndex(DirectionFlag dir)
    {
        return (int) Math.Log2((int) dir);
    }

    #endregion
}

/// <summary>
/// Raised on an entity to recalculate <see cref="ShuttleComponent.CanPiloting"/>. Set <see cref="CanPiloting"/> to false to forbid piloting.
/// </summary>
[ByRefEvent]
public record struct UpdateCanPilotingEvent(bool CanPiloting);
