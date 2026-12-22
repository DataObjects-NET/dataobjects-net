// Copyright (C) 2026 Xtensive LLC.
// This code is distributed under MIT license terms.
// See the License.txt file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Xtensive.Orm.Configuration;
using Xtensive.Orm.Linq.Expressions;
using Xtensive.Orm.Linq.Materialization;
using Xtensive.Orm.Tests.Issues.IssueGithub0487_ScalarAsyncReadsRowAsynchronouslyModel;

namespace Xtensive.Orm.Tests.Issues
{
  namespace IssueGithub0487_ScalarAsyncReadsRowAsynchronouslyModel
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

  public class IssueGithub0487_ScalarAsyncReadsRowAsynchronously : AutoBuildTest
  {
    // Fails if the scalar is read through the synchronous enumerator.
    private sealed class AsyncOnlyReader<T> : IMaterializingReader<T>, IAsyncEnumerator<T>
    {
      private readonly IReadOnlyList<T> items;
      private int index = -1;

      public int RowsRead { get; private set; }

      public bool IsDisposed { get; private set; }

      public Session Session => null;

      public T Current => items[index];

      public IEnumerator<T> AsEnumerator() =>
        throw new AssertionException("The scalar was read through the synchronous enumerator.");

      public IAsyncEnumerator<T> AsAsyncEnumerator() => this;

      public ValueTask<bool> MoveNextAsync()
      {
        if (index + 1 >= items.Count) {
          return new ValueTask<bool>(false);
        }
        index++;
        RowsRead++;
        return new ValueTask<bool>(true);
      }

      public ValueTask DisposeAsync()
      {
        IsDisposed = true;
        return default;
      }

      public AsyncOnlyReader(params T[] items)
      {
        this.items = items;
      }
    }

    protected override DomainConfiguration BuildConfiguration()
    {
      var configuration = base.BuildConfiguration();
      configuration.Types.Register(typeof(TestEntity));
      configuration.UpgradeMode = DomainUpgradeMode.Recreate;
      return configuration;
    }

    protected override void PopulateData()
    {
      using (var session = Domain.OpenSession())
      using (var tx = session.OpenTransaction()) {
        _ = new TestEntity(session) { Name = "A" };
        _ = new TestEntity(session) { Name = "B" };
        _ = new TestEntity(session) { Name = "B" };
        tx.Complete();
      }
    }

    [Test]
    public Task FirstIsReadAsynchronouslyAsync() => AssertReadAsynchronouslyAsync(ResultAccessMethod.First);

    [Test]
    public Task FirstOrDefaultIsReadAsynchronouslyAsync() => AssertReadAsynchronouslyAsync(ResultAccessMethod.FirstOrDefault);

    [Test]
    public Task SingleIsReadAsynchronouslyAsync() => AssertReadAsynchronouslyAsync(ResultAccessMethod.Single);

    [Test]
    public Task SingleOrDefaultIsReadAsynchronouslyAsync() => AssertReadAsynchronouslyAsync(ResultAccessMethod.SingleOrDefault);

    private static async Task AssertReadAsynchronouslyAsync(ResultAccessMethod method)
    {
      var isSingle = method is ResultAccessMethod.Single or ResultAccessMethod.SingleOrDefault;
      // First stops after one row of many; Single reads the only row and then finds no second one.
      var reader = isSingle ? new AsyncOnlyReader<int>(42) : new AsyncOnlyReader<int>(42, 43, 44);
      var result = new QueryResult<int>(reader, null);

      var value = await result.ToScalarAsync(method, default);

      Assert.That(value, Is.EqualTo(42));
      Assert.That(reader.RowsRead, Is.EqualTo(1));
      Assert.That(reader.IsDisposed, Is.True);
    }

    [Test]
    public void SingleReadsNoMoreThanTwoRows()
    {
      var reader = new AsyncOnlyReader<int>(1, 2, 3, 4);
      var result = new QueryResult<int>(reader, null);

      _ = Assert.ThrowsAsync<InvalidOperationException>(
        async () => await result.ToScalarAsync(ResultAccessMethod.Single, default));
      Assert.That(reader.RowsRead, Is.EqualTo(2));
      Assert.That(reader.IsDisposed, Is.True);
    }

    [Test]
    public async Task AsyncScalarOperatorsKeepTheirSemanticsAsync()
    {
      await using var session = await Domain.OpenSessionAsync();
      await using var tx = await session.OpenTransactionAsync();
      var all = session.Query.All<TestEntity>();

      Assert.That((await all.Where(e => e.Name == "A").FirstAsync()).Name, Is.EqualTo("A"));
      Assert.That((await all.Where(e => e.Name == "A").SingleAsync()).Name, Is.EqualTo("A"));
      Assert.That(await all.Where(e => e.Name == "C").FirstOrDefaultAsync(), Is.Null);
      Assert.That(await all.Where(e => e.Name == "C").SingleOrDefaultAsync(), Is.Null);
      Assert.That(await all.CountAsync(), Is.EqualTo(3));
      Assert.That(await all.AnyAsync(e => e.Name == "B"), Is.True);

      _ = Assert.ThrowsAsync<InvalidOperationException>(async () => await all.Where(e => e.Name == "C").FirstAsync());
      _ = Assert.ThrowsAsync<InvalidOperationException>(async () => await all.Where(e => e.Name == "C").SingleAsync());
      _ = Assert.ThrowsAsync<InvalidOperationException>(async () => await all.Where(e => e.Name == "B").SingleAsync());
      _ = Assert.ThrowsAsync<InvalidOperationException>(
        async () => await all.Where(e => e.Name == "B").SingleOrDefaultAsync());
    }
  }
}
