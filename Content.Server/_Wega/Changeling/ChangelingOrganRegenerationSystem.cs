using Content.Server.Surgery;
using Content.Shared._Wega.Changeling;
using Content.Shared.Surgery.Components;

namespace Content.Server._Wega.Changeling;

public sealed partial class ServerChangelingOrganRegenerationSystem : ChangelingOrganRegenerationSystem
{
    [Dependency] private SurgerySystem _surgery = default!;

    protected override void RegenerateOrgans(EntityUid uid, OperatedComponent comp)
    {
        _surgery.RestoreMissingOrgans((uid, comp));
    }
}
