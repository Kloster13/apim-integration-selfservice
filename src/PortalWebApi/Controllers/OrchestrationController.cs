using Microsoft.AspNetCore.Mvc;
using Services;

namespace PortalWebApi.Controllers;

[ApiController]
[Route("api/orchestration")]
public class OrchestrationController(OrchestrationService orcService) : ControllerBase
{
  [HttpGet]
  public async Task<IActionResult> GetFirstQuestion()
  {
    var toReturn = await orcService.GetFirstQuestion();
    return Ok(toReturn);
  }
}
