// Copyright (C) 2011-2025 Xtensive LLC.
// This code is distributed under MIT license terms.
// See the License.txt file in the project root for more information.
// Created by: Malisa Ncube
// Created:    2011.02.25

using System;
using System.Data;
using System.Data.Common;
using System.Diagnostics;
using NUnit.Framework;
using Xtensive.Sql;
using Xtensive.Sql.Compiler;
using Xtensive.Sql.Ddl;
using Xtensive.Sql.Dml;
using Xtensive.Sql.Model;
using Index = Xtensive.Sql.Model.Index;


namespace Xtensive.Orm.Tests.Sql.MySQL
{
  public class SakilaExtractorTest : Sakila
  {
#pragma warning disable NUnit1032 // An IDisposable field/property should be Disposed in a TearDown method
    private DbCommand dbCommand;
    private DbCommand sqlCommand;
#pragma warning restore NUnit1032 // An IDisposable field/property should be Disposed in a TearDown method

    private Schema schema = null;

    protected struct DbCommandExecutionResult
    {
      public int FieldCount;
      public string[] FieldNames;
      public int RowCount;

      public override string ToString()
      {
        if (FieldNames == null)
          FieldNames = new string[0];
        return $"Fields: '{string.Join("', '", FieldNames)}'; Rows: {RowCount}";
      }
    }

    #region Internals

    private bool CompareExecuteDataReader(string commandText, ISqlCompileUnit statement)
    {
      sqlCommand.CommandText = SqlDriver.Compile(statement).GetCommandText();
      sqlCommand.Prepare();
      Console.WriteLine(sqlCommand.CommandText);

      Console.WriteLine(commandText);
      dbCommand.CommandText = commandText;

      DbCommandExecutionResult r1, r2;
      r1 = GetExecuteDataReaderResult(dbCommand);
      r2 = GetExecuteDataReaderResult(sqlCommand);

      Console.WriteLine();
      Console.WriteLine();
      Console.WriteLine(r1);
      Console.WriteLine(r2);

      if (r1.RowCount!=r2.RowCount)
        return false;
      if (r1.FieldCount!=r2.FieldCount)
        return false;
      for (int i = 0; i<r1.FieldCount; i++) {
        if (r1.FieldNames[i]!=r2.FieldNames[i]) {
          return false;
        }
      }
      return true;
    }

    private bool CompareExecuteNonQuery(string commandText, ISqlCompileUnit statement)
    {
      sqlCommand.CommandText = SqlDriver.Compile(statement).GetCommandText();
      sqlCommand.Prepare();
      Console.WriteLine(sqlCommand.CommandText);

      Console.WriteLine(commandText);
      dbCommand.CommandText = commandText;

      DbCommandExecutionResult r1, r2;
      r1 = GetExecuteNonQueryResult(dbCommand);
      r2 = GetExecuteNonQueryResult(sqlCommand);

      Console.WriteLine();
      Console.WriteLine();
      Console.WriteLine(r1);
      Console.WriteLine(r2);

      if (r1.RowCount!=r2.RowCount)
        return false;
      return true;
    }

    private SqlCompilationResult Compile(ISqlCompileUnit statement)
    {
      return SqlDriver.Compile(statement);
    }

    private DbCommandExecutionResult GetExecuteDataReaderResult(IDbCommand cmd)
    {
      DbCommandExecutionResult result = new DbCommandExecutionResult();
      SqlConnection.BeginTransaction();
      try {
        cmd.Transaction = SqlConnection.ActiveTransaction;
        int rowCount = 0;
        int fieldCount = 0;
        string[] fieldNames = new string[0];
        using (IDataReader reader = cmd.ExecuteReader()) {
          while (reader.Read()) {
            if (rowCount == 0) {
              fieldCount = reader.FieldCount;
              fieldNames = new string[fieldCount];
              for (int i = 0; i < fieldCount; i++) {
                fieldNames[i] = reader.GetName(i);
              }
            }
            rowCount++;
          }
        }
        result.RowCount = rowCount;
        result.FieldCount = fieldCount;
        result.FieldNames = fieldNames;
      }
      finally {
        SqlConnection.Rollback();
      }
      return result;
    }

    private DbCommandExecutionResult GetExecuteNonQueryResult(IDbCommand cmd)
    {
      DbCommandExecutionResult result = new DbCommandExecutionResult();
      SqlConnection.BeginTransaction();
      try {
        cmd.Transaction = SqlConnection.ActiveTransaction;
        result.RowCount = cmd.ExecuteNonQuery();
      }
      finally {
        SqlConnection.Rollback();
      }
      return result;
    }

    #endregion

    #region Setup and TearDown

    [OneTimeSetUp]
    public override void SetUp()
    {
      base.SetUp();
      dbCommand = SqlConnection.CreateCommand();
      sqlCommand = SqlConnection.CreateCommand();
      schema = Catalog.DefaultSchema;
    }

    #endregion

    //SET CHARACTER SET utf8

    [Test]
    public void TestExtractCatalog()
    {
      Assert.That(Catalog.Schemas.Count, Is.GreaterThanOrEqualTo(1));
    }

    [Test]
    public void Test000()
    {
      string nativeSql =
                  @"SELECT 
                          actor.actor_id,
                          actor.first_name,
                          actor.last_name,
                          actor.last_update
                        FROM
                          actor
                        WHERE
                          actor.first_name = 'ADAM'
                        ORDER BY
                          actor.last_name";

      var p = sqlCommand.CreateParameter();
      p.ParameterName = "p1";
      p.DbType = DbType.String;
      p.Value = "ADAM";
      sqlCommand.Parameters.Add(p);

      SqlTableRef actor = SqlDml.TableRef(schema.Tables["actor"]);
      SqlSelect select = SqlDml.Select(actor);
      select.Columns.AddRange(actor["actor_id"], actor["first_name"], actor["last_name"], actor["last_update"]);
      select.Where = actor["first_name"]==SqlDml.ParameterRef(p.ParameterName);
      select.OrderBy.Add(actor["last_name"]);

      Assert.That(CompareExecuteDataReader(nativeSql, select), Is.True);
    }

    [Test]
    public void Test001()
    {
      string nativeSql =
          @"SELECT DISTINCT
                      actor.first_name
                    FROM
                      actor
                    WHERE
                      actor.first_name = 'ADAM'";

      var p = sqlCommand.CreateParameter();
      p.ParameterName = "p10";
      p.DbType = DbType.String;
      p.Value = "ADAM";
      sqlCommand.Parameters.Add(p);

      SqlTableRef actor = SqlDml.TableRef(schema.Tables["actor"]);
      SqlSelect select = SqlDml.Select(actor);
      select.Distinct = true;
      select.Columns.AddRange(actor["first_name"]);
      select.Where = actor["first_name"]==SqlDml.ParameterRef(p.ParameterName);

      Assert.That(CompareExecuteDataReader(nativeSql, select), Is.True);
    }

    [Test]
    public void Test002()
    {
      string nativeSql = "SELECT * FROM `city` `a`";

      SqlTableRef city = SqlDml.TableRef(schema.Tables["city"]);
      SqlSelect select = SqlDml.Select(city);
      select.Columns.Add(SqlDml.Asterisk);

      Assert.That(CompareExecuteDataReader(nativeSql, select), Is.True);
    }

    [Test]
    public void Test003()
    {
      string nativeSql = "SELECT `a`.`customer_id`, `a`.`first_name`, `a`.`last_name` FROM `customer` `a` WHERE (`a`.`store_id` < 2) ORDER BY `a`.`first_name` ASC, 3 DESC";

      SqlTableRef customer = SqlDml.TableRef(schema.Tables["customer"]);
      SqlSelect select = SqlDml.Select(customer);
      select.Columns.AddRange(customer["customer_id"], customer["first_name"], customer["last_name"]);
      select.Where = customer["store_id"]<2;
      select.OrderBy.Add(customer["first_name"]);
      select.OrderBy.Add(3, false);

      Assert.That(CompareExecuteDataReader(nativeSql, select), Is.True);
    }

    [Test]
    public void Test006()
    {
      SqlTableRef payment = SqlDml.TableRef(schema.Tables["payment"]);
      SqlSelect select = SqlDml.Select(payment);
      select.Columns.Add(SqlDml.Asterisk);
      select.Where = payment["payment_date"]>DateTime.Now;
      select.OrderBy.Add(payment["payment_date"], false);

      sqlCommand.CommandText = Compile(select).GetCommandText();
      sqlCommand.Prepare();

      DbCommandExecutionResult r = GetExecuteDataReaderResult(sqlCommand);
      Assert.That(r.RowCount, Is.EqualTo(0));
    }

    [Test]
    public void Test007()
    {
      SqlTableRef payment = SqlDml.TableRef(schema.Tables["payment"]);
      SqlSelect select = SqlDml.Select(payment);
      select.Limit = 10;
      select.Columns.Add(SqlDml.Asterisk);

      sqlCommand.CommandText = Compile(select).GetCommandText();
      sqlCommand.Prepare();

      DbCommandExecutionResult r = GetExecuteDataReaderResult(sqlCommand);
      Assert.That(r.RowCount, Is.EqualTo(10));
    }

    [Test]
    public void Test008()
    {
      string nativeSql = @"SELECT 
                                      t.city_id,
                                      t.city,
                                      c.country
                                    FROM
                                      city t
                                      INNER JOIN country c ON (t.country_id = c.country_id)
                                    ORDER BY
                                      t.city_id";

      SqlTableRef city = SqlDml.TableRef(schema.Tables["city"], "t");
      SqlTableRef country = SqlDml.TableRef(schema.Tables["country"], "c");

      SqlSelect select = SqlDml.Select(city.InnerJoin(country, city["country_id"]==country["country_id"]));

      select.Columns.Add(city["city_id"]);
      select.Columns.Add(city["city"]);
      select.Columns.Add(country["country"]);

      select.OrderBy.Add(city["city_id"]);

      Assert.That(CompareExecuteDataReader(nativeSql, select), Is.True);
    }

    [Test]
    public void Test009()
    {
      string nativeSql = @"SELECT 
                                  c.customer_id,
                                  c.first_name,
                                  c.last_name,
                                  c.email,
                                  r.rental_date,
                                  f.title,
                                  f.description,
                                  f.release_year,
                                  r.return_date
                                FROM
                                  customer c
                                  INNER JOIN rental r ON (c.customer_id = r.customer_id)
                                  INNER JOIN inventory i ON (r.inventory_id = i.inventory_id)
                                  INNER JOIN film f ON (i.film_id = f.film_id)";

      SqlTableRef customer = SqlDml.TableRef(schema.Tables["customer"], "e");
      SqlTableRef rental = SqlDml.TableRef(schema.Tables["rental"], "r");
      SqlTableRef inventory = SqlDml.TableRef(schema.Tables["inventory"], "i");
      SqlTableRef film = SqlDml.TableRef(schema.Tables["film"], "f");


      SqlSelect select = SqlDml.Select(customer.InnerJoin(rental, customer["customer_id"]==rental["customer_id"])
                                               .InnerJoin(inventory, inventory["inventory_id"]==rental["inventory_id"])
                                               .InnerJoin(film, film["film_id"]==inventory["film_id"])
                                               );
      select.Columns.Add(customer["customer_id"]);
      select.Columns.Add(customer["first_name"]);
      select.Columns.Add(customer["last_name"]);
      select.Columns.Add(customer["email"]);
      select.Columns.Add(rental["rental_date"]);
      select.Columns.Add(film["title"]);
      select.Columns.Add(film["description"]);
      select.Columns.Add(film["release_year"]);
      select.Columns.Add(rental["return_date"]);

      Assert.That(CompareExecuteDataReader(nativeSql, select), Is.True);
    }

    [Test]
    public void Test010()
    {
      string nativeSql = @"SELECT 
                                      p.payment_id,
                                      round(p.amount * 12, 2) Rounded
                                FROM 
                                      payment p
                                WHERE p.payment_id = 12";

      SqlTableRef payment = SqlDml.TableRef(schema.Tables["payment"], "p");

      SqlSelect select = SqlDml.Select(payment);
      select.Columns.Add(payment["payment_id"]);
      select.Columns.Add(SqlDml.Round(payment["amount"] * 12, 2), "Rounded");
      select.Where = payment["payment_id"]==12;

      Assert.That(CompareExecuteDataReader(nativeSql, select), Is.True);
    }

    [Test]
    public void Test011()
    {
      string nativeSql = @"SELECT 
                                  c.customer_id,
                                  c.first_name,
                                  c.last_name,
                                  SUM(p.amount) AS Total
                                FROM
                                  customer c
                                  INNER JOIN payment p ON (c.customer_id = p.customer_id)
                                GROUP BY
                                  c.customer_id,
                                  c.first_name,
                                  c.last_name
                                ORDER BY c.customer_id";

      SqlTableRef customer = SqlDml.TableRef(schema.Tables["customer"], "c");

      SqlSelect select = SqlDml.Select(customer);
      select.Columns.AddRange(customer["customer_id"], customer["first_name"], customer["last_name"]);
      SqlTableRef payment = SqlDml.TableRef(schema.Tables["payment"], "p");
      SqlSelect sumOfPayment = SqlDml.Select(payment);
      sumOfPayment.Columns.Add(SqlDml.Sum(payment["amount"]));
      sumOfPayment.Where = customer["customer_id"]==payment["customer_id"];
      select.Columns.Add(sumOfPayment, "Total");

      select.OrderBy.Add(customer["customer_id"]);

      Assert.That(CompareExecuteDataReader(nativeSql, select), Is.True);
    }

    [Test]
    public void Test012()
    {
      string nativeSql = @"SELECT 
                                  CASE p.staff_id
                                  WHEN 1 THEN 'STAFF_1'
                                  WHEN 2 THEN 'STAFF_2'
                                  ELSE 'STAFF_OTHER'
                                  END AS Staff,
                                  SUM(p.amount) AS Total
                                FROM
                                  payment p
                                GROUP BY
                                  p.staff_id";

      SqlTableRef payment = SqlDml.TableRef(schema.Tables["payment"], "p");

      SqlSelect select = SqlDml.Select(payment);
      SqlCase totalPayment = SqlDml.Case(payment["staff_id"]);
      totalPayment[1] = SqlDml.Literal("STAFF_1");
      totalPayment[2] = SqlDml.Literal("STAFF_2");
      totalPayment.Else = SqlDml.Literal("STAFF_OTHER");
      select.Columns.Add(totalPayment, "Staff");

      select.Columns.Add(SqlDml.Sum(payment["amount"]), "Total");
      select.GroupBy.AddRange(payment["staff_id"]);

      Assert.That(CompareExecuteDataReader(nativeSql, select), Is.True);
    }

    [Test]
    public void Test013()
    {
      string nativeSql = @"SELECT 
                                  r.inventory_id,
                                  r.return_date, r.rental_date
                                FROM
                                  rental r
                                WHERE
                                  r.return_date IS NOT NULL
                                ORDER BY
                                  r.inventory_id";

      SqlTableRef rental = SqlDml.TableRef(schema.Tables["rental"], "r");
      SqlSelect select = SqlDml.Select(rental);
      select.Columns.AddRange(rental["inventory_id"], rental["return_date"], rental["rental_date"]);

      select.Where = SqlDml.IsNotNull(rental["return_date"]);
      select.OrderBy.Add(rental["inventory_id"]);

      Assert.That(CompareExecuteDataReader(nativeSql, select), Is.True);
    }

    [Test]
    public void Test014()
    {
      string nativeSql = @"SELECT 
                                  r.inventory_id,
                                  r.return_date, r.rental_date,
                                  DATEDIFF(r.return_date, r.rental_date) Days
                                FROM
                                  rental r
                                WHERE
                                  r.return_date IS NOT NULL
                                ORDER BY
                                  r.inventory_id";

      SqlTableRef rental = SqlDml.TableRef(schema.Tables["rental"], "r");
      SqlSelect select = SqlDml.Select(rental);
      select.Columns.AddRange(rental["inventory_id"], rental["return_date"], rental["rental_date"]);
      select.Columns.Add(
                        SqlDml.FunctionCall("DATEDIFF", rental["return_date"], rental["rental_date"]),
                        "Days"
                        );
      select.Where = SqlDml.IsNotNull(rental["return_date"]);
      select.OrderBy.Add(rental["inventory_id"]);

      Assert.That(CompareExecuteDataReader(nativeSql, select), Is.True);
    }

    [Test]
    public void Test015()
    {
      string nativeSql = @"SELECT  
                                  r.rental_id,
                                  DATEDIFF(CURDATE(), r.rental_date) TimeToToday
                                FROM 
                                  rental r
                                WHERE
                                  r.return_date IS NOT NULL";

      SqlTableRef rental = SqlDml.TableRef(schema.Tables["rental"], "r");
      SqlSelect select = SqlDml.Select(rental);
      select.Columns.AddRange(rental["rental_id"]);
      select.Columns.Add(
                        SqlDml.FunctionCall("DATEDIFF", SqlDml.CurrentDate(), rental["rental_date"]),
                        "TimeToToday"
                        );
      select.Where = SqlDml.IsNotNull(rental["return_date"]);

      Assert.That(CompareExecuteDataReader(nativeSql, select), Is.True);
    }

    [Test]
    public void Test016()
    {
      string nativeSql = "SELECT SUM(p.amount) AS sum FROM payment p";

      SqlTableRef payment = SqlDml.TableRef(schema.Tables["payment"], "p");

      SqlSelect select = SqlDml.Select(payment);
      select.Columns.Add(SqlDml.Sum(payment["amount"]), "sum");

      Assert.That(CompareExecuteDataReader(nativeSql, select), Is.True);
    }

    [Test]
    public void Test017()
    {
      string nativeSql = "SELECT c.customer_id, CONCAT(c.first_name, CONCAT(', ', c.last_name)) as FullName FROM customer c";

      SqlTableRef customer = SqlDml.TableRef(schema.Tables["customer"], "c");

      SqlSelect select = SqlDml.Select(customer);
      select.Columns.Add(customer["customer_id"]);
      select.Columns.Add(SqlDml.Concat(customer["first_name"], SqlDml.Concat(SqlDml.Literal(", "), customer["last_name"])),
                         "FullName"
                         );
      Assert.That(CompareExecuteDataReader(nativeSql, select), Is.True);
    }

    [Test]
    public void Test018()
    {
      string nativeSql = @"SELECT 
                                  c.customer_id,
                                  c.first_name,
                                  c.last_name,
                                  SUM(p.amount) AS Total
                                FROM
                                  customer c
                                  INNER JOIN payment p ON (c.customer_id = p.customer_id)
                                GROUP BY
                                  c.customer_id,
                                  c.first_name,
                                  c.last_name
                                HAVING SUM(p.amount) > 140";

      SqlTableRef customer = SqlDml.TableRef(schema.Tables["customer"], "c");
      SqlTableRef payment = SqlDml.TableRef(schema.Tables["payment"], "p");

      SqlSelect select = SqlDml.Select(customer.InnerJoin(payment, customer["customer_id"]==payment["customer_id"]));

      select.Columns.Add(customer["customer_id"]);
      select.Columns.Add(customer["first_name"]);
      select.Columns.Add(customer["last_name"]);
      select.Columns.Add(SqlDml.Sum(payment["amount"]), "Total");

      select.GroupBy.Add(customer["customer_id"]);
      select.GroupBy.Add(customer["first_name"]);
      select.GroupBy.Add(customer["last_name"]);

      select.Having = SqlDml.Sum(payment["amount"])>140;

      Assert.That(CompareExecuteDataReader(nativeSql, select), Is.True);
    }

    [Test]
    public void Test019()
    {
      string nativeSql = @"SELECT 
                                    c.customer_id,
                                    c.first_name,
                                    c.last_name
                                FROM
                                    customer c
                                WHERE c.customer_id IN (SELECT r.customer_id FROM rental r WHERE r.inventory_id = 239)
                                GROUP BY c.customer_id,
                                    c.first_name,
                                    c.last_name";

      SqlTableRef customer = SqlDml.TableRef(schema.Tables["customer"], "c");
      SqlTableRef rental = SqlDml.TableRef(schema.Tables["rental"], "r");

      SqlSelect innerSelect = SqlDml.Select(rental);
      innerSelect.Columns.Add(rental["customer_id"]);
      innerSelect.Where = rental["inventory_id"]==239;

      SqlSelect select = SqlDml.Select(customer);

      select.Columns.Add(customer["customer_id"]);
      select.Columns.Add(customer["first_name"]);
      select.Columns.Add(customer["last_name"]);

      select.Where = SqlDml.In(customer["customer_id"], innerSelect);

      select.GroupBy.Add(customer["customer_id"]);
      select.GroupBy.Add(customer["first_name"]);
      select.GroupBy.Add(customer["last_name"]);

      Assert.That(CompareExecuteDataReader(nativeSql, select), Is.True);
    }

    [Test]
    public void Test020()
    {
      string nativeSql = @"SELECT 
                                  f.film_id,
                                  f.title,
                                  f.description,
                                  f.release_year,
                                  f.rental_rate
                                FROM
                                  film f
                                WHERE
                                  f.rental_duration BETWEEN 4 AND 5
                                ORDER BY f.film_id";

      SqlTableRef film = SqlDml.TableRef(schema.Tables["film"], "f");
      SqlSelect select = SqlDml.Select(film);
      select.Columns.AddRange(film["film_id"], film["title"], film["description"], film["release_year"], film["rental_rate"]);
      select.Where = SqlDml.Between(film["rental_duration"], 4, 5);
      select.OrderBy.Add(film["film_id"]);

      Assert.That(CompareExecuteDataReader(nativeSql, select), Is.True);
    }


    [Test]
    public void Test021()
    {
      string nativeSql = @"SELECT 
                                  f.film_id,
                                  f.title,
                                  f.description,
                                  f.release_year,
                                  f.rating
                                FROM
                                  film f
                                WHERE
                                  f.rating in ('PG', 'PG-13', 'R')
                                ORDER BY f.film_id";

      SqlTableRef film = SqlDml.TableRef(schema.Tables["film"], "f");
      SqlSelect select = SqlDml.Select(film);
      select.Columns.AddRange(film["film_id"], film["title"], film["description"], film["release_year"], film["rating"]);
      select.Where = SqlDml.In(film["rating"], SqlDml.Row("PG", "PG-13", "R"));
      select.OrderBy.Add(film["film_id"]);

      Assert.That(CompareExecuteDataReader(nativeSql, select), Is.True);
    }

    [Test]
    public void Test022()
    {
      string nativeSql = @"SELECT 
                                  f.film_id,
                                  f.title,
                                  f.description,
                                  f.release_year,
                                  f.rating
                                FROM
                                  film f
                                WHERE
                                  f.rating LIKE 'PG%'
                                ORDER BY f.film_id";

      SqlTableRef film = SqlDml.TableRef(schema.Tables["film"], "f");
      SqlSelect select = SqlDml.Select(film);
      select.Columns.AddRange(film["film_id"], film["title"], film["description"], film["release_year"], film["rating"]);
      select.Where = SqlDml.Like(film["rating"], "PG%");
      select.OrderBy.Add(film["film_id"]);

      Assert.That(CompareExecuteDataReader(nativeSql, select), Is.True);
    }

    [Test]
    public void Test023()
    {
      string nativeSql = @"SELECT 
                                  f.film_id,
                                  f.title,
                                  f.description,
                                  f.length
                                FROM
                                  film f
                                WHERE
                                  (f.rating = 'PG' OR 
                                  f.rating = 'PG-13') AND 
                                  f.length < 100
                                ORDER BY
                                  f.film_id";

      SqlTableRef film = SqlDml.TableRef(schema.Tables["film"], "f");
      SqlSelect select = SqlDml.Select(film);
      select.Columns.AddRange(film["film_id"], film["title"], film["description"], film["length"]);
      select.Where = (film["rating"]=="PG" || film["rating"]=="PG-13") && film["length"]<100;
      select.OrderBy.Add(film["film_id"]);

      Assert.That(CompareExecuteDataReader(nativeSql, select), Is.True);
    }

    [Test]
    public void Test024()
    {
      string nativeSql = @"SELECT YEAR(r.rental_date) as Year, COUNT(*) Rented
                                    FROM rental r
                                    GROUP BY YEAR(r.rental_date)";

      SqlTableRef rental = SqlDml.TableRef(schema.Tables["rental"], "r");

      SqlSelect select = SqlDml.Select(rental);
      select.Columns.Add(SqlDml.Extract(SqlDateTimePart.Year, rental["rental_date"]), "Year");
      select.Columns.Add(SqlDml.Count(), "Rented");

      select.GroupBy.Add(SqlDml.Extract(SqlDateTimePart.Year, rental["rental_date"]));

      Assert.That(CompareExecuteDataReader(nativeSql, select), Is.True);
    }

    [Test]
    public void Test025_1()
    {
      Require.ProviderVersionAtMost(StorageProviderVersion.MySql57);
      string nativeSql = @"SELECT last_name FROM customer
                                    ORDER BY last_name 
                                    COLLATE utf8_general_ci ASC";

      SqlTableRef customer = SqlDml.TableRef(schema.Tables["customer"], "c");
      SqlSelect select = SqlDml.Select(customer);
      select.Columns.Add(customer["last_name"]);
      var collation = schema.Collations["utf8_general_ci"] ?? schema.CreateCollation("utf8_general_ci");
      select.OrderBy.Add(SqlDml.Collate(customer["last_name"], collation));

      Assert.That(CompareExecuteDataReader(nativeSql, select), Is.True);
    }

    [Test]
    public void Test025_2()
    {
      Require.ProviderVersionAtLeast(StorageProviderVersion.MySql57);
      Require.ProviderVersionAtMost(StorageProviderVersion.MySql80);
      string nativeSql = @"SELECT last_name FROM customer
                                    ORDER BY last_name 
                                    COLLATE utf8mb4_general_ci ASC";

      SqlTableRef customer = SqlDml.TableRef(schema.Tables["customer"], "c");
      SqlSelect select = SqlDml.Select(customer);
      select.Columns.Add(customer["last_name"]);
      var collation = schema.Collations["utf8mb4_general_ci"] ?? schema.CreateCollation("utf8mb4_general_ci");
      select.OrderBy.Add(SqlDml.Collate(customer["last_name"], collation));

      Assert.That(CompareExecuteDataReader(nativeSql, select), Is.True);
    }

    [Test]
    public void Test025_3()
    {
      Require.ProviderVersionAtLeast(StorageProviderVersion.MySql80);
      string nativeSql = @"SELECT last_name FROM customer
                                    ORDER BY last_name 
                                    COLLATE utf8mb4_unicode_ci ASC";

      SqlTableRef customer = SqlDml.TableRef(schema.Tables["customer"], "c");
      SqlSelect select = SqlDml.Select(customer);
      select.Columns.Add(customer["last_name"]);
      var collation = schema.Collations["utf8mb4_unicode_ci"] ?? schema.CreateCollation("utf8mb4_unicode_ci");
      select.OrderBy.Add(SqlDml.Collate(customer["last_name"], collation));

      Assert.That(CompareExecuteDataReader(nativeSql, select), Is.True);
    }

    [Test]
    public void Test026()
    {
      string nativeSql = @"SELECT 
                                  p.customer_id,
                                  p.amount
                                FROM
                                  payment p
                                WHERE
                                  p.amount = (SELECT MAX(amount) AS LowestPayment FROM payment)";

      SqlTableRef payment1 = SqlDml.TableRef(schema.Tables["payment"], "p1");
      SqlTableRef payment2 = SqlDml.TableRef(schema.Tables["payment"], "p2");

      SqlSelect innerSelect = SqlDml.Select(payment2);
      innerSelect.Columns.Add(SqlDml.Max(payment2["amount"]));

      SqlSelect select = SqlDml.Select(payment1);

      select.Columns.Add(payment1["customer_id"]);
      select.Columns.Add(payment1["amount"]);

      select.Where = SqlDml.Equals(payment1["amount"], innerSelect);

      Assert.That(CompareExecuteDataReader(nativeSql, select), Is.True);
    }

    [Test]
    public void Test027()
    {
      string nativeSql = @"SELECT 
                                  c.customer_id,
                                  c.first_name
                                FROM
                                  customer c
                                WHERE EXISTS
                                    (SELECT * FROM payment p WHERE p.amount > 11.00 AND p.customer_id = c.customer_id )";

      SqlTableRef customer = SqlDml.TableRef(schema.Tables["customer"], "c");
      SqlTableRef payment = SqlDml.TableRef(schema.Tables["payment"], "p");

      SqlSelect innerSelect = SqlDml.Select(payment);
      SqlSelect select = SqlDml.Select(customer);

      innerSelect.Columns.Add(SqlDml.Asterisk);
      innerSelect.Where = payment["amount"]>11.00 && payment["customer_id"]==customer["customer_id"];

      select.Columns.Add(customer["customer_id"]);
      select.Columns.Add(customer["first_name"]);
      select.Where = SqlDml.Exists(innerSelect);

      Assert.That(CompareExecuteDataReader(nativeSql, select), Is.True);
    }

    [Test]
    public void Test028()
    {
      string nativeSql = @"select * FROM customer c limit 0, 10";

      SqlTableRef customer = SqlDml.TableRef(schema.Tables["customer"]);
      SqlSelect select = SqlDml.Select(customer);
      select.Limit = 10;
      select.Offset = 0;
      select.Columns.Add(SqlDml.Asterisk);

      Assert.That(CompareExecuteDataReader(nativeSql, select), Is.True);
    }

    [Test]
    public void Test029()
    {
      string nativeSql = "UPDATE film "
        + "SET rental_rate = rental_rate * 1.1 "
          + "WHERE film_id = 1;";

      SqlTableRef film = SqlDml.TableRef(schema.Tables["film"], "f");
      SqlUpdate update = SqlDml.Update(film);
      update.Values[film["rental_rate"]] = film["rental_rate"] * 1.1;
      update.Where = film["film_id"]==1;

      Assert.That(CompareExecuteNonQuery(nativeSql, update), Is.True);
    }

    [Test]
    public void Test030()
    {
      string nativeSql = @"SELECT  
                                  r.rental_id,
                                  DATEDIFF(CURDATE(), r.rental_date) TimeToToday
                                FROM 
                                  rental r
                                WHERE
                                  r.return_date IS NOT NULL";

      SqlTableRef rental = SqlDml.TableRef(schema.Tables["rental"], "r");
      SqlSelect select = SqlDml.Select(rental);
      select.Columns.AddRange(rental["rental_id"]);
      select.Columns.Add(
                        SqlDml.FunctionCall("DATEDIFF", SqlDml.CurrentDate(), rental["rental_date"]),
                        "TimeToToday"
                        );
      select.Where = SqlDml.IsNotNull(rental["return_date"]);

      Assert.That(CompareExecuteDataReader(nativeSql, select), Is.True);
    }

    [Test]
    public void Test150()
    {
      SqlCreateTable create = SqlDdl.Create(schema.Tables["customer"]);
      Console.Write(Compile(create));
    }

    [Test]
    public void Test151()
    {
      SqlDropTable drop = SqlDdl.Drop(schema.Tables["customer"]);
      Console.Write(Compile(drop));
    }

    [Test]
    public void Test152()
    {
      SqlDropSchema drop = SqlDdl.Drop(schema);
      Console.Write(Compile(drop));
    }

    [Test]
    public void Test153()
    {
      SqlCreateView create = SqlDdl.Create(schema.Views["customer_list"]);
      Console.Write(Compile(create));
    }

    [Test]
    public void Test154()
    {
      SqlCreateSchema create = SqlDdl.Create(schema);
      Console.Write(Compile(create));
    }

    [Test]
    public void Test155()
    {
      SqlAlterTable alter =
        SqlDdl.Alter(
          schema.Tables["customer"],
          SqlDdl.AddColumn(schema.Tables["customer"].TableColumns["first_name"]));

      Console.Write(Compile(alter));
    }

    [Test]
    public void Test156()
    {
      SqlAlterTable alter =
        SqlDdl.Alter(
          schema.Tables["customer"],
          SqlDdl.DropColumn(schema.Tables["customer"].TableColumns["first_name"]));

      Console.Write(Compile(alter));
    }

    [Test]
    public void Test157()
    {
      var renameColumn = SqlDdl.Rename(schema.Tables["customer"].TableColumns["first_name"], "FirstName");

      Console.Write(Compile(renameColumn));
    }

    [Test]
    public void Test158()
    {
      var t = schema.Tables["customer"];
      Xtensive.Sql.Model.UniqueConstraint uc = t.CreateUniqueConstraint("newUniqueConstraint", t.TableColumns["email"]);
      SqlAlterTable stmt = SqlDdl.Alter(t, SqlDdl.AddConstraint(uc));

      Console.Write(Compile(stmt));
    }

    [Test]
    [Ignore("Works")]
    public void Test159()
    {
      var t = Catalog.Schemas["Sakila"].Tables["customer"];
      Xtensive.Sql.Model.UniqueConstraint uc = t.CreateUniqueConstraint("newUniqueConstraint", t.TableColumns["email"]);
      SqlAlterTable stmt = SqlDdl.Alter(t, SqlDdl.DropConstraint(uc));

      Console.Write(Compile(stmt));
    }

    [Test]
    public void Test160()
    {
      var t = schema.Tables["customer"];
      Index index = t.CreateIndex("MegaIndex195");
      index.CreateIndexColumn(t.TableColumns[0]);
      SqlCreateIndex create = SqlDdl.Create(index);

      Console.Write(Compile(create));
    }

    [Test]
    public void Test161()
    {
      var t = schema.Tables["customer"];
      Index index = t.CreateIndex("MegaIndex196");
      index.CreateIndexColumn(t.TableColumns[0]);
      SqlDropIndex drop = SqlDdl.Drop(index);

      Console.Write(Compile(drop));
    }


    [Test]
    public void Test200()
    {
      string nativeSql =
        @"SELECT 
                  c.customer_id,
                  c.store_id,
                  c.first_name,
                  c.last_name,
                  c.email
                FROM 
                  customer c
                USE INDEX(idx_last_name)
                WHERE c.last_name > 'JOHNSON'";

      SqlTableRef c = SqlDml.TableRef(schema.Tables["customer"]);
      SqlSelect select = SqlDml.Select(c);
      select.Columns.AddRange(c["customer_id"], c["store_id"], c["first_name"], c["last_name"], c["email"]);
      select.Where = c["last_name"]>"JOHNSON";

      select.Hints.Add(SqlDml.NativeHint("idx_last_name"));

      Assert.That(CompareExecuteDataReader(nativeSql, select), Is.True);
    }

    [Test]
    public void Test201()
    {
      string nativeSql = "SELECT a.f FROM ((SELECT 1 as f UNION SELECT 2) EXCEPT (SELECT 3 UNION SELECT 4)) a";

      SqlSelect s1 = SqlDml.Select();
      SqlSelect s2 = SqlDml.Select();
      SqlSelect s3 = SqlDml.Select();
      SqlSelect s4 = SqlDml.Select();
      SqlSelect select;
      s1.Columns.Add(1, "f");
      s2.Columns.Add(2);
      s3.Columns.Add(3);
      s4.Columns.Add(4);
      SqlQueryRef qr = SqlDml.QueryRef(s1.Union(s2).Except(s3.Union(s4)), "a");
      select = SqlDml.Select(qr);
      select.Columns.Add(qr["f"]);

      Assert.Throws<NotSupportedException>(() => Assert.That(CompareExecuteNonQuery(nativeSql, select), Is.True));
    }

    [Test]
    [Ignore("ALTER Sequences are not supported")]
    public void Test177()
    {
      Sequence s = schema.CreateSequence("Generator177");
      SqlDropSequence drop = SqlDdl.Drop(s);

      Console.Write(Compile(drop));
    }

    [Test]
    public void Test165()
    {
      var t = schema.Tables["table1"];
      var uc = t.CreatePrimaryKey(string.Empty, t.TableColumns["field1"]);
      SqlAlterTable stmt = SqlDdl.Alter(t, SqlDdl.AddConstraint(uc));

      Console.Write(Compile(stmt));
    }
  }
}
