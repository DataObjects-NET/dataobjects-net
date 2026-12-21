// Copyright (C) 2009-2023 Xtensive LLC.
// This code is distributed under MIT license terms.
// See the License.txt file in the project root for more information.
// Created by: Alexis Kochetov
// Created:    2009.04.21

using System;
using System.Linq.Expressions;
using System.Reflection;
using Xtensive.Linq;
using Xtensive.Linq.SerializableExpressions;
using Xtensive.Linq.SerializableExpressions.Internals;

using System.Linq;
using Xtensive.Reflection;
using System.Collections.Concurrent;

namespace Xtensive.Core
{
  /// <summary>
  /// <see cref="Expression"/> related extension methods.
  /// </summary>
  public static class ExpressionExtensions
  {
    private readonly static ConcurrentDictionary<Type, object> StructDefaultValues = new();

    /// <summary>
    /// Formats the <paramref name="expression"/>.
    /// </summary>
    /// <param name="expression">The expression to format.</param>
    /// <param name="inCSharpNotation">If set to <see langword="true"/>, 
    /// the result will be returned in C# notation 
    /// (<see cref="ExpressionWriter"/> will be used).</param>
    /// <returns>A string containing formatted expression.</returns>
    public static string ToString(this Expression expression, bool inCSharpNotation)
    {
      if (!inCSharpNotation)
        return expression.ToString();

      return ExpressionWriter.Write(expression);

      //      // The old code
      //      string result = expression.ToString();
      //      result = Regex.Replace(result, @"value\([^)]+DisplayClass[^)]+\)\.", "");
      //      return result;
    }

    /// <summary>
    /// Determines whether the specified expression is <see cref="ConstantExpression"/> 
    /// with <see langword="null" /> <see cref="ConstantExpression.Value"/>.
    /// </summary>
    /// <param name="expression">The expression.</param>
    /// <returns>
    ///   <see langword="true" /> if the specified expression is null; otherwise, <see langword="false" />.
    /// </returns>
    public static bool IsNull(this Expression expression)
    {
      ArgumentNullException.ThrowIfNull(expression);
      if (expression.NodeType==ExpressionType.Constant) {
        var constantExpression = (ConstantExpression) expression;
        return constantExpression.Value==null;
      }
      return false;
    }

    /// <summary>
    /// Bind parameter expressions to <see cref="LambdaExpression"/>.
    /// </summary>
    /// <param name="lambdaExpression"><see cref="LambdaExpression"/> to bind parameters.</param>
    /// <param name="parameters"><see cref="Expression"/>s to bind to <paramref name="lambdaExpression"/></param>
    /// <returns>Body of <paramref name="lambdaExpression"/> with lambda's parameters replaced 
    /// with corresponding expression from <paramref name="parameters"/></returns>
    /// <exception cref="InvalidOperationException">Something went wrong :(.</exception>
    public static Expression BindParameters(this LambdaExpression lambdaExpression, params Expression[] parameters)
    {
      if (lambdaExpression.Parameters.Count!=parameters.Length)
        throw new InvalidOperationException(String.Format(
          Strings.ExUnableToBindParametersToLambdaXParametersCountIsIncorrect,
          lambdaExpression.ToString(true)));
      if (parameters.Length==0)
        return lambdaExpression;
      var convertedParameters = new Expression[parameters.Length];
      for (int i = 0; i < lambdaExpression.Parameters.Count; i++) {
        var expressionParameter = lambdaExpression.Parameters[i];
        if (expressionParameter.Type.IsAssignableFrom(parameters[i].Type))
          convertedParameters[i] = expressionParameter.Type==parameters[i].Type
            ? parameters[i]
            : Expression.Convert(parameters[i], expressionParameter.Type);
        else
          throw new InvalidOperationException(String.Format(
            Strings.ExUnableToUseExpressionXAsXParameterOfLambdaXBecauseOfTypeMistmatch,
            parameters[i].ToString(true), i, lambdaExpression.Parameters[i].ToString(true)));
      }
      return ExpressionReplacer.ReplaceAll(
        lambdaExpression.Body, lambdaExpression.Parameters, convertedParameters);
    }

    /// <summary>
    /// Converts specified <see cref="Expression"/> to <see cref="SerializableExpression"/>.
    /// </summary>
    /// <param name="expression">The expression to convert.</param>
    /// <returns>Serializable expression that represents <paramref name="expression"/>.</returns>
    public static SerializableExpression ToSerializableExpression(this Expression expression)
    {
      return new ExpressionToSerializableExpressionConverter(expression).Convert();
    }

    /// <summary>
    /// Converts specified <see cref="SerializableExpression"/> to <see cref="Expression"/>.
    /// </summary>
    /// <param name="expression">The expression to convert.</param>
    /// <returns>Expression that represents given <see cref="SerializableExpression"/>.</returns>
    public static Expression ToExpression(this SerializableExpression expression)
    {
      return new SerializableExpressionToExpressionConverter(expression).Convert();
    }

    /// <summary>
    /// Converts <see cref="DefaultExpression"/> to <see cref="ConstantExpression"/>
    /// with value of default value of type in the <paramref name="defaultExpression"/>.
    /// </summary>
    /// <param name="defaultExpression">The expression to convert.</param>
    /// <returns>Result constant expression.</returns>
    public static ConstantExpression ToConstantExpression(this DefaultExpression defaultExpression)
    {
      var value = GetDefaultValue(defaultExpression);

      return Expression.Constant(value, defaultExpression.Type);
    }

    /// <summary>
    /// Gets the value represented by given <see cref="DefaultExpression"/>.
    /// </summary>
    /// <param name="defaultExpression">The default value expression.</param>
    /// <returns>Object value of default value.</returns>
    public static object GetDefaultValue(this DefaultExpression defaultExpression)
    {
      if (defaultExpression.Type != typeof(void) && defaultExpression.Type.IsValueType) {
        return StructDefaultValues.GetOrAdd<DefaultExpression>(
          defaultExpression.Type,
          static (type, expr) => { return ((Func<object>) Expression.Lambda(Expression.Convert(expr, WellKnownTypes.Object)).Compile()).Invoke(); },
          defaultExpression);
      }
      return null;
    }

    /// <summary>
    /// Gets return type of <see cref="LambdaExpression"/>.
    /// This method is used to write code that is compilable on .NET 3.5,
    /// which do not have corresponding property.
    /// </summary>
    /// <param name="lambda">Expression to get return type for.</param>
    /// <returns>Return type of <paramref name="lambda"/>.</returns>
    public static Type GetReturnType(this LambdaExpression lambda)
    {
      return lambda.Body.Type;
    }

    #region GetXxx methods

    /// <summary>
    /// Gets the <see cref="MemberInfo"/> from passed <paramref name="expression"/>.
    /// </summary>
    /// <param name="expression">The expression to analyze.</param>
    /// <returns><see cref="MemberInfo"/> the expression references by its root <see cref="MemberExpression"/>.</returns>
    /// <exception cref="ArgumentException">The root node of expression isn't of <see cref="MemberExpression"/> type.</exception>
    public static MemberInfo GetMember(this Expression expression)
    {
      ArgumentNullException.ThrowIfNull(expression);
      expression = expression.StripLambda().StripCasts();
      var me = expression as MemberExpression;
      if (me==null)
        throw new ArgumentException(
          string.Format(Strings.ExInvalidArgumentType, typeof (MemberExpression)), nameof(expression));
      return me.Member;
    }

    /// <summary>
    /// Gets the <see cref="FieldInfo"/> from passed <paramref name="expression"/>.
    /// </summary>
    /// <param name="expression">The expression to analyze.</param>
    /// <returns><see cref="MemberInfo"/> the expression references by its root <see cref="MemberExpression"/>.</returns>
    /// <exception cref="ArgumentException">Expression must reference field.</exception>
    public static FieldInfo GetField(this Expression expression)
    {
      var mi = GetMember(expression);
      var fi = mi as FieldInfo;
      if (fi==null)
        throw new ArgumentException(
          string.Format(Strings.ExExpression0MustReferenceField, expression.ToString(true)));
      return fi;
    }

    /// <summary>
    /// Gets the <see cref="PropertyInfo"/> from passed <paramref name="expression"/>.
    /// </summary>
    /// <param name="expression">The expression to analyze.</param>
    /// <returns><see cref="MemberInfo"/> the expression references by its root <see cref="MemberExpression"/>.</returns>
    /// <exception cref="ArgumentException">Expression must reference property.</exception>
    public static PropertyInfo GetProperty(this Expression expression)
    {
      var mi = GetMember(expression);
      var pi = mi as PropertyInfo;
      if (pi==null)
        throw new ArgumentException(
          string.Format(Strings.ExExpression0MustReferenceProperty, expression.ToString(true)));
      return pi;
    }

    /// <summary>
    /// Gets the <see cref="MethodInfo"/> from passed <paramref name="expression"/>.
    /// </summary>
    /// <param name="expression">The expression to analyze.</param>
    /// <returns><see cref="MethodInfo"/> the expression references by its root <see cref="MethodCallExpression"/>.</returns>
    /// <exception cref="ArgumentException">Expression must reference event.</exception>
    public static MethodInfo GetMethod(this Expression expression)
    {
      ArgumentNullException.ThrowIfNull(expression);
      expression = expression.StripLambda().StripCasts();
      var mce = expression as MethodCallExpression;
      if (mce==null)
        throw new ArgumentException(
          string.Format(Strings.ExInvalidArgumentType, typeof (MethodCallExpression)), nameof(expression));
      return mce.Method;
    }

    /// <summary>
    /// Gets the index <see cref="PropertyInfo"/> from passed <paramref name="expression"/>.
    /// </summary>
    /// <param name="expression">The expression to analyze.</param>
    /// <returns><see cref="PropertyInfo"/> the expression references by its root <see cref="IndexExpression"/>.</returns>
    /// <exception cref="ArgumentException">Expression must reference event.</exception>
    public static PropertyInfo GetIndexer(this Expression expression)
    {
      ArgumentNullException.ThrowIfNull(expression);
      expression = expression.StripLambda().StripCasts();
      var ie = expression as IndexExpression;
      if (ie==null)
        throw new ArgumentException(
          string.Format(Strings.ExInvalidArgumentType, typeof (IndexExpression)), nameof(expression));
      return ie.Indexer;
    }

    /// <summary>
    /// Gets the <see cref="ConstructorInfo"/> from passed <paramref name="expression"/>.
    /// </summary>
    /// <param name="expression">The expression to analyze.</param>
    /// <returns><see cref="ConstructorInfo"/> the expression references by its root <see cref="NewExpression"/>.</returns>
    /// <exception cref="ArgumentException">Expression must reference event.</exception>
    public static ConstructorInfo GetConstructor(this Expression expression)
    {
      ArgumentNullException.ThrowIfNull(expression);
      expression = expression.StripLambda().StripCasts();
      var ne = expression as NewExpression;
      if (ne==null)
        throw new ArgumentException(
          string.Format(Strings.ExInvalidArgumentType, typeof (NewExpression)), nameof(expression));
      return ne.Constructor;
    }

    #endregion

    #region StripXxx methods

    /// <summary>
    /// Strips <see cref="Expression.Quote"/> expressions.
    /// </summary>
    /// <param name="expression">The expression.</param>
    public static LambdaExpression StripQuotes(this Expression expression)
    {
      while (expression.NodeType==ExpressionType.Quote)
        expression = ((UnaryExpression) expression).Operand;
      var lambda = expression as LambdaExpression;
      if (lambda==null) {
        if (!typeof (LambdaExpression).IsAssignableFrom(expression.Type))
          throw new InvalidOperationException($"Unable to process expression '{expression}'");
        var typeAs = Expression.TypeAs(expression, typeof (LambdaExpression));
        return FastExpression.Lambda<Func<LambdaExpression>>(typeAs).CachingCompile()();
      }
      return lambda;
    }

    /// <summary>
    /// Strips <see cref="ExpressionType.Convert"/> and <see cref="ExpressionType.TypeAs"/>.
    /// </summary>
    /// <param name="expression">The expression.</param>
    public static Expression StripCasts(this Expression expression)
    {
      while (expression.NodeType==ExpressionType.Convert || expression.NodeType==ExpressionType.TypeAs)
        expression = ((UnaryExpression) expression).Operand;
      return expression;
    }

    /// <summary>
    /// Strips the lambda.
    /// </summary>
    /// <param name="expression">The expression.</param>
    /// <returns></returns>
    public static Expression StripLambda(this Expression expression)
    {
      if (expression.NodeType==ExpressionType.Lambda)
        return ((LambdaExpression) expression).Body;
      return expression;
    }

    /// <summary>
    /// Strips the chain of <see cref="MemberExpression"/>s
    /// </summary>
    /// <param name="expression">Expression to process.</param>
    /// <returns><paramref name="expression"/> with chain of <see cref="MemberExpression"/>s removed (if any).</returns>
    public static Expression StripMemberAccessChain(this Expression expression)
    {
      while (expression.NodeType==ExpressionType.MemberAccess)
        expression = ((MemberExpression) expression).Expression;
      return expression;
    }

    /// <summary>
    /// Strips implicit cast operators calls.
    /// </summary>
    /// <param name="expression">Expression to process.</param>
    /// <returns><paramref name="expression"/> with chan of implicit casts removed (if any).</returns>
    public static Expression StripImplicitCast(this Expression expression)
    {
      while (expression.NodeType is ExpressionType.Call or ExpressionType.Convert or ExpressionType.ConvertChecked) {
        if (expression.NodeType == ExpressionType.Call) {
          var mc = expression as MethodCallExpression;
          if (mc.Method.Name.Equals(WellKnown.Operator.Implicit, StringComparison.Ordinal))
            expression = mc.Arguments[0];
          else
            break;
        }
        else {
          var unary = expression as UnaryExpression;
          if (unary.Method is not null && unary.Method.Name.Equals(WellKnown.Operator.Implicit, StringComparison.Ordinal))
            expression = unary.Operand;
          else
            break;
        }
      }
      return expression;
    }

    #endregion
  }
}