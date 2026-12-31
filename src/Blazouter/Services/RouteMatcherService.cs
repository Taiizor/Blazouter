using Blazouter.Interfaces;
using Blazouter.Internal;
using Blazouter.Models;

namespace Blazouter.Services
{
    /// <summary>
    /// Provides the default implementation of route matching logic for Blazouter.
    /// </summary>
    /// <remarks>
    /// <para>
    /// RouteMatcherService implements sophisticated pattern matching to find the best route match for a given URL.
    /// It handles complex routing scenarios including:
    /// </para>
    /// <list type="bullet">
    /// <item><description>Dynamic parameters (e.g., :id, :slug) with automatic extraction and URL decoding</description></item>
    /// <item><description>Nested routes with hierarchical path matching</description></item>
    /// <item><description>Exact vs. partial matching for routes with and without children</description></item>
    /// <item><description>Query string parsing and parameter extraction</description></item>
    /// <item><description>Typed parameters (e.g., :id:int) that only match values of that type</description></item>
    /// <item><description>Wildcards: * matches one segment, or everything that remains at the end of a path</description></item>
    /// <item><description>Route redirects</description></item>
    /// </list>
    /// <para>
    /// The matcher processes routes in order and returns the first match found, except that routes ending in * are
    /// only considered when no other route of the same level matches. For nested routes, it recursively searches
    /// child routes to find the deepest matching route in the hierarchy.
    /// </para>
    /// <para>
    /// This implementation is stateless and thread-safe.
    /// </para>
    /// </remarks>
    /// <example>
    /// Route matching examples:
    /// <code>
    /// var matcher = new RouteMatcherService();
    /// 
    /// // Simple static route
    /// matcher.MatchRoute("/about", routes);
    /// 
    /// // Route with parameter
    /// matcher.MatchRoute("/users/123", routes);  // Extracts { "id": "123" }
    /// 
    /// // Route with query string
    /// matcher.MatchRoute("/search?q=blazor&amp;page=2", routes);  // Extracts query params
    /// 
    /// // Nested route
    /// matcher.MatchRoute("/products/electronics/42", routes);  // Matches parent and child
    /// </code>
    /// </example>
    public class RouteMatcherService : IRouteMatcherService
    {
        /// <summary>
        /// Matches a URL path against a collection of route configurations.
        /// </summary>
        /// <param name="path">
        /// The URL path to match, optionally including a query string (e.g., "/users/123?tab=profile").
        /// The path is automatically normalized by removing trailing slashes and parsing the query string.
        /// </param>
        /// <param name="routes">
        /// The collection of route configurations representing the application's route tree. Routes are
        /// processed in order, and the first matching route is returned.
        /// </param>
        /// <returns>
        /// A <see cref="RouteMatch"/> object containing the matched route configuration, extracted parameters,
        /// and query string values, or null if no route matches the path.
        /// </returns>
        /// <remarks>
        /// <para>
        /// The matching process:
        /// </para>
        /// <list type="number">
        /// <item><description>Separates the path from the query string</description></item>
        /// <item><description>Normalizes the path (handles trailing slashes, empty paths become "/")</description></item>
        /// <item><description>Parses the query string into key-value pairs</description></item>
        /// <item><description>Recursively searches through routes and their children for a match</description></item>
        /// <item><description>Extracts dynamic parameters from matching route patterns</description></item>
        /// </list>
        /// <para>
        /// For routes with children, the algorithm attempts to find the deepest matching child route.
        /// If a parent route matches but no child matches, the parent is returned only if it matches exactly.
        /// </para>
        /// </remarks>
        public RouteMatch? MatchRoute(string path, List<RouteConfig> routes)
        {
            int queryIndex = path.IndexOf('?');
            string pathWithoutQuery = queryIndex < 0 ? path : path[..queryIndex];
            string queryString = queryIndex < 0 ? string.Empty : path[(queryIndex + 1)..];

            pathWithoutQuery = pathWithoutQuery.TrimEnd('/');
            if (pathWithoutQuery.Length == 0)
            {
                pathWithoutQuery = "/";
            }

            Dictionary<string, string[]> queryValues = QueryStringParser.Parse(queryString);
            string[] segments = RoutePaths.Split(pathWithoutQuery);

            MatchContext context = new(
                pathWithoutQuery,
                segments,
                [.. segments.Select(Uri.UnescapeDataString)],
                queryValues.ToDictionary(pair => pair.Key, pair => pair.Value[^1]),
                queryValues);

            return MatchLevel(context, routes, 0, []);
        }

        /// <summary>
        /// The parts of a URL that stay the same while the route tree is searched.
        /// </summary>
        private sealed record MatchContext(
            string Path,
            string[] Segments,
            string[] DecodedSegments,
            Dictionary<string, string> Query,
            Dictionary<string, string[]> QueryValues);

        /// <summary>
        /// Matches the remaining URL segments against the routes of one level of the route tree.
        /// </summary>
        /// <param name="context">The URL being matched.</param>
        /// <param name="routes">The routes of this level.</param>
        /// <param name="start">The index of the first segment that the parent routes have not consumed.</param>
        /// <param name="parentParameters">The parameters extracted by the parent routes.</param>
        /// <returns>The first match, or null.</returns>
        private static RouteMatch? MatchLevel(
            MatchContext context,
            List<RouteConfig> routes,
            int start,
            Dictionary<string, string> parentParameters)
        {
            List<(RouteConfig Route, string[] Pattern)>? catchAllRoutes = null;

            foreach (RouteConfig route in routes)
            {
                string[] pattern = RoutePaths.Split(route.Path);
                if (IsCatchAll(pattern))
                {
                    (catchAllRoutes ??= []).Add((route, pattern));
                    continue;
                }

                RouteMatch? match = MatchSingle(context, route, pattern, start, parentParameters);
                if (match != null)
                {
                    return match;
                }
            }

            // Catch-all routes only apply when nothing else does, the most specific one first
            return catchAllRoutes?
                .OrderByDescending(candidate => candidate.Pattern.Length)
                .Select(candidate => MatchSingle(context, candidate.Route, candidate.Pattern, start, parentParameters))
                .FirstOrDefault(match => match != null);
        }

        /// <summary>
        /// Matches the remaining URL segments against one route and its descendants.
        /// </summary>
        private static RouteMatch? MatchSingle(
            MatchContext context,
            RouteConfig route,
            string[] pattern,
            int start,
            Dictionary<string, string> parentParameters)
        {
            if (!TryConsume(context, pattern, start, parentParameters, out int next, out Dictionary<string, string> parameters))
            {
                return null;
            }

            bool isComplete = next == context.Segments.Length;

            RouteMatch match = new()
            {
                Route = route,
                Params = parameters,
                Query = context.Query,
                MatchedPath = context.Path,
                ComponentType = route.Component,
                QueryValues = context.QueryValues,
                ConsumedPath = "/" + string.Join('/', context.Segments.Take(next))
            };

            if (!string.IsNullOrEmpty(route.RedirectTo))
            {
                match.ComponentType = null;
                match.MatchedPath = RoutePaths.ResolveRedirect(route.RedirectTo, parameters);
                return isComplete ? match : null;
            }

            if (route.Exact && !isComplete)
            {
                return null;
            }

            match.Child = MatchLevel(context, route.Children, next, parameters);

            // Without a matching child, a route only matches when it accounts for the whole URL
            return match.Child != null || isComplete ? match : null;
        }

        /// <summary>
        /// Consumes as many URL segments as a route pattern describes.
        /// </summary>
        /// <param name="context">The URL being matched.</param>
        /// <param name="pattern">The segments of the route path.</param>
        /// <param name="start">The index of the first available URL segment.</param>
        /// <param name="parentParameters">The parameters to start from.</param>
        /// <param name="next">The index of the first segment that was not consumed.</param>
        /// <param name="parameters">The parent parameters and the ones extracted by this pattern.</param>
        /// <returns>true if the pattern matches; otherwise false.</returns>
        /// <remarks>
        /// <list type="bullet">
        /// <item><description><strong>Static:</strong> "users" matches the same text, whether or not the URL encodes it</description></item>
        /// <item><description><strong>Parameter:</strong> ":id" matches any single segment, ":id:int" only an integer</description></item>
        /// <item><description><strong>Wildcard:</strong> "*" matches any single segment</description></item>
        /// <item><description><strong>Catch-all:</strong> "*" at the end matches all remaining segments, but at least one.
        /// They are available as the parameter "*"</description></item>
        /// </list>
        /// </remarks>
        private static bool TryConsume(
            MatchContext context,
            string[] pattern,
            int start,
            Dictionary<string, string> parentParameters,
            out int next,
            out Dictionary<string, string> parameters)
        {
            next = start;
            parameters = parentParameters;

            if (context.Segments.Length - start < pattern.Length)
            {
                return false;
            }

            List<KeyValuePair<string, string>>? ownParameters = null;

            for (int i = 0; i < pattern.Length; i++)
            {
                string segment = context.DecodedSegments[next];

                if (pattern[i].StartsWith(':'))
                {
                    (string name, string? constraint) = RouteConstraints.Parse(pattern[i]);
                    if (constraint != null && !RouteConstraints.IsSatisfied(constraint, segment))
                    {
                        return false;
                    }

                    (ownParameters ??= []).Add(new(name, segment));
                }
                else if (pattern[i] == "*")
                {
                    if (i == pattern.Length - 1)
                    {
                        (ownParameters ??= []).Add(new("*", string.Join('/', context.DecodedSegments.Skip(next))));
                        next = context.Segments.Length;
                        break;
                    }
                }
                else if (!string.Equals(Uri.UnescapeDataString(pattern[i]), segment, StringComparison.Ordinal))
                {
                    return false;
                }

                next++;
            }

            // Every match gets its own dictionary, and only once it is known to match
            parameters = new Dictionary<string, string>(parentParameters);
            foreach (KeyValuePair<string, string> parameter in ownParameters ?? [])
            {
                parameters[parameter.Key] = parameter.Value;
            }

            return true;
        }

        private static bool IsCatchAll(string[] pattern)
        {
            return pattern.Length > 0 && pattern[^1] == "*";
        }
    }
}
