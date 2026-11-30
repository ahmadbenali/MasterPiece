/* =====================================================================
   northBank - Bank system management with multi-LLM fraud detection
   Target: Microsoft SQL Server 2019+
   Roles : Customer, Admin (fraud agent), Manager
   ===================================================================== */

IF DB_ID(N'NorthBank') IS NULL
    CREATE DATABASE NorthBank;
GO
USE NorthBank;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;   -- required for the filtered index on Devices
GO

/* =====================================================================
   1. USERS & ROLES
   ===================================================================== */

CREATE TABLE dbo.Users (
    UserId            INT IDENTITY(1,1)  PRIMARY KEY,
    Email             NVARCHAR(255)      NOT NULL UNIQUE,
    PasswordHash      NVARCHAR(255)      NOT NULL,
    FullName          NVARCHAR(150)      NOT NULL,
    DisplayName       NVARCHAR(100)      NULL,          -- nickname shown in profile
    PhoneNumber       NVARCHAR(30)       NULL,          -- with country code, used for SMS
    ProfilePhotoUrl   NVARCHAR(500)      NULL,
    Role              NVARCHAR(20)       NOT NULL
        CONSTRAINT CK_Users_Role CHECK (Role IN (N'Customer', N'Admin', N'Manager')),
    Status            NVARCHAR(20)       NOT NULL DEFAULT N'Active'
        CONSTRAINT CK_Users_Status CHECK (Status IN (N'Active', N'Inactive', N'Suspended', N'Deleted')),
    CreatedAt         DATETIME2          NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt         DATETIME2          NULL,
    LastLoginAt       DATETIME2          NULL
);

CREATE TABLE dbo.Branches (
    BranchId          INT IDENTITY(1,1)  PRIMARY KEY,
    Name              NVARCHAR(100)      NOT NULL,
    City              NVARCHAR(100)      NOT NULL,
    Area              NVARCHAR(100)      NULL,
    Address           NVARCHAR(255)      NULL,
    Latitude          DECIMAL(9,6)       NULL,
    Longitude         DECIMAL(9,6)       NULL,
    Phone             NVARCHAR(30)       NULL
);

-- Admins (fraud agents) and managers
CREATE TABLE dbo.Staff (
    StaffId           INT                PRIMARY KEY
        CONSTRAINT FK_Staff_Users REFERENCES dbo.Users(UserId),
    EmployeeCode      NVARCHAR(20)       NOT NULL UNIQUE,
    ManagerId         INT                NULL
        CONSTRAINT FK_Staff_Manager REFERENCES dbo.Staff(StaffId),   -- manager who added the agent
    BranchId          INT                NULL
        CONSTRAINT FK_Staff_Branch REFERENCES dbo.Branches(BranchId),
    ClearanceLevel    TINYINT            NOT NULL DEFAULT 1
        CONSTRAINT CK_Staff_Clearance CHECK (ClearanceLevel BETWEEN 1 AND 5),
    SecurityKeyName   NVARCHAR(100)      NULL,                       -- e.g. YubiKey 5 NFC
    IsOnDuty          BIT                NOT NULL DEFAULT 0,
    HiredAt           DATE               NULL
);

CREATE TABLE dbo.Customers (
    CustomerId              INT          PRIMARY KEY
        CONSTRAINT FK_Customers_Users REFERENCES dbo.Users(UserId),
    CustomerNumber          NVARCHAR(20) NOT NULL UNIQUE,          -- e.g. NB-9941
    CustomerType            NVARCHAR(20) NOT NULL DEFAULT N'Personal'
        CONSTRAINT CK_Customers_Type CHECK (CustomerType IN (N'Personal', N'Business')),
    Tier                    NVARCHAR(30) NOT NULL DEFAULT N'Standard', -- e.g. Premier
    NationalId              NVARCHAR(50) NULL,
    DateOfBirth             DATE         NULL,
    Address                 NVARCHAR(255) NULL,
    HomeBranchId            INT          NULL
        CONSTRAINT FK_Customers_Branch REFERENCES dbo.Branches(BranchId),
    RelationshipManagerId   INT          NULL
        CONSTRAINT FK_Customers_RM REFERENCES dbo.Staff(StaffId)
);

/* =====================================================================
   2. ACCOUNTS, CARDS, LIMITS
   ===================================================================== */

CREATE TABLE dbo.Accounts (
    AccountId         INT IDENTITY(1,1)  PRIMARY KEY,
    CustomerId        INT                NOT NULL
        CONSTRAINT FK_Accounts_Customers REFERENCES dbo.Customers(CustomerId),
    AccountNumber     NVARCHAR(34)       NOT NULL UNIQUE,
    Iban              NVARCHAR(34)       NULL,
    AccountType       NVARCHAR(20)       NOT NULL
        CONSTRAINT CK_Accounts_Type CHECK (AccountType IN (N'Checking', N'Savings')),
    Nickname          NVARCHAR(60)       NULL,          -- e.g. Everyday checking, High-yield savings
    Currency          CHAR(3)            NOT NULL DEFAULT 'USD',
    Balance           DECIMAL(18,2)      NOT NULL DEFAULT 0,
    InterestRateApy   DECIMAL(5,2)       NULL,
    InterestAccrued   DECIMAL(18,2)      NOT NULL DEFAULT 0,
    DailyWireLimit    DECIMAL(18,2)      NULL,
    Status            NVARCHAR(20)       NOT NULL DEFAULT N'Active'
        CONSTRAINT CK_Accounts_Status CHECK (Status IN (N'Active', N'Inactive', N'Suspended', N'Frozen', N'Closed')),
    OpenedAt          DATETIME2          NOT NULL DEFAULT SYSUTCDATETIME(),
    ClosedAt          DATETIME2          NULL
);
-- an IBAN is unique, but many accounts may have none
CREATE UNIQUE INDEX UX_Accounts_Iban ON dbo.Accounts(Iban) WHERE Iban IS NOT NULL;
-- one account per customer: Checking OR Savings
CREATE UNIQUE INDEX UX_Accounts_OneCustomer ON dbo.Accounts(CustomerId);

CREATE TABLE dbo.Cards (
    CardId                 INT IDENTITY(1,1) PRIMARY KEY,
    AccountId              INT               NOT NULL
        CONSTRAINT FK_Cards_Accounts REFERENCES dbo.Accounts(AccountId),
    CardToken              NVARCHAR(100)     NOT NULL UNIQUE,   -- never store full PAN
    Last4                  CHAR(4)           NOT NULL,
    CardType               NVARCHAR(20)      NOT NULL DEFAULT N'Debit'
        CONSTRAINT CK_Cards_Type CHECK (CardType IN (N'Debit', N'Credit')),
    CardTier               NVARCHAR(30)      NULL,              -- e.g. Premier
    HolderName             NVARCHAR(150)     NOT NULL,
    ExpiryMonth            TINYINT           NOT NULL CONSTRAINT CK_Cards_Month CHECK (ExpiryMonth BETWEEN 1 AND 12),
    ExpiryYear             SMALLINT          NOT NULL,
    Status                 NVARCHAR(20)      NOT NULL DEFAULT N'Active'
        CONSTRAINT CK_Cards_Status CHECK (Status IN (N'Active', N'Frozen', N'Blocked', N'Expired')),
    OnlinePaymentsEnabled  BIT               NOT NULL DEFAULT 1,
    ContactlessEnabled     BIT               NOT NULL DEFAULT 1,
    DailySpendingLimit     DECIMAL(18,2)     NULL,
    IssuedAt               DATETIME2         NOT NULL DEFAULT SYSUTCDATETIME()
);

-- Customer-chosen transfer limits
CREATE TABLE dbo.TransferLimits (
    CustomerId        INT                PRIMARY KEY
        CONSTRAINT FK_TransferLimits_Customers REFERENCES dbo.Customers(CustomerId),
    DailyLimit        DECIMAL(18,2)      NOT NULL,
    PerTransferLimit  DECIMAL(18,2)      NOT NULL,
    UpdatedAt         DATETIME2          NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT CK_TransferLimits CHECK (PerTransferLimit > 0 AND PerTransferLimit <= DailyLimit)
);

-- Account / card freeze requests that an admin must approve
CREATE TABLE dbo.FreezeRequests (
    FreezeRequestId   INT IDENTITY(1,1)  PRIMARY KEY,
    CustomerId        INT                NOT NULL
        CONSTRAINT FK_FreezeRequests_Customers REFERENCES dbo.Customers(CustomerId),
    TargetType        NVARCHAR(10)       NOT NULL
        CONSTRAINT CK_FreezeRequests_Target CHECK (TargetType IN (N'Account', N'Card')),
    AccountId         INT                NULL
        CONSTRAINT FK_FreezeRequests_Accounts REFERENCES dbo.Accounts(AccountId),
    CardId            INT                NULL
        CONSTRAINT FK_FreezeRequests_Cards REFERENCES dbo.Cards(CardId),
    Reason            NVARCHAR(500)      NULL,
    Status            NVARCHAR(20)       NOT NULL DEFAULT N'Pending'
        CONSTRAINT CK_FreezeRequests_Status CHECK (Status IN (N'Pending', N'Approved', N'Rejected', N'Cancelled')),
    RequestedAt       DATETIME2          NOT NULL DEFAULT SYSUTCDATETIME(),
    ReviewedBy        INT                NULL
        CONSTRAINT FK_FreezeRequests_Staff REFERENCES dbo.Staff(StaffId),
    ReviewedAt        DATETIME2          NULL,
    ReviewNote        NVARCHAR(500)      NULL,
    CONSTRAINT CK_FreezeRequests_TargetId CHECK (
        (TargetType = N'Account' AND AccountId IS NOT NULL AND CardId IS NULL) OR
        (TargetType = N'Card'    AND CardId    IS NOT NULL AND AccountId IS NULL))
);

/* =====================================================================
   3. DEVICES, SESSIONS, SECURITY, NOTIFICATIONS
   ===================================================================== */

CREATE TABLE dbo.Devices (
    DeviceId          INT IDENTITY(1,1)  PRIMARY KEY,
    UserId            INT                NOT NULL
        CONSTRAINT FK_Devices_Users REFERENCES dbo.Users(UserId),
    DeviceName        NVARCHAR(100)      NOT NULL,      -- e.g. MacBook Pro, iPhone 15
    DeviceType        NVARCHAR(20)       NULL
        CONSTRAINT CK_Devices_Type CHECK (DeviceType IN (N'Desktop', N'Laptop', N'Phone', N'Tablet', N'Other')),
    OperatingSystem   NVARCHAR(50)       NULL,
    Fingerprint       NVARCHAR(255)      NOT NULL,
    IsTrusted         BIT                NOT NULL DEFAULT 0,
    IsPrimary         BIT                NOT NULL DEFAULT 0,
    LastLocation      NVARCHAR(100)      NULL,
    FirstSeenAt       DATETIME2          NOT NULL DEFAULT SYSUTCDATETIME(),
    LastActiveAt      DATETIME2          NULL,
    CONSTRAINT UQ_Devices_UserFingerprint UNIQUE (UserId, Fingerprint)
);
-- only one primary device per user
CREATE UNIQUE INDEX UX_Devices_OnePrimary ON dbo.Devices(UserId) WHERE IsPrimary = 1;

CREATE TABLE dbo.SecuritySettings (
    UserId              INT              PRIMARY KEY
        CONSTRAINT FK_SecuritySettings_Users REFERENCES dbo.Users(UserId),
    SmsLoginAlerts      BIT              NOT NULL DEFAULT 1,   -- SMS on every login
    TwoFactorEnabled    BIT              NOT NULL DEFAULT 1,
    BiometricEnabled    BIT              NOT NULL DEFAULT 0,
    UpdatedAt           DATETIME2        NOT NULL DEFAULT SYSUTCDATETIME()
);

CREATE TABLE dbo.LoginSessions (
    SessionId         BIGINT IDENTITY(1,1) PRIMARY KEY,
    UserId            INT                NOT NULL
        CONSTRAINT FK_LoginSessions_Users REFERENCES dbo.Users(UserId),
    DeviceId          INT                NULL
        CONSTRAINT FK_LoginSessions_Devices REFERENCES dbo.Devices(DeviceId),
    IpAddress         NVARCHAR(45)       NULL,
    Location          NVARCHAR(100)      NULL,
    NetworkType       NVARCHAR(30)       NULL,          -- e.g. Residential, VPN, Tor
    AuthMethod        NVARCHAR(30)       NULL,          -- Password, OTP, FIDO2
    IsRecognized      BIT                NOT NULL DEFAULT 1,
    IsSuccessful      BIT                NOT NULL DEFAULT 1,
    StartedAt         DATETIME2          NOT NULL DEFAULT SYSUTCDATETIME(),
    EndedAt           DATETIME2          NULL,
    RevokedAt         DATETIME2          NULL,
    RevokedBy         INT                NULL
        CONSTRAINT FK_LoginSessions_RevokedBy REFERENCES dbo.Users(UserId)
);

CREATE TABLE dbo.VerificationCodes (
    VerificationCodeId BIGINT IDENTITY(1,1) PRIMARY KEY,
    UserId            INT                NOT NULL
        CONSTRAINT FK_VerificationCodes_Users REFERENCES dbo.Users(UserId),
    Purpose           NVARCHAR(30)       NOT NULL
        CONSTRAINT CK_VerificationCodes_Purpose CHECK (Purpose IN (N'Login', N'PasswordReset', N'Transfer', N'PhoneChange')),
    CodeHash          NVARCHAR(255)      NOT NULL,
    SentTo            NVARCHAR(255)      NOT NULL,
    ExpiresAt         DATETIME2          NOT NULL,
    ConsumedAt        DATETIME2          NULL,
    Attempts          TINYINT            NOT NULL DEFAULT 0,
    CreatedAt         DATETIME2          NOT NULL DEFAULT SYSUTCDATETIME()
);

CREATE TABLE dbo.Notifications (
    NotificationId    BIGINT IDENTITY(1,1) PRIMARY KEY,
    UserId            INT                NOT NULL
        CONSTRAINT FK_Notifications_Users REFERENCES dbo.Users(UserId),
    Channel           NVARCHAR(10)       NOT NULL
        CONSTRAINT CK_Notifications_Channel CHECK (Channel IN (N'SMS', N'Email', N'InApp', N'Push')),
    NotificationType  NVARCHAR(30)       NOT NULL
        CONSTRAINT CK_Notifications_Type CHECK (NotificationType IN
            (N'LoginAlert', N'FraudConfirmation', N'OTP', N'BillReminder', N'BudgetAlert',
             N'FreezeRequestUpdate', N'TransferUpdate', N'General')),
    Recipient         NVARCHAR(255)      NOT NULL,      -- phone or email
    Message           NVARCHAR(1000)     NOT NULL,
    SessionId         BIGINT             NULL
        CONSTRAINT FK_Notifications_Sessions REFERENCES dbo.LoginSessions(SessionId),
    Status            NVARCHAR(20)       NOT NULL DEFAULT N'Queued'
        CONSTRAINT CK_Notifications_Status CHECK (Status IN (N'Queued', N'Sent', N'Delivered', N'Failed', N'Read')),
    CreatedAt         DATETIME2          NOT NULL DEFAULT SYSUTCDATETIME(),
    SentAt            DATETIME2          NULL
);

/* =====================================================================
   4. TRANSACTIONS, BENEFICIARIES, SPENDING, SUBSCRIPTIONS
   ===================================================================== */

CREATE TABLE dbo.Beneficiaries (
    BeneficiaryId     INT IDENTITY(1,1)  PRIMARY KEY,
    CustomerId        INT                NOT NULL
        CONSTRAINT FK_Beneficiaries_Customers REFERENCES dbo.Customers(CustomerId),
    FullName          NVARCHAR(150)      NOT NULL,
    BankName          NVARCHAR(150)      NULL,
    AccountOrIban     NVARCHAR(34)       NOT NULL,
    SwiftCode         NVARCHAR(11)       NULL,
    Country           CHAR(2)            NULL,
    IsVerified        BIT                NOT NULL DEFAULT 0,
    CreatedAt         DATETIME2          NOT NULL DEFAULT SYSUTCDATETIME()
);

CREATE TABLE dbo.SpendingCategories (
    CategoryId        INT IDENTITY(1,1)  PRIMARY KEY,
    Name              NVARCHAR(50)       NOT NULL UNIQUE  -- Food, Shopping, Transport, Bills, Subscriptions, Other
);

CREATE TABLE dbo.Transactions (
    TransactionId     BIGINT IDENTITY(1,1) PRIMARY KEY,
    TransactionRef    NVARCHAR(20)       NOT NULL UNIQUE,   -- e.g. TX-9024
    AccountId         INT                NOT NULL
        CONSTRAINT FK_Transactions_Accounts REFERENCES dbo.Accounts(AccountId),
    CardId            INT                NULL
        CONSTRAINT FK_Transactions_Cards REFERENCES dbo.Cards(CardId),
    BeneficiaryId     INT                NULL
        CONSTRAINT FK_Transactions_Beneficiaries REFERENCES dbo.Beneficiaries(BeneficiaryId),
    CounterAccountId  INT                NULL                  -- internal transfer between northBank accounts
        CONSTRAINT FK_Transactions_CounterAccount REFERENCES dbo.Accounts(AccountId),
    SessionId         BIGINT             NULL
        CONSTRAINT FK_Transactions_Sessions REFERENCES dbo.LoginSessions(SessionId),
    CategoryId        INT                NULL
        CONSTRAINT FK_Transactions_Categories REFERENCES dbo.SpendingCategories(CategoryId),
    Direction         NVARCHAR(6)        NOT NULL
        CONSTRAINT CK_Transactions_Direction CHECK (Direction IN (N'Debit', N'Credit')),
    TransactionType   NVARCHAR(20)       NOT NULL
        CONSTRAINT CK_Transactions_Type CHECK (TransactionType IN
            (N'Transfer', N'CardPayment', N'Deposit', N'Salary', N'Withdrawal', N'Subscription', N'Fee', N'Interest')),
    Rail              NVARCHAR(20)       NULL                  -- SWIFT, RTP, ACH, FedWire, POS
        CONSTRAINT CK_Transactions_Rail CHECK (Rail IN (N'Internal', N'SWIFT', N'RTP', N'ACH', N'FedWire', N'POS', N'ATM')),
    Amount            DECIMAL(18,2)      NOT NULL CONSTRAINT CK_Transactions_Amount CHECK (Amount > 0),
    Currency          CHAR(3)            NOT NULL DEFAULT 'USD',
    Fee               DECIMAL(18,2)      NOT NULL DEFAULT 0,
    Description       NVARCHAR(255)      NULL,
    CounterpartyName  NVARCHAR(150)      NULL,                -- e.g. Organic Market
    Status            NVARCHAR(20)       NOT NULL DEFAULT N'Pending'
        CONSTRAINT CK_Transactions_Status CHECK (Status IN
            (N'Pending', N'Completed', N'OnHold', N'Blocked', N'Cancelled', N'Failed')),
    CreatedAt         DATETIME2          NOT NULL DEFAULT SYSUTCDATETIME(),
    CompletedAt       DATETIME2          NULL
);
CREATE INDEX IX_Transactions_Account_Date ON dbo.Transactions(AccountId, CreatedAt DESC);

CREATE TABLE dbo.Budgets (
    BudgetId          INT IDENTITY(1,1)  PRIMARY KEY,
    CustomerId        INT                NOT NULL
        CONSTRAINT FK_Budgets_Customers REFERENCES dbo.Customers(CustomerId),
    CategoryId        INT                NULL                  -- NULL = whole monthly budget
        CONSTRAINT FK_Budgets_Categories REFERENCES dbo.SpendingCategories(CategoryId),
    BudgetMonth       DATE               NOT NULL,             -- first day of month
    Amount            DECIMAL(18,2)      NOT NULL CONSTRAINT CK_Budgets_Amount CHECK (Amount > 0),
    AlertAtPercent    TINYINT            NOT NULL DEFAULT 80,
    CONSTRAINT UQ_Budgets UNIQUE (CustomerId, CategoryId, BudgetMonth)
);

CREATE TABLE dbo.Subscriptions (
    SubscriptionId     INT IDENTITY(1,1) PRIMARY KEY,
    CustomerId         INT               NOT NULL
        CONSTRAINT FK_Subscriptions_Customers REFERENCES dbo.Customers(CustomerId),
    AccountId          INT               NOT NULL
        CONSTRAINT FK_Subscriptions_Accounts REFERENCES dbo.Accounts(AccountId),
    CategoryId         INT               NULL
        CONSTRAINT FK_Subscriptions_Categories REFERENCES dbo.SpendingCategories(CategoryId),
    ServiceName        NVARCHAR(100)     NOT NULL,
    Amount             DECIMAL(18,2)     NOT NULL,
    BillingCycle       NVARCHAR(10)      NOT NULL DEFAULT N'Monthly'
        CONSTRAINT CK_Subscriptions_Cycle CHECK (BillingCycle IN (N'Weekly', N'Monthly', N'Yearly')),
    NextPaymentDate    DATE              NOT NULL,
    ReminderDaysBefore TINYINT           NULL,
    AutoPay            BIT               NOT NULL DEFAULT 1,
    IsAutoDetected     BIT               NOT NULL DEFAULT 0,  -- detected from recurring payments
    Status             NVARCHAR(20)      NOT NULL DEFAULT N'Active'
        CONSTRAINT CK_Subscriptions_Status CHECK (Status IN (N'Active', N'Paused', N'Cancelled')),
    CreatedAt          DATETIME2         NOT NULL DEFAULT SYSUTCDATETIME()
);

/* =====================================================================
   5. ATM & BRANCH LOCATOR
   ===================================================================== */

CREATE TABLE dbo.Atms (
    AtmId             INT IDENTITY(1,1)  PRIMARY KEY,
    BranchId          INT                NULL
        CONSTRAINT FK_Atms_Branches REFERENCES dbo.Branches(BranchId),
    Name              NVARCHAR(100)      NOT NULL,
    City              NVARCHAR(100)      NOT NULL,
    Area              NVARCHAR(100)      NULL,
    Latitude          DECIMAL(9,6)       NULL,
    Longitude         DECIMAL(9,6)       NULL,
    Is24Hours         BIT                NOT NULL DEFAULT 0,
    IsActive          BIT                NOT NULL DEFAULT 1
);

-- Opening hours for a branch or an ATM
CREATE TABLE dbo.OpeningHours (
    OpeningHoursId    INT IDENTITY(1,1)  PRIMARY KEY,
    BranchId          INT                NULL
        CONSTRAINT FK_OpeningHours_Branches REFERENCES dbo.Branches(BranchId),
    AtmId             INT                NULL
        CONSTRAINT FK_OpeningHours_Atms REFERENCES dbo.Atms(AtmId),
    DayOfWeek         TINYINT            NOT NULL CONSTRAINT CK_OpeningHours_Day CHECK (DayOfWeek BETWEEN 1 AND 7),
    OpensAt           TIME(0)            NULL,
    ClosesAt          TIME(0)            NULL,
    IsClosed          BIT                NOT NULL DEFAULT 0,
    CONSTRAINT CK_OpeningHours_Target CHECK (
        (BranchId IS NOT NULL AND AtmId IS NULL) OR (BranchId IS NULL AND AtmId IS NOT NULL))
);

/* =====================================================================
   6. MULTI-LLM FRAUD DETECTION
   ===================================================================== */

-- Fraud classifier + LLMs (Falcon, Llama, Mistral)
CREATE TABLE dbo.FraudModels (
    ModelId           INT IDENTITY(1,1)  PRIMARY KEY,
    Name              NVARCHAR(50)       NOT NULL,
    Version           NVARCHAR(20)       NOT NULL,
    ModelKind         NVARCHAR(20)       NOT NULL
        CONSTRAINT CK_FraudModels_Kind CHECK (ModelKind IN (N'Classifier', N'LLM')),
    Provider          NVARCHAR(50)       NULL,
    IsActive          BIT                NOT NULL DEFAULT 1,
    CONSTRAINT UQ_FraudModels UNIQUE (Name, Version)
);

-- Detection thresholds edited on the Fraud rules page
CREATE TABLE dbo.FraudRules (
    RuleId                 INT IDENTITY(1,1) PRIMARY KEY,
    Name                   NVARCHAR(100)     NOT NULL UNIQUE,
    RiskScoreThreshold     DECIMAL(4,3)      NOT NULL CONSTRAINT CK_FraudRules_Risk CHECK (RiskScoreThreshold BETWEEN 0 AND 1),
    AmountThreshold        DECIMAL(18,2)     NULL,
    VelocityCount          INT               NULL,   -- transfers within window
    VelocityWindowMinutes  INT               NULL,
    IsActive               BIT               NOT NULL DEFAULT 1,
    UpdatedAt              DATETIME2         NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedBy              INT               NULL
        CONSTRAINT FK_FraudRules_Staff REFERENCES dbo.Staff(StaffId)
);

CREATE TABLE dbo.FraudRuleChanges (
    RuleChangeId      INT IDENTITY(1,1)  PRIMARY KEY,
    RuleId            INT                NOT NULL
        CONSTRAINT FK_FraudRuleChanges_Rules REFERENCES dbo.FraudRules(RuleId),
    FieldName         NVARCHAR(50)       NOT NULL,
    OldValue          NVARCHAR(100)      NULL,
    NewValue          NVARCHAR(100)      NULL,
    Reason            NVARCHAR(500)      NOT NULL,
    ChangedBy         INT                NOT NULL
        CONSTRAINT FK_FraudRuleChanges_Staff REFERENCES dbo.Staff(StaffId),
    ChangedAt         DATETIME2          NOT NULL DEFAULT SYSUTCDATETIME()
);

-- One row per model per transaction (classifier score + each LLM's view)
CREATE TABLE dbo.FraudAssessments (
    AssessmentId      BIGINT IDENTITY(1,1) PRIMARY KEY,
    TransactionId     BIGINT             NOT NULL
        CONSTRAINT FK_FraudAssessments_Transactions REFERENCES dbo.Transactions(TransactionId),
    ModelId           INT                NOT NULL
        CONSTRAINT FK_FraudAssessments_Models REFERENCES dbo.FraudModels(ModelId),
    RiskScore         DECIMAL(4,3)       NOT NULL CONSTRAINT CK_FraudAssessments_Risk CHECK (RiskScore BETWEEN 0 AND 1),
    RiskLevel         NVARCHAR(10)       NOT NULL
        CONSTRAINT CK_FraudAssessments_Level CHECK (RiskLevel IN (N'Low', N'Medium', N'High', N'Critical')),
    Confidence        DECIMAL(5,2)       NULL,          -- percent
    Reasoning         NVARCHAR(MAX)      NULL,          -- LLM explanation
    Recommendation    NVARCHAR(500)      NULL,
    AssessedAt        DATETIME2          NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT UQ_FraudAssessments UNIQUE (TransactionId, ModelId)
);

-- Factor weights per assessment (e.g. Tor proxy +0.42)
CREATE TABLE dbo.AssessmentFactors (
    FactorId          BIGINT IDENTITY(1,1) PRIMARY KEY,
    AssessmentId      BIGINT             NOT NULL
        CONSTRAINT FK_AssessmentFactors_Assessments REFERENCES dbo.FraudAssessments(AssessmentId) ON DELETE CASCADE,
    FactorName        NVARCHAR(100)      NOT NULL,
    Weight            DECIMAL(4,3)       NOT NULL
);

-- Transactions flagged into the ledger / live stream
CREATE TABLE dbo.FraudAlerts (
    AlertId           BIGINT IDENTITY(1,1) PRIMARY KEY,
    TransactionId     BIGINT             NOT NULL UNIQUE
        CONSTRAINT FK_FraudAlerts_Transactions REFERENCES dbo.Transactions(TransactionId),
    RuleId            INT                NULL
        CONSTRAINT FK_FraudAlerts_Rules REFERENCES dbo.FraudRules(RuleId),
    CombinedRiskScore DECIMAL(4,3)       NOT NULL,
    RiskLevel         NVARCHAR(10)       NOT NULL
        CONSTRAINT CK_FraudAlerts_Level CHECK (RiskLevel IN (N'Low', N'Medium', N'High', N'Critical')),
    Indicators        NVARCHAR(255)      NULL,          -- e.g. Tor · Velocity
    Status            NVARCHAR(20)       NOT NULL DEFAULT N'Pending'
        CONSTRAINT CK_FraudAlerts_Status CHECK (Status IN (N'Pending', N'InReview', N'Cleared', N'Confirmed', N'FalsePositive')),
    FlaggedAt         DATETIME2          NOT NULL DEFAULT SYSUTCDATETIME()
);

CREATE TABLE dbo.WatchlistChecks (
    WatchlistCheckId  BIGINT IDENTITY(1,1) PRIMARY KEY,
    BeneficiaryId     INT                NOT NULL
        CONSTRAINT FK_WatchlistChecks_Beneficiaries REFERENCES dbo.Beneficiaries(BeneficiaryId),
    ListName          NVARCHAR(50)       NOT NULL,      -- e.g. OFAC
    Result            NVARCHAR(20)       NOT NULL
        CONSTRAINT CK_WatchlistChecks_Result CHECK (Result IN (N'Clear', N'PossibleMatch', N'Matched')),
    CheckedAt         DATETIME2          NOT NULL DEFAULT SYSUTCDATETIME()
);

-- Customer "Was this you?" responses
CREATE TABLE dbo.CustomerConfirmations (
    ConfirmationId    BIGINT IDENTITY(1,1) PRIMARY KEY,
    TransactionId     BIGINT             NOT NULL
        CONSTRAINT FK_CustomerConfirmations_Transactions REFERENCES dbo.Transactions(TransactionId),
    CustomerId        INT                NOT NULL
        CONSTRAINT FK_CustomerConfirmations_Customers REFERENCES dbo.Customers(CustomerId),
    NotificationId    BIGINT             NULL
        CONSTRAINT FK_CustomerConfirmations_Notifications REFERENCES dbo.Notifications(NotificationId),
    Response          NVARCHAR(20)       NOT NULL DEFAULT N'Awaiting'
        CONSTRAINT CK_CustomerConfirmations_Response CHECK (Response IN (N'Awaiting', N'Recognized', N'NotRecognized')),
    FreezeRequestId   INT                NULL           -- set when customer chose "No, secure my account"
        CONSTRAINT FK_CustomerConfirmations_Freeze REFERENCES dbo.FreezeRequests(FreezeRequestId),
    RequestedAt       DATETIME2          NOT NULL DEFAULT SYSUTCDATETIME(),
    RespondedAt       DATETIME2          NULL
);

-- Investigation cases (duty cases / dossiers)
CREATE TABLE dbo.FraudCases (
    CaseId            INT IDENTITY(1,1)  PRIMARY KEY,
    CaseNumber        NVARCHAR(20)       NOT NULL UNIQUE,   -- e.g. #8812
    AlertId           BIGINT             NOT NULL
        CONSTRAINT FK_FraudCases_Alerts REFERENCES dbo.FraudAlerts(AlertId),
    CustomerId        INT                NOT NULL
        CONSTRAINT FK_FraudCases_Customers REFERENCES dbo.Customers(CustomerId),
    AssignedTo        INT                NULL
        CONSTRAINT FK_FraudCases_Staff REFERENCES dbo.Staff(StaffId),
    Stage             NVARCHAR(20)       NOT NULL DEFAULT N'Investigation'
        CONSTRAINT CK_FraudCases_Stage CHECK (Stage IN (N'Investigation', N'Assessment', N'Decision', N'Closed')),
    Priority          NVARCHAR(10)       NOT NULL DEFAULT N'Medium'
        CONSTRAINT CK_FraudCases_Priority CHECK (Priority IN (N'Low', N'Medium', N'High', N'Critical')),
    IncidentSummary   NVARCHAR(255)      NULL,          -- e.g. SWIFT · Tor
    Disposition       NVARCHAR(30)       NULL,          -- e.g. Auto-hold
    IsEscalated       BIT                NOT NULL DEFAULT 0,
    SlaDueAt          DATETIME2          NULL,
    OpenedAt          DATETIME2          NOT NULL DEFAULT SYSUTCDATETIME(),
    ClosedAt          DATETIME2          NULL
);

CREATE TABLE dbo.CaseTimelineEvents (
    EventId           BIGINT IDENTITY(1,1) PRIMARY KEY,
    CaseId            INT                NOT NULL
        CONSTRAINT FK_CaseTimeline_Cases REFERENCES dbo.FraudCases(CaseId) ON DELETE CASCADE,
    SessionId         BIGINT             NULL
        CONSTRAINT FK_CaseTimeline_Sessions REFERENCES dbo.LoginSessions(SessionId),
    EventAt           DATETIME2          NOT NULL,
    EventType         NVARCHAR(30)       NOT NULL,      -- Login, WireInitiated, Note, StageChange...
    Description       NVARCHAR(500)      NOT NULL,
    CreatedBy         INT                NULL
        CONSTRAINT FK_CaseTimeline_Staff REFERENCES dbo.Staff(StaffId)
);

CREATE TABLE dbo.CaseEvidence (
    EvidenceId        BIGINT IDENTITY(1,1) PRIMARY KEY,
    CaseId            INT                NOT NULL
        CONSTRAINT FK_CaseEvidence_Cases REFERENCES dbo.FraudCases(CaseId) ON DELETE CASCADE,
    EvidenceType      NVARCHAR(30)       NOT NULL,      -- Telemetry, Screenshot, WatchlistResult, Note
    Description       NVARCHAR(1000)     NULL,
    FileUrl           NVARCHAR(500)      NULL,
    AddedBy           INT                NOT NULL
        CONSTRAINT FK_CaseEvidence_Staff REFERENCES dbo.Staff(StaffId),
    AddedAt           DATETIME2          NOT NULL DEFAULT SYSUTCDATETIME()
);

-- Final analyst decision (decision desk)
CREATE TABLE dbo.CaseDecisions (
    DecisionId        INT IDENTITY(1,1)  PRIMARY KEY,
    CaseId            INT                NOT NULL
        CONSTRAINT FK_CaseDecisions_Cases REFERENCES dbo.FraudCases(CaseId),
    DecidedBy         INT                NOT NULL
        CONSTRAINT FK_CaseDecisions_Staff REFERENCES dbo.Staff(StaffId),
    Decision          NVARCHAR(10)       NOT NULL
        CONSTRAINT CK_CaseDecisions_Decision CHECK (Decision IN (N'Approve', N'Reject', N'Hold')),
    Reason            NVARCHAR(1000)     NOT NULL,
    LockAccount       BIT                NOT NULL DEFAULT 0,
    DecidedAt         DATETIME2          NOT NULL DEFAULT SYSUTCDATETIME()
);

/* =====================================================================
   7. REPORTS, MODEL PERFORMANCE, AUDIT
   ===================================================================== */

CREATE TABLE dbo.ModelPerformance (
    PerformanceId     INT IDENTITY(1,1)  PRIMARY KEY,
    ModelId           INT                NOT NULL
        CONSTRAINT FK_ModelPerformance_Models REFERENCES dbo.FraudModels(ModelId),
    PeriodStart       DATE               NOT NULL,
    PeriodEnd         DATE               NOT NULL,
    SampleSize        INT                NOT NULL,
    PrecisionPct      DECIMAL(5,2)       NULL,
    RecallPct         DECIMAL(5,2)       NULL,
    FalsePositivePct  DECIMAL(5,2)       NULL,
    CONSTRAINT UQ_ModelPerformance UNIQUE (ModelId, PeriodStart, PeriodEnd)
);

CREATE TABLE dbo.Reports (
    ReportId          INT IDENTITY(1,1)  PRIMARY KEY,
    Title             NVARCHAR(150)      NOT NULL,      -- e.g. SAR Package #2026-Q1
    ReportType        NVARCHAR(30)       NOT NULL
        CONSTRAINT CK_Reports_Type CHECK (ReportType IN (N'SAR', N'DutySummary', N'FraudTrend', N'ModelComparison', N'Other')),
    Format            NVARCHAR(10)       NOT NULL
        CONSTRAINT CK_Reports_Format CHECK (Format IN (N'XML', N'CSV', N'PDF')),
    PeriodStart       DATE               NULL,
    PeriodEnd         DATE               NULL,
    FileUrl           NVARCHAR(500)      NULL,
    GeneratedBy       INT                NOT NULL
        CONSTRAINT FK_Reports_Staff REFERENCES dbo.Staff(StaffId),
    GeneratedAt       DATETIME2          NOT NULL DEFAULT SYSUTCDATETIME()
);

-- Cases (dossiers) included in a report
CREATE TABLE dbo.ReportCases (
    ReportId          INT                NOT NULL
        CONSTRAINT FK_ReportCases_Reports REFERENCES dbo.Reports(ReportId) ON DELETE CASCADE,
    CaseId            INT                NOT NULL
        CONSTRAINT FK_ReportCases_Cases REFERENCES dbo.FraudCases(CaseId),
    CONSTRAINT PK_ReportCases PRIMARY KEY (ReportId, CaseId)
);

-- Admin/manager actions: suspend, delete, approve freeze, add agent...
CREATE TABLE dbo.AuditLog (
    AuditId           BIGINT IDENTITY(1,1) PRIMARY KEY,
    UserId            INT                NULL
        CONSTRAINT FK_AuditLog_Users REFERENCES dbo.Users(UserId),
    Action            NVARCHAR(50)       NOT NULL,
    EntityType        NVARCHAR(50)       NOT NULL,
    EntityId          NVARCHAR(50)       NULL,
    Details           NVARCHAR(MAX)      NULL,
    IpAddress         NVARCHAR(45)       NULL,
    CreatedAt         DATETIME2          NOT NULL DEFAULT SYSUTCDATETIME()
);
CREATE INDEX IX_AuditLog_Entity ON dbo.AuditLog(EntityType, EntityId);
GO
