using Entities;
using Entities.Enums;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PortalBackend.Tests.IntegrationTests.Infrastructure;

namespace PortalBackend.Tests.IntegrationTests;

/// <summary>The rules the database itself enforces, whatever the code does.</summary>
[Collection(DatabaseCollection.Name)]
[Trait("Category", "Integration")]
public class ConstraintTests(DatabaseFixture db) : DatabaseTest(db)
{
  private static PostgresException DatabaseError(DbUpdateException e) =>
    Assert.IsType<PostgresException>(e.InnerException);

  [Fact]
  public async Task SecondStartQuestionForAType_IsRejected()
  {
    await using var context = Db.CreateContext();
    context.Questions.Add(new Question
    {
      Id = Guid.NewGuid(),
      IntegrationTypeId = IntegrationTypeIds.ThreePl,
      QuestionOrder = 99,
      Text = "Another start?",
      QuestionType = QuestionType.TextInput,
      IsStart = true
    });

    var error = DatabaseError(await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync()));

    Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
    Assert.Equal($"ux_question_start_{Db.Suffix}", error.ConstraintName);
  }

  [Fact]
  public async Task SecondDefaultTransitionFromAQuestion_IsRejected()
  {
    // The partner name question already has its default transition.
    await using var context = Db.CreateContext();
    context.Transitions.Add(new Transition
    {
      Id = Guid.NewGuid(), FromQuestionId = QuestionIds.ThreePlPartnerName, WhenOptionId = null, ToQuestionId = null
    });

    var error = DatabaseError(await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync()));

    Assert.Equal(PostgresErrorCodes.UniqueViolation, error.SqlState);
    Assert.Equal($"ux_transition_from_when_{Db.Suffix}", error.ConstraintName);
  }

  [Fact]
  public async Task IntegrationTypeWithOrders_CannotBeDeleted()
  {
    await SaveOrderAsync();

    await using var context = Db.CreateContext();
    var type = await context.IntegrationTypes.SingleAsync(t => t.Id == IntegrationTypeIds.ThreePl);
    context.IntegrationTypes.Remove(type);

    var error = DatabaseError(await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync()));

    // ON DELETE RESTRICT has its own error code, separate from an ordinary foreign key violation.
    Assert.Equal(PostgresErrorCodes.RestrictViolation, error.SqlState);
  }

  [Fact]
  public async Task DeletingAnOrder_DeletesItsAnswersAndSteps()
  {
    var order = await SaveOrderAsync();
    var other = await SaveOrderAsync();

    await Db.ExecuteAsync($"DELETE FROM {Db.Table("orders")} WHERE id = '{order.Id}'");

    Assert.Equal(0, await Db.CountAsync("order_answer", $"order_id = '{order.Id}'"));
    Assert.Equal(0, await Db.CountAsync("order_step", $"order_id = '{order.Id}'"));
    Assert.Equal(3, await Db.CountAsync("order_step", $"order_id = '{other.Id}'"));
  }

  [Fact]
  public async Task OrderForAnUnknownIntegrationType_IsRejected()
  {
    var order = DbOrders.New();
    order.IntegrationTypeId = Guid.NewGuid();
    await using var context = Db.CreateContext();
    context.Orders.Add(order);

    var error = DatabaseError(await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync()));

    Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, error.SqlState);
  }

  [Fact]
  public async Task PartnerNameLongerThanTheColumn_IsRejected()
  {
    var order = DbOrders.New();
    order.PartnerName = new string('a', 201);
    await using var context = Db.CreateContext();
    context.Orders.Add(order);

    var error = DatabaseError(await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync()));

    Assert.Equal(PostgresErrorCodes.StringDataRightTruncation, error.SqlState);
  }
}
