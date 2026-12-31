using Blazouter.Interfaces;
using Blazouter.Models;

namespace Blazouter.BrowserTests.App
{
    public class LoginGuard : IRouteGuard
    {
        public Task<bool> CanActivateAsync(RouteMatch match) => Task.FromResult(false);

        public Task<string?> GetRedirectPathAsync(RouteMatch match) => Task.FromResult<string?>("/login");
    }
}
