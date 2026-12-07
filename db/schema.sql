IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204084151_InitialCreate'
)
BEGIN
    CREATE TABLE [Tenants] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(200) NOT NULL,
        [Slug] nvarchar(100) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Tenants] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204084151_InitialCreate'
)
BEGIN
    CREATE TABLE [ResourceTypes] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        CONSTRAINT [PK_ResourceTypes] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ResourceTypes_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204084151_InitialCreate'
)
BEGIN
    CREATE TABLE [Services] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [DurationMinutes] int NOT NULL,
        [SlotStepMinutes] int NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_Services] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Service_Duration] CHECK ([DurationMinutes] > 0),
        CONSTRAINT [CK_Service_Step] CHECK ([SlotStepMinutes] > 0),
        CONSTRAINT [FK_Services_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204084151_InitialCreate'
)
BEGIN
    CREATE TABLE [Resources] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [ResourceTypeId] int NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [Capacity] int NOT NULL,
        [BufferMinutes] int NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_Resources] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Resource_Buffer] CHECK ([BufferMinutes] >= 0),
        CONSTRAINT [CK_Resource_Capacity] CHECK ([Capacity] >= 1),
        CONSTRAINT [FK_Resources_ResourceTypes_ResourceTypeId] FOREIGN KEY ([ResourceTypeId]) REFERENCES [ResourceTypes] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Resources_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204084151_InitialCreate'
)
BEGIN
    CREATE TABLE [Bookings] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [ServiceId] int NOT NULL,
        [Start] datetime2 NOT NULL,
        [End] datetime2 NOT NULL,
        [CustomerName] nvarchar(200) NOT NULL,
        [CustomerPhone] nvarchar(30) NOT NULL,
        [Note] nvarchar(1000) NULL,
        [Status] tinyint NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Bookings] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Booking_Range] CHECK ([End] > [Start]),
        CONSTRAINT [FK_Bookings_Services_ServiceId] FOREIGN KEY ([ServiceId]) REFERENCES [Services] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Bookings_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204084151_InitialCreate'
)
BEGIN
    CREATE TABLE [ServiceRequirements] (
        [Id] int NOT NULL IDENTITY,
        [ServiceId] int NOT NULL,
        [ResourceTypeId] int NOT NULL,
        [Quantity] int NOT NULL,
        CONSTRAINT [PK_ServiceRequirements] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ServiceRequirement_Qty] CHECK ([Quantity] >= 1),
        CONSTRAINT [FK_ServiceRequirements_ResourceTypes_ResourceTypeId] FOREIGN KEY ([ResourceTypeId]) REFERENCES [ResourceTypes] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ServiceRequirements_Services_ServiceId] FOREIGN KEY ([ServiceId]) REFERENCES [Services] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204084151_InitialCreate'
)
BEGIN
    CREATE TABLE [WorkingHours] (
        [Id] int NOT NULL IDENTITY,
        [ResourceId] int NOT NULL,
        [DayOfWeek] int NOT NULL,
        [StartTime] time NOT NULL,
        [EndTime] time NOT NULL,
        CONSTRAINT [PK_WorkingHours] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_WorkingHour_Range] CHECK ([EndTime] > [StartTime]),
        CONSTRAINT [FK_WorkingHours_Resources_ResourceId] FOREIGN KEY ([ResourceId]) REFERENCES [Resources] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204084151_InitialCreate'
)
BEGIN
    CREATE TABLE [BookingResources] (
        [BookingId] int NOT NULL,
        [ResourceId] int NOT NULL,
        [Quantity] int NOT NULL,
        CONSTRAINT [PK_BookingResources] PRIMARY KEY ([BookingId], [ResourceId]),
        CONSTRAINT [CK_BookingResource_Qty] CHECK ([Quantity] >= 1),
        CONSTRAINT [FK_BookingResources_Bookings_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [Bookings] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_BookingResources_Resources_ResourceId] FOREIGN KEY ([ResourceId]) REFERENCES [Resources] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204084151_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_BookingResources_ResourceId_BookingId] ON [BookingResources] ([ResourceId], [BookingId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204084151_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Bookings_ServiceId] ON [Bookings] ([ServiceId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204084151_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Bookings_TenantId_Start] ON [Bookings] ([TenantId], [Start]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204084151_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Resources_ResourceTypeId] ON [Resources] ([ResourceTypeId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204084151_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Resources_TenantId] ON [Resources] ([TenantId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204084151_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ResourceTypes_TenantId_Name] ON [ResourceTypes] ([TenantId], [Name]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204084151_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ServiceRequirements_ResourceTypeId] ON [ServiceRequirements] ([ResourceTypeId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204084151_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ServiceRequirements_ServiceId] ON [ServiceRequirements] ([ServiceId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204084151_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Services_TenantId] ON [Services] ([TenantId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204084151_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Tenants_Slug] ON [Tenants] ([Slug]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204084151_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_WorkingHours_ResourceId] ON [WorkingHours] ([ResourceId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204084151_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261204084151_InitialCreate', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204091519_AddTimeOffsAndBookingPolicies'
)
BEGIN
    ALTER TABLE [Services] ADD [CancelNoticeMinutes] int NOT NULL DEFAULT 0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204091519_AddTimeOffsAndBookingPolicies'
)
BEGIN
    ALTER TABLE [Services] ADD [MaxAdvanceDays] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204091519_AddTimeOffsAndBookingPolicies'
)
BEGIN
    ALTER TABLE [Services] ADD [MinNoticeMinutes] int NOT NULL DEFAULT 0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204091519_AddTimeOffsAndBookingPolicies'
)
BEGIN
    CREATE TABLE [TimeOffs] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [ResourceId] int NULL,
        [Start] datetime2 NOT NULL,
        [End] datetime2 NOT NULL,
        [Reason] nvarchar(200) NULL,
        CONSTRAINT [PK_TimeOffs] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_TimeOff_Range] CHECK ([End] > [Start]),
        CONSTRAINT [FK_TimeOffs_Resources_ResourceId] FOREIGN KEY ([ResourceId]) REFERENCES [Resources] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_TimeOffs_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204091519_AddTimeOffsAndBookingPolicies'
)
BEGIN
    EXEC(N'ALTER TABLE [Services] ADD CONSTRAINT [CK_Service_CancelNotice] CHECK ([CancelNoticeMinutes] >= 0)');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204091519_AddTimeOffsAndBookingPolicies'
)
BEGIN
    EXEC(N'ALTER TABLE [Services] ADD CONSTRAINT [CK_Service_MaxAdvance] CHECK ([MaxAdvanceDays] IS NULL OR [MaxAdvanceDays] >= 1)');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204091519_AddTimeOffsAndBookingPolicies'
)
BEGIN
    EXEC(N'ALTER TABLE [Services] ADD CONSTRAINT [CK_Service_MinNotice] CHECK ([MinNoticeMinutes] >= 0)');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204091519_AddTimeOffsAndBookingPolicies'
)
BEGIN
    CREATE INDEX [IX_TimeOffs_ResourceId] ON [TimeOffs] ([ResourceId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204091519_AddTimeOffsAndBookingPolicies'
)
BEGIN
    CREATE INDEX [IX_TimeOffs_TenantId_Start] ON [TimeOffs] ([TenantId], [Start]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204091519_AddTimeOffsAndBookingPolicies'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261204091519_AddTimeOffsAndBookingPolicies', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204092259_AddUsers'
)
BEGIN
    CREATE TABLE [Users] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NULL,
        [Email] nvarchar(256) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [PasswordHash] nvarchar(500) NOT NULL,
        [Role] tinyint NOT NULL,
        [IsActive] bit NOT NULL,
        [FailedLoginCount] int NOT NULL,
        [LockoutUntil] datetime2 NULL,
        [LastLoginAt] datetime2 NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Users] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_User_RoleTenant] CHECK (([Role] = 1 AND [TenantId] IS NULL) OR ([Role] <> 1 AND [TenantId] IS NOT NULL)),
        CONSTRAINT [FK_Users_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204092259_AddUsers'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Users_Email] ON [Users] ([Email]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204092259_AddUsers'
)
BEGIN
    CREATE INDEX [IX_Users_TenantId] ON [Users] ([TenantId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204092259_AddUsers'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261204092259_AddUsers', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204094458_AddTenantSettingsAndDetails'
)
BEGIN
    ALTER TABLE [Tenants] ADD [Address] nvarchar(500) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204094458_AddTenantSettingsAndDetails'
)
BEGIN
    ALTER TABLE [Tenants] ADD [ContactEmail] nvarchar(256) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204094458_AddTenantSettingsAndDetails'
)
BEGIN
    ALTER TABLE [Tenants] ADD [ContactPhone] nvarchar(30) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204094458_AddTenantSettingsAndDetails'
)
BEGIN
    ALTER TABLE [Tenants] ADD [Currency] nvarchar(3) NOT NULL DEFAULT N'TRY';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204094458_AddTenantSettingsAndDetails'
)
BEGIN
    ALTER TABLE [Tenants] ADD [LogoUrl] nvarchar(500) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204094458_AddTenantSettingsAndDetails'
)
BEGIN
    ALTER TABLE [Tenants] ADD [PrimaryColor] nvarchar(7) NOT NULL DEFAULT N'#2563EB';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204094458_AddTenantSettingsAndDetails'
)
BEGIN
    ALTER TABLE [Tenants] ADD [TimeZone] nvarchar(64) NOT NULL DEFAULT N'Europe/Istanbul';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204094458_AddTenantSettingsAndDetails'
)
BEGIN
    ALTER TABLE [Services] ADD [Description] nvarchar(1000) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204094458_AddTenantSettingsAndDetails'
)
BEGIN
    ALTER TABLE [Services] ADD [Price] decimal(10,2) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204094458_AddTenantSettingsAndDetails'
)
BEGIN
    ALTER TABLE [Resources] ADD [Description] nvarchar(1000) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204094458_AddTenantSettingsAndDetails'
)
BEGIN
    ALTER TABLE [Resources] ADD [SortOrder] int NOT NULL DEFAULT 0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204094458_AddTenantSettingsAndDetails'
)
BEGIN
    EXEC(N'ALTER TABLE [Services] ADD CONSTRAINT [CK_Service_Price] CHECK ([Price] IS NULL OR [Price] >= 0)');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204094458_AddTenantSettingsAndDetails'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261204094458_AddTenantSettingsAndDetails', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204095928_AddConsentsAndBookingCodes'
)
BEGIN
    ALTER TABLE [Tenants] ADD [AllowResourceChoice] bit NOT NULL DEFAULT CAST(1 AS bit);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204095928_AddConsentsAndBookingCodes'
)
BEGIN
    ALTER TABLE [Tenants] ADD [PrivacyNotice] nvarchar(max) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204095928_AddConsentsAndBookingCodes'
)
BEGIN
    ALTER TABLE [Tenants] ADD [PrivacyNoticeVersion] int NOT NULL DEFAULT 1;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204095928_AddConsentsAndBookingCodes'
)
BEGIN
    ALTER TABLE [Bookings] ADD [Code] varchar(12) NOT NULL DEFAULT '';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204095928_AddConsentsAndBookingCodes'
)
BEGIN
    CREATE TABLE [Consents] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [BookingId] int NOT NULL,
        [TextVersion] int NOT NULL,
        [GivenAt] datetime2 NOT NULL,
        [IpAddress] nvarchar(45) NULL,
        CONSTRAINT [PK_Consents] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Consents_Bookings_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [Bookings] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_Consents_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204095928_AddConsentsAndBookingCodes'
)
BEGIN
    EXEC(N'ALTER TABLE [Tenants] ADD CONSTRAINT [CK_Tenant_NoticeVersion] CHECK ([PrivacyNoticeVersion] >= 1)');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204095928_AddConsentsAndBookingCodes'
)
BEGIN
    UPDATE [Bookings] SET [Code] = LEFT(REPLACE(CONVERT(varchar(36), NEWID()), '-', ''), 8) WHERE [Code] = '';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204095928_AddConsentsAndBookingCodes'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Bookings_TenantId_Code] ON [Bookings] ([TenantId], [Code]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204095928_AddConsentsAndBookingCodes'
)
BEGIN
    CREATE INDEX [IX_Consents_BookingId] ON [Consents] ([BookingId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204095928_AddConsentsAndBookingCodes'
)
BEGIN
    CREATE INDEX [IX_Consents_TenantId] ON [Consents] ([TenantId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204095928_AddConsentsAndBookingCodes'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261204095928_AddConsentsAndBookingCodes', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207042953_AddCustomersAndNotifications'
)
BEGIN
    ALTER TABLE [Tenants] ADD [NotificationsEnabled] bit NOT NULL DEFAULT CAST(1 AS bit);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207042953_AddCustomersAndNotifications'
)
BEGIN
    ALTER TABLE [Tenants] ADD [ReminderHours] int NOT NULL DEFAULT 24;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207042953_AddCustomersAndNotifications'
)
BEGIN
    ALTER TABLE [Bookings] ADD [CustomerEmail] nvarchar(256) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207042953_AddCustomersAndNotifications'
)
BEGIN
    ALTER TABLE [Bookings] ADD [CustomerId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207042953_AddCustomersAndNotifications'
)
BEGIN
    CREATE TABLE [Customers] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [PhoneKey] varchar(40) NOT NULL,
        [Phone] nvarchar(30) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [Email] nvarchar(256) NULL,
        [CreatedAt] datetime2 NOT NULL,
        [AnonymizedAt] datetime2 NULL,
        CONSTRAINT [PK_Customers] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Customers_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207042953_AddCustomersAndNotifications'
)
BEGIN
    CREATE TABLE [NotificationLogs] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [BookingId] int NOT NULL,
        [Kind] tinyint NOT NULL,
        [Channel] tinyint NOT NULL,
        [Recipient] nvarchar(256) NOT NULL,
        [Subject] nvarchar(300) NULL,
        [Body] nvarchar(4000) NOT NULL,
        [Status] tinyint NOT NULL,
        [Attempts] int NOT NULL,
        [NextAttemptAt] datetime2 NOT NULL,
        [LastError] nvarchar(1000) NULL,
        [CreatedAt] datetime2 NOT NULL,
        [SentAt] datetime2 NULL,
        CONSTRAINT [PK_NotificationLogs] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_NotificationLogs_Bookings_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [Bookings] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_NotificationLogs_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207042953_AddCustomersAndNotifications'
)
BEGIN
    EXEC(N'ALTER TABLE [Tenants] ADD CONSTRAINT [CK_Tenant_ReminderHours] CHECK ([ReminderHours] BETWEEN 0 AND 168)');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207042953_AddCustomersAndNotifications'
)
BEGIN

    INSERT INTO [Customers] ([TenantId], [PhoneKey], [Phone], [Name], [Email], [CreatedAt])
    SELECT b.TenantId, RIGHT(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(b.CustomerPhone, ' ', ''), '-', ''), '(', ''), ')', ''), '+', ''), 10), MAX(b.CustomerPhone), MAX(b.CustomerName), NULL, MIN(b.CreatedAt)
    FROM [Bookings] b
    GROUP BY b.TenantId, RIGHT(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(b.CustomerPhone, ' ', ''), '-', ''), '(', ''), ')', ''), '+', ''), 10);

    UPDATE b SET b.CustomerId = c.Id
    FROM [Bookings] b
    JOIN [Customers] c ON c.TenantId = b.TenantId AND c.PhoneKey = RIGHT(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(b.CustomerPhone, ' ', ''), '-', ''), '(', ''), ')', ''), '+', ''), 10);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207042953_AddCustomersAndNotifications'
)
BEGIN
    CREATE INDEX [IX_Bookings_CustomerId] ON [Bookings] ([CustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207042953_AddCustomersAndNotifications'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Customers_TenantId_PhoneKey] ON [Customers] ([TenantId], [PhoneKey]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207042953_AddCustomersAndNotifications'
)
BEGIN
    CREATE UNIQUE INDEX [IX_NotificationLogs_BookingId_Kind_Channel] ON [NotificationLogs] ([BookingId], [Kind], [Channel]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207042953_AddCustomersAndNotifications'
)
BEGIN
    CREATE INDEX [IX_NotificationLogs_Status_NextAttemptAt] ON [NotificationLogs] ([Status], [NextAttemptAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207042953_AddCustomersAndNotifications'
)
BEGIN
    CREATE INDEX [IX_NotificationLogs_TenantId_CreatedAt] ON [NotificationLogs] ([TenantId], [CreatedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207042953_AddCustomersAndNotifications'
)
BEGIN
    ALTER TABLE [Bookings] ADD CONSTRAINT [FK_Bookings_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207042953_AddCustomersAndNotifications'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261207042953_AddCustomersAndNotifications', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207050748_AddReschedulingLimitsSuspension'
)
BEGIN
    DROP INDEX [IX_NotificationLogs_BookingId_Kind_Channel] ON [NotificationLogs];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207050748_AddReschedulingLimitsSuspension'
)
BEGIN
    ALTER TABLE [Tenants] ADD [MaxBookingsPerPhonePerDay] int NOT NULL DEFAULT 0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207050748_AddReschedulingLimitsSuspension'
)
BEGIN
    ALTER TABLE [Tenants] ADD [SuspendedAt] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207050748_AddReschedulingLimitsSuspension'
)
BEGIN
    ALTER TABLE [Tenants] ADD [SuspensionReason] nvarchar(500) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207050748_AddReschedulingLimitsSuspension'
)
BEGIN
    EXEC(N'ALTER TABLE [Tenants] ADD CONSTRAINT [CK_Tenant_MaxBookingsPerPhone] CHECK ([MaxBookingsPerPhonePerDay] BETWEEN 0 AND 50)');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207050748_AddReschedulingLimitsSuspension'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_NotificationLogs_BookingId_Kind_Channel] ON [NotificationLogs] ([BookingId], [Kind], [Channel]) WHERE [Kind] IN (1, 2, 3)');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207050748_AddReschedulingLimitsSuspension'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261207050748_AddReschedulingLimitsSuspension', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207053310_AddApiKeysAndWebhooks'
)
BEGIN
    CREATE TABLE [ApiKeys] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [Prefix] nvarchar(20) NOT NULL,
        [KeyHash] nchar(64) NOT NULL,
        [Scopes] nvarchar(200) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [LastUsedAt] datetime2 NULL,
        [RevokedAt] datetime2 NULL,
        CONSTRAINT [PK_ApiKeys] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ApiKeys_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207053310_AddApiKeysAndWebhooks'
)
BEGIN
    CREATE TABLE [Webhooks] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [Url] nvarchar(500) NOT NULL,
        [Events] nvarchar(200) NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Webhooks] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Webhooks_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207053310_AddApiKeysAndWebhooks'
)
BEGIN
    CREATE TABLE [WebhookDeliveries] (
        [Id] bigint NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [WebhookId] int NOT NULL,
        [Event] nvarchar(40) NOT NULL,
        [Payload] nvarchar(max) NOT NULL,
        [Status] tinyint NOT NULL,
        [Attempts] int NOT NULL,
        [NextAttemptAt] datetime2 NOT NULL,
        [ResponseStatus] int NULL,
        [DurationMs] int NULL,
        [LastError] nvarchar(1000) NULL,
        [CreatedAt] datetime2 NOT NULL,
        [SentAt] datetime2 NULL,
        CONSTRAINT [PK_WebhookDeliveries] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_WebhookDeliveries_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]),
        CONSTRAINT [FK_WebhookDeliveries_Webhooks_WebhookId] FOREIGN KEY ([WebhookId]) REFERENCES [Webhooks] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207053310_AddApiKeysAndWebhooks'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ApiKeys_Prefix] ON [ApiKeys] ([Prefix]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207053310_AddApiKeysAndWebhooks'
)
BEGIN
    CREATE INDEX [IX_ApiKeys_TenantId] ON [ApiKeys] ([TenantId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207053310_AddApiKeysAndWebhooks'
)
BEGIN
    CREATE INDEX [IX_WebhookDeliveries_Status_NextAttemptAt] ON [WebhookDeliveries] ([Status], [NextAttemptAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207053310_AddApiKeysAndWebhooks'
)
BEGIN
    CREATE INDEX [IX_WebhookDeliveries_TenantId_CreatedAt] ON [WebhookDeliveries] ([TenantId], [CreatedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207053310_AddApiKeysAndWebhooks'
)
BEGIN
    CREATE INDEX [IX_WebhookDeliveries_WebhookId] ON [WebhookDeliveries] ([WebhookId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207053310_AddApiKeysAndWebhooks'
)
BEGIN
    CREATE INDEX [IX_Webhooks_TenantId] ON [Webhooks] ([TenantId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207053310_AddApiKeysAndWebhooks'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261207053310_AddApiKeysAndWebhooks', N'8.0.11');
END;
GO

COMMIT;
GO

