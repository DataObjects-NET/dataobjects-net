// Copyright (C) 2025-2026 Xtensive LLC.
// This code is distributed under MIT license terms.
// See the License.txt file in the project root for more information.

using System;
using System.Diagnostics;
using System.Linq;
using System.Text;
using NpgsqlTypes;
using Xtensive.Core;
using Xtensive.Sql.Compiler;
using Xtensive.Sql.Ddl;
using Xtensive.Sql.Dml;
using Xtensive.Sql.Drivers.PostgreSql.Resources;
using Xtensive.Sql.Model;
using Xtensive.Reflection.PostgreSql;
using Index = Xtensive.Sql.Model.Index;

namespace Xtensive.Sql.Drivers.PostgreSql.v11
{
  internal class Translator : SqlTranslator
  {
    protected struct SqlFunctionTypeTranslations
    {
      private readonly string[] translations;

      public void Add(in SqlFunctionType enumValue, in string value)
      {
        var index = (int) enumValue;
        if (translations[index] != null) {
          throw new InvalidOperationException($"Translation for '{enumValue}' is already defined");
        }
        translations[index] = value;
      }

      public void AddOrOverride(in SqlFunctionType enumValue, in string value)
      {
        var index = (int) enumValue;
        translations[index] = value;
      }

      public string Get(in SqlFunctionType enumValue)
      {
        var index = (int) enumValue;
        return translations[index];
      }

      public SqlFunctionTypeTranslations(int count)
      {
        translations = new string[count];
      }
    }

    protected readonly SqlFunctionTypeTranslations FunctionTypeTranslations = new((int) SqlFunctionType.RoundDoubleToZero);

    /// <inheritdoc/>
    public override string DateTimeFormatString => @"\'yyyyMMdd HHmmss.ffffff\''::timestamp(6)'";

    /// <inheritdoc/>
    public override string DateOnlyFormatString => @"\'yyyyMMdd\''::date'";

    /// <inheritdoc/>
    public override string TimeOnlyFormatString => @"\'HH:mm:ss.ffffff\''::time'";

    /// <inheritdoc/>
    public override string TimeSpanFormatString => "'{0}{1} days {0}{2}:{3}:{4}.{5:000}'::interval";

    /// <inheritdoc/>
    public override string DdlStatementDelimiter => ";";

    public override string DateTimeOffsetFormatString => @"\'yyyyMMdd HHmmss.ffffff zzz\''::timestamp(6) with time zone'";

    public override void Initialize()
    {
      base.Initialize();
      FloatNumberFormat.NumberDecimalSeparator = ".";
      FloatNumberFormat.NumberGroupSeparator = "";
      FloatNumberFormat.NaNSymbol = "'Nan'::float4";
      FloatNumberFormat.NegativeInfinitySymbol = "'-Infinity'::float4";
      FloatNumberFormat.PositiveInfinitySymbol = "'Infinity'::float4";

      DoubleNumberFormat.NumberDecimalSeparator = ".";
      DoubleNumberFormat.NumberGroupSeparator = "";
      DoubleNumberFormat.NaNSymbol = "'Nan'::float8";
      DoubleNumberFormat.NegativeInfinitySymbol = "'-Infinity'::float8";
      DoubleNumberFormat.PositiveInfinitySymbol = "'Infinity'::float8";

      InitFunctionTypeTranslations();
    }

    protected virtual void InitFunctionTypeTranslations()
    {
      FunctionTypeTranslations.Add(SqlFunctionType.User, "current_user");
      FunctionTypeTranslations.Add(SqlFunctionType.CurrentUser, "current_user");
      FunctionTypeTranslations.Add(SqlFunctionType.SessionUser, "session_user");
      FunctionTypeTranslations.Add(SqlFunctionType.NullIf, "nullif");
      FunctionTypeTranslations.Add(SqlFunctionType.Coalesce, "coalesce");
      FunctionTypeTranslations.Add(SqlFunctionType.BinaryLength, "length");

      FunctionTypeTranslations.Add(SqlFunctionType.CurrentDate, "date_trunc('day', clock_timestamp())");
      FunctionTypeTranslations.Add(SqlFunctionType.CurrentTimeStamp, "clock_timestamp()");
      FunctionTypeTranslations.Add(SqlFunctionType.IntervalNegate, "-");

      FunctionTypeTranslations.Add(SqlFunctionType.CharLength, "char_length");
      FunctionTypeTranslations.Add(SqlFunctionType.Lower, "lower");
      FunctionTypeTranslations.Add(SqlFunctionType.Position, "position");
      FunctionTypeTranslations.Add(SqlFunctionType.Substring, "substring");
      FunctionTypeTranslations.Add(SqlFunctionType.Upper, "upper");
      FunctionTypeTranslations.Add(SqlFunctionType.Concat, "textcat");

      FunctionTypeTranslations.Add(SqlFunctionType.Abs, "abs");
      FunctionTypeTranslations.Add(SqlFunctionType.Acos, "acos");
      FunctionTypeTranslations.Add(SqlFunctionType.Asin, "asin");
      FunctionTypeTranslations.Add(SqlFunctionType.Atan, "atan");
      FunctionTypeTranslations.Add(SqlFunctionType.Atan2, "atan2");
      FunctionTypeTranslations.Add(SqlFunctionType.Ceiling, "ceil");
      FunctionTypeTranslations.Add(SqlFunctionType.Cos, "cos");
      FunctionTypeTranslations.Add(SqlFunctionType.Cot, "cot");
      FunctionTypeTranslations.Add(SqlFunctionType.Degrees, "degrees");
      FunctionTypeTranslations.Add(SqlFunctionType.Exp, "exp");
      FunctionTypeTranslations.Add(SqlFunctionType.Floor, "floor");
      FunctionTypeTranslations.Add(SqlFunctionType.Log, "ln");
      FunctionTypeTranslations.Add(SqlFunctionType.Log10, "log");
      FunctionTypeTranslations.Add(SqlFunctionType.Pi, "pi");
      FunctionTypeTranslations.Add(SqlFunctionType.Power, "power");
      FunctionTypeTranslations.Add(SqlFunctionType.Radians, "radians");
      FunctionTypeTranslations.Add(SqlFunctionType.Rand, "random");
      FunctionTypeTranslations.Add(SqlFunctionType.Round, "round");
      FunctionTypeTranslations.Add(SqlFunctionType.Truncate, "trunc");
      FunctionTypeTranslations.Add(SqlFunctionType.Sign, "sign");
      FunctionTypeTranslations.Add(SqlFunctionType.Sqrt, "sqrt");
      FunctionTypeTranslations.Add(SqlFunctionType.Tan, "tan");
    }

    /// <inheritdoc/>
    public override SqlHelper.EscapeSetup EscapeSetup => SqlHelper.EscapeSetup.WithQuotes;

    #region Translate methods for nodes and expressions that write to output directly

    /// <inheritdoc/>
    public override void Translate(SqlCompilerContext context, SchemaNode node)
    {
      if (node is TemporaryTable) {
        TranslateIdentifier(context.Output, node.Name);
      }
      else {
        base.Translate(context, node);
      }
    }

    /// <inheritdoc/>
    public override void Translate(SqlCompilerContext context, SqlCreateTable node, CreateTableSection section)
    {
      switch (section) {
        case CreateTableSection.Exit:
          _ = context.Output.Append(" WITHOUT OIDS");
          break;
      }
      base.Translate(context, node, section);
    }

    /// <inheritdoc/>
    public override void Translate(SqlCompilerContext context, TableColumn column, TableColumnSection section)
    {
      switch (section) {
        case TableColumnSection.Exit:
        case TableColumnSection.SetIdentityInfoElement:
        case TableColumnSection.GenerationExpressionExit:
        case TableColumnSection.Collate:
          break;
        default:
          base.Translate(context, column, section);
          break;
      }
    }

    /// <inheritdoc/>
    public override void Translate(SqlCompilerContext context, SqlCreateIndex node, CreateIndexSection section)
    {
      var output = context.Output;
      var index = node.Index;

      switch (section) {
        case CreateIndexSection.Entry:
          _ = index.IsUnique
            ? output.Append("CREATE UNIQUE INDEX ")
            : output.Append("CREATE INDEX ");
          TranslateIdentifier(output, index.Name);
          _ = output.Append(" ON ");
          Translate(context, index.DataTable);
          if (index.IsSpatial) {
            _ = output.Append(" USING GIST");
          }
          else if (index.IsFullText) {
            _ = output.Append(" USING gin ");
          }
          break;
        case CreateIndexSection.ColumnsEnter:
          _ = output.Append("(");
          break;
        case CreateIndexSection.ColumnsExit:
          if (index.IsFullText) {
            // Add actual columns list
            TranslateFullTextVector(context, (FullTextIndex) index);
          }
          _ = output.Append(")");
          break;
        case CreateIndexSection.NonkeyColumnsEnter:
          _ = output.AppendOpeningPunctuation("INCLUDE (");
          break;
        case CreateIndexSection.NonkeyColumnsExit:
          _ = output.AppendClosingPunctuation(")");
          break;
        case CreateIndexSection.NullsTreatment:
          Translate(output, index.NullTreatment);
          break;
        case CreateIndexSection.StorageOptions:
          AppendIndexStorageParameters(output, index);
          if (!string.IsNullOrEmpty(index.Filegroup)) {
            _ = output.Append(" TABLESPACE ");
            TranslateIdentifier(output, index.Filegroup);
          }

          break;
        case CreateIndexSection.Where:
          _ = output.Append(" WHERE ");
          break;
        case CreateIndexSection.Exit:
          break;
        default:
          break;
      }
    }

    /// <inheritdoc/>
    public override void Translate(SqlCompilerContext context, SqlDropIndex node)
    {
      var index = node.Index;
      _ = context.Output.Append("DROP INDEX ");
      TranslateIdentifier(context.Output, index.DataTable.Schema.DbName, index.DbName);
    }

    /// <inheritdoc/>
    public override void Translate(SqlCompilerContext context, SqlBreak node) => context.Output.Append("EXIT");

    /// <inheritdoc/>
    public override void Translate(SqlCompilerContext context, SqlContinue node) =>
      context.Output.Append("CONTINUE");

    /// <inheritdoc/>
    public override void Translate(SqlCompilerContext context, SqlDeclareVariable node) { }

    /// <inheritdoc/>
    public override void Translate(SqlCompilerContext context, SqlAssignment node, NodeSection section)
    {
    }

    /// <inheritdoc/>
    public override void Translate(SqlCompilerContext context, SqlArray node, ArraySection section)
    {
      _ = context.Output.Append(section switch {
        ArraySection.Entry => "ARRAY[",
        ArraySection.Exit => "]",
        ArraySection.EmptyArray => $"'{{}}'::{TranslateClrType(node.ItemType)}[]",
        _ => throw new ArgumentOutOfRangeException(nameof(section))
      });
    }

    /// <inheritdoc/>
    public override void Translate(SqlCompilerContext context, SqlExtract node, ExtractSection section)
    {
      switch (node.IntervalPart) {
        case SqlIntervalPart.Day:
        case SqlIntervalPart.Hour: {
          switch (section) {
            case ExtractSection.From:
              _ = context.Output.AppendOpeningPunctuation("from justify_hours(");
              return;
            case ExtractSection.Exit:
              _ = context.Output.Append("))");
              return;
          }
          break;
        }
      }

      var isSecond = node.IsSecondExtraction;
      var isMillisecond = node.IsMillisecondExtraction;
      if (!(isSecond || isMillisecond)) {
        base.Translate(context, node, section);
        return;
      }
      switch (section) {
        case ExtractSection.Entry:
          _ = context.Output.AppendOpeningPunctuation(isSecond || isMillisecond ? "(trunc(extract(" : "(extract(");
          break;
        case ExtractSection.Exit:
          _ = context.Output.Append(isMillisecond
           ? "))::int8 % 1000)"
           : isSecond ? ")))" : ")::int8)"
          );
          break;
        default:
          base.Translate(context, node, section);
          break;
      }
    }

    /// <inheritdoc/>
    public override void Translate(SqlCompilerContext context, SqlDeclareCursor node, DeclareCursorSection section)
    {
      var output = context.Output;
      switch (section) {
        case DeclareCursorSection.Entry:
          _ = output.Append("DECLARE ");
          TranslateIdentifier(output, node.Cursor.Name);
          break;
        case DeclareCursorSection.Sensivity:
          break;
        case DeclareCursorSection.Scrollability:
          _ = output.Append(node.Cursor.Scroll ? "SCROLL" : "NO SCROLL");
          break;
        case DeclareCursorSection.Cursor:
          _ = output.Append("CURSOR");
          break;
        case DeclareCursorSection.Holdability:
          if (node.Cursor.WithHold) {
            _ = output.Append("WITH HOLD");
          }
          break;
        case DeclareCursorSection.Returnability:
        case DeclareCursorSection.Updatability:
        case DeclareCursorSection.Exit:
          break;
        case DeclareCursorSection.For:
          _ = output.Append("FOR");
          break;
        default:
          base.Translate(context, node, section);
          break;
      }
    }

    /// <inheritdoc/>
    public override void Translate(SqlCompilerContext context, SqlFetch node, FetchSection section)
    {
      switch (section) {
        case FetchSection.Entry:
          _ = context.Output.Append("FETCH ").Append(node.Option.ToString().ToUpper());
          return;
        case FetchSection.Targets:
          var output = context.Output;
          _ = output.Append("FROM ");
          TranslateIdentifier(output, node.Cursor.Name);
          return;
        case FetchSection.Exit:
          break;
      }
      base.Translate(context, node, section);
    }

    /// <inheritdoc/>
    public override void Translate(SqlCompilerContext context, SqlOpenCursor node)
    {
      // DECLARE CURSOR already opens it
    }

    /// <inheritdoc/>
    public override void Translate(SqlCompilerContext context, SqlMatch node, MatchSection section)
    {
      switch (section) {
        case MatchSection.Entry:
          //MATCH is not supported by PostgreSQL, we need some workaround
          if (node.Value is SqlRow row) {
            var finalQuery = SqlDml.Select();
            finalQuery.Columns.Add(5);
            switch (node.MatchType) {
              case SqlMatchType.None: {
                BuildSelectForUniqueMatchNone(node, row, finalQuery);
                break;
              }
              case SqlMatchType.Full: {
                BuildSelectForUniqueMatchFull(node, row, finalQuery);
                break;
              }
              case SqlMatchType.Partial: {
                BuildSelectForUniqueMatchPartial(node, row, finalQuery);
                break;
              }
            }
            var newNode = SqlDml.Match(SqlDml.Row(), SqlDml.SubQuery(finalQuery).Query, node.Unique, node.MatchType);
            node.ReplaceWith(newNode);
            _ = context.Output.Append("EXISTS(SELECT '");
            break;
          }
          else {
            throw new InvalidOperationException(Strings.ExSqlMatchValueMustBeAnSqlRowInstance);
          }
        case MatchSection.Specification:
          _ = context.Output.Append("' WHERE EXISTS");
          break;
        case MatchSection.Exit:
          _ = context.Output.Append(")");
          break;
      }
    }

    /// <inheritdoc/>
    public override void Translate(SqlCompilerContext context, SqlFunctionCall node, FunctionCallSection section, int position)
    {
      switch (section) {
        case FunctionCallSection.Entry:
          switch (node.FunctionType) {
            case SqlFunctionType.CurrentUser:
            case SqlFunctionType.SessionUser:
            case SqlFunctionType.SystemUser:
            case SqlFunctionType.User:
            case SqlFunctionType.CurrentDate:
            case SqlFunctionType.CurrentTimeStamp:
              Translate(context.Output, node.FunctionType);
              return;
          }
          break;
      }

      base.Translate(context, node, section, position);
    }

    /// <inheritdoc/>
    public override void Translate(SqlCompilerContext context, SqlUnary node, NodeSection section)
    {
      //substitute UNIQUE predicate with a more complex EXISTS predicate,
      //because UNIQUE is not supported

      if (node.NodeType == SqlNodeType.Unique) {
        if (node.Operand is SqlSubQuery origSubselect) {
          var origQuery = SqlDml.QueryRef(origSubselect.Query);
          var existsOp = SqlDml.Select(origQuery);
          existsOp.Columns.Add(1);
          existsOp.Where = true;
          foreach (SqlColumn col in origQuery.Columns) {
            existsOp.Where = existsOp.Where && SqlDml.IsNotNull(col);
            existsOp.GroupBy.Add(col);
          }
          existsOp.Having = SqlDml.Count(SqlDml.Asterisk) > 1;
          existsOp.Limit = 1;

          node.ReplaceWith(SqlDml.Not(SqlDml.Exists(existsOp)));
        }
      }
      base.Translate(context, node, section);
    }

    /// <inheritdoc/>
    public override void Translate(SqlCompilerContext context, SqlNextValue node, NodeSection section)
    {
      switch (section) {
        case NodeSection.Entry:
          _ = context.Output.AppendOpeningPunctuation("nextval('");
          break;
        case NodeSection.Exit:
          _ = context.Output.Append("')");
          break;
      }
    }

    /// <inheritdoc/>
    public override void Translate(SqlCompilerContext context, SqlCast node, NodeSection section)
    {
      // casting this way behaves differently: -32768::int2 is out of range ! We need (-32768)::int2
      switch (section) {
        case NodeSection.Entry:
          _ = context.Output.AppendOpeningPunctuation("(");
          break;
        case NodeSection.Exit:
          _ = context.Output.Append(")::").Append(Translate(node.Type));
          break;
      }
    }

    /// <inheritdoc/>
    public override void Translate(SqlCompilerContext context, SqlOrder node, NodeSection section)
    {
      if (section == NodeSection.Exit) {
        TranslateSortOrder(context.Output, node.Ascending);
      }
    }

    /// <inheritdoc/>
    public override void Translate(SqlCompilerContext context, SqlJoinExpression node, JoinSection section)
    {
      var output = context.Output;
      switch (section) {
        case JoinSection.Specification: {
          if (node.Expression == null) {
            switch (node.JoinType) {
              case SqlJoinType.InnerJoin:
              case SqlJoinType.LeftOuterJoin:
              case SqlJoinType.RightOuterJoin:
              case SqlJoinType.FullOuterJoin:
                throw new NotSupportedException();
              case SqlJoinType.CrossApply:
                _ = output.Append("CROSS JOIN LATERAL");
                return;
              case SqlJoinType.LeftOuterApply:
                _ = output.Append("LEFT JOIN LATERAL");
                return;
            }
          }
          Translate(output, node.JoinType);
          _ = output.Append(" JOIN");
          break;
        }
        case JoinSection.Exit: {
          if (node.JoinType == SqlJoinType.LeftOuterApply) {
            _ = output.Append("ON TRUE");
          }
          break;
        }
        default:
          base.Translate(context, node, section);
          break;
      }
    }

    /// <inheritdoc/>
    public override void Translate(SqlCompilerContext context, object literalValue)
    {
      var output = context.Output;
      // The pattern obj.GetType() == typeof (XType); is extremely optimized;
      // Getting obj.GetType() into a variable makes it worse,
      // as well as caching typeof(XType) into a variable. :-)
      // Old-school dirty style is intentional,
      // no modern variants like switch or if(obj is XType val) are allowed - they are dead-slow.

      if (literalValue.GetType() == typeof(byte[])) {
        var array = (byte[]) literalValue;
        var builder = output.StringBuilder;
        _ = builder.EnsureCapacity(builder.Length + 2 * (array.Length + 6));
        _ = builder.Append(@"E'\\x")
          .AppendHexArray(array)
          .Append('\'');
      }
      else if (literalValue.GetType() == typeof(Guid)) {
        _ = output.Append($"uuid '{SqlHelper.GuidToString((Guid) literalValue)}'");
      }
      else if (literalValue.GetType() == typeof(DateTimeOffset)) {
        _ = output.Append(((DateTimeOffset) literalValue).ToString(DateTimeOffsetFormatString));
      }
      else if (literalValue.GetType() == typeof(NpgsqlPoint)) {
        var point = (NpgsqlPoint) literalValue;
        _ = output.Append($"point'({point.X},{point.Y})'");
      }
      else if (literalValue.GetType() == typeof(NpgsqlLSeg)) {
        var lSeg = (NpgsqlLSeg) literalValue;
        _ = output.Append($"lseg'[({lSeg.Start.X},{lSeg.Start.Y}),({lSeg.End.X},{lSeg.End.Y})]'");
      }
      else if (literalValue.GetType() == typeof(NpgsqlBox)) {
        var box = (NpgsqlBox) literalValue;
        _ = output.Append($"box'({box.LowerLeft.X},{box.LowerLeft.Y}),({box.UpperRight.X},{box.UpperRight.Y})'");
      }
      else if (literalValue.GetType() == typeof(NpgsqlPath)) {
        _ = output.Append($"path'((0,0))'");
      }
      else if (literalValue.GetType() == typeof(NpgsqlPolygon)) {
        _ = output.Append("polygon'((0,0))'");
      }
      else if (literalValue.GetType() == typeof(NpgsqlCircle)) {
        var circle = (NpgsqlCircle) literalValue;
        _ = output.Append($"circle'<({circle.Center.X},{circle.Center.Y}),{circle.Radius}>'");
      }
      else {
        base.Translate(context, literalValue);
      }
    }

    internal protected virtual void TranslateFullTextVector(SqlCompilerContext context, FullTextIndex index)
    {
      var output = context.Output;

      _ = output.AppendOpeningPunctuation("(");
      var languageGroups = index
        .Columns
        .SelectMany(column => column.Languages, (column, language) => new { column, language })
        .GroupBy(pair => pair.language, pair => pair.column);

      var isFirstOuter = true;
      foreach (var languageGroup in languageGroups) {
        if (!isFirstOuter) {
          _ = output.Append(" || ");
        }
        isFirstOuter = false;

        //var columns = languageGroup.ToList();
        var isFirstInner = true;
        _ = output.Append("to_tsvector('")
          .Append(languageGroup.Key.Name)
          .Append("'::regconfig, ");
        foreach (var language in languageGroup) {
          if (!isFirstInner) {
            _ = output.Append(" || ' '::text");
          }
          isFirstInner = false;
          _ = output.Append("(");
          TranslateIdentifier(output, language.Name);
          _ = output.Append(")::text");

        }
        _ = output.Append(")");
      }
      _ = output.AppendClosingPunctuation(")");
    }

    #endregion

    #region Enums and other types that require translation to string

    /// <inheritdoc/>
    public override void Translate(IOutput output, SqlFunctionType type)
    {
      if (type == SqlFunctionType.SystemUser) {
        return;
      }

      var value = FunctionTypeTranslations.Get(type);
      if (value != null)
        _ = output.Append(value);
      else {
        base.Translate(output, type);
      }
    }

    /// <inheritdoc/>
    public override string TranslateToString(SqlFunctionType type)
    {
      if (type == SqlFunctionType.SystemUser) {
        return string.Empty;
      }

      var value = FunctionTypeTranslations.Get(type);
      if (value != null) {
        return value;
      }
      else {
        return base.TranslateToString(type);
      }
    }

    /// <inheritdoc/>
    public override void Translate(IOutput output, ReferentialAction action)
    {
      _ = output.Append(action switch {
        ReferentialAction.Cascade => "CASCADE",
        ReferentialAction.NoAction => "NO ACTION",
        ReferentialAction.Restrict => "RESTRICT",
        ReferentialAction.SetDefault => "SET DEFAULT",
        ReferentialAction.SetNull => "SET NULL",
        _ => string.Empty,
      });
    }

    /// <inheritdoc/>
    public override void Translate(IOutput output, SqlNodeType type)
    {
      switch (type) {
        case SqlNodeType.BitXor:
          _ = output.Append("#");
          break;
        case SqlNodeType.Modulo:
          _ = output.Append("%");
          break;
        case SqlNodeType.Overlaps:
          _ = output.Append("OVERLAPS");
          break;
        case SqlNodeType.DateTimePlusInterval:
          _ = output.Append("+");
          break;
        case SqlNodeType.TimePlusInterval:
          _ = output.Append("+");
          break;
        case SqlNodeType.DateTimeMinusInterval:
        case SqlNodeType.DateTimeMinusDateTime:
        case SqlNodeType.TimeMinusTime:
          _ = output.Append("-");
          break;
        default:
          base.Translate(output, type);
          break;
      }
      ;
    }

    /// <inheritdoc/>
    public override string TranslateToString(SqlNodeType type)
    {
      return type switch {
        SqlNodeType.Modulo => "%",
        _ => base.TranslateToString(type),
      };
    }

    /// <inheritdoc/>
    public override void Translate(IOutput output, SqlMatchType mt)
    {
      _ = output.Append(mt switch {
        SqlMatchType.Full => "FULL",
        _ => "SIMPLE",
      });
    }

    /// <inheritdoc/>
    public override void Translate(IOutput output, SqlDateTimePart part)
    {
      switch (part) {
        case SqlDateTimePart.Millisecond:
          _ = output.Append("MILLISECONDS");
          break;
        case SqlDateTimePart.DayOfYear:
          _ = output.Append("DOY");
          break;
        case SqlDateTimePart.DayOfWeek:
          _ = output.Append("DOW");
          break;
        default:
          base.Translate(output, part);
          break;
      }
    }

    /// <inheritdoc/>
    public override void Translate(IOutput output, SqlDateTimeOffsetPart part)
    {
      switch (part) {
        case SqlDateTimeOffsetPart.Millisecond:
          _ = output.Append("MILLISECONDS");
          break;
        case SqlDateTimeOffsetPart.DayOfYear:
          _ = output.Append("DOY");
          break;
        case SqlDateTimeOffsetPart.DayOfWeek:
          _ = output.Append("DOW");
          break;
        case SqlDateTimeOffsetPart.Offset:
          _ = output.Append("TIMEZONE");
          break;
        case SqlDateTimeOffsetPart.TimeZoneHour:
          _ = output.Append("TIMEZONE_HOUR");
          break;
        case SqlDateTimeOffsetPart.TimeZoneMinute:
          _ = output.Append("TIMEZONE_MINUTE");
          break;
        default:
          base.Translate(output, part);
          break;
      }
    }

    /// <inheritdoc/>
    public override void Translate(IOutput output, SqlDatePart part)
    {
      switch (part) {
        case SqlDatePart.DayOfYear:
          _ = output.Append("DOY");
          break;
        case SqlDatePart.DayOfWeek:
          _ = output.Append("DOW");
          break;
        default:
          base.Translate(output, part);
          break;
      }
    }

    /// <inheritdoc/>
    public override void Translate(IOutput output, SqlTimePart part)
    {
      if (part == SqlTimePart.Millisecond) {
        _ = output.Append("MILLISECONDS");
      }
      else {
        base.Translate(output, part);
      }
    }

    /// <inheritdoc/>
    public override void Translate(IOutput output, SqlLockType lockType)
    {
      _ = lockType.Supports(SqlLockType.Shared)
        ? output.Append("FOR SHARE")
        : output.Append("FOR UPDATE");
      if (lockType.Supports(SqlLockType.ThrowIfLocked)) {
        _ = output.Append(" NOWAIT");
      }
      else if (lockType.Supports(SqlLockType.SkipLocked)) {
        _ = output.Append(" SKIP LOCKED");
      }
    }

    /// <summary>
    /// Translates .NET common types to SQL counterpart
    /// </summary>
    /// <param name="type"></param>
    /// <returns></returns>
    protected virtual string TranslateClrType(Type type)
    {
      switch (Type.GetTypeCode(type)) {
        case TypeCode.Boolean:
        case TypeCode.Byte:
        case TypeCode.SByte:
        case TypeCode.Int16:
        case TypeCode.UInt16:
        case TypeCode.Int32:
        case TypeCode.UInt32:
        case TypeCode.Int64:
        case TypeCode.UInt64:
        case TypeCode.Decimal:
        case TypeCode.Single:
        case TypeCode.Double:
        case TypeCode.Char:
        case TypeCode.String:
        case TypeCode.DateTime: {
          var valueType = Driver.TypeMappings.GetMapping(type).MapType();

          var dataTypeInfo = Driver.ServerInfo.DataTypes[valueType.Type];
          if (dataTypeInfo == null) {
            throw new NotSupportedException($"Type '{((valueType.Type == SqlType.Unknown) ? valueType.TypeName : valueType.Type.Name)}' is not supported");
          }

          return dataTypeInfo.NativeTypes.First();
        }
        default:
          if (type == WellKnownTypes.TimeSpanType || type == WellKnownTypes.GuidType) {
            var valueType = Driver.TypeMappings.GetMapping(type).MapType();

            var dataTypeInfo = Driver.ServerInfo.DataTypes[valueType.Type];
            if (dataTypeInfo == null) {
              throw new NotSupportedException($"Type '{((valueType.Type == SqlType.Unknown) ? valueType.TypeName : valueType.Type.Name)}' is not supported");
            }

            return dataTypeInfo.NativeTypes.First();
          }
          return "text";
      }

      //switch (Type.GetTypeCode(type)) {
      //  case TypeCode.Boolean:
      //    return "bool";
      //  case TypeCode.Byte:
      //  case TypeCode.SByte:
      //  case TypeCode.Int16:
      //    return "int2";
      //  case TypeCode.UInt16:
      //  case TypeCode.Int32:
      //    return "int4";
      //  case TypeCode.UInt32:
      //  case TypeCode.Int64:
      //    return "int8";
      //  case TypeCode.UInt64:
      //  case TypeCode.Decimal:
      //    return "numeric";
      //  case TypeCode.Single:
      //    return "float4";
      //  case TypeCode.Double:
      //    return "float8";
      //  case TypeCode.Char:
      //  case TypeCode.String:
      //    return "text";
      //  case TypeCode.DateTime:
      //    return "timestamp";
      //  default:
      //    if (type == WellKnownTypes.TimeSpanType) {
      //      return "interval";
      //    }
      //    if (type == WellKnownTypes.GuidType) {
      //      return "uuid";
      //    }
      //    return "text";
      //}
    }

    #endregion

    #region Other types that can be written directly to output

    /// <inheritdoc/>
    public override void TranslateSortOrder(IOutput output, bool ascending) =>
      output.Append(ascending ? "ASC NULLS FIRST" : "DESC NULLS LAST");

    /// <inheritdoc/>
    public override void TranslateString(IOutput output, string str)
    {
      _ = output.Append('E');
      base.TranslateString(output, str);
    }

    /// <inheritdoc/>
    protected override void TranslateChar(IOutput output, char ch)
    {
      switch (ch) {
        case '\\':
          _ = output.AppendLiteral("\\\\");
          break;
        default:
          base.TranslateChar(output, ch);
          break;
      }
    }

    protected virtual void AppendIndexStorageParameters(IOutput output, Index index)
    {
      if (index.FillFactor != null) {
        _ = output.Append($"WITH(FILLFACTOR={index.FillFactor})");
      }
    }

    #endregion

    #region Methods that are used ouside SqlTranslators/SqlCompilers

    /// <inheritdoc/>
    [DebuggerStepThrough]
    [Obsolete]
    public override string QuoteString(string str) =>
      "E'" + str.Replace("'", "''").Replace(@"\", @"\\").Replace("\0", string.Empty) + "'";

    #endregion

    private void BuildSelectForUniqueMatchNone(SqlMatch node, SqlRow row, SqlSelect finalQuery)
    {
      var existsNull = false;
      var @case = SqlDml.Case();
      var subQueryNeeded = true;
      //if any of the row elements is NULL then true
      if (row.Count > 0) {
        var allLiteral = true; //if true then there is no NULL element
        SqlExpression when = null;
        for (var i = 0; i < row.Count; i++) {
          var elementIsNotLiteral = row[i].NodeType != SqlNodeType.Literal;
          //if the row element is the NULL value
          if (row[i].NodeType == SqlNodeType.Null) {
            existsNull = true;
            break;
          }
          if (allLiteral && elementIsNotLiteral) {
            allLiteral = false;
          }
          if (elementIsNotLiteral) {
            when = when == null
              ? SqlDml.IsNull(row[i])
              : when || SqlDml.IsNull(row[i]);
          }
        }
        if (existsNull) {
          //Some row element is the NULL value, MATCH result is true
          subQueryNeeded = false;
        }
        else if (allLiteral) {
          //No row element is the NULL value
          subQueryNeeded = true;
        }
        else { //(!whenNotNeeded)
               //Check if any row element is NULL
          _ = @case.Add(when == null ? true : when, true);
          subQueryNeeded = true;
        }
      }
      //find row in subquery
      if (subQueryNeeded) {
        var originalQuery = SqlDml.QueryRef(node.SubQuery.Query);
        var subquery = SqlDml.Select(originalQuery);
        subquery.Columns.Add(1);
        var columns = originalQuery.Columns;
        SqlExpression where = null;
        for (var i = 0; i < columns.Count; i++) {
          if (i == 0) {
            where = columns[i] == row[i];
          }
          else {
            where = where && columns[i] == row[i];
          }
          if (node.Unique) {
            subquery.GroupBy.Add(columns[i]);
          }
        }
        subquery.Where = where;
        if (node.Unique) {
          subquery.Having = SqlDml.Count(SqlDml.Asterisk) == 1;
        }
        //c.Add(Sql.Exists(q1), true);
        @case.Else = SqlDml.Exists(subquery);
      }
      if (@case.Else == null) {
        @case.Else = false;
      }
      if (existsNull) {
        finalQuery.Where = null;
      }
      else if (@case.Count > 0) {
        finalQuery.Where = @case;
      }
      else {
        finalQuery.Where = @case.Else;
      }
    }

    private void BuildSelectForUniqueMatchFull(SqlMatch node, SqlRow row, SqlSelect finalQuery)
    {
      var @case = SqlDml.Case();
      var noMoreWhenNeeded = false;
      var allNull = true;
      SqlExpression when1 = true;
      //if all row elements are null then true
      if (row.Count > 0) {
        var whenNotNeeded = false;
        for (var i = 0; i < row.Count; i++) {
          //if any row element is surely not the NULL value
          if (row[i].NodeType == SqlNodeType.Literal) {
            whenNotNeeded = true;
            break;
          }
          if (allNull && row[i].NodeType != SqlNodeType.Null) {
            allNull = false;
          }
          if (i == 0) {
            when1 = SqlDml.IsNull(row[i]);
          }
          else {
            when1 = when1 && SqlDml.IsNull(row[i]);
          }
        }
        if (allNull) {
          when1 = true;
        }
        if (!whenNotNeeded) {
          _ = @case.Add(when1, true);
        }
      }
      if (!noMoreWhenNeeded) {
        var whenNotNeeded = false;
        var allLiteral = true;
        SqlExpression when2 = true;
        //if no row elements are null then subcase
        for (var i = 0; i < row.Count; i++) {
          if (row[i].NodeType == SqlNodeType.Null) {
            whenNotNeeded = true;
            when2 = false;
            break;
          }
          if (allLiteral && row[i].NodeType != SqlNodeType.Literal) {
            allLiteral = false;
          }
          if (i == 0) {
            when2 = SqlDml.IsNotNull(row[i]);
          }
          else {
            when2 = when2 && SqlDml.IsNotNull(row[i]);
          }
        }
        if (allLiteral) {
          when2 = true;
        }
        if (!whenNotNeeded) {
          //find row in subquery
          var originalQuery = SqlDml.QueryRef(node.SubQuery.Query);
          var subQuery = SqlDml.Select(originalQuery);
          subQuery.Columns.Add(1);

          var columns = originalQuery.Columns;
          SqlExpression where = null;
          for (var i = 0; i < columns.Count; i++) {
            if (i == 0) {
              where = columns[i] == row[i];
            }
            else {
              where = where && columns[i] == row[i];
            }
            if (node.Unique) {
              subQuery.GroupBy.Add(columns[i]);
            }
          }
          subQuery.Where = where;
          if (node.Unique) {
            subQuery.Having = SqlDml.Count(SqlDml.Asterisk) == 1;
          }
          _ = @case.Add(when2, SqlDml.Exists(subQuery));
        }
      }
      //else false
      @case.Else = false;
      finalQuery.Where = @case.Count > 0 ? @case : (SqlExpression) false;
    }

    private void BuildSelectForUniqueMatchPartial(SqlMatch node, SqlRow row, SqlSelect finalQuery)
    {
      var allNull = true;
      var @case = SqlDml.Case();
      SqlExpression when = true;
      //if all row elements are null then true
      if (row.Count > 0) {
        var whenNotNeeded = false;
        for (var i = 0; i < row.Count; i++) {
          //if any row element is surely not the NULL value
          if (row[i].NodeType == SqlNodeType.Literal) {
            allNull = false;
            whenNotNeeded = true;
            break;
          }
          if (allNull && row[i].NodeType != SqlNodeType.Null) {
            allNull = false;
          }
          when = i == 0
            ? SqlDml.IsNull(row[i])
            : when && SqlDml.IsNull(row[i]);
        }
        if (allNull) {
          when = true;
        }
        if (!whenNotNeeded) {
          _ = @case.Add(when, true);
        }
      }
      //otherwise
      if (!allNull) {
        //find row in subquery
        var originalQuery = SqlDml.QueryRef(node.SubQuery.Query);
        var subQuery = SqlDml.Select(originalQuery);
        subQuery.Columns.Add(8);
        var columns = originalQuery.Columns;
        SqlExpression where = null;
        for (var i = 0; i < columns.Count; i++) {
          //if row[i] would be NULL then c3 would result in true,
          if (row[i].NodeType != SqlNodeType.Null) {
            var c3 = SqlDml.Case();
            _ = c3.Add(SqlDml.IsNull(row[i]), true);
            c3.Else = row[i] == columns[i];

            where = where == null ? c3 : where && c3;
          }
          if (node.Unique) {
            var c4 = SqlDml.Case();
            _ = c4.Add(SqlDml.IsNull(row[i]), 0);
            c4.Else = columns[i];
            subQuery.GroupBy.Add(c4);
          }
        }
        subQuery.Where = where;
        if (node.Unique) {
          subQuery.Having = SqlDml.Count(SqlDml.Asterisk) == 1;
        }
        @case.Else = SqlDml.Exists(subQuery);
      }
      if (@case.Else == null) {
        @case.Else = false;
      }
      if (allNull) {
        finalQuery.Where = null;
      }
      else if (@case.Count > 0) {
        finalQuery.Where = @case;
      }
      else {
        finalQuery.Where = @case.Else;
      }
    }

    // Constructors

    public Translator(SqlDriver driver)
      : base(driver)
    {
      FloatFormatString = base.FloatFormatString + "'::float4'";
      DoubleFormatString = base.DoubleFormatString + "'::float8'";
    }
  }
}