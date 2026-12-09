// Copyright (C) 2026 Xtensive LLC.
// This code is distributed under MIT license terms.
// See the License.txt file in the project root for more information.

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Xtensive.Orm.Configuration;
using Xtensive.Orm.Providers;
using Xtensive.Orm.Tests.Issues.IssueGithub0485_NestedTransactionAsyncBeginModel;

namespace Xtensive.Orm.Tests.Issues
{
  namespace IssueGithub0485_NestedTransactionAsyncBeginModel
  {
    [HierarchyRoot]
    public sealed class TestEntity : Entity
    {
      [Field, Key]
      public int Id { get; private set; }

      [Field]
      public string Name { get; set; }

      public TestEntity(Session session)
        : base(session)
      {
      }
    }
  }

  public class IssueGithub0485_NestedTransactionAsyncBegin : AutoBuildTest
  {
    protected override void CheckRequirements() =>
      Require.AllFeaturesSupported(ProviderFeatures.Savepoints);

    protected override DomainConfiguration BuildConfiguration()
    {
      var configuration = base.BuildConfiguration();
      configuration.Types.Register(typeof(TestEntity));
      configuration.UpgradeMode = DomainUpgradeMode.Recreate;
      return configuration;
    }

    [Test]
    public async Task NestedTransactionOpenedAsyncHonorsCancellationOfPendingChangesSaveAsync()
    {
      await using var session = await Domain.OpenSessionAsync();
      await using var outerScope = await session.OpenTransactionAsync();
      await StartServerTransactionAsync(session);
      _ = new TestEntity(session) { Name = "Pending" };

      using var cts = new CancellationTokenSource();
      cts.Cancel();

      // Opening a nested transaction saves pending changes first. The async overload has to save them
      // asynchronously, so a canceled token stops the save instead of being ignored.
      _ = Assert.CatchAsync<OperationCanceledException>(
        async () => await session.OpenTransactionAsync(TransactionOpenMode.New, cts.Token));
    }

    [Test]
    public async Task OuterTransactionStaysCurrentAfterNestedTransactionFailsToOpenAsync()
    {
      await using var session = await Domain.OpenSessionAsync();
      var outerScope = await session.OpenTransactionAsync();
      var outerTransaction = session.Transaction;
      await StartServerTransactionAsync(session);
      _ = new TestEntity(session) { Name = "Pending" };

      using var cts = new CancellationTokenSource();
      cts.Cancel();
      _ = Assert.CatchAsync<OperationCanceledException>(
        async () => await session.OpenTransactionAsync(TransactionOpenMode.New, cts.Token));

      // The nested transaction never began, so the session must still be in the outer one,
      // and the outer one must still roll back cleanly.
      Assert.That(session.Transaction, Is.SameAs(outerTransaction));
      Assert.That(outerTransaction.State, Is.EqualTo(TransactionState.Active));
      Assert.DoesNotThrowAsync(async () => await outerScope.DisposeAsync());
      Assert.That(outerTransaction.State, Is.EqualTo(TransactionState.RolledBack));
      Assert.That(session.Transaction, Is.Null);
    }

    [Test]
    public async Task NestedTransactionOpenedAsyncSavesPendingChangesBeforeSavepointAsync()
    {
      await using var session = await Domain.OpenSessionAsync();
      await using var outerScope = await session.OpenTransactionAsync();
      await StartServerTransactionAsync(session);
      _ = new TestEntity(session) { Name = "Outer" };

      await using (await session.OpenTransactionAsync(TransactionOpenMode.New)) {
        _ = new TestEntity(session) { Name = "Inner" };
        // Not completed: rolls back to the savepoint.
      }

      var names = await session.Query.All<TestEntity>().Select(e => e.Name).ExecuteAsync();
      Assert.That(names.ToList(), Is.EquivalentTo(new[] { "Outer" }));
    }

    // Runs a query so the connection is open and the server transaction has begun before the test
    // leaves changes pending.
    private static async Task StartServerTransactionAsync(Session session) =>
      _ = await session.Query.All<TestEntity>().CountAsync();
  }
}
