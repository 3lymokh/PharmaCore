:ON ERROR EXIT
USE PharmaCoreLab;
GO
SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF OBJECT_ID(N'dbo.AppUsers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AppUsers (
        Username nvarchar(100) COLLATE Latin1_General_100_BIN2 NOT NULL PRIMARY KEY,
        PasswordSalt binary(16) NOT NULL,
        PasswordHash binary(32) NOT NULL
    );
    -- The existing demo login uses PBKDF2-HMAC-SHA256 with 600000 iterations.
    INSERT dbo.AppUsers (Username, PasswordSalt, PasswordHash)
    VALUES (N'admin', 0x34143af65ef87cd580f195238065c106, 0x1b8fef896d662b53424a6b4990390f71488a1635d0497a149c66368473d2edd8);
END;
COMMIT TRANSACTION;
GO
