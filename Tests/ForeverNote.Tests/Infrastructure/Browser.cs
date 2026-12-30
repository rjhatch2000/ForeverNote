using Microsoft.Playwright;

namespace ForeverNote.Tests.Infrastructure
{
    /// <summary>
    /// Microsoft Edge without a window, for what the scripts of the pages do
    /// </summary>
    public sealed class Browser : IAsyncLifetime
    {
        private readonly SemaphoreSlim _lock = new(1, 1);
        private IPlaywright? _playwright;
        private IBrowser? _browser;

        public ValueTask InitializeAsync() => ValueTask.CompletedTask;

        /// <summary>
        /// Opens a page in a window of its own, signed in to the app
        /// </summary>
        /// <param name="screen">Without one, a window on a computer</param>
        public async Task<TestPage> Open(App app, string url, Screen? screen = null, string? timeZone = null, bool isSignedIn = true, bool hasMicrophone = true)
        {
            await _lock.WaitAsync();
            try
            {
                _playwright ??= await Playwright.CreateAsync();
                // The one that comes with Windows. Playwright would download its own.
                _browser ??= await _playwright.Chromium.LaunchAsync(new()
                {
                    Channel = "msedge",
                    // A microphone that beeps
                    Args = ["--use-fake-device-for-media-stream"],
                });
            }
            finally
            {
                _ = _lock.Release();
            }

            screen ??= Screen.Window;
            var context = await _browser.NewContextAsync(new()
            {
                BaseURL = app.Address,
                ViewportSize = new() { Width = screen.Width, Height = screen.Height },
                IsMobile = screen.IsTouch,
                HasTouch = screen.IsTouch,
                TimezoneId = timeZone,
                Permissions = hasMicrophone ? ["microphone"] : [],
            });
            context.SetDefaultTimeout(10_000);
            if (isSignedIn)
            {
                await context.AddCookiesAsync(app.Client.Cookies.Select(x => new Microsoft.Playwright.Cookie
                {
                    Name = x.Name,
                    Value = x.Value,
                    Url = app.Address,
                }));
            }
            var page = new TestPage(context, await context.NewPageAsync(), screen);
            _ = await page.Page.GotoAsync(url);
            return page;
        }

        public async ValueTask DisposeAsync()
        {
            if (_browser != null)
                await _browser.DisposeAsync();
            _playwright?.Dispose();
        }
    }

    /// <summary>
    /// Closes the window after the test, and fails the test when a script had an error
    /// </summary>
    public sealed class TestPage : IAsyncDisposable
    {
        private readonly IBrowserContext _context;
        private readonly List<string> _errors = [];

        public IPage Page { get; }
        public Screen Screen { get; private set; }
        /// <summary>What the page asked or said in a pop-up. It always gets OK.</summary>
        public List<string> Dialogs { get; } = [];

        public ILocator Editor => Page.Locator("#note-form .note-editable");
        public ILocator Status => Page.Locator("#note-status");

        public TestPage(IBrowserContext context, IPage page, Screen screen)
        {
            Screen = screen;
            _context = context;
            Page = page;
            page.PageError += (_, error) => _errors.Add(error);
            page.Dialog += (_, dialog) =>
            {
                Dialogs.Add(dialog.Message);
                _ = dialog.AcceptAsync();
            };
        }

        public ILocator Locate(string selector, string? text = null) => Page.Locator(selector, new() { HasText = text });

        /// <summary>Taps or clicks, whatever the screen is for. Fails when something else is in front of it.</summary>
        public Task Press(ILocator locator) => Screen.IsTouch ? locator.TapAsync() : locator.ClickAsync();

        /// <summary>Turns the device on its side, or back</summary>
        public async Task Turn()
        {
            Screen = Screen.Turned();
            await Page.SetViewportSizeAsync(Screen.Width, Screen.Height);
        }

        public async Task AssertFits()
        {
            var actual = await Page.EvaluateAsync<int>("document.documentElement.scrollWidth");
            Assert.True(actual <= Screen.Width, $"{Page.Url} is {actual} wide on a screen of {Screen.Width} x {Screen.Height}");
        }

        /// <summary>Whether all of it can be seen, without scrolling sideways, and also without scrolling down when <paramref name="scroll"/> is false</summary>
        public async Task AssertInScreen(ILocator locator, bool scroll = true)
        {
            await Assertions.Expect(locator).ToBeVisibleAsync();
            if (scroll)
            {
                await locator.ScrollIntoViewIfNeededAsync();
                // Playwright can also scroll what a finger or a mouse can't
                var stuck = await locator.EvaluateAsync<string?>("""
                (element) => {
                    for (let x = element.parentElement; x && x !== document.body; x = x.parentElement) {
                        const style = getComputedStyle(x);
                        if (x.scrollTop && style.overflowY === 'hidden' || x.scrollLeft && style.overflowX === 'hidden')
                            return x.id || x.className;
                    }
                    return null;
                }
                """);
                Assert.True(stuck == null, $"{locator} can only be seen by scrolling '{stuck}', which can't be scrolled");
            }
            var box = (await locator.BoundingBoxAsync())!;
            Assert.True(box.X >= -1 && box.Y >= -1 && box.X + box.Width <= Screen.Width + 1 && box.Y + box.Height <= Screen.Height + 1,
                $"{locator} is at {box.X:0}, {box.Y:0} and is {box.Width:0} x {box.Height:0}, on a screen of {Screen.Width} x {Screen.Height}");
        }

        /// <summary>Waits until the editor stored everything</summary>
        public Task WaitUntilSaved() => Assertions.Expect(Status).ToHaveTextAsync("Saved");

        public Task ClickToolbar(string button) =>
            Page.Locator($".note-toolbar button[aria-label^='{button}']").ClickAsync();

        public async ValueTask DisposeAsync()
        {
            await _context.DisposeAsync();
            Assert.Empty(_errors);
        }
    }
}
