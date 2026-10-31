SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;

-- idempotent: remove previous seed likes and seed users
DELETE FROM Likes WHERE UserId LIKE 'seedlike-user-%';
DELETE FROM AspNetUsers WHERE Id LIKE 'seedlike-user-%';

INSERT INTO AspNetUsers (Id, FirstName, LastName, RefreshTokenExpiryTime, Provider, ProviderId, CreatedAt,
                         UserName, NormalizedUserName, Email, NormalizedEmail,
                         EmailConfirmed, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, AccessFailedCount)
SELECT CONCAT('seedlike-user-', v.n), 'Seed', CONCAT('Liker', v.n), SYSUTCDATETIME(), 'local',
       CONCAT('seedlike-user-', v.n), SYSUTCDATETIME(),
       CONCAT('seedliker', v.n), CONCAT('SEEDLIKER', v.n),
       CONCAT('seedliker', v.n, '@example.invalid'), CONCAT('SEEDLIKER', v.n, '@EXAMPLE.INVALID'),
       0, 0, 0, 0, 0
FROM (VALUES (1), (2), (3), (4), (5)) AS v(n);

;WITH sp AS (
    SELECT Id, ROW_NUMBER() OVER (ORDER BY Id) AS rn
    FROM Properties WHERE Title LIKE 'SEED %'
)
INSERT INTO Likes (Id, PropertyId, UserId, CreatedAt)
SELECT CAST(NEWID() AS nvarchar(450)), sp.Id, CONCAT('seedlike-user-', u.n), SYSUTCDATETIME()
FROM sp
JOIN (VALUES (1), (2), (3), (4), (5)) AS u(n) ON u.n <= sp.rn % 6;

SELECT COUNT(*) AS total_likes FROM Likes;
SELECT c AS likes_per_property, COUNT(*) AS properties
FROM (SELECT PropertyId, COUNT(*) AS c FROM Likes GROUP BY PropertyId) x
GROUP BY c ORDER BY c;
