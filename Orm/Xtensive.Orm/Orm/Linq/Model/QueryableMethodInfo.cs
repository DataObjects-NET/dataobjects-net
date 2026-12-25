using System;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using Xtensive.Core;

namespace Xtensive.Orm.Linq.Model
{
  internal static class QueryableMethodInfo
  {
    public static readonly MethodInfo Select = MethodOf(static q => q.Select(static o => o));
    public static readonly MethodInfo GroupBy = MethodOf(static q => q.GroupBy(static o => o));
    public static readonly MethodInfo GroupByWithElementSelector = MethodOf(static q => q.GroupBy(static o => o, static o => o.ToString()));
    public static readonly MethodInfo GroupByWithResultSelector = MethodOf(static q => q.GroupBy(static o => o, static (key, items) => items.Count()));
    public static readonly MethodInfo GroupByWithElementAndResultSelectors = MethodOf(static q => q.GroupBy(static o => o, static o => o.ToString(), static (key, items) => items.Count()));

    private static MethodInfo MethodOf<T>(Expression<Func<IQueryable<object>, IQueryable<T>>> methodExpression)
    {
      var callExpression = (MethodCallExpression) methodExpression.Body.StripCasts();
      return callExpression.Method.GetGenericMethodDefinition();
    }
  }
}
