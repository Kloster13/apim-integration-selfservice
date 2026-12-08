using Entities;
using Contracts.RepositoryContracts;

namespace Services;

public class IntegrationService(IIntegrationTypeRepository integrationRepo)
{
  public async Task<IReadOnlyList<IntegrationType>> GetAllIntegrations(CancellationToken ct = default)
  {
    return await integrationRepo.GetAllAsync(ct);
  }
}
