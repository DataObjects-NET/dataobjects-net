// Copyright (C) 2026 Xtensive LLC.
// This code is distributed under MIT license terms.
// See the License.txt file in the project root for more information.

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Xtensive.Orm.Configuration;
using Xtensive.Orm.Internals;
using Xtensive.Orm.Providers;
using Xtensive.Orm.Services;
using Xtensive.Orm.Tests.Issues.IssueGithub0489_SubqueryAsyncMaterializationModel;

namespace Xtensive.Orm.Tests.Issues
{
  namespace IssueGithub0489_SubqueryAsyncMaterializationModel
  {
    [HierarchyRoot]
    public sealed class Owner : Entity
    {
      [Field, Key]
      public int Id { get; private set; }

      [Field]
      public string Name { get; set; }

      [Field, Association(PairTo = nameof(Item.Owner))]
      public EntitySet<Item> Items { get; private set; }

      public Owner(Session session)
        : base(session)
      {
      }
    }

    [HierarchyRoot]
    public sealed class Item : Entity
    {
      [Field, Key]
      public int Id { get; private set; }

      [Field]
      public string Name { get; set; }

      [Field]
      public Owner Owner { get; set; }

      public Item(Session session)
        : base(session)
      {
      }
    }
  }

  public class IssueGithub0489_SubqueryAsyncMaterialization : AutoBuildTest
  {
    // Counts synchronous query-task execution and persists, which async enumeration must not use.
    private sealed class SyncCallCountingHandler : ChainingSessionHandler
    {
      public int SyncQueryTaskExecutions { get; private set; }

      public int SyncPersists { get; private set; }

      public override void ExecuteQueryTasks(IEnumerable<QueryTask> queryTasks, bool allowPartialExecution)
      {
        SyncQueryTaskExecutions++;
        base.ExecuteQueryTasks(queryTasks, allowPartialExecution);
      }

      public override void Persist(EntityChangeRegistry registry, bool allowPartialExecution)
      {
        SyncPersists++;
        base.Persist(registry, allowPartialExecution);
      }

      public SyncCallCountingHandler(SessionHandler chainedHandler)
        : base(chainedHandler)
      {
      }
    }

    private const int OwnerCount = 30;

    protected override DomainConfiguration BuildConfiguration()
    {
      var configuration = base.BuildConfiguration();
      configuration.Types.Register(typeof(Owner).Assembly, typeof(Owner).Namespace);
      configuration.UpgradeMode = DomainUpgradeMode.Recreate;
      return configuration;
    }

    protected override void PopulateData()
    {
      using (var session = Domain.OpenSession())
      using (var tx = session.OpenTransaction()) {
        for (var i = 0; i < OwnerCount; i++) {
          var owner = new Owner(session) { Name = $"Owner {i:D2}" };
          _ = new Item(session) { Name = $"Item {i:D2}-1", Owner = owner };
          _ = new Item(session) { Name = $"Item {i:D2}-2", Owner = owner };
        }
        tx.Complete();
      }
    }

    [Test]
    public async Task QuerySubqueryInProjectionRunsAsynchronouslyAsync()
    {
      await using var session = await Domain.OpenSessionAsync();
      await using var tx = await session.OpenTransactionAsync();
      var handler = InstallCountingHandler(session, out var restore);
      using (restore) {
        var result = await session.Query.All<Owner>()
          .OrderBy(o => o.Name)
          .Select(o => new {
            o.Name,
            ItemNames = session.Query.All<Item>().Where(i => i.Owner == o).Select(i => i.Name)
          })
          .ToListAsync();

        AssertNoSyncCalls(handler);
        Assert.That(result.Count, Is.EqualTo(OwnerCount));
        Assert.That(result[0].ItemNames.OrderBy(n => n), Is.EqualTo(new[] { "Item 00-1", "Item 00-2" }));
        Assert.That(result.All(r => r.ItemNames.Count() == 2), Is.True);
        AssertNoSyncCalls(handler);
      }
    }

    [Test]
    public async Task EntitySetInProjectionRunsAsynchronouslyAsync()
    {
      await using var session = await Domain.OpenSessionAsync();
      await using var tx = await session.OpenTransactionAsync();
      var handler = InstallCountingHandler(session, out var restore);
      using (restore) {
        var result = await session.Query.All<Owner>()
          .OrderBy(o => o.Name)
          .Select(o => new { o.Name, ItemNames = o.Items.Select(i => i.Name) })
          .ToListAsync();

        AssertNoSyncCalls(handler);
        Assert.That(result.Count, Is.EqualTo(OwnerCount));
        Assert.That(result.All(r => r.ItemNames.Count() == 2), Is.True);
        AssertNoSyncCalls(handler);
      }
    }

    // Known limitation: SubQuery.MaterializeSelf reads the loaded results of a first-level subquery through a
    // synchronous MaterializingReader with its own queue, so subqueries nested inside it are still executed
    // synchronously. Making them async needs an async MaterializeSelf.
    [Test]
    [Explicit("Nested subqueries are still executed synchronously.")]
    public async Task NestedSubqueryInProjectionRunsAsynchronouslyAsync()
    {
      await using var session = await Domain.OpenSessionAsync();
      await using var tx = await session.OpenTransactionAsync();
      var handler = InstallCountingHandler(session, out var restore);
      using (restore) {
        var result = await session.Query.All<Owner>()
          .OrderBy(o => o.Name)
          .Select(o => new {
            o.Name,
            Items = session.Query.All<Item>()
              .Where(i => i.Owner == o)
              .Select(i => new {
                i.Name,
                SiblingNames = session.Query.All<Item>().Where(s => s.Owner == i.Owner).Select(s => s.Name)
              })
          })
          .ToListAsync();

        AssertNoSyncCalls(handler);
        Assert.That(result.Count, Is.EqualTo(OwnerCount));
        var firstItems = result[0].Items.OrderBy(i => i.Name).ToList();
        Assert.That(firstItems.Select(i => i.Name), Is.EqualTo(new[] { "Item 00-1", "Item 00-2" }));
        Assert.That(firstItems[0].SiblingNames.OrderBy(n => n), Is.EqualTo(new[] { "Item 00-1", "Item 00-2" }));
        Assert.That(result.All(r => r.Items.Count() == 2 && r.Items.All(i => i.SiblingNames.Count() == 2)), Is.True);
        AssertNoSyncCalls(handler);
      }
    }

    [Test]
    public async Task StoppingAsyncEnumerationEarlyRunsSubqueriesAsynchronouslyAsync()
    {
      await using var session = await Domain.OpenSessionAsync();
      await using var tx = await session.OpenTransactionAsync();
      var handler = InstallCountingHandler(session, out var restore);
      using (restore) {
        var query = session.Query.All<Owner>()
          .OrderBy(o => o.Name)
          .Select(o => new {
            o.Name,
            ItemNames = session.Query.All<Item>().Where(i => i.Owner == o).Select(i => i.Name)
          });

        IEnumerable<string> firstItemNames = null;
        await foreach (var row in query.AsAsyncEnumerable()) {
          firstItemNames = row.ItemNames;
          break;
        }

        AssertNoSyncCalls(handler);
        Assert.That(firstItemNames.OrderBy(n => n), Is.EqualTo(new[] { "Item 00-1", "Item 00-2" }));
        AssertNoSyncCalls(handler);
      }
    }

    private static SyncCallCountingHandler InstallCountingHandler(Session session, out System.IDisposable restore)
    {
      var handler = new SyncCallCountingHandler(session.Handler);
      restore = session.Services.Get<DirectSessionAccessor>().ChangeSessionHandler(handler);
      return handler;
    }

    private static void AssertNoSyncCalls(SyncCallCountingHandler handler)
    {
      Assert.That(handler.SyncQueryTaskExecutions, Is.Zero, "Subqueries were executed synchronously.");
      Assert.That(handler.SyncPersists, Is.Zero, "Changes were persisted synchronously.");
    }
  }
}
