using Entities;
using Contracts.RepositoryContracts;
using Services.Dtos;

namespace Services;

public class IntegrationService(IIntegrationTypeRepository integrationRepo)
{
  /// <summary>The integration types shown on the start page: only those an order can be placed for.</summary>
  public async Task<IReadOnlyList<IntegrationSummaryDto>> GetAllIntegrations(CancellationToken ct = default)
  {
    var types = await integrationRepo.GetAllAsync(ct);
    return types
      .Where(t => IntegrationTypeIds.Orderable.Contains(t.Id))
      .Select(t => new IntegrationSummaryDto(t.Id, t.Name, t.Description))
      .ToList();
  }
}
