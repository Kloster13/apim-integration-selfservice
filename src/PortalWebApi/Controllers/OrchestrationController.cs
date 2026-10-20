using Microsoft.AspNetCore.Mvc;
using Services;

namespace PortalWebApi.Controllers;

[ApiController]
[Route("api/orchestration")]
public class OrchestrationController(OrchestrationService orcService) : ControllerBase
{
  private readonly OrchestrationService orcService = orcService;
  
  [HttpGet]
  public async Task<IActionResult> GetFirstQuestion()
  {
    var toReturn = orcService.GetFirstQuestion();
    return Ok(toReturn);
  }
}
