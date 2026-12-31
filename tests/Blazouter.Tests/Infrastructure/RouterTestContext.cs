using Blazouter.Components;
using Blazouter.Extensions;
using Blazouter.Models;
using Blazouter.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Blazouter.Tests.Infrastructure
{
    /// <summary>
    /// The base class of all tests that render a router.
    /// </summary>
    public abstract class RouterTestContext : BunitContext
    {
        protected RouterTestContext()
        {
            Services.AddBlazouter();
            UseBaseUri("http://localhost/");
        }

        protected TestNavigationManager Navigation { get; private set; } = null!;

        protected RouterStateService RouterState => Services.GetRequiredService<RouterStateService>();

        protected void UseBaseUri(string baseUri)
        {
            Navigation = new TestNavigationManager(baseUri);
            Services.AddSingleton<NavigationManager>(Navigation);
        }

        /// <summary>
        /// Opens a URL and renders a router with the given routes.
        /// </summary>
        protected IRenderedComponent<Router> Open(string url, params RouteConfig[] routes)
        {
            return Open(url, _ => { }, routes);
        }

        protected IRenderedComponent<Router> Open(
            string url,
            Action<ComponentParameterCollectionBuilder<Router>> configure,
            params RouteConfig[] routes)
        {
            Navigation.NavigateTo(url);
            Navigation.History.Clear();

            return Render<Router>(parameters =>
            {
                parameters.Add(router => router.Routes, [.. routes]);
                configure(parameters);
            });
        }

        protected static RouteConfig Route<TComponent>(string path, params RouteConfig[] children) where TComponent : IComponent
        {
            return new RouteConfig { Path = path, Component = typeof(TComponent), Children = [.. children] };
        }
    }
}
