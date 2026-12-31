using System.Globalization;

namespace Blazouter.Internal
{
    /// <summary>
    /// Evaluates the type constraints of route parameters, such as ":id:int".
    /// </summary>
    internal static class RouteConstraints
    {
        /// <summary>
        /// Splits a parameter segment into its name and its optional constraint.
        /// </summary>
        /// <param name="segment">The segment, including its leading colon.</param>
        public static (string Name, string? Constraint) Parse(string segment)
        {
            int separator = segment.IndexOf(':', 1);
            return separator < 0
                ? (segment[1..], null)
                : (segment[1..separator], segment[(separator + 1)..]);
        }

        /// <summary>
        /// Determines whether a value satisfies a constraint.
        /// </summary>
        /// <exception cref="InvalidOperationException">The constraint is unknown.</exception>
        public static bool IsSatisfied(string constraint, string value)
        {
            CultureInfo culture = CultureInfo.InvariantCulture;
            return constraint.ToLowerInvariant() switch
            {
                "int" => int.TryParse(value, NumberStyles.Integer, culture, out _),
                "long" => long.TryParse(value, NumberStyles.Integer, culture, out _),
                "guid" => Guid.TryParse(value, out _),
                "bool" => bool.TryParse(value, out _),
                "double" => double.TryParse(value, NumberStyles.Float, culture, out _),
                "decimal" => decimal.TryParse(value, NumberStyles.Number, culture, out _),
                "datetime" => DateTime.TryParse(value, culture, DateTimeStyles.None, out _),
                _ => throw new InvalidOperationException(
                    $"Unknown route constraint '{constraint}'. Supported constraints: int, long, guid, bool, double, decimal, datetime.")
            };
        }
    }
}
