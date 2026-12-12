/* =====================================================================
   Manually link two users as partners  (INTERIM, until phase 2)
   ---------------------------------------------------------------------
   Phase 1 removed the "pick a user" dropdown (it exposed every user).
   Phase 2 replaces it with invite codes. Until then, link a couple here.

   1. Set the two email addresses below. Each person needs a Users row:
      either an existing (pre-Entra) account, or one created by signing in
      once. Works before or after their first Entra sign-in: the relink
      on first sign-in rewrites links too.
   2. Run against the app database:
        sqlcmd -S localhost -E -C -d Smooches -i manual-link-partners.sql
   3. Both people refresh the app. They now see each other's services.

   Refuses (and changes nothing) if either email matches 0 or 2+ users, or
   if either person already has a link. Unlink in the app, or:
     DELETE FROM dbo.UserJoins WHERE UserJoinsKey = '<key>';
   ===================================================================== */

DECLARE @EmailA NVARCHAR(320) = N'partner-one@example.com';
DECLARE @EmailB NVARCHAR(320) = N'partner-two@example.com';

SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRANSACTION;

DECLARE @UidA NVARCHAR(64), @UidB NVARCHAR(64), @CountA INT, @CountB INT;

SELECT @CountA = COUNT(*), @UidA = MAX(Uid) FROM dbo.Users WHERE LOWER(Email) = LOWER(@EmailA);
SELECT @CountB = COUNT(*), @UidB = MAX(Uid) FROM dbo.Users WHERE LOWER(Email) = LOWER(@EmailB);

IF @CountA <> 1 OR @CountB <> 1
BEGIN
    ROLLBACK;
    RAISERROR('Each email must match exactly one user (found %d and %d). Have them sign in once, or fix duplicates.', 16, 1, @CountA, @CountB);
    RETURN;
END;

IF @UidA = @UidB
BEGIN
    ROLLBACK;
    RAISERROR('Both emails are the same user.', 16, 1);
    RETURN;
END;

IF EXISTS (SELECT 1 FROM dbo.UserJoins
           WHERE User1FBKey IN (@UidA, @UidB) OR User2FBKey IN (@UidA, @UidB))
BEGIN
    ROLLBACK;
    RAISERROR('One of them already has a partner link (pending or confirmed). Remove it first.', 16, 1);
    RETURN;
END;

INSERT dbo.UserJoins (UserJoinsKey, User1FBKey, User2FBKey, Confirm)
VALUES (LOWER(LEFT(REPLACE(CONVERT(NVARCHAR(36), NEWID()), '-', ''), 24)), @UidA, @UidB, 1);

COMMIT;

SELECT j.UserJoinsKey, a.Name AS PartnerA, b.Name AS PartnerB, j.Confirm
FROM dbo.UserJoins j
JOIN dbo.Users a ON a.Uid = j.User1FBKey
JOIN dbo.Users b ON b.Uid = j.User2FBKey
WHERE j.User1FBKey = @UidA AND j.User2FBKey = @UidB;
