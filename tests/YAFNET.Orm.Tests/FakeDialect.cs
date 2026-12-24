// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

using System;
using System.Globalization;

namespace YAF.Orm.Tests;

/// <summary>
/// A dialect without a driver. It only has what every dialect needs, the rest is the code of the base class.
/// </summary>
internal sealed class FakeDialect() : Dialect(new DialectOptions { Naming = new TestNaming(null) })
{
    public override DatabaseKind Kind => DatabaseKind.Sqlite;

    public override string ServerName => "Fake";

    public override int MaxParameters => 100;

    public override string UtcNow => "NOW()";

    protected override SqlTextSyntax TextSyntax => SqlTextSyntax.Standard;

    protected override SqlFragment ReturnIdentity(SqlFragment insert, string column)
    {
        return insert;
    }

    protected override SqlFragment WidenInteger(SqlFragment value, bool toDecimal)
    {
        return value;
    }

    protected override string FormatDateDiff(bool inDays, string from, string to)
    {
        return $"{to} - {from}";
    }

    protected override string FormatDate(DateTime value)
    {
        return "'" + value.ToString("O", CultureInfo.InvariantCulture) + "'";
    }

    protected override string FormatGuid(Guid value)
    {
        return $"'{value:D}'";
    }
}
