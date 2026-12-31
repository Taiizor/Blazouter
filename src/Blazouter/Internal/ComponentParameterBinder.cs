using Blazouter.Models;
using Microsoft.AspNetCore.Components;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;

namespace Blazouter.Internal
{
    /// <summary>
    /// Builds the parameters that a routed component receives.
    /// </summary>
    internal static class ComponentParameterBinder
    {
        /// <summary>
        /// Collects route parameters, route data and middleware data, in ascending order of precedence.
        /// </summary>
        /// <param name="componentType">The component that will be rendered.</param>
        /// <param name="match">The match that the component belongs to.</param>
        /// <param name="middlewareData">The data that middleware has stored for this navigation.</param>
        /// <param name="bindRouteParameters">Whether URL parameters are passed to the component as well.</param>
        /// <returns>Only values for which the component declares a [Parameter] property.</returns>
        public static Dictionary<string, object> Bind(
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type componentType,
            RouteMatch match,
            IReadOnlyDictionary<string, object>? middlewareData,
            bool bindRouteParameters)
        {
            Dictionary<string, object> parameters = new(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, Type> accepted = GetParameterProperties(componentType);

            if (bindRouteParameters)
            {
                foreach (KeyValuePair<string, string> parameter in match.Params)
                {
                    if (accepted.TryGetValue(parameter.Key, out Type? type) && TryConvert(parameter.Value, type, out object? value))
                    {
                        parameters[parameter.Key] = value;
                    }
                }
            }

            AddAccepted(parameters, accepted, match.Route.Data);

            if (middlewareData != null)
            {
                AddAccepted(parameters, accepted, middlewareData);
            }

            return parameters;
        }

        /// <summary>
        /// Determines whether a component has to be created again to forget values that it no longer receives.
        /// </summary>
        /// <remarks>
        /// Blazor leaves a property unchanged when its parameter is missing. A component that is reused for the next
        /// route would otherwise keep showing the data of the previous one.
        /// </remarks>
        public static bool RequiresNewInstance(Dictionary<string, object> previous, Dictionary<string, object> current)
        {
            return previous.Keys.Any(name => !current.ContainsKey(name));
        }

        private static void AddAccepted(
            Dictionary<string, object> parameters,
            Dictionary<string, Type> accepted,
            IEnumerable<KeyValuePair<string, object>> values)
        {
            foreach (KeyValuePair<string, object> value in values)
            {
                if (accepted.ContainsKey(value.Key))
                {
                    parameters[value.Key] = value.Value;
                }
            }
        }

        // [CascadingParameter] is left out on purpose: Blazor rejects explicit values for such properties
        private static Dictionary<string, Type> GetParameterProperties(
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type componentType)
        {
            Dictionary<string, Type> properties = new(StringComparer.OrdinalIgnoreCase);

            foreach (PropertyInfo property in componentType.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (property.GetCustomAttribute<ParameterAttribute>() != null)
                {
                    properties.TryAdd(property.Name, property.PropertyType);
                }
            }

            return properties;
        }

        private static bool TryConvert(string text, Type targetType, [NotNullWhen(true)] out object? value)
        {
            Type type = Nullable.GetUnderlyingType(targetType) ?? targetType;
            CultureInfo culture = CultureInfo.InvariantCulture;

            value = type switch
            {
                _ when type == typeof(string) || type == typeof(object) => text,
                _ when type == typeof(int) => int.TryParse(text, NumberStyles.Integer, culture, out int result) ? result : null,
                _ when type == typeof(long) => long.TryParse(text, NumberStyles.Integer, culture, out long result) ? result : null,
                _ when type == typeof(Guid) => Guid.TryParse(text, out Guid result) ? result : null,
                _ when type == typeof(bool) => bool.TryParse(text, out bool result) ? result : null,
                _ when type == typeof(double) => double.TryParse(text, NumberStyles.Float, culture, out double result) ? result : null,
                _ when type == typeof(decimal) => decimal.TryParse(text, NumberStyles.Number, culture, out decimal result) ? result : null,
                _ when type == typeof(DateTime) => DateTime.TryParse(text, culture, DateTimeStyles.RoundtripKind, out DateTime result) ? result : null,
                _ when type.IsEnum => Enum.TryParse(type, text, ignoreCase: true, out object? result) ? result : null,
                _ => null
            };

            return value != null;
        }
    }
}
