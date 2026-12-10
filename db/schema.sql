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

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207070147_AddCustomerNoteAndBlock'
)
BEGIN
    ALTER TABLE [Customers] ADD [BlockReason] nvarchar(500) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207070147_AddCustomerNoteAndBlock'
)
BEGIN
    ALTER TABLE [Customers] ADD [BlockedAt] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207070147_AddCustomerNoteAndBlock'
)
BEGIN
    ALTER TABLE [Customers] ADD [Note] nvarchar(2000) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207070147_AddCustomerNoteAndBlock'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261207070147_AddCustomerNoteAndBlock', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207070458_AddResourcePhoto'
)
BEGIN
    ALTER TABLE [Resources] ADD [PhotoUrl] nvarchar(500) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207070458_AddResourcePhoto'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261207070458_AddResourcePhoto', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207093233_AddNotificationTemplates'
)
BEGIN
    CREATE TABLE [NotificationTemplates] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [Kind] tinyint NOT NULL,
        [Channel] tinyint NOT NULL,
        [Subject] nvarchar(200) NULL,
        [Body] nvarchar(4000) NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_NotificationTemplates] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_NotificationTemplates_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207093233_AddNotificationTemplates'
)
BEGIN
    CREATE UNIQUE INDEX [IX_NotificationTemplates_TenantId_Kind_Channel] ON [NotificationTemplates] ([TenantId], [Kind], [Channel]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207093233_AddNotificationTemplates'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261207093233_AddNotificationTemplates', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207093510_AddWebhookSecret'
)
BEGIN
    ALTER TABLE [Webhooks] ADD [Secret] varchar(100) NOT NULL DEFAULT '';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207093510_AddWebhookSecret'
)
BEGIN
    UPDATE Webhooks SET Secret = 'whsec_' + LOWER(CONVERT(varchar(64), HASHBYTES('SHA2_256', CONVERT(varchar(36), NEWID()) + CONVERT(varchar(36), NEWID())), 2)) WHERE Secret = ''
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207093510_AddWebhookSecret'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261207093510_AddWebhookSecret', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207094039_AddSpecialHours'
)
BEGIN
    CREATE TABLE [SpecialHours] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [ResourceId] int NULL,
        [Date] date NOT NULL,
        [StartTime] time NOT NULL,
        [EndTime] time NOT NULL,
        [Note] nvarchar(200) NULL,
        CONSTRAINT [PK_SpecialHours] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_SpecialHour_Range] CHECK ([EndTime] > [StartTime]),
        CONSTRAINT [FK_SpecialHours_Resources_ResourceId] FOREIGN KEY ([ResourceId]) REFERENCES [Resources] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_SpecialHours_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207094039_AddSpecialHours'
)
BEGIN
    CREATE INDEX [IX_SpecialHours_ResourceId] ON [SpecialHours] ([ResourceId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207094039_AddSpecialHours'
)
BEGIN
    CREATE INDEX [IX_SpecialHours_TenantId_Date] ON [SpecialHours] ([TenantId], [Date]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207094039_AddSpecialHours'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261207094039_AddSpecialHours', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207094443_AddBookingApproval'
)
BEGIN
    DROP INDEX [IX_NotificationLogs_BookingId_Kind_Channel] ON [NotificationLogs];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207094443_AddBookingApproval'
)
BEGIN
    ALTER TABLE [Services] ADD [RequiresApproval] bit NOT NULL DEFAULT CAST(0 AS bit);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207094443_AddBookingApproval'
)
BEGIN
    ALTER TABLE [Bookings] ADD [CancelReason] nvarchar(500) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207094443_AddBookingApproval'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_NotificationLogs_BookingId_Kind_Channel] ON [NotificationLogs] ([BookingId], [Kind], [Channel]) WHERE [Kind] IN (1, 2, 3, 5)');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207094443_AddBookingApproval'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261207094443_AddBookingApproval', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207095146_AddWaitlist'
)
BEGIN
    DECLARE @var0 sysname;
    SELECT @var0 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[NotificationLogs]') AND [c].[name] = N'BookingId');
    IF @var0 IS NOT NULL EXEC(N'ALTER TABLE [NotificationLogs] DROP CONSTRAINT [' + @var0 + '];');
    ALTER TABLE [NotificationLogs] ALTER COLUMN [BookingId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207095146_AddWaitlist'
)
BEGIN
    ALTER TABLE [NotificationLogs] ADD [WaitlistEntryId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207095146_AddWaitlist'
)
BEGIN
    CREATE TABLE [WaitlistEntries] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [ServiceId] int NOT NULL,
        [Date] date NOT NULL,
        [CustomerName] nvarchar(200) NOT NULL,
        [CustomerPhone] nvarchar(30) NOT NULL,
        [PhoneKey] varchar(40) NOT NULL,
        [CustomerEmail] nvarchar(256) NULL,
        [ConsentVersion] int NOT NULL,
        [IpAddress] nvarchar(45) NULL,
        [Status] tinyint NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [NotifiedAt] datetime2 NULL,
        CONSTRAINT [PK_WaitlistEntries] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_WaitlistEntries_Services_ServiceId] FOREIGN KEY ([ServiceId]) REFERENCES [Services] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_WaitlistEntries_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207095146_AddWaitlist'
)
BEGIN
    CREATE INDEX [IX_NotificationLogs_WaitlistEntryId] ON [NotificationLogs] ([WaitlistEntryId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207095146_AddWaitlist'
)
BEGIN
    EXEC(N'ALTER TABLE [NotificationLogs] ADD CONSTRAINT [CK_NotificationLog_Target] CHECK (([BookingId] IS NOT NULL AND [WaitlistEntryId] IS NULL) OR ([BookingId] IS NULL AND [WaitlistEntryId] IS NOT NULL))');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207095146_AddWaitlist'
)
BEGIN
    CREATE INDEX [IX_WaitlistEntries_ServiceId] ON [WaitlistEntries] ([ServiceId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207095146_AddWaitlist'
)
BEGIN
    CREATE INDEX [IX_WaitlistEntries_Status_Date] ON [WaitlistEntries] ([Status], [Date]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207095146_AddWaitlist'
)
BEGIN
    CREATE UNIQUE INDEX [IX_WaitlistEntries_TenantId_ServiceId_Date_PhoneKey] ON [WaitlistEntries] ([TenantId], [ServiceId], [Date], [PhoneKey]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207095146_AddWaitlist'
)
BEGIN
    ALTER TABLE [NotificationLogs] ADD CONSTRAINT [FK_NotificationLogs_WaitlistEntries_WaitlistEntryId] FOREIGN KEY ([WaitlistEntryId]) REFERENCES [WaitlistEntries] ([Id]) ON DELETE CASCADE;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207095146_AddWaitlist'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261207095146_AddWaitlist', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207095656_AddRetentionAndAudit'
)
BEGIN
    ALTER TABLE [Tenants] ADD [DataRetentionMonths] int NOT NULL DEFAULT 0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207095656_AddRetentionAndAudit'
)
BEGIN
    CREATE TABLE [AuditLogs] (
        [Id] bigint NOT NULL IDENTITY,
        [TenantId] int NULL,
        [UserId] int NULL,
        [ApiKeyId] int NULL,
        [Actor] nvarchar(256) NOT NULL,
        [Action] varchar(200) NOT NULL,
        [Path] nvarchar(400) NOT NULL,
        [EntityId] nvarchar(50) NULL,
        [StatusCode] int NOT NULL,
        [IpAddress] nvarchar(45) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_AuditLogs] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207095656_AddRetentionAndAudit'
)
BEGIN
    EXEC(N'ALTER TABLE [Tenants] ADD CONSTRAINT [CK_Tenant_Retention] CHECK ([DataRetentionMonths] BETWEEN 0 AND 120)');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207095656_AddRetentionAndAudit'
)
BEGIN
    CREATE INDEX [IX_AuditLogs_CreatedAt] ON [AuditLogs] ([CreatedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207095656_AddRetentionAndAudit'
)
BEGIN
    CREATE INDEX [IX_AuditLogs_TenantId_CreatedAt] ON [AuditLogs] ([TenantId], [CreatedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207095656_AddRetentionAndAudit'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261207095656_AddRetentionAndAudit', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209105218_AddSignupRequests'
)
BEGIN
    CREATE TABLE [SignupRequests] (
        [Id] int NOT NULL IDENTITY,
        [BusinessName] nvarchar(200) NOT NULL,
        [Slug] nvarchar(100) NOT NULL,
        [Template] nvarchar(50) NULL,
        [OwnerName] nvarchar(200) NOT NULL,
        [Email] nvarchar(256) NOT NULL,
        [PasswordHash] nvarchar(500) NOT NULL,
        [TokenHash] char(64) NOT NULL,
        [IpAddress] nvarchar(45) NULL,
        [CreatedAt] datetime2 NOT NULL,
        [ExpiresAt] datetime2 NOT NULL,
        CONSTRAINT [PK_SignupRequests] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209105218_AddSignupRequests'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SignupRequests_Email] ON [SignupRequests] ([Email]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209105218_AddSignupRequests'
)
BEGIN
    CREATE INDEX [IX_SignupRequests_ExpiresAt] ON [SignupRequests] ([ExpiresAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209105218_AddSignupRequests'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SignupRequests_Slug] ON [SignupRequests] ([Slug]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209105218_AddSignupRequests'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SignupRequests_TokenHash] ON [SignupRequests] ([TokenHash]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209105218_AddSignupRequests'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261209105218_AddSignupRequests', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209124739_AddTenantTheme'
)
BEGIN
    ALTER TABLE [Tenants] ADD [Theme] nvarchar(30) NOT NULL DEFAULT N'modern';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209124739_AddTenantTheme'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261209124739_AddTenantTheme', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209140131_AddUserOnboarding'
)
BEGIN
    ALTER TABLE [Users] ADD [OnboardedAt] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209140131_AddUserOnboarding'
)
BEGIN
    UPDATE Users SET OnboardedAt = LastLoginAt WHERE LastLoginAt IS NOT NULL
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209140131_AddUserOnboarding'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261209140131_AddUserOnboarding', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209142439_AddPasswordResetTokens'
)
BEGIN
    CREATE TABLE [PasswordResetTokens] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [TokenHash] char(64) NOT NULL,
        [IpAddress] nvarchar(45) NULL,
        [CreatedAt] datetime2 NOT NULL,
        [ExpiresAt] datetime2 NOT NULL,
        CONSTRAINT [PK_PasswordResetTokens] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PasswordResetTokens_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209142439_AddPasswordResetTokens'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PasswordResetTokens_TokenHash] ON [PasswordResetTokens] ([TokenHash]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209142439_AddPasswordResetTokens'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PasswordResetTokens_UserId] ON [PasswordResetTokens] ([UserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209142439_AddPasswordResetTokens'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261209142439_AddPasswordResetTokens', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210043433_SeriesPackagesCalendarReviews'
)
BEGIN
    ALTER TABLE [Tenants] ADD [ReviewRequestsEnabled] bit NOT NULL DEFAULT CAST(1 AS bit);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210043433_SeriesPackagesCalendarReviews'
)
BEGIN
    ALTER TABLE [Resources] ADD [CalendarToken] varchar(64) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210043433_SeriesPackagesCalendarReviews'
)
BEGIN
    ALTER TABLE [Bookings] ADD [PackageId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210043433_SeriesPackagesCalendarReviews'
)
BEGIN
    ALTER TABLE [Bookings] ADD [ReviewToken] varchar(64) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210043433_SeriesPackagesCalendarReviews'
)
BEGIN
    ALTER TABLE [Bookings] ADD [SeriesId] uniqueidentifier NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210043433_SeriesPackagesCalendarReviews'
)
BEGIN
    CREATE TABLE [CustomerPackages] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [CustomerId] int NOT NULL,
        [ServiceId] int NULL,
        [Name] nvarchar(200) NOT NULL,
        [Sessions] int NOT NULL,
        [ExpiresOn] date NULL,
        [Note] nvarchar(500) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_CustomerPackages] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CustomerPackage_Sessions] CHECK ([Sessions] BETWEEN 1 AND 500),
        CONSTRAINT [FK_CustomerPackages_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_CustomerPackages_Services_ServiceId] FOREIGN KEY ([ServiceId]) REFERENCES [Services] ([Id]),
        CONSTRAINT [FK_CustomerPackages_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210043433_SeriesPackagesCalendarReviews'
)
BEGIN
    CREATE TABLE [Reviews] (
        [Id] int NOT NULL IDENTITY,
        [TenantId] int NOT NULL,
        [BookingId] int NOT NULL,
        [Rating] int NOT NULL,
        [Comment] nvarchar(1000) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Reviews] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Review_Rating] CHECK ([Rating] BETWEEN 1 AND 5),
        CONSTRAINT [FK_Reviews_Bookings_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [Bookings] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_Reviews_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210043433_SeriesPackagesCalendarReviews'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Resources_CalendarToken] ON [Resources] ([CalendarToken]) WHERE [CalendarToken] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210043433_SeriesPackagesCalendarReviews'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_Bookings_PackageId] ON [Bookings] ([PackageId]) WHERE [PackageId] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210043433_SeriesPackagesCalendarReviews'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Bookings_ReviewToken] ON [Bookings] ([ReviewToken]) WHERE [ReviewToken] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210043433_SeriesPackagesCalendarReviews'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_Bookings_SeriesId] ON [Bookings] ([SeriesId]) WHERE [SeriesId] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210043433_SeriesPackagesCalendarReviews'
)
BEGIN
    CREATE INDEX [IX_CustomerPackages_CustomerId] ON [CustomerPackages] ([CustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210043433_SeriesPackagesCalendarReviews'
)
BEGIN
    CREATE INDEX [IX_CustomerPackages_ServiceId] ON [CustomerPackages] ([ServiceId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210043433_SeriesPackagesCalendarReviews'
)
BEGIN
    CREATE INDEX [IX_CustomerPackages_TenantId_CustomerId] ON [CustomerPackages] ([TenantId], [CustomerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210043433_SeriesPackagesCalendarReviews'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Reviews_BookingId] ON [Reviews] ([BookingId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210043433_SeriesPackagesCalendarReviews'
)
BEGIN
    CREATE INDEX [IX_Reviews_TenantId_CreatedAt] ON [Reviews] ([TenantId], [CreatedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210043433_SeriesPackagesCalendarReviews'
)
BEGIN
    ALTER TABLE [Bookings] ADD CONSTRAINT [FK_Bookings_CustomerPackages_PackageId] FOREIGN KEY ([PackageId]) REFERENCES [CustomerPackages] ([Id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210043433_SeriesPackagesCalendarReviews'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261210043433_SeriesPackagesCalendarReviews', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210052223_BookingPriceAndPackagePrice'
)
BEGIN
    ALTER TABLE [CustomerPackages] ADD [Price] decimal(10,2) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210052223_BookingPriceAndPackagePrice'
)
BEGIN
    ALTER TABLE [Bookings] ADD [Price] decimal(10,2) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210052223_BookingPriceAndPackagePrice'
)
BEGIN
    UPDATE b SET b.[Price] = s.[Price] FROM [Bookings] b INNER JOIN [Services] s ON s.[Id] = b.[ServiceId] WHERE b.[Price] IS NULL
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210052223_BookingPriceAndPackagePrice'
)
BEGIN
    EXEC(N'ALTER TABLE [CustomerPackages] ADD CONSTRAINT [CK_CustomerPackage_Price] CHECK ([Price] IS NULL OR [Price] >= 0)');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210052223_BookingPriceAndPackagePrice'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261210052223_BookingPriceAndPackagePrice', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210104734_AddStoredImages'
)
BEGIN
    CREATE TABLE [StoredImages] (
        [Id] uniqueidentifier NOT NULL,
        [TenantId] int NOT NULL,
        [ContentType] nvarchar(32) NOT NULL,
        [Data] varbinary(max) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_StoredImages] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_StoredImages_Tenants_TenantId] FOREIGN KEY ([TenantId]) REFERENCES [Tenants] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210104734_AddStoredImages'
)
BEGIN
    CREATE INDEX [IX_StoredImages_TenantId] ON [StoredImages] ([TenantId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210104734_AddStoredImages'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261210104734_AddStoredImages', N'8.0.11');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210130108_AddWaitlistHoldsAndCalendarSync'
)
BEGIN
    DROP INDEX [IX_TimeOffs_ResourceId] ON [TimeOffs];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210130108_AddWaitlistHoldsAndCalendarSync'
)
BEGIN
    ALTER TABLE [WaitlistEntries] ADD [HoldEnd] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210130108_AddWaitlistHoldsAndCalendarSync'
)
BEGIN
    ALTER TABLE [WaitlistEntries] ADD [HoldResources] varchar(200) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210130108_AddWaitlistHoldsAndCalendarSync'
)
BEGIN
    ALTER TABLE [WaitlistEntries] ADD [HoldStart] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210130108_AddWaitlistHoldsAndCalendarSync'
)
BEGIN
    ALTER TABLE [WaitlistEntries] ADD [HoldToken] varchar(64) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210130108_AddWaitlistHoldsAndCalendarSync'
)
BEGIN
    ALTER TABLE [WaitlistEntries] ADD [HoldUntil] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210130108_AddWaitlistHoldsAndCalendarSync'
)
BEGIN
    ALTER TABLE [TimeOffs] ADD [IsExternal] bit NOT NULL DEFAULT CAST(0 AS bit);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210130108_AddWaitlistHoldsAndCalendarSync'
)
BEGIN
    ALTER TABLE [Resources] ADD [ExternalCalendarError] nvarchar(300) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210130108_AddWaitlistHoldsAndCalendarSync'
)
BEGIN
    ALTER TABLE [Resources] ADD [ExternalCalendarSyncedAt] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210130108_AddWaitlistHoldsAndCalendarSync'
)
BEGIN
    ALTER TABLE [Resources] ADD [ExternalCalendarUrl] nvarchar(1000) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210130108_AddWaitlistHoldsAndCalendarSync'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_WaitlistEntries_HoldToken] ON [WaitlistEntries] ([HoldToken]) WHERE [HoldToken] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210130108_AddWaitlistHoldsAndCalendarSync'
)
BEGIN
    CREATE INDEX [IX_WaitlistEntries_TenantId_Status_HoldUntil] ON [WaitlistEntries] ([TenantId], [Status], [HoldUntil]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210130108_AddWaitlistHoldsAndCalendarSync'
)
BEGIN
    CREATE INDEX [IX_TimeOffs_ResourceId_IsExternal] ON [TimeOffs] ([ResourceId], [IsExternal]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210130108_AddWaitlistHoldsAndCalendarSync'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261210130108_AddWaitlistHoldsAndCalendarSync', N'8.0.11');
END;
GO

COMMIT;
GO

