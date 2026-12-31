using Blazouter.Interfaces;
using Blazouter.Models;

namespace Blazouter.Tests.Infrastructure
{
    public class UnregisteredDependency;

    /// <summary>
    /// Configurable guard that is registered in dependency injection.
    /// </summary>
    public class TestGuard : IRouteGuard
    {
        public Func<RouteMatch, Task<bool>> CanActivate { get; set; } = _ => Task.FromResult(true);

        public string? RedirectPath { get; set; }

        public List<string> Calls { get; } = [];

        public Task<bool> CanActivateAsync(RouteMatch match)
        {
            Calls.Add(match.Route.Path);
            return CanActivate(match);
        }

        public Task<string?> GetRedirectPathAsync(RouteMatch match)
        {
            return Task.FromResult(RedirectPath);
        }
    }

    public class SecondTestGuard : TestGuard;

    public class DenyingGuard : IRouteGuard
    {
        public Task<bool> CanActivateAsync(RouteMatch match) => Task.FromResult(false);

        public Task<string?> GetRedirectPathAsync(RouteMatch match) => Task.FromResult<string?>(null);
    }

    public class GuardWithDependency(UnregisteredDependency dependency) : DenyingGuard
    {
        public UnregisteredDependency Dependency { get; } = dependency;
    }

    public class DisposableGuard : DenyingGuard, IDisposable
    {
        public static int Disposed;

        public void Dispose()
        {
            Interlocked.Increment(ref Disposed);
            GC.SuppressFinalize(this);
        }
    }

    public class AsyncDisposableGuard : DenyingGuard, IAsyncDisposable
    {
        public static int Disposed;

        public ValueTask DisposeAsync()
        {
            Interlocked.Increment(ref Disposed);
            GC.SuppressFinalize(this);
            return ValueTask.CompletedTask;
        }
    }

    /// <summary>
    /// Configurable middleware that is registered in dependency injection.
    /// </summary>
    public class TestMiddleware : IRouteMiddleware
    {
        public Func<RouteMiddlewareContext, Func<Task>, Task> Handler { get; set; } = (_, next) => next();

        public Task InvokeAsync(RouteMiddlewareContext context, Func<Task> next) => Handler(context, next);
    }

    public class SecondTestMiddleware : TestMiddleware;

    public class MiddlewareWithDependency(UnregisteredDependency dependency) : TestMiddleware
    {
        public UnregisteredDependency Dependency { get; } = dependency;
    }
}
