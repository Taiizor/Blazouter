using Blazouter.Enums;
using Blazouter.Extensions;
using Blazouter.Internal;
using Blazouter.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Blazouter.Components
{
    /// <summary>
    /// A component that renders child routes within nested route hierarchies.
    /// </summary>
    /// <remarks>
    /// <para>
    /// RouterOutlet is used in parent route components to display their matched child routes.
    /// It's the key component for implementing nested routing in Blazouter, similar to React Router's
    /// Outlet component.
    /// </para>
    /// <para>
    /// When a parent route matches and has children defined, the parent component renders normally
    /// and can include a RouterOutlet component where the child route's component should appear.
    /// The outlet automatically determines which child route matches and renders it.
    /// </para>
    /// <para>
    /// Key features:
    /// </para>
    /// <list type="bullet">
    /// <item><description>Automatic child route detection and rendering</description></item>
    /// <item><description>Support for transition animations on child routes</description></item>
    /// <item><description>Component key generation to force re-render on parameter changes</description></item>
    /// <item><description>Reactive updates when navigation occurs</description></item>
    /// <item><description>Optional default content when no child matches</description></item>
    /// </list>
    /// </remarks>
    /// <example>
    /// Parent component with outlet:
    /// <code>
    /// @* UserLayout.razor *@
    /// &lt;div class="user-layout"&gt;
    ///     &lt;h1&gt;Users&lt;/h1&gt;
    ///     &lt;nav&gt;
    ///         &lt;RouterLink Href="/users"&gt;List&lt;/RouterLink&gt;
    ///         &lt;RouterLink Href="/users/new"&gt;New User&lt;/RouterLink&gt;
    ///     &lt;/nav&gt;
    ///     &lt;RouterOutlet&gt;
    ///         &lt;DefaultContent&gt;
    ///             &lt;p&gt;Select a user or create a new one&lt;/p&gt;
    ///         &lt;/DefaultContent&gt;
    ///     &lt;/RouterOutlet&gt;
    /// &lt;/div&gt;
    /// </code>
    /// </example>
    /// <example>
    /// Route configuration for nested routes:
    /// <code>
    /// new RouteConfig
    /// {
    ///     Path = "/users",
    ///     Component = typeof(UserLayout),
    ///     Children = new List&lt;RouteConfig&gt;
    ///     {
    ///         new RouteConfig { Path = "", Component = typeof(UserList), Exact = true },
    ///         new RouteConfig { Path = "new", Component = typeof(UserCreate) },
    ///         new RouteConfig { Path = ":id", Component = typeof(UserDetail) }
    ///     }
    /// }
    /// </code>
    /// </example>
    public partial class RouterOutlet
    {
        /// <summary>
        /// Gets or sets the content to display when no child route matches.
        /// </summary>
        /// <value>
        /// A <see cref="RenderFragment"/> containing the default content, or null to display nothing.
        /// </value>
        /// <remarks>
        /// <para>
        /// This content is shown when the parent route matches but no child route matches the current URL.
        /// It's useful for providing guidance or default information in the outlet area.
        /// </para>
        /// <para>
        /// For example, in a user management section with /users (list) and /users/:id (detail), the
        /// default content could appear at /users when no specific user is selected.
        /// </para>
        /// </remarks>
        [Parameter]
        public RenderFragment? DefaultContent { get; set; }

        /// <summary>
        /// Gets or sets the current route match from the parent component.
        /// </summary>
        /// <value>
        /// A <see cref="RouteMatch"/> object cascaded from the parent router, or null.
        /// </value>
        /// <remarks>
        /// This is a cascading parameter that receives the route match of the surrounding routed component. The
        /// outlet renders its child, and passes that child on to the outlets inside of it. This way outlets can be
        /// nested to any depth. Applications typically don't need to set this parameter explicitly.
        /// </remarks>
        [CascadingParameter]
        public RouteMatch? RouteMatch { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether route transitions and animations are enabled for child routes.
        /// </summary>
        /// <value>
        /// true to enable transitions (default); false to disable transitions for this outlet.
        /// </value>
        /// <remarks>
        /// <para>
        /// When enabled, the outlet applies CSS transition classes based on each child route's Transition
        /// property, creating smooth visual effects when switching between child routes.
        /// </para>
        /// <para>
        /// This can be disabled per-outlet without affecting the main Router's transition settings,
        /// allowing fine-grained control over where animations appear in the application.
        /// </para>
        /// </remarks>
        [Parameter]
        public bool EnableTransitions { get; set; } = true;

        [CascadingParameter]
        private Router? OwningRouter { get; set; }

        private RouteMatch? _childMatch;
        private Dictionary<string, object> _componentParameters = [];
        private string _transitionClass = "";
        private string _componentKey = "";
        private int _componentVersion;

        /// <summary>
        /// Subscribes to route changes.
        /// </summary>
        protected override void OnInitialized()
        {
            RouterState.OnRouteChanged += OnRouteChanged;
        }

        /// <summary>
        /// Updates the outlet when the route match of the surrounding component changes.
        /// </summary>
        protected override void OnParametersSet()
        {
            UpdateChildRoute();
        }

        private void OnRouteChanged(RouteMatch? route)
        {
            // Inside of a Router, the cascading route match announces the change
            if (RouteMatch == null)
            {
                _ = InvokeAsync(() =>
                {
                    UpdateChildRoute();
                    StateHasChanged();
                });
            }
        }

        private void UpdateChildRoute()
        {
            _childMatch = (RouteMatch ?? RouterState.CurrentRoute)?.Child;

            if (_childMatch?.ComponentType == null)
            {
                return;
            }

            Dictionary<string, object> parameters = ComponentParameterBinder.Bind(
                _childMatch.ComponentType,
                _childMatch,
                RouterState.MiddlewareData,
                OwningRouter?.BindRouteParameters == true);
            if (ComponentParameterBinder.RequiresNewInstance(_componentParameters, parameters))
            {
                _componentVersion++;
            }

            _componentParameters = parameters;

            _transitionClass = EnableTransitions && _childMatch.Route.Transition != RouteTransition.None
                ? $"transition-{_childMatch.Route.Transition.ToCssClass()}"
                : "";

            // Recreate the component when its own part of the URL changes, but not when only a deeper route does
            string values = string.Join("_", _childMatch.Params.Select(p => $"{p.Key}={p.Value}"));
            _componentKey = $"{_childMatch.ConsumedPath ?? _childMatch.MatchedPath}_{values}_{_componentVersion}";
        }

        private void RenderComponent(RenderTreeBuilder builder)
        {
            builder.OpenComponent(0, _childMatch!.ComponentType!);
            builder.AddMultipleAttributes(1, _componentParameters);
            builder.CloseComponent();
        }

        /// <summary>
        /// Releases all resources used by the RouterOutlet component.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Releases the unmanaged resources used by the RouterOutlet component and optionally releases the managed resources.
        /// </summary>
        /// <param name="disposing">
        /// true to release both managed and unmanaged resources; false to release only unmanaged resources.
        /// </param>
        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
            {
                RouterState.OnRouteChanged -= OnRouteChanged;
            }
        }
    }
}
