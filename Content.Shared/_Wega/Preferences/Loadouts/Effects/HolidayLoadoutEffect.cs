
using System.Diagnostics.CodeAnalysis;
using Content.Shared.Holiday;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared.Preferences.Loadouts.Effects;

/// <summary>
///     Loadout effect that restricts an item to a specific holiday being celebrated.
/// </summary>
public sealed partial class HolidayLoadoutEffect : LoadoutEffect
{
    [DataField(required: true)]
    public ProtoId<HolidayPrototype> Holiday = string.Empty;

    public override bool Validate(
        HumanoidCharacterProfile profile,
        RoleLoadout loadout,
        LoadoutPrototype proto,
        ICommonSession? session,
        IDependencyCollection collection,
        [NotNullWhen(false)] out FormattedMessage? reason)
    {
        reason = null;

        var holidaySystem = collection.Resolve<IEntitySystemManager>()
            .GetEntitySystem<SharedHolidaySystem>();

        if (holidaySystem.IsCurrentlyHoliday(Holiday))
            return true;

        var protoManager = collection.Resolve<IPrototypeManager>();
        var holidayName = protoManager.TryIndex(Holiday, out var holidayProto)
            ? Loc.GetString(holidayProto.Name)
            : Holiday.Id;

        reason = FormattedMessage.FromUnformatted(Loc.GetString("loadout-group-holiday-restriction", ("holiday", holidayName)));
        return false;
    }
}
