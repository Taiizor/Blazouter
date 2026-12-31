using Microsoft.AspNetCore.Components;

namespace Blazouter.Internal
{
    /// <summary>
    /// Path helpers shared by the router, the links and the navigation service.
    /// </summary>
    internal static class RoutePaths
    {
        /// <summary>
        /// Splits a path into its segments, ignoring leading and trailing slashes.
        /// </summary>
        public static string[] Split(string path)
        {
            string trimmed = path.Trim('/');
            return trimmed.Length == 0 ? [] : trimmed.Split('/');
        }

        /// <summary>
        /// Appends a child route path to the pattern of its parent.
        /// </summary>
        public static string Combine(string parent, string child)
        {
            string trimmedChild = child.Trim('/');
            string trimmedParent = parent.TrimEnd('/');
            return trimmedChild.Length == 0
                ? (trimmedParent.Length == 0 ? "/" : trimmedParent)
                : $"{trimmedParent}/{trimmedChild}";
        }

        /// <summary>
        /// Gets the current location relative to the application's base path, always starting with a slash.
        /// </summary>
        /// <returns>The path and the query string (including its question mark, or empty).</returns>
        public static (string Path, string Query) GetCurrentLocation(NavigationManager navigationManager)
        {
            string relative = navigationManager.ToBaseRelativePath(navigationManager.Uri);
            relative = RemoveFragment(relative);

            int queryIndex = relative.IndexOf('?');
            return queryIndex < 0
                ? ("/" + relative, string.Empty)
                : ("/" + relative[..queryIndex], relative[queryIndex..]);
        }

        /// <summary>
        /// Turns an application path such as "/users" into one that stays inside the application's base path.
        /// </summary>
        /// <remarks>
        /// Paths that already contain the base path, relative paths and absolute URLs are returned unchanged.
        /// </remarks>
        public static string Resolve(NavigationManager navigationManager, string path)
        {
            if (!path.StartsWith('/') || path.StartsWith("//", StringComparison.Ordinal))
            {
                return path;
            }

            string basePath = new Uri(navigationManager.BaseUri).AbsolutePath.TrimEnd('/');
            if (basePath.Length == 0 || IsSameOrBelow(RemoveQueryAndFragment(path), basePath))
            {
                return path;
            }

            return basePath + path;
        }

        /// <summary>
        /// Determines whether a link target points at the given application path.
        /// </summary>
        /// <param name="navigationManager">The navigation manager that knows the base path.</param>
        /// <param name="href">The link target.</param>
        /// <param name="currentPath">The current application path.</param>
        /// <param name="exact">true to require the same path; false to also accept paths below the target.</param>
        public static bool IsActive(NavigationManager navigationManager, string href, string currentPath, bool exact)
        {
            string target;
            try
            {
                Uri absolute = navigationManager.ToAbsoluteUri(Resolve(navigationManager, href));
                target = navigationManager.ToBaseRelativePath(absolute.AbsoluteUri);
            }
            catch (Exception ex) when (ex is ArgumentException or UriFormatException)
            {
                // The target is outside of the application
                return false;
            }

            target = Uri.UnescapeDataString(RemoveQueryAndFragment(target)).Trim('/');
            string current = Uri.UnescapeDataString(currentPath).Trim('/');

            // "/" is the parent of every path, so it only counts as active on the home page itself
            return exact || target.Length == 0
                ? string.Equals(current, target, StringComparison.Ordinal)
                : IsSameOrBelow(current, target);
        }

        /// <summary>
        /// Replaces the ":name" segments of a redirect target with the matched parameters.
        /// </summary>
        public static string ResolveRedirect(string target, IReadOnlyDictionary<string, string> parameters)
        {
            if (parameters.Count == 0 || !target.Contains("/:", StringComparison.Ordinal))
            {
                return target;
            }

            int suffixIndex = target.IndexOfAny(['?', '#']);
            string path = suffixIndex < 0 ? target : target[..suffixIndex];
            string suffix = suffixIndex < 0 ? string.Empty : target[suffixIndex..];

            IEnumerable<string> segments = path.Split('/').Select(segment =>
                segment.StartsWith(':') && parameters.TryGetValue(segment[1..], out string? value)
                    ? Uri.EscapeDataString(value)
                    : segment);

            return string.Join('/', segments) + suffix;
        }

        private static bool IsSameOrBelow(string path, string parent)
        {
            return path.StartsWith(parent, StringComparison.Ordinal)
                && (path.Length == parent.Length || path[parent.Length] == '/');
        }

        private static string RemoveFragment(string path)
        {
            int index = path.IndexOf('#');
            return index < 0 ? path : path[..index];
        }

        private static string RemoveQueryAndFragment(string path)
        {
            int index = path.IndexOfAny(['?', '#']);
            return index < 0 ? path : path[..index];
        }
    }
}
