using Lotus.Core.Catalog;
using Lotus.Core.Diary;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Lotus.App.Controls;

// "Descobrir": the Game list on the big screen. Steam charts, a search with an on-screen keyboard, the player's own list
// ("Quero jogar"), and a store page per game with a button to keep it for later and one to open it in Steam to download.
// Same data and cache as the Game list page (nothing new is downloaded for the big screen).
public sealed partial class BigScreenView
{
    private string discoverMode = "chart"; // chart | mine
    private bool searchedHere;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? catalogTimer;
    private GameListViewModel Catalog => H.Catalog!;

    private void CatalogChanged() { if (!toppingUp) CatalogChangedLater(); }
    private void CatalogChangedLater() => DispatcherQueue.TryEnqueueSafe(() =>
    {
        if (sheetKind == SheetKind.Keyboard) UpdateKeyField();
        if (!IsOpen || page != Page.Discover || discoverMode != "chart") return;
        if (catalogTimer is null)
        {
            catalogTimer = DispatcherQueue.CreateTimer();
            catalogTimer.Interval = TimeSpan.FromMilliseconds(180); catalogTimer.IsRepeating = false;
            catalogTimer.Tick += (_, _) => { if (IsOpen && page == Page.Discover) { entering = true; Refresh(); } };
        }
        catalogTimer.Stop(); catalogTimer.Start();
    });

    private static string SteamKey(string appId) => Lotus.Core.Diary.DiaryEntry.SteamKey(appId);
    private bool Listed(string appId) => H.DiaryEntry(SteamKey(appId)) is not null;
    // "Na sua lista" only for what "Minha lista" shows (Quero jogar); a game already played shows its own status.
    private string? ListedText(string appId) => H.DiaryEntry(SteamKey(appId)) is { } e ? e.Status == DiaryStatus.Want ? T["BsListed"] : StatusText(e.Status) : null;
    private IReadOnlyList<Lotus.Core.Diary.DiaryEntry> Wanted() => [.. H.WantList().Where(e => e.Status == DiaryStatus.Want).OrderByDescending(e => e.Added)];

    // Descobrir shows the chart 100 games at a time (the list itself grows by its own page size).
    private const int ShownStep = 100;
    private int discoverShown = ShownStep;
    private bool toppingUp;
    private void TopUp(GameListViewModel c)
    {
        if (c.Items.Count == 0 || c.Loading) return;
        toppingUp = true;
        try { while (c.Items.Count < discoverShown && c.CanShowMore) c.ShowMore(); }
        finally { toppingUp = false; }
    }

    private void BuildDiscover()
    {
        DiscoverPage.Children.Clear();
        var c = Catalog;
        if (discoverMode == "chart" && c.Items.Count == 0 && !c.Loading) _ = c.ShowAsync();
        var root = new Grid { RowSpacing = 22 };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18 };
        head.Children.Add(PageTitle(T["BsDiscover"]));
        head.Children.Add(new TextBlock { Text = T["BsDiscoverSub"], FontSize = 18, Foreground = Muted, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 10) });
        root.Children.Add(head);

        // Search field, the charts and the player's list, in one row.
        var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        controls.Children.Add(SearchField());
        var searching = c.Searching && discoverMode == "chart";
        if (searching) controls.Children.Add(Chip(T["BsClearSearch"], false, () => { c.Query = ""; searchedHere = false; focusTag = "search"; Refresh(keepFocus: false); }, "clear", ""));
        foreach (var id in CatalogText.Charts)
        {
            var chart = id;
            var on = !searching && discoverMode == "chart" && c.Chart == id;
            controls.Children.Add(Chip(T["GlChart" + id], on, () =>
            {
                discoverMode = "chart";
                if (c.Query.Length > 0) { c.Query = ""; searchedHere = false; }
                c.Chart = chart; discoverShown = ShownStep;
                focusTag = "chart:" + chart; Sound(ElementSoundKind.Invoke);
                Refresh(keepFocus: false);
            }, "chart:" + chart));
        }
        var wanted = Wanted();
        controls.Children.Add(Chip(T.Format("BsMyList", wanted.Count), discoverMode == "mine", () => { discoverMode = "mine"; focusTag = "mine"; Sound(ElementSoundKind.Invoke); Refresh(keepFocus: false); }, "mine", ""));
        var controlScroll = Shelf(controls, 24, 18);
        Grid.SetRow(controlScroll, 1);
        root.Children.Add(controlScroll);

        var wrap = new VariableSizedWrapGrid { Orientation = Orientation.Horizontal, ItemWidth = 244, ItemHeight = 356, Margin = new Thickness(34, 36, 34, 40) }; // room for the focus ring: a ScrollViewer clips inside its own padding
        UIElement content = new ScrollViewer { Content = wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Margin = new Thickness(-34, -30, -34, 0) };
        if (discoverMode == "mine")
        {
            foreach (var e in wanted) wrap.Children.Add(WantTile(e));
            if (wanted.Count == 0) content = EmptyState("", T["BsMyListEmpty"], T["BsMyListEmptyBody"]);
            defaultFocus = wanted.Count > 0 ? "want:" + wanted[0].Key : "mine";
        }
        else
        {
            TopUp(c);
            // The covers in view (and up to the focused one) come first; the rest follows in small batches, so opening the
            // tab never stops the controller while 100 covers are built.
            var cards = c.Items.Take(discoverShown).ToList();
            var focused = cards.FindIndex(x => focusTag == "cat:" + x.Item.AppId);
            var first = Math.Max(FirstCovers, focused + CoverBatch);
            foreach (var card in cards.Take(first)) wrap.Children.Add(CatalogTile(card));
            var more = c.Items.Count > discoverShown || c.CanShowMore;
            if (cards.Count > first) FillCovers(wrap, cards, first, more);
            else if (more) wrap.Children.Add(ShowMoreTile());
            if (c.Items.Count == 0) content = c.Loading ? LoadingState(c.Status) : EmptyState("", c.Status, "");
            defaultFocus = c.Items.Count > 0 ? "cat:" + c.Items[0].Item.AppId : searching ? "search" : "chart:" + c.Chart;
            if (c.Items.FirstOrDefault() is { } top && !c.Items.Take(discoverShown).Any(x => focusTag == "cat:" + x.Item.AppId)) { rotationIndex = 0; ShowCatalogArt(top.Item.AppId, top.Item.Wide); }
            RestartRotation();
        }
        Grid.SetRow((FrameworkElement)content, 2);
        root.Children.Add(content);
        DiscoverPage.Children.Add(root);
        Cascade(wrap.Children);
        SetHints([("A", "BsHintOpen"), ("Y", "BsHintSearch"), ("LB", "BsHintTabs"), ("B", "BsHintBack")]);
    }

    private const int FirstCovers = 24, CoverBatch = 12;
    private int coverFill; // a newer build of the page cancels the batches of the older one
    private void FillCovers(VariableSizedWrapGrid wrap, List<CatalogCard> cards, int from, bool more)
    {
        var fill = ++coverFill;
        void Next()
        {
            if (fill != coverFill || !IsOpen || page != Page.Discover) return;
            foreach (var card in cards.Skip(from).Take(CoverBatch)) wrap.Children.Add(CatalogTile(card));
            from += CoverBatch;
            if (from < cards.Count) DispatcherQueue.TryEnqueueSafe(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, Next);
            else if (more) wrap.Children.Add(ShowMoreTile());
        }
        DispatcherQueue.TryEnqueueSafe(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, Next);
    }

    private Button SearchField()
    {
        var c = Catalog;
        var has = c.Query.Trim().Length > 0;
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(new FontIcon { Glyph = "", FontSize = 17, Foreground = EyebrowInk, VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(new TextBlock { Text = has ? c.Query : T["BsSearchPlaceholder"], FontSize = 16, Foreground = has ? Ink : Muted, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 300, TextTrimming = TextTrimming.CharacterEllipsis });
        var body = new Border { Height = 46, Width = 380, Padding = new Thickness(18, 0, 18, 0), CornerRadius = new CornerRadius(23), Background = Solid(0x33, 0x0B, 0x07, 0x10), BorderBrush = Solid(0x4D, 0xFF, 0xFF, 0xFF), BorderThickness = new Thickness(1.5), Child = row };
        // Y opens the keyboard from anywhere on this page (the field carries the Y badge tag).
        var b = Focusable(body, body.CornerRadius, 1.04, OpenKeyboard, "badge:Y", () => (T["BsSearch"], T["BsSearchHint"]));
        AutomationProperties.SetName(b, T["BsSearch"]);
        return b;
    }

    private Button CatalogTile(CatalogCard card)
    {
        var item = card.Item;
        var body = CoverBody(item.Name, item.Cover, 204, 306, item.AppId);
        if (body.Child is Grid grid)
        {
            if (card.Rank.Length > 0) grid.Children.Add(Corner(SmallBadge("", "#" + card.Rank, rose: false), HorizontalAlignment.Right, VerticalAlignment.Bottom));
            if (card.Installed) grid.Children.Add(Corner(SmallBadge("", T["BsInstalled"], rose: true), HorizontalAlignment.Left, VerticalAlignment.Bottom));
            else if (ListedText(item.AppId) is { } mine) grid.Children.Add(Corner(SmallBadge("", mine, rose: true), HorizontalAlignment.Left, VerticalAlignment.Bottom));
        }
        var tag = "cat:" + item.AppId;
        var b = Focusable(body, body.CornerRadius, 1.08, () => { lastOpenedTag = tag; Go(Page.Store, item: item, from: body); }, tag,
            () => (item.Name, string.Join("  •  ", new[] { card.Rank.Length > 0 ? "#" + card.Rank : null, card.Meta, card.Installed ? T["BsInstalled"] : ListedText(item.AppId) }.Where(x => !string.IsNullOrEmpty(x)))),
            () => { ShowCatalogArt(item.AppId, item.Wide); rotationIndex = Math.Max(0, Catalog.Items.IndexOf(card)); RestartRotation(); });
        b.HorizontalAlignment = HorizontalAlignment.Left; b.VerticalAlignment = VerticalAlignment.Top;
        AutomationProperties.SetName(b, item.Name);
        return b;
    }

    private Button WantTile(Lotus.Core.Diary.DiaryEntry entry)
    {
        var cover = entry.Cover ?? (entry.AppId is { } id ? CatalogText.Portrait(id) : null);
        var body = CoverBody(entry.Name, cover, 204, 306, entry.AppId);
        var tag = "want:" + entry.Key;
        var b = Focusable(body, body.CornerRadius, 1.08, () =>
        {
            if (entry.AppId is not { } appId) { Sound(ElementSoundKind.Focus); return; }
            lastOpenedTag = tag;
            Go(Page.Store, item: new CatalogItem(appId, entry.Name, cover ?? CatalogText.Portrait(appId), entry.Wide ?? CatalogText.Header(appId)), from: body);
        }, tag, () => (entry.Name, T.Format("BsAddedOn", entry.Added.LocalDateTime.ToString("d", Culture))),
        () => { if (entry.AppId is { } id) ShowCatalogArt(id, entry.Wide); });
        b.HorizontalAlignment = HorizontalAlignment.Left; b.VerticalAlignment = VerticalAlignment.Top;
        AutomationProperties.SetName(b, entry.Name);
        return b;
    }

    private Button ShowMoreTile()
    {
        var c = Catalog;
        var stack = new StackPanel { Spacing = 12, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        stack.Children.Add(new Border { Width = 60, Height = 60, CornerRadius = new CornerRadius(30), Background = Solid(0x40, 0xD6, 0x30, 0x6F), HorizontalAlignment = HorizontalAlignment.Center, Child = new FontIcon { Glyph = "", FontSize = 22, Foreground = RoseInk } });
        stack.Children.Add(new TextBlock { Text = T["BsShowMore"], FontSize = 18, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = Ink, HorizontalAlignment = HorizontalAlignment.Center });
        stack.Children.Add(new TextBlock { Text = c.MoreText, FontSize = 13, Foreground = Muted, HorizontalAlignment = HorizontalAlignment.Center, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Margin = new Thickness(16, 0, 16, 0) });
        var body = new Border { Width = 204, Height = 306, CornerRadius = new CornerRadius(14), Background = Glass, BorderBrush = GlassEdge, BorderThickness = new Thickness(1), Child = stack };
        var b = Focusable(body, body.CornerRadius, 1.06, () =>
        {
            var before = Math.Min(c.Items.Count, discoverShown);
            discoverShown += ShownStep;
            TopUp(c);
            if (c.Items.Count > before) focusTag = "cat:" + c.Items[before].Item.AppId;
            Refresh(keepFocus: false);
        }, "more", () => (T["BsShowMore"], c.MoreText));
        b.HorizontalAlignment = HorizontalAlignment.Left; b.VerticalAlignment = VerticalAlignment.Top;
        return b;
    }

    private static StackPanel EmptyState(string glyph, string title, string body)
    {
        var s = new StackPanel { Spacing = 12, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 40, 0, 0), MaxWidth = 640 };
        s.Children.Add(new Border { Width = 64, Height = 64, CornerRadius = new CornerRadius(32), Background = Solid(0x40, 0xD6, 0x30, 0x6F), HorizontalAlignment = HorizontalAlignment.Left, Child = new FontIcon { Glyph = glyph, FontSize = 26, Foreground = RoseInk } });
        s.Children.Add(new TextBlock { Text = title, FontFamily = Display, FontSize = 28, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = Ink, TextWrapping = TextWrapping.Wrap });
        if (body.Length > 0) s.Children.Add(Body(body, 17, muted: true));
        return s;
    }

    private static StackPanel LoadingState(string status)
    {
        var s = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 48, 0, 0) };
        s.Children.Add(new ProgressRing { IsActive = true, Width = 36, Height = 36, Foreground = Solid(0xFF, 0xF2, 0x7B, 0xA8) });
        s.Children.Add(new TextBlock { Text = status, FontSize = 18, Foreground = Muted, VerticalAlignment = VerticalAlignment.Center });
        return s;
    }

    // ================= Store page (a game from the Game list) =================
    private System.ComponentModel.PropertyChangedEventHandler? detailsWatch;
    private (TextBlock Synopsis, Border Meta, StackPanel Reviews, StackPanel Length, StackPanel Difficulty)? storeParts;

    private void BuildStore(CatalogItem item)
    {
        StorePage.Children.Clear();
        var c = Catalog;
        var installed = c.InstalledFor(item.AppId);
        var listed = Listed(item.AppId);
        var root = new Grid { RowSpacing = 30 };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var top = new Grid { ColumnSpacing = 52, VerticalAlignment = VerticalAlignment.Center };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        top.ColumnDefinitions.Add(new ColumnDefinition());
        var cover = CoverBody(item.Name, item.Cover, 260, 390, item.AppId);
        cover.Shadow = shadow; cover.Translation = new System.Numerics.Vector3(0, 0, 48);
        top.Children.Add(cover);
        var info = new StackPanel { Spacing = 18, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 980, HorizontalAlignment = HorizontalAlignment.Left };
        info.Children.Add(installed is not null ? Status("", T["BsInstalled"]) : ListedText(item.AppId) is { } mine ? Status("", mine) : Eyebrow("Steam"));
        info.Children.Add(TitleArt(item.Name, () => Task.FromResult<string?>(CatalogText.Logo(item.AppId)), 60, 130));
        var meta = new Border { Child = MetaLine(StoreMeta(item, null)) };
        info.Children.Add(meta);
        var synopsis = Body("", 17, muted: true); synopsis.MaxLines = 3; synopsis.TextTrimming = TextTrimming.WordEllipsis; synopsis.MaxWidth = 900;
        info.Children.Add(synopsis);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18, Margin = new Thickness(0, 8, 0, 0) };
        if (installed is not null)
        {
            actions.Children.Add(Pill("A", T[H.Games.CanPrepare ? "BsPrepare" : "BsPlay"], true, () => StartGame(installed), ""));
            actions.Children.Add(Pill("Y", T["BsOpenSteam"], false, () => OpenSteam(item.AppId), ""));
        }
        else
        {
            actions.Children.Add(Pill("A", T[listed ? "BsListedAction" : "BsWant"], !listed, () => WantItem(item), listed ? "" : ""));
            actions.Children.Add(Pill("X", T["BsOpenSteam"], false, () => OpenSteam(item.AppId), ""));
        }
        info.Children.Add(actions);
        Grid.SetColumn(info, 1);
        top.Children.Add(info);
        root.Children.Add(top);

        var reviews = new StackPanel { Spacing = 6 }; reviews.Children.Add(Body(T["Loading"], 15, muted: true));
        var length = new StackPanel { Spacing = 6 }; length.Children.Add(Body(T["Loading"], 15, muted: true));
        var difficulty = new StackPanel { Spacing = 6 }; difficulty.Children.Add(Body(T["Loading"], 15, muted: true));
        var cards = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 22 };
        cards.Children.Add(InfoCard("", T["BsReviews"], reviews, 400));
        cards.Children.Add(InfoCard("", T["BsLength"], length, 400));
        cards.Children.Add(InfoCard("", T["BsDifficulty"], difficulty, 400));
        cards.Children.Add(PicturesCard(async () => (await H.Details(item.AppId))?.Screenshots ?? [], item.AppId));
        var cardScroll = Shelf(cards, 30, 30);
        Grid.SetRow(cardScroll, 1);
        root.Children.Add(cardScroll);
        StorePage.Children.Add(root);
        Cascade(cards.Children, step: 60, start: 160);
        storeParts = (synopsis, meta, reviews, length, difficulty);
        ShowCatalogArt(item.AppId, item.Wide);
        Land(cover);
        defaultFocus = "badge:A";
        SetHints([("A", "BsHintSelect"), (installed is null ? "X" : "Y", "BsHintSteam"), ("B", "BsHintBack")]);

        // Details come from the same cache as the Game list page; the page fills in as they arrive.
        var details = c.Details;
        if (detailsWatch is not null) details.PropertyChanged -= detailsWatch;
        detailsWatch = (_, _) => DispatcherQueue.TryEnqueueSafe(() => FillStore(item));
        details.PropertyChanged += detailsWatch;
        if (details.Title != item.Name || details.Info?.SteamAppId != item.AppId) _ = c.OpenAsync(item);
        else FillStore(item);
    }

    private IEnumerable<string?> StoreMeta(CatalogItem item, GameDetailsViewModel? d) =>
    [
        d?.Genres is { Length: > 0 } g ? g : null,
        d?.Release is { Length: > 0 } r ? r : item.Released is { } when ? when.Year.ToString(Culture) : null,
        d is { HasMetacritic: true } ? "Metacritic " + d.MetacriticText : item.Metacritic is { } mc ? "Metacritic " + mc : null,
        item.Free == true || d?.Info?.IsFree == true ? T["GlFree"] : null,
    ];

    private void FillStore(CatalogItem item)
    {
        if (page != Page.Store || shownItem is null || shownItem.AppId != item.AppId || storeParts is not { } parts) return;
        var d = Catalog.Details;
        if (d.Info?.SteamAppId is { } id && id != item.AppId) return; // another game's details (an older request)
        parts.Meta.Child = MetaLine(StoreMeta(item, d));
        if (d.HasInfo) parts.Synopsis.Text = d.Synopsis;
        UIElement[]? None() => d.Loading ? null : [Body(T["BsNoData"], 15, muted: true)]; // a new text per card: one element cannot sit in two panels
        Replace(parts.Reviews, d.HasReviews ? new UIElement[] { Big(d.ReviewsLabel), Body(d.ReviewsText, 15, muted: true) } : None());
        Replace(parts.Length, d.HasLength ? new UIElement[] { Big(d.LengthMain), Body(d.LengthMainLabel + (d.LengthMore.Length > 0 ? "  •  " + d.LengthMore : ""), 15, muted: true) } : None());
        Replace(parts.Difficulty, d.HasDifficulty ? new UIElement[] { Big(d.DifficultyText), Body(T["BsDifficultyNote"], 14, muted: true) } : None());
    }
    private static void Replace(StackPanel target, IReadOnlyList<UIElement>? items)
    {
        if (items is null) return;
        target.Children.Clear();
        foreach (var i in items) target.Children.Add(i);
    }
    private static TextBlock Big(string text) => new() { Text = text, FontFamily = Display, FontSize = 26, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = Ink, TextWrapping = TextWrapping.Wrap };

    private void WantItem(CatalogItem item)
    {
        if (Listed(item.AppId)) { Sound(ElementSoundKind.Focus); return; }
        var d = Catalog.Details;
        var entry = d.Info?.SteamAppId == item.AppId ? d.ToDiaryEntry() : new Lotus.Core.Diary.DiaryEntry
        {
            Key = SteamKey(item.AppId), Name = item.Name, AppId = item.AppId, Cover = CatalogText.Portrait(item.AppId), Wide = item.Wide,
        };
        H.Want(entry);
        focusTag = "badge:A";
        Refresh(keepFocus: false);
    }

    // Steam opens the game's store page (buy or download there); the browser when Steam is not installed.
    private void OpenSteam(string appId)
    {
        var steam = Lotus.Infrastructure.Games.WindowsGameLibrary.SteamInstalled();
        H.OpenUri(new Uri(steam ? $"steam://store/{appId}" : CatalogText.Store(appId)));
    }
}
