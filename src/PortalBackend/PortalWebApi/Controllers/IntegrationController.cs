using Microsoft.AspNetCore.Mvc;
using Services;
using Services.Dtos;

namespace PortalWebApi.Controllers;

[ApiController]
[Route("api/integrations")]
public class IntegrationController(IntegrationService integrationService, FlowService flowService) : ControllerBase
{
  /// <summary>Returns the integration type with its start question, or 404.</summary>
  [HttpGet("{integrationId:Guid}")]
  public async Task<IActionResult> GetFirstQuestion([FromRoute] Guid integrationId, CancellationToken ct = default)
  {
    var toReturn = await flowService.GetFirstQuestionAsync(integrationId, ct);
    if (toReturn is null)
      return NotFound();
    return Ok(toReturn);
  }

  /// <summary>Validates the answers so far and returns the next question.</summary>
  [HttpPost("next")]
  public async Task<IActionResult> GetNextQuestion([FromBody] NextQuestionRequest request,
    CancellationToken ct = default)
  {
    var toReturn = await flowService.GetNextQuestionAsync(request, ct);
    return Ok(toReturn);
  }

  /// <summary>Returns the integration types an order can be placed for.</summary>
  [HttpGet]
  public async Task<IActionResult> GetAllIntegrations(CancellationToken ct = default)
  {
    var toReturn = await integrationService.GetAllIntegrations(ct);
    return Ok(toReturn);
  }
}
