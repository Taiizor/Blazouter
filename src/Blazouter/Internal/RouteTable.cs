using Blazouter.Models;

namespace Blazouter.Internal
{
    /// <summary>
    /// Copies and compares route tables, so the router can tell whether its routes have really changed.
    /// </summary>
    /// <remarks>
    /// A parent component that is rendered again passes its routes again. Running guards and middleware
    /// for the same routes and the same URL would repeat their side effects.
    /// </remarks>
    internal static class RouteTable
    {
        /// <summary>
        /// Copies a route table, so later changes to the original can be detected.
        /// </summary>
        public static List<RouteConfig> Snapshot(List<RouteConfig> routes)
        {
            return [.. routes.Select(route => route.Copy())];
        }

        /// <summary>
        /// Determines whether two route tables are equivalent.
        /// </summary>
        /// <param name="left">The first route table.</param>
        /// <param name="right">The second route table.</param>
        /// <param name="ignoreInstances">
        /// true to ignore route data and the variables that component loaders have captured. Both differ on every
        /// render when a parent builds its routes inline.
        /// </param>
        public static bool AreEquivalent(List<RouteConfig> left, List<RouteConfig> right, bool ignoreInstances)
        {
            if (left.Count != right.Count)
            {
                return false;
            }

            for (int i = 0; i < left.Count; i++)
            {
                if (!AreEquivalent(left[i], right[i], ignoreInstances))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool AreEquivalent(RouteConfig left, RouteConfig right, bool ignoreInstances)
        {
            return left.Path == right.Path
                && left.Component == right.Component
                && left.RedirectTo == right.RedirectTo
                && left.Exact == right.Exact
                && left.Title == right.Title
                && left.Layout == right.Layout
                && left.HasExplicitLayout == right.HasExplicitLayout
                && left.Transition == right.Transition
                && left.EnableCache == right.EnableCache
                && left.Guards.SequenceEqual(right.Guards)
                && left.Middleware.SequenceEqual(right.Middleware)
                && (ignoreInstances
                    ? left.ComponentLoader?.Method == right.ComponentLoader?.Method
                    : Equals(left.ComponentLoader, right.ComponentLoader) && HaveSameData(left.Data, right.Data))
                && AreEquivalent(left.Children, right.Children, ignoreInstances);
        }

        private static bool HaveSameData(Dictionary<string, object> left, Dictionary<string, object> right)
        {
            return left.Count == right.Count
                && left.All(pair => right.TryGetValue(pair.Key, out object? value) && Equals(pair.Value, value));
        }
    }
}
