using System.Text;

namespace DatabaseRepositories.Data;

internal static class SnakeCase
{
    /// <summary>Converts PascalCase to snake_case, e.g. IntegrationTypeId -> integration_type_id.</summary>
    public static string Lower(string name)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < name.Length; i++)
        {
            if (i > 0 && char.IsUpper(name[i])) sb.Append('_');
            sb.Append(char.ToLowerInvariant(name[i]));
        }
        return sb.ToString();
    }

    /// <summary>Converts PascalCase to UPPER_SNAKE_CASE, e.g. InProgress -> IN_PROGRESS.</summary>
    public static string Upper(string name) => Lower(name).ToUpperInvariant();
}
