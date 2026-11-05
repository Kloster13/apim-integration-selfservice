using Npgsql;

namespace DatabaseRepositories.Data;

/// <summary>Maps C# enum values to the labels used in the EER diagram, e.g. InProgress -> IN_PROGRESS.</summary>
internal sealed class UpperSnakeCaseNameTranslator : INpgsqlNameTranslator
{
    public string TranslateTypeName(string clrName) => SnakeCase.Lower(clrName);
    public string TranslateMemberName(string clrName) => SnakeCase.Upper(clrName);
}
