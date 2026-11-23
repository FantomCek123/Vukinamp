using VukinamP.Sources.FileSearch;
using VukinamP.Sources.FileSearch.Everything;

namespace VukinamP.Tests.Sources.FileSearch;

/// <summary>
/// Pravi razgovor sa programom Everything, kad je pokrenut na računaru gde se testovi izvršavaju (inače test nema šta
/// da proveri i prolazi): upit, odgovor, redosled, filter i fajlovi koji zaista postoje.
/// </summary>
public sealed class RealEverythingTests
{
    [Fact]
    public async Task RunningEverything_AnswersWithRealFiles()
    {
        using var client = new EverythingClient();
        if (client.GetState() != EverythingState.Ready)
        {
            return;
        }

        var bySize = new FileSearchQuery(string.Empty, FileSearchFilter.Executable, default, new FileSearchSort(FileSearchSortColumn.Size, Descending: true));
        var page = await client.SearchAsync(bySize, 0, 20, CancellationToken.None);

        Assert.True(page.TotalCount > 0);
        Assert.NotEmpty(page.Items);
        Assert.All(page.Items, item => Assert.False(item.IsFolder));
        Assert.Contains(page.Items, item => File.Exists(item.FullPath));
        var sizes = page.Items.Select(item => item.Size ?? 0).ToList();
        Assert.Equal(sizes.OrderDescending(), sizes);

        var nextPage = await client.SearchAsync(bySize, 1, 1, CancellationToken.None);
        Assert.Equal(1, nextPage.Offset);
        Assert.Equal(page.Items[1].FullPath, Assert.Single(nextPage.Items).FullPath);
    }

    [Fact]
    public async Task RunningEverything_FolderFilter_GivesOnlyFolders()
    {
        using var client = new EverythingClient();
        if (client.GetState() != EverythingState.Ready)
        {
            return;
        }

        var query = new FileSearchQuery("windows", FileSearchFilter.Folder, default, FileSearchSort.Default);
        var page = await client.SearchAsync(query, 0, 10, CancellationToken.None);

        Assert.NotEmpty(page.Items);
        Assert.All(page.Items, item => Assert.True(item.IsFolder));
    }
}
