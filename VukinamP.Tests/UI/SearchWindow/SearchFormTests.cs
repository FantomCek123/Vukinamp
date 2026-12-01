using System.Drawing;
using System.Runtime.ExceptionServices;
using System.Windows.Forms;
using Microsoft.Extensions.Time.Testing;
using VukinamP.Core.Settings;
using VukinamP.Infrastructure.Settings;
using VukinamP.Sources.FileSearch;
using VukinamP.Sources.Settings;
using VukinamP.Tests.Settings;
using VukinamP.UI.SearchWindow;

namespace VukinamP.Tests.UI.SearchWindow;

/// <summary>Prozor "Search" sa lažnim izvorom rezultata: pretraga dok se kuca, meni, redosled, puštanje izabranog.</summary>
public sealed class SearchFormTests
{
    private const int OffScreen = -20000;
    private const string Folder = @"C:\Muzika";

    [Fact]
    public void Open_StartsWithEverythingFilter_AndShowsCount()
    {
        RunOnSta(() =>
        {
            using var scope = new Scope(Items("a.mp3", "b.flac", "c.mp3"));
            scope.Open();

            var query = scope.Provider.Queries[^1];
            Assert.Equal(FileSearchFilter.Everything, query.Filter);
            Assert.Equal(string.Empty, query.Text);
            Assert.Equal(FileSearchFilter.Everything, scope.Form.Filter);
            Assert.Equal(3, scope.Form.ResultCount);
            Assert.Equal("3 objects", scope.Form.StatusText);
            Assert.Equal(1, scope.Provider.Activations);
            Assert.Equal("VukinamP Search", scope.Form.Text);
        });
    }

    [Fact]
    public void Open_DoesNotBelongToMainWindow_AndHasTaskbarButton()
    {
        RunOnSta(() =>
        {
            using var scope = new Scope(Items("a.mp3"));
            scope.Open();

            // Da pripada glavnom, Windows bi ga uvek držao iznad glavnog prozora (prijava korisnika posle koraka 34).
            Assert.Null(scope.Form.Owner);
            Assert.True(scope.Form.ShowInTaskbar);
            Assert.True(scope.Form.MinimizeBox);
        });
    }

    [Fact]
    public void EveryOpening_StartsWithEverythingFilter()
    {
        RunOnSta(() =>
        {
            using var scope = new Scope(Items("a.mp3"));
            scope.Open();
            scope.Form.SelectFilter(FileSearchFilter.Audio);
            scope.Form.Hide();

            scope.Open();

            Assert.Equal(FileSearchFilter.Everything, scope.Form.Filter);
            Assert.Equal(FileSearchFilter.Everything, scope.Provider.Queries[^1].Filter);
        });
    }

    [Fact]
    public void Typing_SearchesAsYouType_AndSetsTitle()
    {
        RunOnSta(() =>
        {
            using var scope = new Scope(Items("abba.mp3", "queen.mp3"));
            scope.Provider.Filter = (query, item) => item.Name.Contains(query.Text, StringComparison.OrdinalIgnoreCase);
            scope.Open();

            scope.Form.SearchTextValue = "abba";

            Assert.Equal("abba", scope.Provider.Queries[^1].Text);
            Assert.Equal(1, scope.Form.ResultCount);
            Assert.Equal("abba - VukinamP Search", scope.Form.Text);
        });
    }

    [Fact]
    public void MenuSwitch_ChangesSetting_AndSearchesAgain()
    {
        RunOnSta(() =>
        {
            using var scope = new Scope(Items("a.mp3"));
            scope.Open();

            var item = scope.FindMenuItem("Match Case");
            Assert.Equal(Keys.Control | Keys.I, item.ShortcutKeys);
            item.PerformClick();
            Application.DoEvents();

            Assert.True(scope.Settings.GetValue(SearchMatchCaseSetting.Instance));
            Assert.True(item.Checked);
            Assert.True(scope.Provider.Queries[^1].Options.MatchCase);
        });
    }

    [Fact]
    public void Menu_HasOnlySearchMenu_WithSwitchesAndFilters()
    {
        RunOnSta(() =>
        {
            using var scope = new Scope(Items("a.mp3"));
            scope.Open();

            var menu = Assert.Single(scope.Form.MainMenuStrip!.Items.OfType<ToolStripMenuItem>());
            Assert.Equal("&Search", menu.Text);
            var names = menu.DropDownItems.OfType<ToolStripMenuItem>().Select(item => item.Text).ToList();
            Assert.Equal(
                ["Match Case", "Match Whole Word", "Match Path", "Match Diacritics", "Enable Regex",
                 "Everything", "Audio", "Compressed", "Document", "Executable", "Folder", "Picture", "Video"],
                names);
            Assert.True(scope.FindMenuItem("Everything").Checked);
        });
    }

    [Fact]
    public void FilterAndSort_ChangeQuery()
    {
        RunOnSta(() =>
        {
            using var scope = new Scope(Items("a.mp3"));
            scope.Open();

            scope.FindMenuItem("Folder").PerformClick();
            Assert.Equal(FileSearchFilter.Folder, scope.Provider.Queries[^1].Filter);
            Assert.True(scope.FindMenuItem("Folder").Checked);
            Assert.False(scope.FindMenuItem("Audio").Checked);

            scope.Form.ChangeSort(FileSearchSortColumn.Size);
            Assert.Equal(new FileSearchSort(FileSearchSortColumn.Size, Descending: true), scope.Provider.Queries[^1].Sort);
            scope.Form.ChangeSort(FileSearchSortColumn.Size);
            Assert.Equal(new FileSearchSort(FileSearchSortColumn.Size, Descending: false), scope.Form.Sort);
            scope.Form.ChangeSort(FileSearchSortColumn.Name);
            Assert.Equal(FileSearchSort.Default, scope.Provider.Queries[^1].Sort);
        });
    }

    [Fact]
    public void Activate_PlaysSupportedFilesAndFolders_SkipsOthers()
    {
        RunOnSta(() =>
        {
            var items = new[]
            {
                Item("song.mp3"), Item("cover.jpg"), new FileSearchItem("Album", Folder, IsFolder: true, IsDrive: false, null, null), Item("notes.txt"),
            };
            using var scope = new Scope(items);
            scope.Open();

            scope.Form.SelectRows(0, 1, 2, 3);
            scope.Form.ActivateSelection();

            var (owner, paths) = Assert.Single(scope.Played);
            Assert.Same(scope.Form, owner);
            Assert.Equal([@"C:\Muzika\song.mp3", @"C:\Muzika\Album"], paths);
        });
    }

    [Fact]
    public void Activate_SubtitleFile_GoesToPlayingVideo()
    {
        RunOnSta(() =>
        {
            using var scope = new Scope([Item("Film.srt"), Item("Film.vtt")]);
            scope.Open();

            scope.Form.SelectRows(0);
            scope.Form.ActivateSelection();
            scope.Form.SelectRows(1);
            scope.Form.ActivateSelection();

            Assert.Equal([@"C:\Muzika\Film.srt", @"C:\Muzika\Film.vtt"], scope.Subtitles);
            Assert.Empty(scope.Played);
        });
    }

    [Fact]
    public void Activate_OneFolder_OpensItInPlace_OtherResultsStay_AgainCloses()
    {
        RunOnSta(() =>
        {
            var album = new FileSearchItem("Album", Folder, IsFolder: true, IsDrive: false, null, null);
            var disc = new FileSearchItem("CD2", @"C:\Muzika\Album", IsFolder: true, IsDrive: false, null, null);
            var inside = new FileSearchItem("01 intro.mp3", @"C:\Muzika\Album", IsFolder: false, IsDrive: false, 10, null);
            var deeper = new FileSearchItem("02 outro.mp3", @"C:\Muzika\Album\CD2", IsFolder: false, IsDrive: false, 10, null);
            using var scope = new Scope([album, Item("song.mp3")]);
            scope.Provider.Children[@"C:\Muzika\Album"] = [disc, inside];
            scope.Provider.Children[@"C:\Muzika\Album\CD2"] = [deeper];
            scope.Open();

            scope.Form.SelectRows(0);
            scope.Form.ActivateSelection();

            Assert.Empty(scope.Played);
            Assert.Equal(string.Empty, scope.Form.SearchTextValue);
            Assert.Equal(4, scope.Form.ResultCount);
            Assert.True(scope.Form.IsFolderOpen(0));
            Assert.True(scope.Form.TryGetItem(2, out var second));
            Assert.Equal(inside, second);
            Assert.True(scope.Form.TryGetItem(3, out var last));
            Assert.Equal("song.mp3", last.Name);
            Assert.Equal("parent:\"C:\\Muzika\\Album\"", scope.Provider.Queries[^1].Text);
            Assert.Equal(FileSearchFilter.Everything, scope.Provider.Queries[^1].Filter);

            // Podfolder se otvara ispod sebe, a datoteka iz otvorenog foldera se pušta.
            scope.Form.SelectRows(1);
            scope.Form.ActivateSelection();
            Assert.Equal(5, scope.Form.ResultCount);
            Assert.True(scope.Form.TryGetItem(2, out var nested));
            Assert.Equal(deeper, nested);

            scope.Form.SelectRows(3);
            scope.Form.ActivateSelection();
            Assert.Equal([inside.FullPath], Assert.Single(scope.Played).Paths);

            scope.Form.SelectRows(0);
            scope.Form.ActivateSelection();
            Assert.Equal(2, scope.Form.ResultCount);
            Assert.False(scope.Form.IsFolderOpen(0));
        });
    }

    [Fact]
    public void Activate_RowNotYetLoaded_IsFetchedFirst()
    {
        RunOnSta(() =>
        {
            using var scope = new Scope([.. Enumerable.Range(0, 1000).Select(i => Item($"t{i:D4}.mp3"))]);
            scope.Open();

            scope.Form.SelectRows(900);
            scope.Form.ActivateSelection();

            // Red se traži posebno, ili sa svojom stranicom (768–1023) ako ga je lista već zatražila pri izboru.
            Assert.Equal([@"C:\Muzika\t0900.mp3"], Assert.Single(scope.Played).Paths);
            Assert.Contains(scope.Provider.Requests, request => request.Offset is 768 or 900);
        });
    }

    [Fact]
    public void Selection_ShowsCountAndSize()
    {
        RunOnSta(() =>
        {
            using var scope = new Scope(Items("a.mp3", "b.mp3"));
            scope.Open();

            scope.Form.SelectRows(0, 1);

            Assert.Equal("2 objects selected, 4 KB", scope.Form.StatusText);
        });
    }

    [Fact]
    public void ErrorPage_IsShownInStatusBar()
    {
        RunOnSta(() =>
        {
            using var scope = new Scope([]);
            scope.Provider.Error = "Invalid regular expression: x";
            scope.Open();

            Assert.Equal("Invalid regular expression: x", scope.Form.StatusText);
        });
    }

    [Fact]
    public void Hiding_DeactivatesSearch_AndShowingAgainActivates()
    {
        RunOnSta(() =>
        {
            using var scope = new Scope(Items("a.mp3"));
            scope.Open();

            scope.Form.Hide();
            Assert.Equal(1, scope.Provider.Deactivations);

            scope.Open();
            Assert.Equal(2, scope.Provider.Activations);
        });
    }

    [Fact]
    public void Dispose_Twice_IsSafe()
    {
        // Glavni prozor se pri izlazu zatvara dvaput, pa i prozor pretrage dobija dva poziva.
        RunOnSta(() =>
        {
            using var scope = new Scope(Items("a.mp3"));
            scope.Open();

            scope.Form.Dispose();
            scope.Form.Dispose();

            Assert.True(scope.Form.IsDisposed);
            Assert.Equal(1, scope.Provider.Deactivations);
        });
    }

    [Fact]
    public void Layout_IsRestored_AndReportedForSession()
    {
        RunOnSta(() =>
        {
            using var scope = new Scope([]);
            Assert.Null(scope.Form.SavedBounds);

            scope.Form.RestoreLayout(new Point(OffScreen, OffScreen), new Size(900, 500));

            Assert.Equal(new Rectangle(OffScreen, OffScreen, 900, 500), scope.Form.SavedBounds);
        });
    }

    private static FileSearchItem Item(string name) => new(name, Folder, IsFolder: false, IsDrive: false, 2048, null);

    private static FileSearchItem[] Items(params string[] names) => [.. names.Select(Item)];

    private static void RunOnSta(Action action)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                // Izuzetak u obradi poruke prozora izlazi napolje i obara test, umesto da ga WinForms proguta.
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException, threadScope: true);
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

    private sealed class Scope : IDisposable
    {
        private readonly SettingsService _settings = new(new SettingsCatalog(SearchSettings.All), new FakeSettingsStore(), new FakeTimeProvider());
        private readonly Form _owner = new() { StartPosition = FormStartPosition.Manual, Location = new Point(OffScreen, OffScreen), ShowInTaskbar = false };

        public Scope(IReadOnlyList<FileSearchItem> items)
        {
            Provider = new FakeProvider(items);
            Form = new SearchForm(
                Provider,
                _settings,
                new SearchActions(
                    (owner, paths) => Played.Add((owner, paths)),
                    (owner, paths) => Added.Add((owner, paths)),
                    (owner, paths) => Enqueued.Add((owner, paths)),
                    path =>
                    {
                        Subtitles.Add(path);
                        return true;
                    }));
        }

        public List<string> Subtitles { get; } = [];

        public FakeProvider Provider { get; }

        public SearchForm Form { get; }

        public SettingsService Settings => _settings;

        public List<(IWin32Window Owner, IReadOnlyList<string> Paths)> Played { get; } = [];

        public List<(IWin32Window Owner, IReadOnlyList<string> Paths)> Added { get; } = [];

        public List<(IWin32Window Owner, IReadOnlyList<string> Paths)> Enqueued { get; } = [];

        public void Open()
        {
            if (!_owner.Visible)
            {
                _owner.Show();
            }

            Form.Open(_owner);
            Application.DoEvents();
        }

        public ToolStripMenuItem FindMenuItem(string text) =>
            Form.MainMenuStrip!.Items.OfType<ToolStripMenuItem>()
                .SelectMany(menu => menu.DropDownItems.OfType<ToolStripMenuItem>())
                .Single(item => item.Text == text);

        public void Dispose()
        {
            Form.Dispose();
            _owner.Dispose();
            _settings.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
    }

    private sealed class FakeProvider(IReadOnlyList<FileSearchItem> items) : IFileSearchProvider
    {
        public List<FileSearchQuery> Queries { get; } = [];

        public List<(FileSearchQuery Query, int Offset, int Count)> Requests { get; } = [];

        public Func<FileSearchQuery, FileSearchItem, bool> Filter { get; set; } = (_, _) => true;

        public string? Error { get; set; }

        public int Activations { get; private set; }

        public int Deactivations { get; private set; }

        public FileSearchStatus GetStatus() => new(FileSearchBackend.BuiltInIndex, FileSearchState.Ready, items.Count, 0);

        public void Activate() => Activations++;

        public void Deactivate() => Deactivations++;

        public void Refresh(TimeSpan maxAge)
        {
        }

        public void InvalidateResults()
        {
        }

        /// <summary>Sadržaj foldera za upit <c>parent:"…"</c>.</summary>
        public Dictionary<string, FileSearchItem[]> Children { get; } = [];

        public Task<FileSearchPage> SearchAsync(FileSearchQuery query, int offset, int count, CancellationToken cancellationToken)
        {
            if (offset == 0)
            {
                Queries.Add(query);
            }

            Requests.Add((query, offset, count));
            const string ParentPrefix = "parent:\"";
            var matches = query.Text.StartsWith(ParentPrefix, StringComparison.Ordinal)
                ? [.. Children.GetValueOrDefault(query.Text[ParentPrefix.Length..^1], [])]
                : items.Where(item => Filter(query, item)).ToList();
            return Task.FromResult(new FileSearchPage(query, matches.Count, offset, [.. matches.Skip(offset).Take(count)], Error));
        }
    }
}
