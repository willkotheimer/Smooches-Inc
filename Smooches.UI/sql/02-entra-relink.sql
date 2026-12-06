/* =====================================================================
   02 — Entra sign-in: relink columns + lookup indexes (phase 1)
   Run AFTER 01-create-database.sql, against the same database:
     sqlcmd -S <server> -d Smooches -i 02-entra-relink.sql   (local: add -E -C)
   Safe to re-run: every change is guarded.
   ===================================================================== */

/* 1. Pre-flight: this must return ZERO rows before you cut over. -------------
      Duplicate emails would make relink-by-email ambiguous (the API then
      refuses to relink and creates a fresh account instead). Fix by hand. */
SELECT LOWER(Email) AS Email, COUNT(*) AS Accounts
FROM dbo.Users
WHERE Email IS NOT NULL
GROUP BY LOWER(Email)
HAVING COUNT(*) > 1;
GO

/* 2. Relink audit columns. ------------------------------------------------ */
IF COL_LENGTH('dbo.Users', 'LegacyFirebaseUid') IS NULL
    ALTER TABLE dbo.Users ADD LegacyFirebaseUid NVARCHAR(64) NULL;   -- old Firebase uid
IF COL_LENGTH('dbo.Users', 'RelinkedAt') IS NULL
    ALTER TABLE dbo.Users ADD RelinkedAt DATETIME2(3) NULL;          -- when it was relinked
GO

/* 3. Let a relink change Users.Uid. -------------------------------------------
      Services.Uid references Users.Uid. With the default NO ACTION, SQL Server
      refuses to change a user's uid while their services still point at it (and
      refuses to point services at an oid that isn't in Users yet), so a relink
      could never succeed. ON UPDATE CASCADE moves the services with the user. */
IF EXISTS (SELECT 1 FROM sys.foreign_keys
           WHERE name = 'FK_Services_Users' AND update_referential_action_desc <> 'CASCADE')
    ALTER TABLE dbo.Services DROP CONSTRAINT FK_Services_Users;
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Services_Users')
    ALTER TABLE dbo.Services WITH CHECK
        ADD CONSTRAINT FK_Services_Users FOREIGN KEY (Uid) REFERENCES dbo.Users (Uid) ON UPDATE CASCADE;
GO

/* 4. Lookups the API now does on every sign-in / relink. -------------------
      (Users.Uid is already unique via UQ_Users_Uid.) */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Users_Email' AND object_id = OBJECT_ID('dbo.Users'))
    CREATE INDEX IX_Users_Email ON dbo.Users(Email);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Todos_RequesterId' AND object_id = OBJECT_ID('dbo.Todos'))
    CREATE INDEX IX_Todos_RequesterId ON dbo.Todos(RequesterId);
GO
