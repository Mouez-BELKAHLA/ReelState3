SET NOCOUNT ON;
DECLARE @user nvarchar(450) = (SELECT TOP 1 Id FROM AspNetUsers);
IF @user IS NULL
BEGIN
    RAISERROR('No user found. Register one user first (http://localhost:8080/swagger), then run this again.', 16, 1);
    RETURN;
END

-- idempotent: remove previous seed rows
DELETE FROM PropertyPhotos WHERE PropertyId IN (SELECT Id FROM Properties WHERE Title LIKE 'SEED %');
DELETE FROM Properties WHERE Title LIKE 'SEED %';

DECLARE @n int = 5000;
;WITH nums AS (
    SELECT TOP (@n) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS i
    FROM sys.all_objects a CROSS JOIN sys.all_objects b
)
INSERT INTO Properties (Id, Title, Caption, Rooms, PropertyType, Space, Address, City, Latitude, Longitude,
                        VideoUrl, UserId, CreatedAt, Views, Status, RejectionReason, PropertyPreferences, PropertyFeatures,
                        UploadToYouTube, UploadToTikTok, UploadToInstagram, UploadToFacebook)
SELECT CAST(NEWID() AS nvarchar(450)),
       CONCAT('SEED ', CHOOSE(i % 4 + 1, 'Apartment', 'Villa', 'House', 'Studio'), ' ', i),
       CONCAT('Seeded listing number ', i),
       i % 6 + 1,
       CHOOSE(i % 4 + 1, 'Apartment', 'Villa', 'House', 'Studio'),
       30 + i % 200,
       CONCAT(i, ' Test Street'),
       CHOOSE(i % 6 + 1, 'Tunis', 'Sousse', 'Monastir', 'Sfax', 'Nabeul', 'Bizerte'),
       36.0 + (i % 100) / 100.0,
       10.0 + (i % 100) / 100.0,
       'https://example.invalid/seed.mp4',
       @user,
       DATEADD(minute, -i, SYSUTCDATETIME()),
       i % 500,
       1,
       NULL,
       CHOOSE(i % 3 + 1, '["Quiet"]', '["Near Beach"]', '["Family Friendly"]'),
       CHOOSE(i % 4 + 1, '["Garden","Pool"]', '["Parking"]', '["Garden"]', '["Elevator","Balcony"]'),
       0, 0, 0, 0
FROM nums;

INSERT INTO PropertyPhotos (Id, PropertyId, PhotoUrl, CreatedAt)
SELECT CAST(NEWID() AS nvarchar(450)), p.Id, CONCAT('https://example.invalid/seed-', v.n, '.jpg'), SYSUTCDATETIME()
FROM Properties p CROSS JOIN (VALUES (1), (2)) AS v(n)
WHERE p.Title LIKE 'SEED %';

SELECT COUNT(*) AS seeded_properties FROM Properties WHERE Title LIKE 'SEED %';
GO