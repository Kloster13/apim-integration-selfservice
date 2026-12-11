using Entities;

namespace Contracts.RepositoryContracts;

public interface IIntegrationTypeRepository
{
  /// <summary>The integration type without its questions, or null.</summary>
  /// <summary>The integration type without its questions, or null.</summary>
  Task<IntegrationType?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
  /// <summary>All integration types without their questions.</summary>
  /// <summary>All integration types without their questions.</summary>
  Task<IReadOnlyList<IntegrationType>> GetAllAsync(CancellationToken cancellationToken = default);
  /// <summary>The integration type with its questions, answer options and outgoing transitions.</summary>
  Task<IntegrationType?> GetByIdWithQuestionsAsync(Guid id, CancellationToken ct = default);
  /// <summary>The integration type with only its start question and that question's answer options.</summary>
  /// <summary>The integration type with only its start question and that question's answer options.</summary>
  Task<IntegrationType?> GetWithStartQuestionAsync(Guid integrationId, CancellationToken ct = default);
}
