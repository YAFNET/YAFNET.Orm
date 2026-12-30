// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using YAF.Orm.Attributes;

namespace YAF.Orm.Tests;

/// <summary>
/// What a dialect of an application gets for its bulk copy. No database is needed.
/// </summary>
[TestFixture]
public class BulkCopyRowsTests
{
    private FakeConnection connection = null!;

    [SetUp]
    public void Open()
    {
        this.connection = new FakeConnection();
    }

    [TearDown]
    public void Close()
    {
        this.connection.Dispose();
    }

    [Test]
    public void The_Columns()
    {
        this.Copy([new Line { Number = 1, Name = "a" }, new Line { Number = 2 }], rows =>
        {
            Assert.That(rows.Read(), Is.True);

            Assert.Multiple(() =>
            {
                Assert.That((rows.FieldCount, rows.Depth, rows.HasRows, rows.RecordsAffected, rows.IsClosed), Is.EqualTo((2, 0, true, -1, false)));
                Assert.That((rows.GetName(0), rows.GetName(1)), Is.EqualTo(("Number", "Name")));
                Assert.That((rows.GetOrdinal("Number"), rows.GetOrdinal("Name")), Is.EqualTo((0, 1)));
                Assert.That(() => rows.GetOrdinal("Other"), Throws.ArgumentException.With.Message.Contains("Other"));
                Assert.That((rows[0], rows["Name"]), Is.EqualTo(((object)1, (object)"a")));
                Assert.That((rows.GetFieldType(0), rows.GetFieldType(1)), Is.EqualTo((typeof(int), typeof(string))));
                Assert.That(rows.GetDataTypeName(1), Is.EqualTo("String"));
            });

            Assert.That(rows.Read(), Is.True);

            Assert.Multiple(() =>
            {
                Assert.That(rows.IsDBNull(1), Is.True);
                Assert.That(rows["Name"], Is.EqualTo(DBNull.Value));
                Assert.That(rows.GetFieldType(1), Is.EqualTo(typeof(object)));
            });

            Assert.That(rows.Read(), Is.False);
            Assert.That(rows.NextResult(), Is.False);
            Assert.That(rows.Count, Is.EqualTo(2));
            rows.Close();
            Assert.That(rows.IsClosed, Is.True);
        });
    }

    [Test]
    public void The_Values_With_Their_Types()
    {
        var date = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        var key = Guid.NewGuid();
        (object Value, Func<BulkCopyRows, object> Read)[] types =
        [
            (true, rows => rows.GetBoolean(0)),
            ((byte)200, rows => rows.GetByte(0)),
            ('c', rows => rows.GetChar(0)),
            (date, rows => rows.GetDateTime(0)),
            (1.5m, rows => rows.GetDecimal(0)),
            (2.5, rows => rows.GetDouble(0)),
            (3.5f, rows => rows.GetFloat(0)),
            (key, rows => rows.GetGuid(0)),
            ((short)-4, rows => rows.GetInt16(0)),
            (-5, rows => rows.GetInt32(0)),
            (long.MaxValue, rows => rows.GetInt64(0)),
            ("text", rows => rows.GetString(0))
        ];

        this.Copy(Enumerable.Range(0, types.Length).Select(i => new Line { Number = i }), rows =>
        {
            rows.Convert = (_, number) => types[(int)number].Value;

            foreach (var (value, read) in types)
            {
                Assert.That(rows.Read(), Is.True);
                Assert.That(read(rows), Is.EqualTo(value).And.TypeOf(value.GetType()));
            }
        });
    }

    [Test]
    public void Parts_Of_A_Value()
    {
        object[] values = [new byte[] { 1, 2, 3, 4, 5 }, "abcde"];

        this.Copy([new Line { Number = 0 }, new Line { Number = 1 }], rows =>
        {
            rows.Convert = (_, number) => values[(int)number];
            var bytes = new byte[4];
            var chars = new char[4];

            rows.Read();
            Assert.That(rows.GetBytes(0, 0, null, 0, 0), Is.EqualTo(5), "the length");
            Assert.That(rows.GetBytes(0, 1, bytes, 1, 2), Is.EqualTo(2));
            Assert.That(bytes, Is.EqualTo(new byte[] { 0, 2, 3, 0 }));
            Assert.That(rows.GetBytes(0, 4, bytes, 0, 4), Is.EqualTo(1), "the rest");
            Assert.That(rows.GetBytes(0, 5, bytes, 0, 4), Is.Zero);

            rows.Read();
            Assert.That(rows.GetChars(0, 0, null, 0, 0), Is.EqualTo(5), "the length");
            Assert.That(rows.GetChars(0, 3, chars, 0, 4), Is.EqualTo(2));
            Assert.That(chars, Is.EqualTo(new[] { 'd', 'e', '\0', '\0' }));
        });
    }

    [Test]
    public void The_Rows_In_A_Loop()
    {
        this.Copy([new Line { Number = 1 }, new Line { Number = 2 }], rows =>
            Assert.That(rows.Cast<DbDataRecord>().Select(row => row["Number"]), Is.EqualTo(new object[] { 1, 2 })));
    }

    /// <summary>
    /// MySqlConnector can't end a copy because of an error, so the rows end and the error is thrown afterwards.
    /// </summary>
    [Test]
    public void The_Rows_End_After_An_Error()
    {
        this.Copy([new Line { Number = 1 }, null!, new Line { Number = 3 }], rows =>
        {
            rows.EndsAfterError = true;

            Assert.That(rows.Read(), Is.True);
            Assert.That(rows.Read(), Is.False);
            Assert.That(rows.Read(), Is.False, "the row after the error is not read");
            Assert.That(rows.ThrowError, Throws.InstanceOf<ArgumentException>());
        });
    }

    [Test]
    public void A_Dialect_With_A_Text_Needs_A_Bulk_Copy()
    {
        using var db = new Database(new IncompleteDialect(), string.Empty).Wrap(this.connection);

        Assert.That(() => db.BulkCopy([new Line()]), Throws.TypeOf<NotSupportedException>().With.Message.EqualTo("Fake has no bulk copy."));
    }

    [Test]
    public void A_Dialect_With_A_Limit_For_Lists_Needs_A_Query()
    {
        var dialect = new IncompleteDialect();

        Assert.That(
            () => dialect.From<User>().Where(x => Sql.In(x.ID, 1, 2)).ToSql(),
            Throws.TypeOf<NotSupportedException>().With.Message.EqualTo("Fake has no query for a list of numbers."));
        Assert.That(dialect.From<User>().Where(x => Sql.In(1, x.ID, x.BoardID)).ToSql().Parameters, Has.Count.EqualTo(1), "columns are no numbers");
    }

    /// <summary>
    /// Runs a bulk copy whose driver is the action.
    /// </summary>
    private void Copy(IEnumerable<Line> lines, Action<BulkCopyRows> read)
    {
        var dialect = new CopyDialect(read);
        using var db = new Database(dialect, string.Empty).Wrap(this.connection);
        db.BulkCopy(lines);

        Assert.That(dialect.IsCalled, Is.True);
    }

    private sealed class Line
    {
        [PrimaryKey]
        public int Number { get; set; }

        public string? Name { get; set; }
    }

    private sealed class CopyDialect(Action<BulkCopyRows> read) : FakeDialect
    {
        public bool IsCalled { get; private set; }

        protected override string GetBulkCopyText(BulkCopyRows rows)
        {
            return "COPY";
        }

        protected override ValueTask BulkCopyAsync(DbCommand command, BulkCopyRows rows, bool isAsync, CancellationToken token)
        {
            read(rows);
            this.IsCalled = true;

            return default;
        }
    }

    /// <summary>
    /// Says that it has a bulk copy and a query for numbers, but the methods are those of the base class.
    /// </summary>
    private sealed class IncompleteDialect : FakeDialect
    {
        protected override int MinNumberQueryLength => 2;

        protected override string GetBulkCopyText(BulkCopyRows rows)
        {
            return "COPY";
        }
    }

#if NET481

    /// <summary>
    /// The COPY runs in another thread, which is not started any more. The connection is not even opened, so no server is needed.
    /// </summary>
    [Test]
    public void A_Cancelled_Copy_To_PostgreSQL_Does_Not_Start()
    {
        var run = typeof(PostgreSQL.PostgreSqlDialect).Assembly.GetType("YAF.Orm.PostgreSQL.PostgreSqlBulkCopy", true)!.GetMethod("RunAsync")!;
        using var command = new Npgsql.NpgsqlCommand();

        Assert.That(
            async () => await (ValueTask)run.Invoke(null, [command, null, Array.Empty<string>(), true, new CancellationToken(true)])!,
            Throws.InstanceOf<OperationCanceledException>());
    }

#endif
}
