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
INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260225165128_InitialCreate', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
CREATE TABLE [TransactionCategories] (
    [Id] int NOT NULL IDENTITY,
    [CategoryName] nvarchar(100) NULL,
    CONSTRAINT [PK_TransactionCategories] PRIMARY KEY ([Id])
);

CREATE TABLE [TransactionStatuses] (
    [Id] int NOT NULL IDENTITY,
    [StatusName] nvarchar(100) NULL,
    CONSTRAINT [PK_TransactionStatuses] PRIMARY KEY ([Id])
);

CREATE TABLE [AssetImpacts] (
    [Id] int NOT NULL IDENTITY,
    [ImpactStatus] nvarchar(10) NULL,
    CONSTRAINT [PK_AssetImpacts] PRIMARY KEY ([Id])
);

CREATE TABLE [Transactions] (
    [Id] int NOT NULL IDENTITY,
    [UserId] nvarchar(450) NOT NULL,
    [Amount] decimal(18,2) NULL,
    [Date] datetime2 NOT NULL,
    [Type] nvarchar(10) NOT NULL,
    [Description] nvarchar(500) NULL,
    [TransactionCategoryId] int NOT NULL,
    [TransactionStatusId] int NOT NULL,
    [IsAssetImpactingId] int NOT NULL,
    CONSTRAINT [PK_Transactions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Transactions_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_Transactions_TransactionCategories_TransactionCategoryId] FOREIGN KEY ([TransactionCategoryId]) REFERENCES [TransactionCategories] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_Transactions_TransactionStatuses_TransactionStatusId] FOREIGN KEY ([TransactionStatusId]) REFERENCES [TransactionStatuses] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_Transactions_AssetImpacts_IsAssetImpactingId] FOREIGN KEY ([IsAssetImpactingId]) REFERENCES [AssetImpacts] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [InvestmentGrowths] (
    [Id] int NOT NULL IDENTITY,
    [ApplicationUserId] nvarchar(450) NOT NULL,
    [Date] datetime2 NOT NULL,
    [InvestedBalance] decimal(18,2) NOT NULL,
    CONSTRAINT [PK_InvestmentGrowths] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_InvestmentGrowths_AspNetUsers_ApplicationUserId] FOREIGN KEY ([ApplicationUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
);

CREATE INDEX [IX_Transactions_UserId] ON [Transactions] ([UserId]);

CREATE INDEX [IX_Transactions_TransactionCategoryId] ON [Transactions] ([TransactionCategoryId]);

CREATE INDEX [IX_Transactions_TransactionStatusId] ON [Transactions] ([TransactionStatusId]);

CREATE INDEX [IX_Transactions_IsAssetImpactingId] ON [Transactions] ([IsAssetImpactingId]);

CREATE INDEX [IX_InvestmentGrowths_ApplicationUserId] ON [InvestmentGrowths] ([ApplicationUserId]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260225165938_AddTransactionsAndGrowth', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
DECLARE @var nvarchar(max);
SELECT @var = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Tranche]') AND [c].[name] = N'Status');
IF @var IS NOT NULL EXEC(N'ALTER TABLE [Tranche] DROP CONSTRAINT ' + @var + ';');
ALTER TABLE [Tranche] ALTER COLUMN [Status] nvarchar(max) NULL;

DECLARE @var1 nvarchar(max);
SELECT @var1 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Tranche]') AND [c].[name] = N'Securities');
IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [Tranche] DROP CONSTRAINT ' + @var1 + ';');
ALTER TABLE [Tranche] ALTER COLUMN [Securities] nvarchar(max) NULL;

DECLARE @var2 nvarchar(max);
SELECT @var2 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Tranche]') AND [c].[name] = N'LoanSize');
IF @var2 IS NOT NULL EXEC(N'ALTER TABLE [Tranche] DROP CONSTRAINT ' + @var2 + ';');
ALTER TABLE [Tranche] ALTER COLUMN [LoanSize] nvarchar(max) NULL;

DECLARE @var3 nvarchar(max);
SELECT @var3 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Tranche]') AND [c].[name] = N'Interest');
IF @var3 IS NOT NULL EXEC(N'ALTER TABLE [Tranche] DROP CONSTRAINT ' + @var3 + ';');
ALTER TABLE [Tranche] ALTER COLUMN [Interest] nvarchar(max) NULL;

DECLARE @var4 nvarchar(max);
SELECT @var4 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Company]') AND [c].[name] = N'CompanyPhoneNumber');
IF @var4 IS NOT NULL EXEC(N'ALTER TABLE [Company] DROP CONSTRAINT ' + @var4 + ';');
ALTER TABLE [Company] ALTER COLUMN [CompanyPhoneNumber] nvarchar(max) NULL;

DECLARE @var5 nvarchar(max);
SELECT @var5 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Company]') AND [c].[name] = N'CompanyName');
IF @var5 IS NOT NULL EXEC(N'ALTER TABLE [Company] DROP CONSTRAINT ' + @var5 + ';');
ALTER TABLE [Company] ALTER COLUMN [CompanyName] nvarchar(max) NULL;

DECLARE @var6 nvarchar(max);
SELECT @var6 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Company]') AND [c].[name] = N'CompanyEmail');
IF @var6 IS NOT NULL EXEC(N'ALTER TABLE [Company] DROP CONSTRAINT ' + @var6 + ';');
ALTER TABLE [Company] ALTER COLUMN [CompanyEmail] nvarchar(max) NULL;

DECLARE @var7 nvarchar(max);
SELECT @var7 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Company]') AND [c].[name] = N'CompanyDescription');
IF @var7 IS NOT NULL EXEC(N'ALTER TABLE [Company] DROP CONSTRAINT ' + @var7 + ';');
ALTER TABLE [Company] ALTER COLUMN [CompanyDescription] nvarchar(max) NULL;

DECLARE @var8 nvarchar(max);
SELECT @var8 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Company]') AND [c].[name] = N'CompanyAddress');
IF @var8 IS NOT NULL EXEC(N'ALTER TABLE [Company] DROP CONSTRAINT ' + @var8 + ';');
ALTER TABLE [Company] ALTER COLUMN [CompanyAddress] nvarchar(max) NULL;

ALTER TABLE [AspNetUsers] ADD [AutoInvestEnabled] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [AspNetUsers] ADD [CurrentDebt] decimal(18,2) NOT NULL DEFAULT 0.0;

ALTER TABLE [AspNetUsers] ADD [IdentityVerified] bit NOT NULL DEFAULT CAST(0 AS bit);

DECLARE @var9 nvarchar(max);
SELECT @var9 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Area]') AND [c].[name] = N'Role');
IF @var9 IS NOT NULL EXEC(N'ALTER TABLE [Area] DROP CONSTRAINT ' + @var9 + ';');
ALTER TABLE [Area] ALTER COLUMN [Role] nvarchar(max) NULL;

DECLARE @var10 nvarchar(max);
SELECT @var10 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Area]') AND [c].[name] = N'PhoneNumber');
IF @var10 IS NOT NULL EXEC(N'ALTER TABLE [Area] DROP CONSTRAINT ' + @var10 + ';');
ALTER TABLE [Area] ALTER COLUMN [PhoneNumber] nvarchar(max) NULL;

DECLARE @var11 nvarchar(max);
SELECT @var11 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Area]') AND [c].[name] = N'Name');
IF @var11 IS NOT NULL EXEC(N'ALTER TABLE [Area] DROP CONSTRAINT ' + @var11 + ';');
ALTER TABLE [Area] ALTER COLUMN [Name] nvarchar(max) NULL;

CREATE TABLE [Notifications] (
    [Id] int NOT NULL IDENTITY,
    [UserId] nvarchar(450) NOT NULL,
    [Message] nvarchar(500) NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [IsRead] bit NOT NULL,
    [Type] nvarchar(max) NOT NULL,
    CONSTRAINT [PK_Notifications] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Notifications_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
);

CREATE INDEX [IX_Notifications_UserId] ON [Notifications] ([UserId]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260226181414_AddProFintechFeatures', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
DECLARE @var12 nvarchar(max);
SELECT @var12 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[AspNetUsers]') AND [c].[name] = N'InvestedBalance');
IF @var12 IS NOT NULL EXEC(N'ALTER TABLE [AspNetUsers] DROP CONSTRAINT ' + @var12 + ';');
UPDATE [AspNetUsers] SET [InvestedBalance] = 0.0 WHERE [InvestedBalance] IS NULL;
ALTER TABLE [AspNetUsers] ALTER COLUMN [InvestedBalance] decimal(18,2) NOT NULL;
ALTER TABLE [AspNetUsers] ADD DEFAULT 0.0 FOR [InvestedBalance];

DECLARE @var13 nvarchar(max);
SELECT @var13 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[AspNetUsers]') AND [c].[name] = N'AvailableBalance');
IF @var13 IS NOT NULL EXEC(N'ALTER TABLE [AspNetUsers] DROP CONSTRAINT ' + @var13 + ';');
UPDATE [AspNetUsers] SET [AvailableBalance] = 0.0 WHERE [AvailableBalance] IS NULL;
ALTER TABLE [AspNetUsers] ALTER COLUMN [AvailableBalance] decimal(18,2) NOT NULL;
ALTER TABLE [AspNetUsers] ADD DEFAULT 0.0 FOR [AvailableBalance];

ALTER TABLE [AspNetUsers] ADD [AMLPassed] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [AspNetUsers] ADD [EthereumBalance] decimal(28,18) NOT NULL DEFAULT 0.0;

ALTER TABLE [AspNetUsers] ADD [IsNotPoliticalPerson] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [AspNetUsers] ADD [RegulatoryTermsAcceptedAt] datetime2 NULL;

ALTER TABLE [AspNetUsers] ADD [StakedEthereum] decimal(28,18) NOT NULL DEFAULT 0.0;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260226182656_AddEthereumAndCompliance', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
ALTER TABLE [AspNetUsers] ADD [ProfileIcon] nvarchar(max) NULL;

ALTER TABLE [AspNetUsers] ADD [ProfilePicture] varbinary(max) NULL;

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260301223856_AddProfileCustomizationToUsers', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
CREATE TABLE [AuditLogs] (
    [Id] int NOT NULL IDENTITY,
    [UserId] nvarchar(450) NOT NULL,
    [Action] nvarchar(255) NOT NULL,
    [Description] nvarchar(max) NULL,
    [Timestamp] datetime2 NOT NULL,
    [IpAddress] nvarchar(45) NULL,
    CONSTRAINT [PK_AuditLogs] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_AuditLogs_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [SystemSettings] (
    [Id] int NOT NULL IDENTITY,
    [Key] nvarchar(100) NOT NULL,
    [Value] nvarchar(max) NOT NULL,
    [Type] nvarchar(50) NOT NULL,
    [Description] nvarchar(255) NULL,
    [LastUpdated] datetime2 NOT NULL,
    CONSTRAINT [PK_SystemSettings] PRIMARY KEY ([Id])
);

CREATE INDEX [IX_AuditLogs_UserId] ON [AuditLogs] ([UserId]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260305224241_AddAdminModels', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
ALTER TABLE [AspNetUsers] ADD [KycDocumentPath] nvarchar(max) NULL;

ALTER TABLE [AspNetUsers] ADD [KycSubmitted] bit NOT NULL DEFAULT CAST(0 AS bit);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260306164428_AddKycDocument', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
UPDATE Transactions SET Type = '0' WHERE Type = 'Credit'

UPDATE Transactions SET Type = '1' WHERE Type = 'Debit'

DECLARE @var14 nvarchar(max);
SELECT @var14 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Transactions]') AND [c].[name] = N'Type');
IF @var14 IS NOT NULL EXEC(N'ALTER TABLE [Transactions] DROP CONSTRAINT ' + @var14 + ';');
ALTER TABLE [Transactions] ALTER COLUMN [Type] int NOT NULL;

ALTER TABLE [AspNetUsers] ADD [RefreshToken] nvarchar(max) NULL;

ALTER TABLE [AspNetUsers] ADD [RefreshTokenExpiryTime] datetime2 NULL;

CREATE INDEX [IX_Project_AreaID] ON [Project] ([AreaID]);

CREATE INDEX [IX_Project_AttachmentID] ON [Project] ([AttachmentID]);

CREATE INDEX [IX_Project_CompanyID] ON [Project] ([CompanyID]);

CREATE INDEX [IX_Project_FinancialsID] ON [Project] ([FinancialsID]);

CREATE INDEX [IX_Project_InterestID] ON [Project] ([InterestID]);

CREATE INDEX [IX_Project_LoanInformationID] ON [Project] ([LoanInformationID]);

CREATE INDEX [IX_Project_RiskID] ON [Project] ([RiskID]);

CREATE INDEX [IX_Project_SecuritiesID] ON [Project] ([SecuritiesID]);

CREATE INDEX [IX_Project_TermsOfConditionID] ON [Project] ([TermsOfConditionID]);

CREATE INDEX [IX_Project_TrancheID] ON [Project] ([TrancheID]);

ALTER TABLE [Project] ADD CONSTRAINT [FK_Project_Area_AreaID] FOREIGN KEY ([AreaID]) REFERENCES [Area] ([AreaID]);

ALTER TABLE [Project] ADD CONSTRAINT [FK_Project_Attachments_AttachmentID] FOREIGN KEY ([AttachmentID]) REFERENCES [Attachments] ([AttachmentID]);

ALTER TABLE [Project] ADD CONSTRAINT [FK_Project_Company_CompanyID] FOREIGN KEY ([CompanyID]) REFERENCES [Company] ([CompanyID]);

ALTER TABLE [Project] ADD CONSTRAINT [FK_Project_Financials_FinancialsID] FOREIGN KEY ([FinancialsID]) REFERENCES [Financials] ([FinancialsID]);

ALTER TABLE [Project] ADD CONSTRAINT [FK_Project_Interest_InterestID] FOREIGN KEY ([InterestID]) REFERENCES [Interest] ([InterestID]);

ALTER TABLE [Project] ADD CONSTRAINT [FK_Project_LoanInformation_LoanInformationID] FOREIGN KEY ([LoanInformationID]) REFERENCES [LoanInformation] ([LoanInformationID]);

ALTER TABLE [Project] ADD CONSTRAINT [FK_Project_Risk_RiskID] FOREIGN KEY ([RiskID]) REFERENCES [Risk] ([RiskID]);

ALTER TABLE [Project] ADD CONSTRAINT [FK_Project_Securities_SecuritiesID] FOREIGN KEY ([SecuritiesID]) REFERENCES [Securities] ([SecuritiesID]);

ALTER TABLE [Project] ADD CONSTRAINT [FK_Project_TermsOfCondition_TermsOfConditionID] FOREIGN KEY ([TermsOfConditionID]) REFERENCES [TermsOfCondition] ([TermsOfConditionID]);

ALTER TABLE [Project] ADD CONSTRAINT [FK_Project_Tranche_TrancheID] FOREIGN KEY ([TrancheID]) REFERENCES [Tranche] ([TrancheID]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260313182602_AddRefreshTokens', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
DROP INDEX [IX_Transactions_UserId] ON [Transactions];

DROP INDEX [IX_Notifications_UserId] ON [Notifications];

CREATE TABLE [IdempotencyRecords] (
    [Id] int NOT NULL IDENTITY,
    [UserId] nvarchar(450) NOT NULL,
    [KeyHash] nvarchar(450) NOT NULL,
    [ResponseStatusCode] int NOT NULL,
    [ResponseBody] nvarchar(max) NULL,
    [CreatedAt] datetime2 NOT NULL,
    [ExpiresAt] datetime2 NOT NULL,
    CONSTRAINT [PK_IdempotencyRecords] PRIMARY KEY ([Id])
);

CREATE TABLE [OutboxMessages] (
    [Id] int NOT NULL IDENTITY,
    [Type] nvarchar(max) NOT NULL,
    [Payload] nvarchar(max) NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [ProcessedAt] datetime2 NULL,
    [RetryCount] int NOT NULL,
    [Error] nvarchar(max) NULL,
    CONSTRAINT [PK_OutboxMessages] PRIMARY KEY ([Id])
);

CREATE INDEX [IX_Transactions_UserId_Date] ON [Transactions] ([UserId], [Date]);

CREATE INDEX [IX_Notifications_UserId_IsRead] ON [Notifications] ([UserId], [IsRead]);

CREATE INDEX [IX_AspNetUsers_IdentityVerified_AMLPassed] ON [AspNetUsers] ([IdentityVerified], [AMLPassed]);

CREATE INDEX [IX_AspNetUsers_InvestedBalance] ON [AspNetUsers] ([InvestedBalance]);

CREATE UNIQUE INDEX [UX_IdempotencyRecords_UserId_KeyHash] ON [IdempotencyRecords] ([UserId], [KeyHash]);

CREATE INDEX [IX_OutboxMessages_ProcessedAt] ON [OutboxMessages] ([ProcessedAt]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260315215259_BackendEnhancements_IdempotencyOutboxIndexes', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
DECLARE @var15 nvarchar(max);
SELECT @var15 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[AspNetUsers]') AND [c].[name] = N'KycSubmitted');
IF @var15 IS NOT NULL EXEC(N'ALTER TABLE [AspNetUsers] DROP CONSTRAINT ' + @var15 + ';');
ALTER TABLE [AspNetUsers] DROP COLUMN [KycSubmitted];

ALTER TABLE [AspNetUsers] ADD [KycRejectionReason] nvarchar(max) NULL;

ALTER TABLE [AspNetUsers] ADD [KycStatus] int NOT NULL DEFAULT 0;

CREATE TABLE [LoanRecords] (
    [Id] int NOT NULL IDENTITY,
    [UserId] nvarchar(450) NOT NULL,
    [Principal] decimal(18,2) NOT NULL,
    [OutstandingBalance] decimal(18,2) NOT NULL,
    [AnnualInterestRate] decimal(5,4) NOT NULL,
    [TermMonths] int NOT NULL,
    [CollateralEthAmount] decimal(28,18) NOT NULL,
    [StartDate] datetime2 NOT NULL,
    [PaidOffDate] datetime2 NULL,
    [Status] int NOT NULL,
    [Purpose] nvarchar(500) NULL,
    CONSTRAINT [PK_LoanRecords] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_LoanRecords_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
);

CREATE INDEX [IX_LoanRecords_UserId_Status] ON [LoanRecords] ([UserId], [Status]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260316002442_Phase2_LoanRecords_KycStatus_Stripe', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
ALTER TABLE [AspNetUsers] ADD [EthereumCostBasisUsd] decimal(18,2) NOT NULL DEFAULT 0.0;

ALTER TABLE [AspNetUsers] ADD [IsDripEnabled] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [AspNetUsers] ADD [StakedVaultBalance] decimal(18,2) NOT NULL DEFAULT 0.0;

ALTER TABLE [AspNetUsers] ADD [StakingYieldEarned] decimal(18,2) NOT NULL DEFAULT 0.0;

CREATE TABLE [LimitOrders] (
    [Id] int NOT NULL IDENTITY,
    [UserId] nvarchar(450) NOT NULL,
    [OrderType] int NOT NULL,
    [TargetPrice] decimal(18,2) NOT NULL,
    [Amount] decimal(18,8) NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [ExecutedAt] datetime2 NULL,
    [Status] int NOT NULL,
    [TransactionHash] nvarchar(max) NULL,
    CONSTRAINT [PK_LimitOrders] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_LimitOrders_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [LiquidationRequests] (
    [Id] int NOT NULL IDENTITY,
    [UserId] nvarchar(450) NOT NULL,
    [DebtAmount] decimal(18,2) NOT NULL,
    [CollateralEthAmount] decimal(18,2) NOT NULL,
    [EthPriceAtRequest] decimal(18,2) NOT NULL,
    [RequestedAt] datetime2 NOT NULL,
    [RequestedByAdminId] nvarchar(max) NOT NULL,
    [ApprovedByAdminId] nvarchar(max) NULL,
    [ActedAt] datetime2 NULL,
    [Status] int NOT NULL,
    [Notes] nvarchar(max) NULL,
    CONSTRAINT [PK_LiquidationRequests] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_LiquidationRequests_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [Organizations] (
    [Id] int NOT NULL IDENTITY,
    [Name] nvarchar(100) NOT NULL,
    [LegalEntityIdentifier] nvarchar(max) NULL,
    [Description] nvarchar(max) NULL,
    [CreatedAt] datetime2 NOT NULL,
    [SharedBalance] decimal(18,2) NOT NULL,
    CONSTRAINT [PK_Organizations] PRIMARY KEY ([Id])
);

CREATE TABLE [YieldHistories] (
    [Id] int NOT NULL IDENTITY,
    [UserId] nvarchar(450) NULL,
    [YieldAmount] decimal(18,2) NOT NULL,
    [NewBalance] decimal(18,2) NOT NULL,
    [Timestamp] datetime2 NOT NULL,
    CONSTRAINT [PK_YieldHistories] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_YieldHistories_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
);

CREATE TABLE [OrganizationUsers] (
    [Id] int NOT NULL IDENTITY,
    [OrganizationId] int NOT NULL,
    [UserId] nvarchar(450) NOT NULL,
    [Role] int NOT NULL,
    [JoinedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_OrganizationUsers] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_OrganizationUsers_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_OrganizationUsers_Organizations_OrganizationId] FOREIGN KEY ([OrganizationId]) REFERENCES [Organizations] ([Id]) ON DELETE CASCADE
);

CREATE INDEX [IX_LimitOrders_UserId] ON [LimitOrders] ([UserId]);

CREATE INDEX [IX_LiquidationRequests_UserId] ON [LiquidationRequests] ([UserId]);

CREATE UNIQUE INDEX [IX_OrganizationUsers_OrganizationId_UserId] ON [OrganizationUsers] ([OrganizationId], [UserId]);

CREATE INDEX [IX_OrganizationUsers_UserId] ON [OrganizationUsers] ([UserId]);

CREATE INDEX [IX_YieldHistories_UserId_Timestamp] ON [YieldHistories] ([UserId], [Timestamp]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260316013829_AddPhase7UserFields', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
ALTER TABLE [AuditLogs] DROP CONSTRAINT [FK_AuditLogs_AspNetUsers_UserId];

DECLARE @var16 nvarchar(max);
SELECT @var16 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[AuditLogs]') AND [c].[name] = N'UserId');
IF @var16 IS NOT NULL EXEC(N'ALTER TABLE [AuditLogs] DROP CONSTRAINT ' + @var16 + ';');
ALTER TABLE [AuditLogs] ALTER COLUMN [UserId] nvarchar(450) NULL;

DECLARE @var17 nvarchar(max);
SELECT @var17 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[AuditLogs]') AND [c].[name] = N'IpAddress');
IF @var17 IS NOT NULL EXEC(N'ALTER TABLE [AuditLogs] DROP CONSTRAINT ' + @var17 + ';');
ALTER TABLE [AuditLogs] ALTER COLUMN [IpAddress] nvarchar(max) NULL;

DECLARE @var18 nvarchar(max);
SELECT @var18 = QUOTENAME([d].[name])
FROM [sys].[default_constraints] [d]
INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
WHERE ([d].[parent_object_id] = OBJECT_ID(N'[AuditLogs]') AND [c].[name] = N'Action');
IF @var18 IS NOT NULL EXEC(N'ALTER TABLE [AuditLogs] DROP CONSTRAINT ' + @var18 + ';');
ALTER TABLE [AuditLogs] ALTER COLUMN [Action] nvarchar(max) NULL;

ALTER TABLE [AuditLogs] ADD [AffectedColumns] nvarchar(max) NULL;

ALTER TABLE [AuditLogs] ADD [NewValues] nvarchar(max) NULL;

ALTER TABLE [AuditLogs] ADD [OldValues] nvarchar(max) NULL;

ALTER TABLE [AuditLogs] ADD [PrimaryKey] nvarchar(max) NULL;

ALTER TABLE [AuditLogs] ADD [TableName] nvarchar(max) NULL;

ALTER TABLE [AuditLogs] ADD CONSTRAINT [FK_AuditLogs_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260322210551_AddMissingAuditLogColumns', N'10.0.0');

COMMIT;
GO

BEGIN TRANSACTION;
CREATE TABLE [NexoTrades] (
    [Id] int NOT NULL IDENTITY,
    [TransactionId] nvarchar(max) NOT NULL,
    [Timestamp] datetimeoffset NOT NULL,
    [Symbol] nvarchar(max) NOT NULL,
    [Type] nvarchar(max) NOT NULL,
    [Amount] decimal(18,8) NOT NULL,
    [Asset] nvarchar(max) NOT NULL,
    [Side] nvarchar(max) NOT NULL,
    [DealId] nvarchar(max) NOT NULL,
    CONSTRAINT [PK_NexoTrades] PRIMARY KEY ([Id])
);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20260409183457_AddNexoTrade', N'10.0.0');

COMMIT;
GO

