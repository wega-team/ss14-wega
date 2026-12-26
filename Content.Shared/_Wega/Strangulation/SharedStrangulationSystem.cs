using Content.Shared.ActionBlocker;
using Content.Shared.Movement.Events;

namespace Content.Shared.Strangulation
{
    public abstract partial class SharedStrangulationSystem : EntitySystem
    {
        [Dependency] private ActionBlockerSystem _actionBlocker = default!;

        public override void Initialize()
        {
            SubscribeLocalEvent<StrangulationComponent, UpdateCanMoveEvent>(HandleMovementBlock);
            SubscribeLocalEvent<StrangulationComponent, ComponentStartup>(OnStartup);
            SubscribeLocalEvent<StrangulationComponent, ComponentShutdown>(OnShutdown);
        }

        private void OnStartup(EntityUid uid, StrangulationComponent component, ComponentStartup args)
        {
            _actionBlocker.UpdateCanMove(uid);
        }

        private void OnShutdown(EntityUid uid, StrangulationComponent component, ComponentShutdown args)
        {
            _actionBlocker.UpdateCanMove(uid);
        }

        private void HandleMovementBlock(EntityUid uid, StrangulationComponent component, UpdateCanMoveEvent args)
        {
            if (component.Cancelled)
                return;

            args.Cancel();
        }
    }
}
