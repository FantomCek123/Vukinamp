using VukinamP.Core.Settings;
using static VukinamP.Tests.Settings.TestSettings;

namespace VukinamP.Tests.Settings;

public sealed class SettingsCatalogTests
{
    [Fact]
    public void Definitions_AreOrderedByGroupThenOrderThenKey()
    {
        var late = new KeyedFlag("late.one", SettingGroups.Windows);
        var early = new KeyedFlag("early.one", SettingGroups.Transition);
        var sameOrderB = new KeyedFlag("other.b", SettingGroups.Other, order: 1);
        var sameOrderA = new KeyedFlag("other.a", SettingGroups.Other, order: 1);
        var first = new KeyedFlag("other.first", SettingGroups.Other, order: 0);

        var catalog = new SettingsCatalog([late, sameOrderB, first, early, sameOrderA]);

        Assert.Equal(
            ["early.one", "late.one", "other.first", "other.a", "other.b"],
            catalog.Definitions.Select(d => d.Key));
    }

    [Fact]
    public void Groups_OnlyUsedOnesInOrder()
    {
        var catalog = new SettingsCatalog(
        [
            new KeyedFlag("a.one", SettingGroups.Other),
            new KeyedFlag("a.two", SettingGroups.Transition),
            new KeyedFlag("a.three", SettingGroups.Other),
        ]);

        Assert.Equal([SettingGroups.Transition, SettingGroups.Other], catalog.Groups);
    }

    [Fact]
    public void GetDefinitions_ReturnsOnlyThatGroup()
    {
        var catalog = new SettingsCatalog(
        [
            new KeyedFlag("a.one", SettingGroups.Other),
            new KeyedFlag("a.two", SettingGroups.Transition),
        ]);

        var definitions = catalog.GetDefinitions(SettingGroups.Transition);

        Assert.Equal(["a.two"], definitions.Select(d => d.Key));
    }

    [Fact]
    public void Constructor_DuplicateKey_Throws()
    {
        Assert.Throws<ArgumentException>(() => new SettingsCatalog([new KeyedFlag("a.one"), new KeyedFlag("a.one")]));
    }

    [Fact]
    public void Constructor_SameGroupIdDescribedDifferently_Throws()
    {
        var other = new SettingGroup(SettingGroups.Other.Id, "Drugačije ime", SettingGroups.Other.Order);

        Assert.Throws<ArgumentException>(() => new SettingsCatalog(
            [new KeyedFlag("a.one", SettingGroups.Other), new KeyedFlag("a.two", other)]));
    }

    [Fact]
    public void Constructor_NullDefinition_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new SettingsCatalog([new KeyedFlag("a.one"), null!]));
    }

    [Fact]
    public void FindAndTryGet_ByKey()
    {
        var catalog = CreateCatalog();

        Assert.Same(Count, catalog.Find("test.count"));
        Assert.Null(catalog.Find("test.nepoznato"));
        Assert.True(catalog.TryGet("test.delay", out var delay));
        Assert.Same(Delay, delay);
        Assert.False(catalog.TryGet("TEST.COUNT", out _));
    }

    [Fact]
    public void EmptyCatalog_IsAllowed()
    {
        var catalog = new SettingsCatalog([]);

        Assert.Empty(catalog.Definitions);
        Assert.Empty(catalog.Groups);
    }
}
