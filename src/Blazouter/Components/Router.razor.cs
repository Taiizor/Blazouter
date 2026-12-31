using Blazouter.Components.Layouts;
using Blazouter.Enums;
using Blazouter.Extensions;
using Blazouter.Handlers;
using Blazouter.Interfaces;
using Blazouter.Internal;
using Blazouter.Models;
using Blazouter.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Blazouter.Components
{
    /// <summary>
    /// The main routing component that handles URL matching and component rendering for Blazouter.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The Router component is the core of Blazouter's routing system. It monitors browser URL changes,
    /// matches them against configured routes, executes route guards, handles lazy loading, and renders
    /// the appropriate components with transitions.
    /// </para>
    /// <para>
    /// Key responsibilities:
    /// </para>
    /// <list type="bullet">
    /// <item><description>Route matching using the IRouteMatcherService</description></item>
    /// <item><description>Route guard execution for access control</description></item>
    /// <item><description>Lazy loading of route components</description></item>
    /// <item><description>Route transition animations</description></item>
    /// <item><description>Handling redirects</description></item>
    /// <item><description>Managing router state through RouterStateService</description></item>
    /// <item><description>Error handling and recovery for routing failures</description></item>
    /// </list>
    /// <para>
    /// The Router must be placed at the root level of your application and configured with a collection
    /// of RouteConfig objects that define your application's routes.
    /// </para>
    /// </remarks>
    /// <example>
    /// Basic router setup in App.razor:
    /// <code>
    /// @using Blazouter.Components
    /// @using Blazouter.Models
    /// 
    /// &lt;Router Routes="@_routes"&gt;
    ///     &lt;NotFound&gt;
    ///         &lt;h1&gt;404 - Page Not Found&lt;/h1&gt;
    ///     &lt;/NotFound&gt;
    ///     &lt;Loading&gt;
    ///         &lt;p&gt;Loading...&lt;/p&gt;
    ///     &lt;/Loading&gt;
    ///     &lt;ErrorContent Context="errorInfo"&gt;
    ///         &lt;h1&gt;Error&lt;/h1&gt;
    ///         &lt;p&gt;@errorInfo.Message&lt;/p&gt;
    ///     &lt;/ErrorContent&gt;
    /// &lt;/Router&gt;
    /// 
    /// @code {
    ///     private List&lt;RouteConfig&gt; _routes = new()
    ///     {
    ///         new RouteConfig
    ///         {
    ///             Path = "/",
    ///             Component = typeof(Home),
    ///             Transition = RouteTransition.Fade
    ///         },
    ///         new RouteConfig
    ///         {
    ///             Path = "/users/:id",
    ///             Component = typeof(UserDetail),
    ///             Guards = new List&lt;Type&gt; { typeof(AuthGuard) }
    ///         }
    ///     };
    /// }
    /// </code>
    /// </example>
    public partial class Router
    {
        /// <summary>
        /// Gets or sets the collection of route configurations that define the application's routing structure.
        /// </summary>
        /// <value>
        /// A list of <see cref="RouteConfig"/> objects. This parameter is required and must be provided.
        /// </value>
        /// <remarks>
        /// <para>
        /// This is the primary configuration for the router. Routes are processed in order, and the first
        /// matching route is used. Routes can contain nested children, dynamic parameters, guards, and
        /// other configuration options.
        /// </para>
        /// <para>
        /// The EditorRequired attribute ensures that this parameter must be explicitly set, preventing
        /// configuration errors.
        /// </para>
        /// </remarks>
        [Parameter, EditorRequired]
        public List<RouteConfig> Routes { get; set; } = [];

        /// <summary>
        /// Gets or sets the content to display when no route matches the current URL.
        /// </summary>
        /// <value>
        /// A <see cref="RenderFragment"/> containing the 404/not found UI, or null to display nothing.
        /// </value>
        /// <remarks>
        /// <para>
        /// This content is displayed when the URL doesn't match any configured route. It's typically used
        /// to show a "404 Page Not Found" message with navigation options.
        /// </para>
        /// <para>
        /// Use as child content in the Router component: &lt;NotFound&gt;...&lt;/NotFound&gt;
        /// </para>
        /// </remarks>
        /// <example>
        /// <code>
        /// &lt;Router Routes="@_routes"&gt;
        ///     &lt;NotFound&gt;
        ///         &lt;div class="not-found"&gt;
        ///             &lt;h1&gt;404 - Page Not Found&lt;/h1&gt;
        ///             &lt;p&gt;The page you're looking for doesn't exist.&lt;/p&gt;
        ///             &lt;RouterLink Href="/"&gt;Go Home&lt;/RouterLink&gt;
        ///         &lt;/div&gt;
        ///     &lt;/NotFound&gt;
        /// &lt;/Router&gt;
        /// </code>
        /// </example>
        [Parameter]
        public RenderFragment? NotFound { get; set; }

        /// <summary>
        /// Gets or sets the content to display while lazy-loaded route components are being loaded.
        /// </summary>
        /// <value>
        /// A <see cref="RenderFragment"/> containing the loading UI, or null to display nothing during loading.
        /// </value>
        /// <remarks>
        /// <para>
        /// This content is shown temporarily when navigating to a route that uses the ComponentLoader
        /// property for lazy loading. It provides visual feedback that the component is being loaded.
        /// </para>
        /// <para>
        /// Use as child content in the Router component: &lt;Loading&gt;...&lt;/Loading&gt;
        /// </para>
        /// <para>
        /// If not specified, the router will show nothing while loading, which may appear as a brief
        /// flash of blank content.
        /// </para>
        /// </remarks>
        /// <example>
        /// <code>
        /// &lt;Router Routes="@_routes"&gt;
        ///     &lt;Loading&gt;
        ///         &lt;div class="loading-spinner"&gt;
        ///             &lt;p&gt;Loading page...&lt;/p&gt;
        ///             &lt;div class="spinner"&gt;&lt;/div&gt;
        ///         &lt;/div&gt;
        ///     &lt;/Loading&gt;
        /// &lt;/Router&gt;
        /// </code>
        /// </example>
        [Parameter]
        public RenderFragment? Loading { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether route transitions and animations are enabled.
        /// </summary>
        /// <value>
        /// true to enable transitions (default); false to disable all route transitions.
        /// </value>
        /// <remarks>
        /// <para>
        /// When enabled, the router applies CSS transition classes based on each route's Transition property.
        /// This creates smooth visual effects when navigating between routes.
        /// </para>
        /// <para>
        /// You can disable transitions globally by setting this to false, or disable them per-route by
        /// setting the route's Transition property to RouteTransition.None.
        /// </para>
        /// <para>
        /// Transitions require the Blazouter CSS stylesheet to be included in your application for the
        /// transition classes to have any effect.
        /// </para>
        /// </remarks>
        [Parameter]
        public bool EnableTransitions { get; set; } = true;

        /// <summary>
        /// Gets or sets the default layout component type to use for routes that don't specify their own layout.
        /// </summary>
        /// <value>
        /// A Type that inherits from LayoutComponentBase, or null to not use a default layout.
        /// </value>
        /// <remarks>
        /// <para>
        /// This provides a centralized way to apply a common layout to all routes. Individual routes can
        /// override this by specifying their own Layout property in RouteConfig.
        /// </para>
        /// <para>
        /// The layout component must inherit from LayoutComponentBase and use @Body to render the route component.
        /// If a route explicitly sets Layout to null, no layout will be used for that route regardless of this setting.
        /// </para>
        /// </remarks>
        /// <example>
        /// <code>
        /// &lt;Router Routes="@_routes" DefaultLayout="typeof(MainLayout)"&gt;
        ///     &lt;NotFound&gt;&lt;h1&gt;404&lt;/h1&gt;&lt;/NotFound&gt;
        /// &lt;/Router&gt;
        /// </code>
        /// </example>
        [Parameter]
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
        public Type? DefaultLayout { get; set; } = typeof(BlankLayout);

        /// <summary>
        /// Gets or sets the content to display when a routing error occurs.
        /// </summary>
        /// <value>
        /// A <see cref="RenderFragment{RouterErrorInfo}"/> that receives error information, or null to display a default error message.
        /// </value>
        /// <remarks>
        /// <para>
        /// This content is displayed when an error occurs during routing operations such as component loading,
        /// guard execution, or component rendering. The error information is passed as context to the render fragment.
        /// </para>
        /// <para>
        /// Use as child content in the Router component: &lt;ErrorContent Context="errorInfo"&gt;...&lt;/ErrorContent&gt;
        /// </para>
        /// <para>
        /// If not specified, a default error message will be displayed showing the error type and message.
        /// </para>
        /// </remarks>
        /// <example>
        /// <code>
        /// &lt;Router Routes="@_routes"&gt;
        ///     &lt;ErrorContent Context="errorInfo"&gt;
        ///         &lt;div class="error-container"&gt;
        ///             &lt;h1&gt;Oops! Something went wrong&lt;/h1&gt;
        ///             &lt;p&gt;Error: @errorInfo.Message&lt;/p&gt;
        ///             &lt;button @onclick="errorInfo.Retry"&gt;Try Again&lt;/button&gt;
        ///         &lt;/div&gt;
        ///     &lt;/ErrorContent&gt;
        /// &lt;/Router&gt;
        /// </code>
        /// </example>
        [Parameter]
        public RenderFragment<RouterErrorInfo>? ErrorContent { get; set; }

        /// <summary>
        /// Gets or sets the event callback that is invoked when a routing error occurs.
        /// </summary>
        /// <value>
        /// An <see cref="EventCallback{RouterErrorEventArgs}"/> that receives error event data.
        /// </value>
        /// <remarks>
        /// <para>
        /// This event is invoked before the error UI is displayed, allowing you to perform custom
        /// error handling logic such as logging to external services, showing notifications, or
        /// implementing custom recovery strategies.
        /// </para>
        /// <para>
        /// The event provides access to the exception, error context, and allows you to cancel
        /// the default error UI display if you handle the error differently.
        /// </para>
        /// </remarks>
        /// <example>
        /// <code>
        /// &lt;Router Routes="@_routes" OnError="@HandleError"&gt;
        ///     &lt;NotFound&gt;&lt;h1&gt;404&lt;/h1&gt;&lt;/NotFound&gt;
        /// &lt;/Router&gt;
        /// 
        /// @code {
        ///     private async Task HandleError(RouterErrorEventArgs args)
        ///     {
        ///         // Log to external service
        ///         await MyLogger.LogErrorAsync(args.Exception, args.Context);
        ///         
        ///         // Show toast notification
        ///         await ToastService.ShowError("Navigation failed");
        ///     }
        /// }
        /// </code>
        /// </example>
        [Parameter]
        public EventCallback<RouterErrorEventArgs> OnError { get; set; }

        /// <summary>
        /// Gets or sets the callback that is invoked during each navigation before route matching occurs.
        /// </summary>
        /// <value>
        /// An <see cref="EventCallback{BlazouterNavigationContext}"/> that receives navigation context data.
        /// </value>
        /// <remarks>
        /// <para>
        /// This callback enables lazy loading of assemblies during navigation. It is invoked before route
        /// matching, allowing you to load assemblies on demand (e.g., via LazyAssemblyLoader in Blazor WebAssembly)
        /// and update the <see cref="AdditionalAssemblies"/> parameter so that routes from newly loaded assemblies
        /// are discovered and matched.
        /// </para>
        /// <para>
        /// If a new navigation occurs while OnNavigateAsync is still executing, the previous callback's
        /// <see cref="BlazouterNavigationContext.CancellationToken"/> is cancelled to prevent stale navigations.
        /// </para>
        /// <para>
        /// While OnNavigateAsync is executing, the Router displays the Loading content (if defined).
        /// </para>
        /// </remarks>
        /// <example>
        /// Lazy-load WASM assemblies during navigation:
        /// <code>
        /// &lt;Router Routes="@_routes"
        ///         AdditionalAssemblies="@_lazyLoadedAssemblies"
        ///         OnNavigateAsync="OnNavigateAsync"&gt;
        ///     &lt;Loading&gt;&lt;p&gt;Loading...&lt;/p&gt;&lt;/Loading&gt;
        ///     &lt;NotFound&gt;&lt;h1&gt;404&lt;/h1&gt;&lt;/NotFound&gt;
        /// &lt;/Router&gt;
        ///
        /// @code {
        ///     private readonly List&lt;Assembly&gt; _lazyLoadedAssemblies = new();
        ///
        ///     private async Task OnNavigateAsync(BlazouterNavigationContext context)
        ///     {
        ///         if (context.Path.StartsWith("/admin"))
        ///         {
        ///             var assemblies = await AssemblyLoader.LoadAssembliesAsync(
        ///                 new[] { "MyApp.Admin.wasm" });
        ///             _lazyLoadedAssemblies.AddRange(assemblies);
        ///         }
        ///     }
        /// }
        /// </code>
        /// </example>
        /// <seealso cref="AdditionalAssemblies"/>
        /// <seealso cref="BlazouterNavigationContext"/>
        [Parameter]
        public EventCallback<BlazouterNavigationContext> OnNavigateAsync { get; set; }

        /// <summary>
        /// Gets or sets additional assemblies to scan for components with Blazouter route attributes.
        /// </summary>
        /// <value>
        /// A collection of <see cref="Assembly"/> objects to scan, or null if no additional assemblies are needed.
        /// </value>
        /// <remarks>
        /// <para>
        /// When set, the Router scans these assemblies for components decorated with Blazouter's
        /// <c>[Route]</c> attribute and other route attributes (such as <c>[RouteGuard]</c>, <c>[RouteTransition]</c>,
        /// <c>[RouteLayout]</c>, etc.). Discovered routes are merged with the programmatic <see cref="Routes"/>
        /// configuration during route matching.
        /// </para>
        /// <para>
        /// This parameter is designed for use with Blazor WebAssembly lazy-loaded assemblies (RCLs).
        /// After loading assemblies via <c>LazyAssemblyLoader.LoadAssembliesAsync</c> in the
        /// <see cref="OnNavigateAsync"/> callback, add the loaded assemblies to this collection so that
        /// their route-attributed components become available for routing.
        /// </para>
        /// <para>
        /// Each assembly is scanned only once. Subsequent navigations reuse previously discovered routes,
        /// ensuring efficient performance even with frequent navigations.
        /// </para>
        /// <para>
        /// Components in additional assemblies must use Blazouter's <c>[Route]</c> attribute
        /// (from <c>Blazouter.Attributes</c> namespace), not the standard <c>@page</c> directive.
        /// </para>
        /// </remarks>
        /// <example>
        /// Use with lazy-loaded WASM assemblies:
        /// <code>
        /// &lt;Router Routes="@_routes"
        ///         AdditionalAssemblies="@_lazyLoadedAssemblies"
        ///         OnNavigateAsync="OnNavigateAsync"&gt;
        ///     &lt;NotFound&gt;&lt;h1&gt;404&lt;/h1&gt;&lt;/NotFound&gt;
        /// &lt;/Router&gt;
        ///
        /// @code {
        ///     private readonly List&lt;Assembly&gt; _lazyLoadedAssemblies = new();
        ///
        ///     private async Task OnNavigateAsync(BlazouterNavigationContext context)
        ///     {
        ///         if (context.Path.StartsWith("/support"))
        ///         {
        ///             var assemblies = await AssemblyLoader.LoadAssembliesAsync(
        ///                 new[] { "MyApp.Support.wasm" });
        ///             _lazyLoadedAssemblies.AddRange(assemblies);
        ///         }
        ///     }
        /// }
        /// </code>
        /// </example>
        /// <seealso cref="OnNavigateAsync"/>
        [Parameter]
        public IEnumerable<Assembly>? AdditionalAssemblies { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether URL parameters are passed to the component parameters of the same name.
        /// </summary>
        /// <value>
        /// true to bind URL parameters; false (default) to only make them available through <see cref="RouterStateService"/>.
        /// </value>
        /// <remarks>
        /// <para>
        /// Values are converted to the type of the property. Supported types are string, int, long, Guid, bool, double,
        /// decimal, DateTime, enums and their nullable versions. A value that cannot be converted is not passed; use a
        /// typed parameter such as ":id:int" to reject such URLs altogether.
        /// </para>
        /// <para>
        /// Route data and middleware data of the same name take precedence over the URL.
        /// </para>
        /// </remarks>
        /// <example>
        /// <code>
        /// &lt;Router Routes="@_routes" BindRouteParameters="true" /&gt;
        ///
        /// // Route: "/users/:id:int"
        /// [Parameter] public int Id { get; set; }
        /// </code>
        /// </example>
        [Parameter]
        public bool BindRouteParameters { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the default error UI shows the exception message and the URL.
        /// </summary>
        /// <value>
        /// true to show the details; false (default) to show a general message.
        /// </value>
        /// <remarks>
        /// Exception messages can reveal internals of the application, so enable this during development only. Errors are
        /// always logged, and <see cref="ErrorContent"/> always receives all details.
        /// </remarks>
        [Parameter]
        public bool ShowErrorDetails { get; set; }

        /// <summary>
        /// The number of consecutive redirects after which the router assumes a redirect loop
        /// </summary>
        private const int MaxRedirects = 10;

        // What is currently displayed
        private RouteMatch? _currentMatch;
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
        private Type? _componentType;
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
        private Type? _layoutType;
        private Dictionary<string, object> _componentParameters = [];
        private int _componentVersion;
        private string _currentPath = "/";
        private string _transitionClass = "";
        private string? _title;
        private bool _isLoading;
        private bool _hasError;
        private RouterErrorInfo? _errorInfo;

        // The inputs of the last navigation
        private string? _routedUri;
        private List<RouteConfig>? _routedRoutes;
        private bool _lastNavigationFailed;

        /// <summary>
        /// The URL of the content that is currently displayed, or null while the first navigation is running
        /// </summary>
        private string? _displayedUri;

        /// <summary>
        /// Identifies the latest navigation. An older one must not change anything after an await.
        /// </summary>
        private int _navigationId;
        private CancellationTokenSource? _navigationCts;
        private int _redirectCount;
        private bool _isDisposed;

        /// <summary>
        /// false while prerendering, where lazy components are not loaded to keep the initial page load fast
        /// </summary>
        private bool _isInteractive;

        /// <summary>
        /// Loads the lazy components of the initial page once the router is interactive
        /// </summary>
        private Func<Task>? _deferredLoad;

        // OnNavigateAsync runs once per path, and may change the parameters of this component while it is running
        private bool _isInvokingOnNavigate;
        private string? _lastNavigatedPath;

        // Routes discovered in AdditionalAssemblies
        private readonly HashSet<Assembly> _scannedAssemblies = [];
        private readonly List<RouteConfig> _additionalRoutes = [];

        // Running component loaders, so the same assembly is never fetched twice at the same time
        private readonly Dictionary<Func<Task<Type>>, Task<Type>> _runningLoaders = [];

        // The loaders behind the cached component types: a path alone does not identify a component
        private readonly Dictionary<string, Func<Task<Type>>> _cachedLoaders = [];

        /// <summary>
        /// Subscribes to navigation events.
        /// </summary>
        protected override void OnInitialized()
        {
            NavigationManager.LocationChanged += OnLocationChanged;
        }

        /// <summary>
        /// Navigates when the component is first displayed, and when the routes or the additional assemblies change.
        /// </summary>
        /// <returns>A task representing the asynchronous operation.</returns>
        /// <remarks>
        /// A parent component that is merely rendered again does not run guards and middleware again. Call
        /// <see cref="RefreshAsync"/> to do that, for example after the user has signed out.
        /// </remarks>
        protected override async Task OnParametersSetAsync()
        {
            UpdatePresentation();

            // While OnNavigateAsync is running, the current navigation picks up new parameters itself
            if (!_isInvokingOnNavigate && HasInputChanged())
            {
                await NavigateAsync();
            }
        }

        /// <summary>
        /// Enables client-side navigation for links and loads the lazy components that prerendering has skipped.
        /// </summary>
        /// <param name="firstRender">true if this is the first time the component has been rendered; otherwise, false.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (!firstRender)
            {
                return;
            }

            _isInteractive = true;

            // Without this, Blazor fetches the whole page from the server for every link
            await NavigationInterception.EnableNavigationInterceptionAsync();

            if (_deferredLoad is Func<Task> load)
            {
                _deferredLoad = null;
                await load();
                StateHasChanged();
            }
        }

        /// <summary>
        /// Runs middleware and guards for the current URL again and updates the page accordingly.
        /// </summary>
        /// <returns>A task representing the asynchronous operation.</returns>
        /// <remarks>
        /// Use this when something that a guard depends on has changed without a navigation, such as the user signing out.
        /// </remarks>
        /// <example>
        /// The router is available to all routed components as a cascading parameter:
        /// <code>
        /// [CascadingParameter] public Router? Router { get; set; }
        ///
        /// private async Task SignOutAsync()
        /// {
        ///     await AuthService.SignOutAsync();
        ///     await Router!.RefreshAsync();
        /// }
        /// </code>
        /// </example>
        public Task RefreshAsync()
        {
            return InvokeAsync(async () =>
            {
                await NavigateAsync();
                StateHasChanged();
            });
        }

        private async void OnLocationChanged(object? sender, LocationChangedEventArgs e)
        {
            try
            {
                await InvokeAsync(async () =>
                {
                    if (!_isDisposed)
                    {
                        await NavigateAsync(e.IsNavigationIntercepted);
                        StateHasChanged();
                    }
                });
            }
#if NET8_0_OR_GREATER
            catch (Exception ex)
            {
                await DispatchExceptionAsync(ex);
            }
#else
            catch (ObjectDisposedException)
            {
                // The user has left while the navigation was running
            }
#endif
        }

        private bool HasInputChanged()
        {
            // URL changes are not checked here, because LocationChanged reports each of them
            return _routedRoutes == null
                || AdditionalAssemblies?.Any(assembly => !_scannedAssemblies.Contains(assembly)) == true
                // After an error, OnError has rendered the parent. Routes that it builds inline then differ
                // in their instances only, and must not start the failed navigation over and over again.
                || !RouteTable.AreEquivalent(_routedRoutes, Routes, ignoreInstances: _lastNavigationFailed);
        }

        /// <summary>
        /// Starts a navigation to the current URL, which supersedes the previous one.
        /// </summary>
        /// <param name="isIntercepted">Whether the user has clicked a link, as opposed to a programmatic navigation.</param>
        private async Task NavigateAsync(bool isIntercepted = false)
        {
            int navigationId = ++_navigationId;

            _navigationCts?.Cancel();
            _navigationCts?.Dispose();
            _navigationCts = new CancellationTokenSource();
            CancellationToken cancellationToken = _navigationCts.Token;

            _routedUri = NavigationManager.Uri;
            _routedRoutes = RouteTable.Snapshot(Routes);
            _lastNavigationFailed = false;
            _isInvokingOnNavigate = false;
            _deferredLoad = null;
            _isLoading = false;
            _hasError = false;
            _errorInfo = null;

            try
            {
                await NavigateCoreAsync(navigationId, isIntercepted, cancellationToken);
            }
            catch (Exception ex) when (ex is not NavigationException)
            {
                // A NavigationException is how a redirect ends prerendering, so the framework has to see it
                await HandleErrorAsync(navigationId, ex, RouterErrorType.Unknown, null);
            }
        }

        private async Task NavigateCoreAsync(int navigationId, bool isIntercepted, CancellationToken cancellationToken)
        {
            (string path, string query) = RoutePaths.GetCurrentLocation(NavigationManager);
            _currentPath = path;

            if (OnNavigateAsync.HasDelegate && _lastNavigatedPath != path)
            {
                if (!await InvokeOnNavigateAsync(navigationId, path, cancellationToken))
                {
                    if (navigationId == _navigationId)
                    {
                        Deny(null);
                    }

                    return;
                }

                // The callback may have loaded assemblies or changed the routes
                _routedRoutes = RouteTable.Snapshot(Routes);
            }

            ScanAdditionalAssemblies();

            List<RouteConfig> routes = _additionalRoutes.Count > 0 ? [.. Routes, .. _additionalRoutes] : Routes;

            // Matches may come from the cache, so this navigation works on its own copy
            RouteMatch? match = RouteMatcher.MatchRoute(path + query, routes)?.Copy();
            if (match == null)
            {
                if (isIntercepted)
                {
                    // Not a page of this router, but maybe an endpoint such as a download or a sign-in page
                    NavigationManager.NavigateTo(NavigationManager.Uri, forceLoad: true);
                    return;
                }

                Display(null, null);
                return;
            }

            RouteMatch[] chain = [.. match.Chain()];

            if (!string.IsNullOrEmpty(chain[^1].Route.RedirectTo))
            {
                Redirect(RoutePaths.ResolveRedirect(chain[^1].Route.RedirectTo!, chain[^1].Params));
                return;
            }

            RouteMiddlewareContext? middlewareContext = null;
            if (chain.Any(level => level.Route.Middleware.Count > 0))
            {
                try
                {
                    middlewareContext = await ExecuteMiddlewareAsync(chain, path, cancellationToken);
                }
                catch (Exception ex) when (ex is not NavigationException)
                {
                    await HandleErrorAsync(navigationId, ex, RouterErrorType.MiddlewareExecution, chain[^1].Route.Path);
                    return;
                }

                if (navigationId != _navigationId)
                {
                    return;
                }

                if (middlewareContext.Abort)
                {
                    Deny(middlewareContext.RedirectPath);
                    return;
                }
            }

            foreach (RouteMatch level in chain)
            {
                foreach (Type guardType in level.Route.Guards)
                {
                    bool isAllowed;
                    string? redirectPath = null;

                    try
                    {
                        (isAllowed, redirectPath) = await ExecuteGuardAsync(guardType, level);
                    }
                    catch (Exception ex) when (ex is not NavigationException)
                    {
                        await HandleErrorAsync(navigationId, ex, RouterErrorType.GuardExecution, level.Route.Path);
                        return;
                    }

                    if (navigationId != _navigationId)
                    {
                        return;
                    }

                    if (!isAllowed)
                    {
                        Deny(redirectPath);
                        return;
                    }
                }
            }

            List<LazyComponent> lazyComponents = FindLazyComponents(chain);
            if (lazyComponents.Count == 0)
            {
                Display(match, middlewareContext?.Data);
                return;
            }

            _isLoading = true;

            if (!_isInteractive)
            {
                _deferredLoad = () => LoadAndDisplayAsync(navigationId, match, lazyComponents, middlewareContext?.Data);
                return;
            }

            StateHasChanged(); // Show the loading content; the layout stays in place
            await LoadAndDisplayAsync(navigationId, match, lazyComponents, middlewareContext?.Data);
        }

        /// <summary>
        /// Invokes the OnNavigateAsync callback.
        /// </summary>
        /// <returns>true to continue; false if the navigation was superseded or cancelled.</returns>
        private async Task<bool> InvokeOnNavigateAsync(int navigationId, string path, CancellationToken cancellationToken)
        {
            _isInvokingOnNavigate = true;

            try
            {
                Task callback = OnNavigateAsync.InvokeAsync(new BlazouterNavigationContext(path, cancellationToken));
                if (!callback.IsCompleted)
                {
                    _isLoading = true;
                    StateHasChanged();
                }

                await callback;

                if (navigationId == _navigationId)
                {
                    _lastNavigatedPath = path;
                    return true;
                }

                return false;
            }
            catch (OperationCanceledException)
            {
                return false;
            }
            finally
            {
                if (navigationId == _navigationId)
                {
                    _isInvokingOnNavigate = false;
                    _isLoading = false;
                }
            }
        }

        /// <summary>
        /// Runs the middleware of all matched routes, from the outermost to the innermost.
        /// </summary>
        private async Task<RouteMiddlewareContext> ExecuteMiddlewareAsync(RouteMatch[] chain, string path, CancellationToken cancellationToken)
        {
            RouteMiddlewareContext context = new()
            {
                Path = path,
                Match = chain[^1],
                CancellationToken = cancellationToken
            };

            Func<Task> pipeline = () => Task.CompletedTask;

            // Built from the inside out, so that it runs from the outside in
            foreach (RouteMatch level in Enumerable.Reverse(chain))
            {
                foreach (Type middlewareType in Enumerable.Reverse(level.Route.Middleware))
                {
                    Func<Task> next = pipeline;

                    pipeline = async () =>
                    {
                        (IRouteMiddleware middleware, bool isOwned) = Resolve<IRouteMiddleware>(middlewareType);

                        try
                        {
                            context.Match = level;
                            await middleware.InvokeAsync(context, async () =>
                            {
                                await next();
                                context.Match = level;
                            });
                        }
                        finally
                        {
                            await DisposeIfOwnedAsync(middleware, isOwned);
                        }
                    };
                }
            }

            await pipeline();

            return context;
        }

        private async Task<(bool IsAllowed, string? RedirectPath)> ExecuteGuardAsync(Type guardType, RouteMatch match)
        {
            (IRouteGuard guard, bool isOwned) = Resolve<IRouteGuard>(guardType);

            try
            {
                return await guard.CanActivateAsync(match)
                    ? (true, null)
                    : (false, await guard.GetRedirectPathAsync(match));
            }
            finally
            {
                await DisposeIfOwnedAsync(guard, isOwned);
            }
        }

        /// <summary>
        /// Gets a guard or middleware from dependency injection, or creates it.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// The type is unsuitable or cannot be created. It must never be skipped: a missing guard would open the route to everyone.
        /// </exception>
        [UnconditionalSuppressMessage("Trimming", "IL2067", Justification = "A type whose constructor was trimmed causes an error instead of being skipped. Registering it in dependency injection preserves its constructors.")]
        [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "See above.")]
        private (T Service, bool IsOwned) Resolve<T>(Type type) where T : class
        {
            if (ServiceProvider.GetService(type) is T service)
            {
                return (service, false);
            }

            if (!typeof(T).IsAssignableFrom(type))
            {
                throw new InvalidOperationException($"'{type.FullName}' is configured on a route but does not implement {typeof(T).Name}.");
            }

            try
            {
                object instance = type.GetConstructor(Type.EmptyTypes) != null
                    ? Activator.CreateInstance(type)!
                    : ActivatorUtilities.CreateInstance(ServiceProvider, type);

                return ((T)instance, true);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    $"'{type.FullName}' is configured on a route but could not be created. Register it in dependency injection, " +
                    $"for example with services.AddScoped<{type.Name}>().", ex);
            }
        }

        private static async ValueTask DisposeIfOwnedAsync(object instance, bool isOwned)
        {
            if (!isOwned)
            {
                return;
            }

            if (instance is IAsyncDisposable asyncDisposable)
            {
                await asyncDisposable.DisposeAsync();
            }
            else if (instance is IDisposable disposable)
            {
                disposable.Dispose();
            }
        }

        private sealed record LazyComponent(RouteMatch Match, string Pattern, Func<Task<Type>> Loader);

        /// <summary>
        /// Finds the matched routes whose component still has to be loaded, and completes the ones that are cached.
        /// </summary>
        private List<LazyComponent> FindLazyComponents(RouteMatch[] chain)
        {
            List<LazyComponent> lazyComponents = [];
            string pattern = "/";

            foreach (RouteMatch match in chain)
            {
                pattern = RoutePaths.Combine(pattern, match.Route.Path);

                if (match.ComponentType != null || match.Route.ComponentLoader is not Func<Task<Type>> loader)
                {
                    continue;
                }

                if (_cachedLoaders.TryGetValue(pattern, out Func<Task<Type>>? cachedLoader)
                    && cachedLoader == loader
                    && CacheService.GetCachedComponentType(pattern) is Type cachedType)
                {
                    SetComponentType(match, cachedType);
                }
                else
                {
                    lazyComponents.Add(new LazyComponent(match, pattern, loader));
                }
            }

            return lazyComponents;
        }

        private async Task LoadAndDisplayAsync(
            int navigationId,
            RouteMatch match,
            List<LazyComponent> lazyComponents,
            Dictionary<string, object>? middlewareData)
        {
            foreach (LazyComponent component in lazyComponents)
            {
                try
                {
                    Type componentType = await LoadAsync(component);
                    SetComponentType(component.Match, componentType);
                }
                catch (Exception ex)
                {
                    await HandleErrorAsync(navigationId, ex, RouterErrorType.ComponentLoading, component.Match.Route.Path);
                    return;
                }

                if (navigationId != _navigationId)
                {
                    return;
                }
            }

            _isLoading = false;
            Display(match, middlewareData);
        }

        private async Task<Type> LoadAsync(LazyComponent component)
        {
            if (!_runningLoaders.TryGetValue(component.Loader, out Task<Type>? running))
            {
                running = component.Loader();
                _runningLoaders[component.Loader] = running;
            }

            try
            {
                Type componentType = await running ?? throw new InvalidOperationException(
                    $"The ComponentLoader of route '{component.Pattern}' did not return a component type.");

                _cachedLoaders[component.Pattern] = component.Loader;
                CacheService.CacheComponentType(component.Pattern, componentType);

                return componentType;
            }
            finally
            {
                _runningLoaders.Remove(component.Loader);
            }
        }

        [UnconditionalSuppressMessage("Trimming", "IL2067", Justification = "The type comes from a ComponentLoader of the application, which has to preserve it.")]
        private static void SetComponentType(RouteMatch match, Type componentType)
        {
            match.ComponentType = componentType;
        }

        /// <summary>
        /// Completes a navigation by displaying its result.
        /// </summary>
        /// <param name="match">The match to display, or null if there is none.</param>
        /// <param name="middlewareData">The data that middleware has stored for the matched components.</param>
        private void Display(RouteMatch? match, Dictionary<string, object>? middlewareData)
        {
            _redirectCount = 0;
            _displayedUri = _routedUri;

            _currentMatch = match;
            _componentType = match?.ComponentType;
            _title = match?.Chain().LastOrDefault(level => !string.IsNullOrEmpty(level.Route.Title))?.Route.Title;

            Dictionary<string, object> parameters = match != null && _componentType != null
                ? ComponentParameterBinder.Bind(_componentType, match, middlewareData, BindRouteParameters)
                : [];
            if (ComponentParameterBinder.RequiresNewInstance(_componentParameters, parameters))
            {
                _componentVersion++;
            }

            _componentParameters = parameters;

            UpdatePresentation();

            RouterState.SetCurrentRoute(match, _currentPath, middlewareData);
        }

        /// <summary>
        /// Applies the parameters that only affect how the current route is displayed.
        /// </summary>
        private void UpdatePresentation()
        {
            RouteConfig? route = _currentMatch?.Route;

            // An explicit null means that the route wants no layout at all
            _layoutType = route == null ? null : route.HasExplicitLayout ? route.Layout : DefaultLayout;

            _transitionClass = route != null && EnableTransitions && route.Transition != RouteTransition.None
                ? $"transition-{route.Transition.ToCssClass()}"
                : "";
        }

        /// <summary>
        /// Ends a navigation that middleware or a guard has rejected.
        /// </summary>
        private void Deny(string? redirectPath)
        {
            if (redirectPath != null)
            {
                Redirect(redirectPath);
                return;
            }

            _redirectCount = 0;
            HideIfDisplayed();
        }

        /// <summary>
        /// Removes the current page if it is the one that cannot be opened (any more). Other pages stay visible.
        /// </summary>
        private void HideIfDisplayed()
        {
            if (_displayedUri == null || _displayedUri == _routedUri)
            {
                Display(null, null);
            }
        }

        private void Redirect(string target)
        {
            if (++_redirectCount > MaxRedirects)
            {
                _redirectCount = 0;
                throw new InvalidOperationException(
                    $"Too many redirects. The last one was from '{_currentPath}' to '{target}'. " +
                    "Check whether the target is protected by the same guard, for example because it is a child of the guarded route.");
            }

            // Replacing the history entry keeps the back button from running into the redirect again
            NavigationManager.NavigateTo(RoutePaths.Resolve(NavigationManager, target), replace: true);
        }

        private async Task HandleErrorAsync(int navigationId, Exception exception, RouterErrorType errorType, string? routePath)
        {
            if (navigationId != _navigationId)
            {
                return;
            }

            _isLoading = false;
            _lastNavigationFailed = true;

            string url = _currentPath;
            RouterErrorContext context = new()
            {
                Url = url,
                ErrorType = errorType,
                RoutePath = routePath
            };

            IRouterErrorHandler errorHandler = ServiceProvider.GetService(typeof(IRouterErrorHandler)) as IRouterErrorHandler
                ?? new DefaultRouterErrorHandler(ServiceProvider.GetService<ILoggerFactory>()?.CreateLogger<DefaultRouterErrorHandler>());

            bool shouldShowError = await errorHandler.HandleErrorAsync(exception, context);

            if (OnError.HasDelegate)
            {
                RouterErrorEventArgs args = new()
                {
                    Handled = false,
                    Context = context,
                    Exception = exception
                };

                await OnError.InvokeAsync(args);

                shouldShowError &= !args.Handled;
            }

            if (navigationId != _navigationId)
            {
                return;
            }

            HideIfDisplayed();

            if (shouldShowError)
            {
                _hasError = true;
                _errorInfo = new RouterErrorInfo
                {
                    Url = url,
                    ErrorType = errorType,
                    RoutePath = routePath,
                    Exception = exception,
                    Retry = RefreshAsync
                };
            }
        }

        /// <summary>
        /// Scans the assemblies in AdditionalAssemblies for route attributes. Each one is scanned only once.
        /// </summary>
        [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "The application chooses the assemblies to scan. Assemblies that are loaded on demand are not trimmed.")]
        private void ScanAdditionalAssemblies()
        {
            Assembly[] newAssemblies = [.. AdditionalAssemblies?.Where(_scannedAssemblies.Add) ?? []];
            if (newAssemblies.Length > 0)
            {
                _additionalRoutes.AddRange(RouteAttributeDiscoveryService.DiscoverRoutes(newAssemblies));
                RouteAttributeDiscoveryService.SortBySpecificity(_additionalRoutes);
            }
        }

        private void RenderLayout(RenderTreeBuilder builder)
        {
            builder.OpenComponent(0, _layoutType!);
            builder.AddAttribute(1, "Body", RenderContent);
            builder.CloseComponent();
        }

        private void RenderComponent(RenderTreeBuilder builder)
        {
            builder.OpenComponent(0, _componentType!);
            builder.SetKey(_componentVersion);
            builder.AddMultipleAttributes(1, _componentParameters);
            builder.CloseComponent();
        }

        /// <summary>
        /// Releases all resources used by the Router component.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Releases the unmanaged resources used by the Router component and optionally releases the managed resources.
        /// </summary>
        /// <param name="disposing">
        /// true to release both managed and unmanaged resources; false to release only unmanaged resources.
        /// </param>
        protected virtual void Dispose(bool disposing)
        {
            if (disposing && !_isDisposed)
            {
                _isDisposed = true;
                _navigationId++;
                NavigationManager.LocationChanged -= OnLocationChanged;
                _navigationCts?.Cancel();
                _navigationCts?.Dispose();
            }
        }
    }
}
