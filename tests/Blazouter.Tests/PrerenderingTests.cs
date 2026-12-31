using Blazouter.Components;
using Blazouter.Extensions;
using Blazouter.Models;
using Blazouter.Tests.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using System.Net;

namespace Blazouter.Tests
{
    [Route("/{**path}")]
    public class PrerenderedApp : ComponentBase
    {
        [Parameter] public string? Path { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            List<RouteConfig> routes =
            [
                new() { Path = "/login", Component = typeof(LoginPage) },
                new() { Path = "/users/:id", Component = typeof(StatePage) },
                new() { Path = "/old", RedirectTo = "/login" },
                new() { Path = "/admin", Component = typeof(ParentPage), Guards = [typeof(LoginGuard)], Children = [new() { Path = "users", Component = typeof(SecretPage) }] }
            ];

            builder.OpenComponent<Router>(0);
            builder.AddAttribute(1, nameof(Router.Routes), routes);
            builder.CloseComponent();
        }

        public class LoginGuard : Interfaces.IRouteGuard
        {
            public async Task<bool> CanActivateAsync(RouteMatch match)
            {
                await Task.Yield();
                return false;
            }

            public Task<string?> GetRedirectPathAsync(RouteMatch match) => Task.FromResult<string?>("/login");
        }
    }

    /// <summary>
    /// Runs the router inside of a real ASP.NET Core application.
    /// </summary>
    public class PrerenderingTests : IAsyncLifetime
    {
        private WebApplication _app = null!;

        public async ValueTask InitializeAsync()
        {
            WebApplicationBuilder builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();
            builder.Services.AddRazorComponents();
            builder.Services.AddBlazouter();

            _app = builder.Build();
            _app.UsePathBase("/app");
            _app.UseRouting();
            _app.UseAntiforgery();
            _app.MapRazorComponents<PrerenderedApp>();
            await _app.StartAsync();
        }

        public async ValueTask DisposeAsync()
        {
            await _app.DisposeAsync();
            GC.SuppressFinalize(this);
        }

        [Theory]
        [InlineData("/old", "/login")]
        [InlineData("/admin/users", "/login")]
        [InlineData("/app/admin/users", "/app/login")]
        public async Task Redirects_are_sent_to_the_browser(string url, string expected)
        {
            HttpResponseMessage response = await _app.GetTestClient().GetAsync(url, TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Equal(expected, new Uri(new Uri("http://localhost"), response.Headers.Location!).AbsolutePath);
        }

        [Theory]
        [InlineData("/users/5")]
        [InlineData("/app/users/5")]
        public async Task Pages_are_prerendered(string url)
        {
            string html = await _app.GetTestClient().GetStringAsync(url, TestContext.Current.CancellationToken);
            Assert.Contains("[path=/users/5 id=5]", html);
        }
    }
}
