using Microsoft.AspNetCore.Mvc;
using Services;

namespace PortalWebApi.Controllers;
[ApiController]
[Route("api/integrations")]
public class IntegrationController(IntegrationService integrationService) : ControllerBase
{
  [HttpGet("{integrationId:Guid}")]
  public async Task<IActionResult> GetFirstQuestion([FromRoute]Guid integrationId, CancellationToken ct = default)
  {
    var toReturn = await integrationService.GetFirstQuestion(integrationId,ct);
    if (toReturn is null)
      return NotFound();
    return Ok(toReturn);
  }

  [HttpGet]
  public async Task<IActionResult> GetAllIntegrations(CancellationToken ct = default)
  {
    var toReturn = await integrationService.GetAllIntegrations(ct);
    return Ok(toReturn);
  }
}
