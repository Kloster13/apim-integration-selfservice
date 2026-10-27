using Entities;
using RepositoryContracts;

namespace Services;

public class OrchestrationService(IIntegrationTypeRepository integrationTypeRepository)
{
  public async Task<IntegrationType?> GetFirstQuestion()
  {
    return await integrationTypeRepository.GetWithQuestionsByNameAsync("REST API");
  }
}
