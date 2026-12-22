// Copyright (C) 2020 Xtensive LLC.
// This code is distributed under MIT license terms.
// See the License.txt file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xtensive.Orm.Linq.Expressions;

namespace Xtensive.Orm
{
  internal static class QueryResultExtensions
  {
    public static TResult ToScalar<TResult>(this in QueryResult<TResult> sequence, ResultAccessMethod resultAccessMethod) =>
      resultAccessMethod switch {
        ResultAccessMethod.First => sequence.First(),
        ResultAccessMethod.FirstOrDefault => sequence.FirstOrDefault(),
        ResultAccessMethod.Single => sequence.Single(),
        ResultAccessMethod.SingleOrDefault => sequence.SingleOrDefault(),
        _ => throw new InvalidOperationException("Query is not scalar.")
      };

    /// <summary>
    /// Asynchronous counterpart of <see cref="ToScalar{TResult}"/>: reads the rows it needs
    /// (one for First, two for Single) through the asynchronous enumerator, so neither reading
    /// nor closing the data reader blocks.
    /// </summary>
    public static async ValueTask<TResult> ToScalarAsync<TResult>(this QueryResult<TResult> sequence,
      ResultAccessMethod resultAccessMethod, CancellationToken token)
    {
      // First needs only the first row. Single must also try to read a second row, because finding one
      // is what makes it throw for more than one element; when there is just one row, that second read
      // returns false.
      var rowsNeeded = resultAccessMethod switch {
        ResultAccessMethod.First or ResultAccessMethod.FirstOrDefault => 1,
        ResultAccessMethod.Single or ResultAccessMethod.SingleOrDefault => 2,
        _ => throw new InvalidOperationException("Query is not scalar.")
      };

      var items = new List<TResult>(rowsNeeded);
      await foreach (var item in sequence.AsAsyncEnumerable().ConfigureAwait(false)) {
        items.Add(item);
        if (items.Count == rowsNeeded) {
          break;
        }
        token.ThrowIfCancellationRequested();
      }

      // The sync operators over the buffered rows keep the exact semantics and exceptions of ToScalar.
      return resultAccessMethod switch {
        ResultAccessMethod.First => items.First(),
        ResultAccessMethod.FirstOrDefault => items.FirstOrDefault(),
        ResultAccessMethod.Single => items.Single(),
        _ => items.SingleOrDefault()
      };
    }
  }
}
