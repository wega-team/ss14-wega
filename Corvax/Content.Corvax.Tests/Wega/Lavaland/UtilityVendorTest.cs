#nullable enable
using System.Collections.Generic;
using System.Reflection;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Utility;
using Content.Shared.FixedPoint;
using Content.Shared.Lavaland;
using Content.Shared.Lavaland.Components;
using Robust.Client.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Corvax.Tests.Wega.Lavaland;

[TestOf(typeof(UtilityVendorCategoryPrototype))]
public sealed class UtilityVendorTest : GameTest
{
    private static readonly string[] Categories = GameDataScrounger.PrototypesOfKind<UtilityVendorCategoryPrototype>();
    private static readonly string[] VendorEntities = GameDataScrounger.EntitiesWithComponent("UtilityVendor");

    [Test]
    [TestCaseSource(nameof(Categories))]
    [Description("Ensures every utility vendor category prototype is valid.")]
    public async Task CategoryPrototypeIsValid(string categoryId)
    {
        await Server.WaitAssertion(() =>
        {
            Assert.That(SProtoMan.TryIndex<UtilityVendorCategoryPrototype>(categoryId, out var category), Is.True,
                $"Category prototype {categoryId} not found");

            using (Assert.EnterMultipleScope())
            {
                Assert.That(category!.Name, Is.Not.Null.And.Not.Empty, $"Category {categoryId} has empty name");
                Assert.That(Loc.GetString(category.Name) != string.Empty, Is.True,
                    $"Category {categoryId} name '{category.Name}' is not a valid localization key");

                var icon = category.Icon;
                Assert.That(icon, Is.Not.Null, $"Category {categoryId} has null icon");

                switch (icon)
                {
                    case SpriteSpecifier.Rsi rsi:
                        Assert.That(rsi.RsiPath, Is.Not.EqualTo(ResPath.Empty), $"Category {categoryId} RSI path is empty");
                        Assert.That(rsi.RsiState, Is.Not.Null.And.Not.Empty, $"Category {categoryId} RSI state is empty");
                        break;

                    case SpriteSpecifier.Texture texture:
                        Assert.That(texture.TexturePath, Is.Not.EqualTo(ResPath.Empty), $"Category {categoryId} texture path is empty");
                        break;

                    case SpriteSpecifier.EntityPrototype entIcon:
                        Assert.That(SProtoMan.TryIndex(entIcon.EntityPrototypeId, out EntityPrototype? iconProto), Is.True,
                            $"Category {categoryId} entity icon references unknown prototype {entIcon.EntityPrototypeId}");
                        Assert.That(iconProto!.Abstract, Is.False,
                            $"Category {categoryId} entity icon references abstract prototype {entIcon.EntityPrototypeId}");
                        break;

                    default:
                        Assert.Fail($"Category {categoryId} icon has unsupported type {icon.GetType().Name}");
                        break;
                }

                Assert.That(category.InventoryTemplate, Is.Not.Null, $"Category {categoryId} inventory is null");
                Assert.That(category.InventoryTemplate.Count, Is.GreaterThan(0), $"Category {categoryId} inventory is empty");

                foreach (var (entProtoId, price) in category.InventoryTemplate)
                {
                    Assert.That(SProtoMan.TryIndex(entProtoId, out EntityPrototype? entProto), Is.True,
                        $"Category {categoryId} references unknown entity prototype {entProtoId}");
                    Assert.That(entProto!.Abstract, Is.False,
                        $"Category {categoryId} references abstract entity prototype {entProtoId}");
                    Assert.That(price, Is.GreaterThan(FixedPoint2.Zero),
                        $"Category {categoryId} has non-positive price {price} for {entProtoId}");
                }
            }
        });

        await Client.WaitAssertion(() =>
        {
            var category = CProtoMan.Index<UtilityVendorCategoryPrototype>(categoryId);
            if (category.Icon is not SpriteSpecifier.EntityPrototype entIcon)
                return;

            Assert.That(CProtoMan.TryIndex(entIcon.EntityPrototypeId, out EntityPrototype? iconProto), Is.True,
                $"Category {categoryId} entity icon references unknown prototype {entIcon.EntityPrototypeId}");

            var factory = Client.ResolveDependency<IComponentFactory>();
            Assert.That(iconProto!.HasComp<SpriteComponent>(factory), Is.True,
                $"Category {categoryId} entity icon prototype {entIcon.EntityPrototypeId} has no Sprite component");
        });
    }

    [Test]
    [Description("Ensures every utility vendor component references existing categories and has a non-empty category list.")]
    public async Task VendorEntitiesReferenceValidCategories()
    {
        await Server.WaitAssertion(() =>
        {
            using (Assert.EnterMultipleScope())
            {
                foreach (var vendorId in VendorEntities)
                {
                    var proto = SProtoMan.Index<EntityPrototype>(vendorId);
                    if (proto.Abstract)
                        continue;

                    Assert.That(proto.TryComp<UtilityVendorComponent>(out var vendor, SEntMan.ComponentFactory), Is.True,
                        $"Vendor {vendorId} is missing UtilityVendorComponent");

                    var categoriesProp = typeof(UtilityVendorComponent).GetProperty("Categories",
                        BindingFlags.Public | BindingFlags.Instance);
                    Assert.That(categoriesProp, Is.Not.Null, "UtilityVendorComponent.Categories property not found");

                    var categories = (List<ProtoId<UtilityVendorCategoryPrototype>>?) categoriesProp!.GetValue(vendor);

                    Assert.That(categories, Is.Not.Null, $"Vendor {vendorId} has null categories");
                    Assert.That(categories!.Count, Is.GreaterThan(0), $"Vendor {vendorId} has no categories");

                    foreach (var categoryId in categories)
                    {
                        Assert.That(SProtoMan.TryIndex(categoryId, out UtilityVendorCategoryPrototype? _), Is.True,
                            $"Vendor {vendorId} references unknown category {categoryId}");
                    }
                }
            }
        });
    }
}
