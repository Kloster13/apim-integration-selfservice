using Entities;
using Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace DatabaseRepositories.Data;

public static class DatabaseSeeder
{
  public static async Task SeedAsync(AppDbContext context, CancellationToken ct = default)
  {
    if (await context.IntegrationTypes.AnyAsync(ct))
      return;

    var isPublic = new Question
    {
      Id = Guid.NewGuid(),
      QuestionOrder = 1,
      Text = "Is the API public?",
      QuestionType = QuestionType.SingleChoice,
      IsRequired = true,
      IsStart = true
    };
    var apiName = new Question
    {
      Id = Guid.NewGuid(),
      QuestionOrder = 2,
      Text = "Name for API?",
      QuestionType = QuestionType.TextInput,
      IsRequired = true
    };
    var reason = new Question
    {
      Id = Guid.NewGuid(),
      QuestionOrder = 3,
      Text = "How is your relationship with your mother?",
      QuestionType = QuestionType.TextInput,
      IsRequired = false
    };
    
    var yes = new AnswerOption { Id = Guid.NewGuid(), Label = "Yes", Value = "yes" };
    var no = new AnswerOption { Id = Guid.NewGuid(), Label = "No", Value = "no" };
    isPublic.AnswerOptions.Add(yes);
    isPublic.AnswerOptions.Add(no);

    isPublic.OutgoingTransitions.Add(new Transition { Id = Guid.NewGuid(), WhenOption = yes, ToQuestion = apiName });
    isPublic.OutgoingTransitions.Add(new Transition { Id = Guid.NewGuid(), WhenOption = no, ToQuestion = reason });
    reason.OutgoingTransitions.Add(new Transition { Id = Guid.NewGuid(), ToQuestion = apiName });
    apiName.OutgoingTransitions.Add(new Transition { Id = Guid.NewGuid(), ToQuestion = null }); 

    var restApi = new IntegrationType
    {
      Id = Guid.NewGuid(),
      Name = "REST API",
      Description = "Expose a REST API via APIM",
      Questions = { isPublic, apiName, reason }
    };

    context.IntegrationTypes.Add(restApi);
    await context.SaveChangesAsync(ct);
  }
}
