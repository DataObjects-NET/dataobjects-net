// Copyright (C) 2009-2026 Xtensive LLC.
// This code is distributed under MIT license terms.
// See the License.txt file in the project root for more information.

using System;
using System.IO;
using System.Net.Sockets;
using System.Security;
using Npgsql;
using Xtensive.Sql.Info;

namespace Xtensive.Sql.Drivers.PostgreSql
{
  internal abstract class Driver : SqlDriver
  {
    /// <summary>
    /// PosgreSQL-specific information about server.
    /// </summary>
    internal PostgreServerInfo PostgreServerInfo { get; }

    [SecuritySafeCritical]
    protected override SqlConnection DoCreateConnection()
    {
      return new Connection(this);
    }

    public override SqlExceptionInfo GetExceptionInfo(Exception exception)
    {
      var exceptionType = GetExceptionType(exception);
      if (RequireExtraInfo(exceptionType) && exception is PostgresException nativeException) {
        var info = new SqlExceptionInfo {
          Type = exceptionType,
          Constraint = nativeException.ConstraintName,
          Table = nativeException.TableName,
          Column = nativeException.ColumnName
        };
        info.Lock();
        return info;
      }

      return SqlExceptionInfo.Create(exceptionType);


      static bool RequireExtraInfo(SqlExceptionType exceptionType)
      {
        return exceptionType == SqlExceptionType.CheckConstraintViolation
          || exceptionType == SqlExceptionType.ReferentialConstraintViolation
          || exceptionType == SqlExceptionType.UniqueConstraintViolation;
      }
    }

    [SecuritySafeCritical]
    public override SqlExceptionType GetExceptionType(Exception exception)
    {
      // PostgresException is server-side exception.
      // NpgsqlException is might be a client-side exception.
      // for instance, Timeout of connection is client-side now (don't know why:))
      if (exception is PostgresException serverSideException) {
        return ProcessServerSideException(serverSideException);
      }

      if (exception is NpgsqlException clientSideException) {
        return ProcessClientSideException(clientSideException);
      }

      return SqlExceptionType.Unknown;
    }

    private SqlExceptionType ProcessServerSideException(PostgresException serverSideException)
    {
      // There is no guaranteed way to detect a operation timeout.
      // We simply check that error message says something about CommandTimeout connection parameter.
      if (serverSideException.Message.Contains("COMMANDTIMEOUT", StringComparison.OrdinalIgnoreCase)) {
        return SqlExceptionType.OperationTimeout;
      }

      if (serverSideException.SqlState.Length != 5) {
        return SqlExceptionType.Unknown;
      }

      var errorCode = serverSideException.SqlState.ToUpperInvariant();
      var errorCodeClass = errorCode.Substring(0, 2);

      // Error codes have been taken from
      // http://www.postgresql.org/docs/8.4/static/errcodes-appendix.html

      switch (errorCodeClass) {
        case "08": // connection_exception
          return SqlExceptionType.ConnectionError;
        case "42": // syntax_error_or_access_rule_violation
          if (errorCode == "42501") {
            return SqlExceptionType.Unknown;
          }
          return SqlExceptionType.SyntaxError;
      }

      switch (errorCode) {
        case "23502": // not_null_violation
        case "23514": // check_violation
          return SqlExceptionType.CheckConstraintViolation;
        case "23001": // restrict_violation
        case "23503": // foreign_key_violation
          return SqlExceptionType.ReferentialConstraintViolation;
        case "23505": // unique_violation
          return SqlExceptionType.UniqueConstraintViolation;
        case "40P01": // deadlock_detected
          return SqlExceptionType.Deadlock;
        case "40001": // serialization_failure
          return SqlExceptionType.SerializationFailure;
        case "57014": {
          // This error code means more than one type of canceled operation
          // but it is unlikely that something like manual cancellation of operaton by administrator
          // will apear here, and if so - it is still some sort of operation timeout.
          return SqlExceptionType.OperationTimeout;
        }
      }

      return SqlExceptionType.Unknown;
    }

    private SqlExceptionType ProcessClientSideException(NpgsqlException clientSideException)
    {
      var innerException = clientSideException.InnerException;
      if (innerException == null) {
        return SqlExceptionType.Unknown;
      }
      if (innerException is IOException ioException) {
        if (ioException.InnerException != null) {
          if (ioException.InnerException is SocketException socetException && socetException.SocketErrorCode == SocketError.TimedOut) {
            return SqlExceptionType.OperationTimeout;
          }
        }
      }
      if (innerException is TimeoutException timeoutException) {
        return SqlExceptionType.OperationTimeout;
      }
      return SqlExceptionType.Unknown;
    }

    // Constructors

    protected Driver(CoreServerInfo coreServerInfo, PostgreServerInfo pgServerInfo)
      : base(coreServerInfo)
    {
      PostgreServerInfo = pgServerInfo;
    }
  }
}