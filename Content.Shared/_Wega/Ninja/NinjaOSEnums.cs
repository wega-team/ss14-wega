using Content.Shared.Ninja.Components;
using Robust.Shared.Serialization;

namespace Content.Shared.Ninja;

/// <summary>
/// Suit gender choice stored in <see cref="SpiderOSComponent.SuitGender"/>.
/// </summary>
[Serializable, NetSerializable]
public enum NinjaSuitGender : byte
{
    Male = 0,
    Female = 1,
}

/// <summary>
/// Suit style variant stored in <see cref="SpiderOSComponent.SuitStyleVariant"/>.
/// </summary>
[Serializable, NetSerializable]
public enum NinjaSuitStyle : byte
{
    Classic = 0,
    New = 1,
}

/// <summary>
/// Suit colour choice stored in <see cref="SpiderOSComponent.SuitColor"/>.
/// </summary>
[Serializable, NetSerializable]
public enum NinjaSuitColor : byte
{
    Red = 0,
    Blue = 1,
    Green = 2,
}

/// <summary>
/// Ability column choice stored in <see cref="SpiderOSComponent.AbilityChoices"/>.
/// </summary>
[Serializable, NetSerializable]
public enum NinjaAbilityChoice : byte
{
    Ghost = 0,
    Snake = 1,
    Steel = 2,
}
