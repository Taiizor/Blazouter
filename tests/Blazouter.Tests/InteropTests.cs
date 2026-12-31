using Blazouter.Interops;
using Blazouter.Tests.Infrastructure;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Blazouter.Tests
{
    public partial class InteropTests
    {
        /// <summary>
        /// Checks that a call reaches the expected JavaScript function with the expected arguments.
        /// </summary>
        private static async Task AssertCall<T>(Func<TestJSRuntime, Task<T>> call, string result, T expected, string identifier, params object?[] arguments)
        {
            TestJSRuntime js = new(result);

            Assert.Equal(expected, await call(js));
            AssertSingleCall(js, identifier, arguments);
        }

        private static async Task AssertCall(Func<TestJSRuntime, Task> call, string identifier, params object?[] arguments)
        {
            TestJSRuntime js = new();

            await call(js);
            AssertSingleCall(js, identifier, arguments);
        }

        private static void AssertSingleCall(TestJSRuntime js, string identifier, object?[] arguments)
        {
            (string actualIdentifier, object?[] actualArguments) = Assert.Single(js.Calls);
            Assert.Equal(identifier, actualIdentifier);
            Assert.Equal(arguments, actualArguments);
        }

        [Fact]
        public async Task Clipboard()
        {
            await AssertCall(js => new ClipboardInterop(js).CopyTextAsync("x"), "true", true, "blazouterClipboard.copyText", "x");
            await AssertCall(js => new ClipboardInterop(js).ReadTextAsync(), "\"x\"", "x", "blazouterClipboard.readText");
            await AssertCall(js => new ClipboardInterop(js).ReadTextAsync(), "null", null, "blazouterClipboard.readText");
            await AssertCall(js => new ClipboardInterop(js).IsClipboardSupportedAsync(), "true", true, "blazouterClipboard.isClipboardSupported");
            await AssertCall(js => new ClipboardInterop(js).HasClipboardReadPermissionAsync(), "true", true, "blazouterClipboard.hasClipboardReadPermission");
            await AssertCall(js => new ClipboardInterop(js).HasClipboardWritePermissionAsync(), "false", false, "blazouterClipboard.hasClipboardWritePermission");
        }

        [Fact]
        public async Task Document()
        {
            await AssertCall(js => new DocumentInterop(js).SetTitleAsync("x"), "blazouterDocument.setTitle", "x");
            await AssertCall(js => new DocumentInterop(js).GetTitleAsync(), "\"x\"", "x", "blazouterDocument.getTitle");
            await AssertCall(js => new DocumentInterop(js).SetMetaTagAsync("a", "b"), "blazouterDocument.setMetaTag", "a", "b");
            await AssertCall(js => new DocumentInterop(js).GetMetaTagAsync("a"), "\"b\"", "b", "blazouterDocument.getMetaTag", "a");
            await AssertCall(js => new DocumentInterop(js).RemoveMetaTagAsync("a"), "blazouterDocument.removeMetaTag", "a");
            await AssertCall(js => new DocumentInterop(js).SetOpenGraphTagAsync("a", "b"), "blazouterDocument.setOpenGraphTag", "a", "b");
            await AssertCall(js => new DocumentInterop(js).SetCanonicalUrlAsync("/a"), "blazouterDocument.setCanonicalUrl", "/a");
            await AssertCall(js => new DocumentInterop(js).FocusElementAsync("#a"), "true", true, "blazouterDocument.focusElement", "#a");
            await AssertCall(js => new DocumentInterop(js).ScrollToTopAsync(), "blazouterDocument.scrollToTop", true);
            await AssertCall(js => new DocumentInterop(js).ScrollToElementAsync("#a", false), "true", true, "blazouterDocument.scrollToElement", "#a", false);
            await AssertCall(js => new DocumentInterop(js).GetScrollPositionAsync(), """{ "x": 1.6, "y": 200 }""", new DocumentInterop.ScrollPosition(2, 200), "blazouterDocument.getScrollPosition");
            await AssertCall(js => new DocumentInterop(js).SetScrollPositionAsync(1, 2), "blazouterDocument.setScrollPosition", 1, 2, false);
            await AssertCall(js => new DocumentInterop(js).IsElementVisibleAsync("#a"), "true", true, "blazouterDocument.isElementVisible", "#a");
            await AssertCall(js => new DocumentInterop(js).AddClassAsync("#a", "b"), "true", true, "blazouterDocument.addClass", "#a", "b");
            await AssertCall(js => new DocumentInterop(js).RemoveClassAsync("#a", "b"), "true", true, "blazouterDocument.removeClass", "#a", "b");
            await AssertCall(js => new DocumentInterop(js).ToggleClassAsync("#a", "b"), "true", true, "blazouterDocument.toggleClass", "#a", "b");
            await AssertCall(js => new DocumentInterop(js).GetReadyStateAsync(), "\"complete\"", "complete", "blazouterDocument.getReadyState");
            await AssertCall(js => new DocumentInterop(js).IsDocumentReadyAsync(), "true", true, "blazouterDocument.isDocumentReady");
        }

        [Fact]
        public async Task Navigation()
        {
            await AssertCall(js => new NavigationInterop(js).GoBackAsync(), "blazouterNavigation.goBack");
            await AssertCall(js => new NavigationInterop(js).GoForwardAsync(), "blazouterNavigation.goForward");
            await AssertCall(js => new NavigationInterop(js).GoAsync(-2), "blazouterNavigation.go", -2);
            await AssertCall(js => new NavigationInterop(js).GetHistoryLengthAsync(), "3", 3, "blazouterNavigation.getHistoryLength");
            await AssertCall(js => new NavigationInterop(js).CanGoBackAsync(), "true", true, "blazouterNavigation.canGoBack");
            await AssertCall(js => new NavigationInterop(js).PushStateAsync("s", "t", "/a"), "blazouterNavigation.pushState", "s", "t", "/a");
            await AssertCall(js => new NavigationInterop(js).ReplaceStateAsync("s", "t"), "blazouterNavigation.replaceState", "s", "t", null);
            await AssertCall(js => new NavigationInterop(js).GetCurrentUrlAsync(), "\"/a\"", "/a", "blazouterNavigation.getCurrentUrl");
            await AssertCall(js => new NavigationInterop(js).GetPathnameAsync(), "\"/a\"", "/a", "blazouterNavigation.getPathname");
            await AssertCall(js => new NavigationInterop(js).GetHashAsync(), "\"a\"", "a", "blazouterNavigation.getHash");
            await AssertCall(js => new NavigationInterop(js).SetHashAsync("a"), "blazouterNavigation.setHash", "a");
            await AssertCall(js => new NavigationInterop(js).GetQueryStringAsync(), "\"a=1\"", "a=1", "blazouterNavigation.getQueryString");
            await AssertCall(js => new NavigationInterop(js).GetQueryParamAsync("a"), "null", null, "blazouterNavigation.getQueryParam", "a");
            await AssertCall(js => new NavigationInterop(js).GetAllQueryParamsAsync(), """{ "a": "1" }""", new Dictionary<string, string> { ["a"] = "1" }, "blazouterNavigation.getAllQueryParams");
            await AssertCall(js => new NavigationInterop(js).ReloadAsync(), "blazouterNavigation.reload", false);
        }

        [Theory]
        [InlineData("""{ "page": 2 }""", 2)]
        [InlineData("null", null)]
        public async Task History_state(string json, int? expected)
        {
            object? state = await new NavigationInterop(new TestJSRuntime(json)).GetStateAsync();
            Assert.Equal(expected, state is JsonElement element ? element.GetProperty("page").GetInt32() : null);
        }

        private sealed record Settings(string Theme);

        [Fact]
        public async Task Storage()
        {
            Settings settings = new("dark");
            const string Json = """{ "theme": "dark" }""";

            await AssertCall(js => new StorageInterop(js).SetLocalStorageAsync("a", settings), "true", true, "blazouterStorage.setLocalStorage", "a", settings);
            await AssertCall(js => new StorageInterop(js).GetLocalStorageAsync<Settings>("a"), Json, settings, "blazouterStorage.getLocalStorage", "a");
            await AssertCall(js => new StorageInterop(js).GetLocalStorageAsync<Settings>("a"), "null", null, "blazouterStorage.getLocalStorage", "a");
            await AssertCall(js => new StorageInterop(js).RemoveLocalStorageAsync("a"), "true", true, "blazouterStorage.removeLocalStorage", "a");
            await AssertCall(js => new StorageInterop(js).ClearLocalStorageAsync(), "true", true, "blazouterStorage.clearLocalStorage");
            await AssertCall(js => new StorageInterop(js).GetLocalStorageKeysAsync(), """["a"]""", ["a"], "blazouterStorage.getLocalStorageKeys");
            await AssertCall(js => new StorageInterop(js).HasLocalStorageAsync("a"), "true", true, "blazouterStorage.hasLocalStorage", "a");

            await AssertCall(js => new StorageInterop(js).SetSessionStorageAsync("a", settings), "true", true, "blazouterStorage.setSessionStorage", "a", settings);
            await AssertCall(js => new StorageInterop(js).GetSessionStorageAsync<Settings>("a"), Json, settings, "blazouterStorage.getSessionStorage", "a");
            await AssertCall(js => new StorageInterop(js).RemoveSessionStorageAsync("a"), "true", true, "blazouterStorage.removeSessionStorage", "a");
            await AssertCall(js => new StorageInterop(js).ClearSessionStorageAsync(), "true", true, "blazouterStorage.clearSessionStorage");
            await AssertCall(js => new StorageInterop(js).GetSessionStorageKeysAsync(), """["a"]""", ["a"], "blazouterStorage.getSessionStorageKeys");
            await AssertCall(js => new StorageInterop(js).HasSessionStorageAsync("a"), "true", true, "blazouterStorage.hasSessionStorage", "a");
        }

        [Fact]
        public async Task Viewport()
        {
            const string Size = """{ "width": 1280, "height": 720 }""";

            await AssertCall(js => new ViewportInterop(js).GetViewportWidthAsync(), "1280", 1280, "blazouterViewport.getViewportWidth");
            await AssertCall(js => new ViewportInterop(js).GetViewportHeightAsync(), "720", 720, "blazouterViewport.getViewportHeight");
            await AssertCall(js => new ViewportInterop(js).GetViewportSizeAsync(), Size, new ViewportInterop.Size(1280, 720), "blazouterViewport.getViewportSize");
            await AssertCall(js => new ViewportInterop(js).GetScreenWidthAsync(), "1280", 1280, "blazouterViewport.getScreenWidth");
            await AssertCall(js => new ViewportInterop(js).GetScreenHeightAsync(), "720", 720, "blazouterViewport.getScreenHeight");
            await AssertCall(js => new ViewportInterop(js).GetScreenSizeAsync(), Size, new ViewportInterop.Size(1280, 720), "blazouterViewport.getScreenSize");
            await AssertCall(js => new ViewportInterop(js).GetPixelRatioAsync(), "1.5", 1.5, "blazouterViewport.getPixelRatio");
            await AssertCall(js => new ViewportInterop(js).IsPortraitAsync(), "true", true, "blazouterViewport.isPortrait");
            await AssertCall(js => new ViewportInterop(js).IsLandscapeAsync(), "true", true, "blazouterViewport.isLandscape");
            await AssertCall(js => new ViewportInterop(js).GetOrientationAsync(), "\"portrait\"", "portrait", "blazouterViewport.getOrientation");
            await AssertCall(js => new ViewportInterop(js).IsMobileAsync(), "true", true, "blazouterViewport.isMobile");
            await AssertCall(js => new ViewportInterop(js).IsTabletAsync(), "true", true, "blazouterViewport.isTablet");
            await AssertCall(js => new ViewportInterop(js).IsDesktopAsync(), "true", true, "blazouterViewport.isDesktop");
            await AssertCall(js => new ViewportInterop(js).GetDeviceTypeAsync(), "\"mobile\"", "mobile", "blazouterViewport.getDeviceType");
            await AssertCall(js => new ViewportInterop(js).IsFullscreenAsync(), "true", true, "blazouterViewport.isFullscreen");
            await AssertCall(js => new ViewportInterop(js).RequestFullscreenAsync(), "true", true, "blazouterViewport.requestFullscreen");
            await AssertCall(js => new ViewportInterop(js).ExitFullscreenAsync(), "true", true, "blazouterViewport.exitFullscreen");
        }

        [GeneratedRegex("""
            "(blazouter\w+)\.(\w+)"
            """)]
        private static partial Regex CSharpCall();

        [GeneratedRegex(@"window\.(blazouter\w+) = \{([^}]*)\};")]
        private static partial Regex JavaScriptObject();

        /// <summary>
        /// The names are plain strings on both sides, so no compiler notices when they drift apart.
        /// </summary>
        [Fact]
        public void Every_called_function_exists_in_the_javascript_modules()
        {
            HashSet<string> called = [.. Directory
                .GetFiles(GetLibraryPath("Interops"), "*.cs")
                .SelectMany(file => CSharpCall().Matches(File.ReadAllText(file)))
                .Select(match => $"{match.Groups[1].Value}.{match.Groups[2].Value}")];

            HashSet<string> defined = [.. Directory
                .GetFiles(GetLibraryPath("wwwroot/js"), "*.js")
                .SelectMany(file => JavaScriptObject().Matches(File.ReadAllText(file)))
                .SelectMany(match => match.Groups[2].Value
                    .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                    .Select(name => $"{match.Groups[1].Value}.{name}"))];

            Assert.NotEmpty(called);
            Assert.Empty(called.Except(defined));
        }

        internal static string GetLibraryPath(string path, [CallerFilePath] string sourceFile = "")
        {
            return Path.Combine(Path.GetDirectoryName(sourceFile)!, "..", "..", "src", "Blazouter", path);
        }
    }
}
