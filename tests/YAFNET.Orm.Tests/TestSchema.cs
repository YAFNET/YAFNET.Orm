// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

namespace YAF.Orm.Tests;

/// <summary>
/// The tables of the models, with the column types of YAF.
/// </summary>
internal static class TestSchema
{
    public const string Sql = """
        CREATE TABLE "yaf_User" ("UserID" INTEGER PRIMARY KEY AUTOINCREMENT, "BoardID" INTEGER NOT NULL, "Name" NVARCHAR(255) NOT NULL,
          "Email" NVARCHAR(255), "Flags" INTEGER NOT NULL, "IsActive" INTEGER NOT NULL, "IsDirty" INTEGER, "Joined" VARCHAR(8000) NOT NULL,
          "LastVisit" VARCHAR(8000), "ProviderKey" CHAR(36) NOT NULL, "RankID" INTEGER, "Points" DECIMAL(18,2), "Rights" INTEGER NOT NULL,
          "Level" NVARCHAR(20));
        CREATE TABLE "yaf_Forum" ("ForumID" INTEGER PRIMARY KEY AUTOINCREMENT, "ParentID" INTEGER, "Name" NVARCHAR(50) NOT NULL);
        CREATE TABLE "yaf_Topic" ("TopicID" INTEGER PRIMARY KEY AUTOINCREMENT, "ForumID" INTEGER NOT NULL, "UserID" INTEGER NOT NULL,
          "PollID" INTEGER, "Topic" NVARCHAR(100), "Views" INTEGER NOT NULL, "Flags" INTEGER NOT NULL, "LastPosted" VARCHAR(8000));
        CREATE TABLE "yaf_Message" ("MessageID" INTEGER PRIMARY KEY AUTOINCREMENT, "TopicID" INTEGER NOT NULL, "UserID" INTEGER NOT NULL,
          "Text" NVARCHAR(1000000));
        CREATE TABLE "yaf_UserForum" ("UserID" INTEGER NOT NULL, "ForumID" INTEGER NOT NULL, "AccessMaskID" INTEGER NOT NULL,
          PRIMARY KEY ("UserID", "ForumID"));
        CREATE TABLE "yaf_Attachment" ("AttachmentID" INTEGER PRIMARY KEY AUTOINCREMENT, "FileData" BLOB, "FileKey" CHAR(36), "Size" DOUBLE,
          "Bytes" INTEGER, "Small" INTEGER, "Tiny" INTEGER, "Level" NVARCHAR(20), "Rights" INTEGER);
        CREATE TABLE "yaf_Duel" ("DuelID" INTEGER PRIMARY KEY AUTOINCREMENT, "UserID" INTEGER NOT NULL, "OpponentID" INTEGER);
        CREATE TABLE "yaf_Role" ("Id" CHAR(36) NOT NULL PRIMARY KEY, "Name" NVARCHAR(50));
        CREATE TABLE "UserRole" ("UserID" INTEGER NOT NULL, "RoleID" INTEGER NOT NULL, PRIMARY KEY ("UserID", "RoleID"));
        """;
}
