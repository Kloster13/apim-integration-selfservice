using Microsoft.AspNetCore.Mvc;
using Services;
using Services.Dtos;

namespace PortalWebApi.Controllers;

[ApiController]
[Route("api/integrations")]
public class IntegrationController(IntegrationService integrationService, FlowService flowService) : ControllerBase
{
  [HttpGet("{integrationId:Guid}")]
  public async Task<IActionResult> GetFirstQuestion([FromRoute] Guid integrationId, CancellationToken ct = default)
  {
    var toReturn = await flowService.GetFirstQuestionAsync(integrationId, ct);
    if (toReturn is null)
      return NotFound();
    return Ok(toReturn);
  }

  [HttpPost("next")]
  public async Task<IActionResult> GetNextQuestion([FromBody] NextQuestionRequest request,
    CancellationToken ct = default)
  {
    var toReturn = await flowService.GetNextQuestionAsync(request, ct);
    return Ok(toReturn);
  }

  [HttpGet]
  public async Task<IActionResult> GetAllIntegrations(CancellationToken ct = default)
  {
    var toReturn = await integrationService.GetAllIntegrations(ct);
    return Ok(toReturn);
  }
}
