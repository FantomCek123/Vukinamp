using System.Diagnostics;
using System.Runtime.ExceptionServices;
using VukinamP.Sources.Subtitles;
using VukinamP.Tests.Sources.Subtitles;
using VukinamP.UI.VideoWindow;
using Forms = System.Windows.Forms;

namespace VukinamP.Tests.UI.VideoWindow;

public sealed class SubtitleSearchFormTests
{
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(5);

    [Fact]
    public void Search_FillsTheList_BestFirst_AndDownloadGivesTheFileToThePlayer()
    {
        var provider = new SubtitleSearchServiceTests.FakeProvider("Test", [("en", SubtitleLanguage.English), ("sr", SubtitleLanguage.Serbian)]);
        using var service = new SubtitleSearchService([provider]);
        var request = new SubtitleSearchRequest { Query = "Film", Season = 1, Episode = 2, Languages = [SubtitleLanguage.Serbian, SubtitleLanguage.English] };
        (SubtitleSearchResult Result, byte[] Content)? applied = null;

        RunOnSta(() =>
        {
            using var form = new SubtitleSearchForm(service, request, service.Providers, isSong: false, searchWhenShown: false, (result, content) =>
            {
                applied = (result, content);
                return Task.FromResult<string?>(@"C:\Filmovi\Film.sr.srt");
            });

            form.QueryText = "Drugi film";
            var search = form.RunSearchAsync();
            WaitUntil(() => search.IsCompleted);

            // Srpski (prvi jezik) ide pre engleskog; upit je iz polja prozora, sa sezonom i epizodom.
            Assert.Equal(["sr", "en"], form.Results.Select(result => result.Id));
            Assert.Equal(0, form.SelectedIndex);
            Assert.StartsWith("Found 2.", form.StatusText, StringComparison.Ordinal);
            var asked = Assert.Single(provider.Requests);
            Assert.Equal("Drugi film", asked.Query);
            Assert.Equal(1, asked.Season);
            Assert.Equal(2, asked.Episode);

            var download = form.DownloadSelectedAsync();
            WaitUntil(() => download.IsCompleted);

            Assert.Equal("sr", applied?.Result.Id);
            Assert.Equal(provider.Content, applied?.Content);
            Assert.Equal(@"C:\Filmovi\Film.sr.srt", form.SavedPath);
            Assert.Equal(Forms.DialogResult.OK, form.DialogResult);
        });
    }

    [Fact]
    public void NothingFound_AndServiceDown_AreToldInTheStatus()
    {
        var empty = new SubtitleSearchServiceTests.FakeProvider("Prazan", []);
        var broken = new SubtitleSearchServiceTests.FakeProvider("Pokvaren", [], fail: true);
        using var service = new SubtitleSearchService([empty, broken]);

        RunOnSta(() =>
        {
            using var form = new SubtitleSearchForm(service, new SubtitleSearchRequest { Query = "Film" }, service.Providers, isSong: false, searchWhenShown: false, (_, _) => Task.FromResult<string?>(null));

            var search = form.RunSearchAsync();
            WaitUntil(() => search.IsCompleted);

            Assert.Empty(form.Results);
            Assert.Contains("No subtitles found", form.StatusText, StringComparison.Ordinal);
            Assert.Contains("Not answering: Pokvaren", form.StatusText, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void Song_SearchesLyrics_TitleSaysSo()
    {
        var lyrics = new SubtitleSearchServiceTests.FakeProvider("lrclib.net", [], isForLyrics: true);
        using var service = new SubtitleSearchService([lyrics]);

        RunOnSta(() =>
        {
            using var form = new SubtitleSearchForm(service, new SubtitleSearchRequest { Query = "Izvođač - Pesma" }, service.Providers, isSong: true, searchWhenShown: false, (_, _) => Task.FromResult<string?>(null));

            var search = form.RunSearchAsync();
            WaitUntil(() => search.IsCompleted);

            Assert.Equal("Lyrics online", form.Text);
            Assert.Equal("No synced lyrics found.", form.StatusText);
            Assert.Equal("Izvođač - Pesma", Assert.Single(lyrics.Requests).Query);
        });
    }

    private static void WaitUntil(Func<bool> condition)
    {
        var stopwatch = Stopwatch.StartNew();
        while (!condition())
        {
            if (stopwatch.Elapsed > WaitTimeout)
            {
                throw new TimeoutException("Uslov nije ispunjen.");
            }

            Forms.Application.DoEvents();
            Thread.Sleep(5);
        }
    }

    private static void RunOnSta(Action action)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                Forms.Application.SetUnhandledExceptionMode(Forms.UnhandledExceptionMode.ThrowException, threadScope: true);
                SynchronizationContext.SetSynchronizationContext(new Forms.WindowsFormsSynchronizationContext());
                action();
            }
            catch (Exception exception)
            {
                failure = ExceptionDispatchInfo.Capture(exception);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }
}
