using Npgsql;

namespace DatabaseRepositories.Data;

/// <summary>Maps C# enum values to database labels, e.g. InProgress -> IN_PROGRESS.</summary>
internal sealed class UpperSnakeCaseNameTranslator : INpgsqlNameTranslator
{
    /// <summary>The snake_case type name.</summary>
    /// <summary>The snake_case type name.</summary>
    public string TranslateTypeName(string clrName) => SnakeCase.Lower(clrName);
    /// <summary>The UPPER_SNAKE_CASE enum label.</summary>
    /// <summary>The UPPER_SNAKE_CASE enum label.</summary>
    public string TranslateMemberName(string clrName) => SnakeCase.Upper(clrName);
}
