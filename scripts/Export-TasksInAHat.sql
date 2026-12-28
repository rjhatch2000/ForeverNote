/*
    Exports the projects, tasks, hats and history of Tasks in a Hat, for the import of ForeverNote.
    It only reads. Needs SQL Server 2016 or newer.

    In SQL Server Management Studio:
    1. Open this file, connect to the server, and choose the database of Tasks in a Hat in the list at the top.
    2. Execute it, with the results in a grid (Ctrl+D before executing).
    3. Right-click the results, choose Save Results As, and save it as a CSV file.
    4. In ForeverNote, open Projects, then Import, and choose that file.

    Every row is one line of JSON. The last one tells how many there are, so ForeverNote notices when some are missing.
*/
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;

-- Only needed when the database has projects of more than one user
DECLARE @Username NVARCHAR(400) = NULL;

IF OBJECT_ID(N'dbo.TaskItem') IS NULL OR OBJECT_ID(N'dbo.Project') IS NULL
BEGIN
    RAISERROR(N'This is not the database of Tasks in a Hat. Choose it in the list at the top.', 16, 1);
    RETURN;
END;

DECLARE @UserId UNIQUEIDENTIFIER, @UserCount INT, @Usernames NVARCHAR(1000);

SELECT  @UserId = CAST(MIN(CAST(u.Id AS BINARY(16))) AS UNIQUEIDENTIFIER), @UserCount = COUNT(*)
FROM    dbo.[User] u
WHERE   (@Username IS NULL OR u.Username = @Username)
  AND   EXISTS (SELECT 1 FROM dbo.Project p WHERE p.UserId = u.Id);

IF @UserCount <> 1
BEGIN
    SET @Usernames = STUFF((
        SELECT  N', ' + ISNULL(u.Username, N'?')
        FROM    dbo.[User] u
        WHERE   EXISTS (SELECT 1 FROM dbo.Project p WHERE p.UserId = u.Id)
        FOR XML PATH(N''), TYPE).value(N'.', N'NVARCHAR(1000)'), 1, 2, N'');
    RAISERROR(N'Set @Username, near the top, to one of the users with projects: %s', 16, 1, @Usernames);
    RETURN;
END;

DECLARE @Lines TABLE (Id INT IDENTITY PRIMARY KEY, Line NVARCHAR(MAX) NOT NULL);

-- All columns, whatever this version of the database has
INSERT INTO @Lines (Line)
SELECT  N'{"table":"Project","row":' + (SELECT t.* FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES) + N'}'
FROM    dbo.Project t
WHERE   t.UserId = @UserId;

INSERT INTO @Lines (Line)
SELECT  N'{"table":"TaskItem","row":' + (SELECT t.* FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES) + N'}'
FROM    dbo.TaskItem t
WHERE   t.UserId = @UserId;

INSERT INTO @Lines (Line)
SELECT  N'{"table":"Priority","row":' + (SELECT t.* FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES) + N'}'
FROM    dbo.Priority t
WHERE   t.UserId IS NULL OR t.UserId = @UserId;

INSERT INTO @Lines (Line)
SELECT  N'{"table":"Effort","row":' + (SELECT t.* FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES) + N'}'
FROM    dbo.Effort t
WHERE   t.UserId IS NULL OR t.UserId = @UserId;

IF OBJECT_ID(N'dbo.RecurringTaskHistory') IS NOT NULL
    INSERT INTO @Lines (Line)
    SELECT  N'{"table":"RecurringTaskHistory","row":' + (SELECT t.* FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES) + N'}'
    FROM    dbo.RecurringTaskHistory t
    WHERE   t.UserId = @UserId;

IF OBJECT_ID(N'dbo.DailyTask') IS NOT NULL AND OBJECT_ID(N'dbo.DateFact') IS NOT NULL
    INSERT INTO @Lines (Line)
    SELECT  N'{"table":"DailyTask","row":' + (SELECT t.*, d.DateValue FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES) + N'}'
    FROM    dbo.DailyTask t INNER JOIN dbo.DateFact d ON d.Id = t.DateFactId
    WHERE   t.UserId = @UserId AND t.IsCompleted = 1;

IF OBJECT_ID(N'dbo.Hat') IS NOT NULL
    INSERT INTO @Lines (Line)
    SELECT  N'{"table":"Hat","row":' + (SELECT t.* FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES) + N'}'
    FROM    dbo.Hat t
    WHERE   t.UserId = @UserId;

IF OBJECT_ID(N'dbo.Hat') IS NOT NULL AND OBJECT_ID(N'dbo.HatEffort') IS NOT NULL
    INSERT INTO @Lines (Line)
    SELECT  N'{"table":"HatEffort","row":' + (SELECT t.* FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES) + N'}'
    FROM    dbo.HatEffort t INNER JOIN dbo.Hat h ON h.Id = t.HatId
    WHERE   h.UserId = @UserId;

IF OBJECT_ID(N'dbo.Hat') IS NOT NULL AND OBJECT_ID(N'dbo.HatPriority') IS NOT NULL
    INSERT INTO @Lines (Line)
    SELECT  N'{"table":"HatPriority","row":' + (SELECT t.* FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES) + N'}'
    FROM    dbo.HatPriority t INNER JOIN dbo.Hat h ON h.Id = t.HatId
    WHERE   h.UserId = @UserId;

IF OBJECT_ID(N'dbo.Hat') IS NOT NULL AND OBJECT_ID(N'dbo.HatProject') IS NOT NULL
    INSERT INTO @Lines (Line)
    SELECT  N'{"table":"HatProject","row":' + (SELECT t.* FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES) + N'}'
    FROM    dbo.HatProject t INNER JOIN dbo.Hat h ON h.Id = t.HatId
    WHERE   h.UserId = @UserId;

INSERT INTO @Lines (Line)
SELECT  N'{"table":"End","row":{"Count":' + CAST(COUNT(*) AS NVARCHAR(20)) + N'}}'
FROM    @Lines;

SELECT Line FROM @Lines ORDER BY Id;
