namespace Services;

public class OrchestrationService
{
  public OrchestrationService()
  {
  }

  public string GetFirstQuestion()
  {
    Guid yo = Guid.NewGuid();
    return yo.ToString();
  }
}
