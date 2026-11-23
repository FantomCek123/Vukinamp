using VukinamP.UI.SearchWindow;

namespace VukinamP.Tests.UI.SearchWindow;

public sealed class SearchPageCacheTests
{
    [Fact]
    public void StoredPage_GivesItemsByIndex()
    {
        var cache = new SearchPageCache<string>(pageSize: 4, maxPages: 10);

        cache.Store(1, ["e", "f", "g"]);

        Assert.True(cache.TryGet(5, out var item));
        Assert.Equal("f", item);
        Assert.False(cache.TryGet(7, out _));
        Assert.False(cache.TryGet(0, out _));
        Assert.False(cache.TryGet(-1, out _));
        Assert.Equal(2, cache.GetPage(9));
    }

    [Fact]
    public void PendingPage_IsNotRequestedTwice_UntilForgotten()
    {
        var cache = new SearchPageCache<string>(pageSize: 4, maxPages: 10);

        Assert.True(cache.NeedsRequest(0));
        cache.MarkPending(0);
        Assert.False(cache.NeedsRequest(0));
        cache.Forget(0);
        Assert.True(cache.NeedsRequest(0));
        cache.Store(0, ["a"]);
        Assert.False(cache.NeedsRequest(0));
        Assert.False(cache.NeedsRequest(-1));
    }

    [Fact]
    public void OldestPages_AreForgottenOverLimit()
    {
        var cache = new SearchPageCache<string>(pageSize: 2, maxPages: 2);

        cache.Store(0, ["a", "b"]);
        cache.Store(1, ["c", "d"]);
        cache.Store(1, ["c2", "d2"]);
        cache.Store(2, ["e", "f"]);

        Assert.Equal(2, cache.Count);
        Assert.False(cache.TryGet(0, out _));
        Assert.True(cache.TryGet(2, out var replaced));
        Assert.Equal("c2", replaced);
        Assert.True(cache.TryGet(4, out _));
    }

    [Fact]
    public void Clear_ForgetsPagesAndPending()
    {
        var cache = new SearchPageCache<string>(pageSize: 2, maxPages: 2);
        cache.Store(0, ["a"]);
        cache.MarkPending(1);

        cache.Clear();

        Assert.Equal(0, cache.Count);
        Assert.True(cache.NeedsRequest(0));
        Assert.True(cache.NeedsRequest(1));
    }
}
