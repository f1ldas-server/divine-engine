using System.Numerics;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuPhysics.CollisionDetection;
using BepuPhysics.Constraints;
using BepuUtilities;

namespace Divine.Engine.Physics;

internal struct PoseCallbacks(PhysicsWorld world) : IPoseIntegratorCallbacks
{
    private Vector3Wide _gravityDelta;

    public AngularIntegrationMode AngularIntegrationMode => AngularIntegrationMode.Nonconserving;
    public bool AllowSubstepsForUnconstrainedBodies => false;
    public bool IntegrateVelocityForKinematics => false;

    public void Initialize(Simulation simulation) { }
    public void PrepareForIntegration(float dt) =>
        Vector3Wide.Broadcast(world.Gravity * dt, out _gravityDelta);

    public void IntegrateVelocity(Vector<int> bodyIndices, Vector3Wide position, QuaternionWide orientation,
        BodyInertiaWide localInertia, Vector<int> integrationMask, int workerIndex, Vector<float> dt,
        ref BodyVelocityWide velocity)
    {
        // Keep kinematic velocities intact even during bounds prediction in a mixed bundle.
        Vector3Wide.ConditionalSelect(integrationMask, velocity.Linear + _gravityDelta, velocity.Linear,
            out velocity.Linear);
    }
}

internal readonly struct ContactCallbacks(ContactTracker tracker) : INarrowPhaseCallbacks
{
    public void Initialize(Simulation simulation) { }
    public void Dispose() { }

    public bool AllowContactGeneration(int workerIndex, CollidableReference a, CollidableReference b,
        ref float speculativeMargin) =>
        a.Mobility == CollidableMobility.Dynamic || b.Mobility == CollidableMobility.Dynamic;

    public bool AllowContactGeneration(int workerIndex, CollidablePair pair, int childIndexA, int childIndexB) => true;

    public bool ConfigureContactManifold<TManifold>(int workerIndex, CollidablePair pair, ref TManifold manifold,
        out PairMaterialProperties pairMaterial) where TManifold : unmanaged, IContactManifold<TManifold>
    {
        pairMaterial = new PairMaterialProperties(1f, 2f, new SpringSettings(30f, 1f));
        tracker.Collect(pair, ref manifold);
        return true;
    }

    public bool ConfigureContactManifold(int workerIndex, CollidablePair pair, int childIndexA, int childIndexB,
        ref ConvexContactManifold manifold) => true;
}
