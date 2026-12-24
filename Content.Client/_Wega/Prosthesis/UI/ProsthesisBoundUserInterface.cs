using System.Linq;
using Content.Shared.Prosthesis;
using Content.Shared.Decals;
using Robust.Client.GameObjects;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;

namespace Content.Client._Wega.Prosthesis.UI
{
    public sealed partial class ProsthesisBoundUserInterface : BoundUserInterface
    {
        [ViewVariables]
        private ProsthesisWindow? _menu;

        public ProsthesisBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
        {
        }

        protected override void Open()
        {
            base.Open();
            _menu = this.CreateWindowCenteredLeft<ProsthesisWindow>();
            _menu.OnColorSelected += SelectColor;
            _menu.OnSynchronizationToggled += SetSynchronization;
        }

        public void SetSynchronization(bool synchronization)
        {
            SendMessage(new ProsthesisSynchronizationMessage(synchronization));
        }

        public void SelectColor(Color color)
        {
            SendMessage(new ProsthesisColorMessage(color));
        }

        protected override void UpdateState(BoundUserInterfaceState state)
        {
            base.UpdateState(state);

            if (state is not ProsthesisBoundUserInterfaceState cast || _menu == null)
                return;

            _menu.UpdateColor(cast.Color);
            _menu.UpdateSynchronization(cast.Synchronization);
        }
    }
}