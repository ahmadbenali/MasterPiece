# northBank database: schema diagram

Every table with its columns, SQL Server types and keys, split by module. Tables from another module are shown with their primary key only.

- `PK` primary key, `FK` foreign key, `UK` unique, `NULL` nullable column

## Users and roles

```mermaid
erDiagram
    Users {
        int UserId PK
        nvarchar(255) Email UK
        nvarchar(255) PasswordHash
        nvarchar(150) FullName
        nvarchar(100) DisplayName "NULL"
        nvarchar(30) PhoneNumber "NULL"
        nvarchar(500) ProfilePhotoUrl "NULL"
        nvarchar(20) Role
        nvarchar(20) Status
        datetime2 CreatedAt
        datetime2 UpdatedAt "NULL"
        datetime2 LastLoginAt "NULL"
    }
    Staff {
        int StaffId PK,FK
        nvarchar(20) EmployeeCode UK
        int ManagerId FK "NULL"
        int BranchId FK "NULL"
        tinyint ClearanceLevel
        nvarchar(100) SecurityKeyName "NULL"
        bit IsOnDuty
        date HiredAt "NULL"
    }
    Customers {
        int CustomerId PK,FK
        nvarchar(20) CustomerNumber UK
        nvarchar(20) CustomerType
        nvarchar(30) Tier
        nvarchar(50) NationalId "NULL"
        date DateOfBirth "NULL"
        nvarchar(255) Address "NULL"
        int HomeBranchId FK "NULL"
        int RelationshipManagerId FK "NULL"
    }
    Branches {
        int BranchId PK
        nvarchar(100) Name
        nvarchar(100) City
        nvarchar(100) Area "NULL"
        nvarchar(255) Address "NULL"
        decimal Latitude "(9,6) NULL"
        decimal Longitude "(9,6) NULL"
        nvarchar(30) Phone "NULL"
    }
    Accounts {
        int AccountId PK "other module"
    }
    Atms {
        int AtmId PK "other module"
    }
    AuditLog {
        bigint AuditId PK "other module"
    }
    Beneficiaries {
        int BeneficiaryId PK "other module"
    }
    Budgets {
        int BudgetId PK "other module"
    }
    CaseDecisions {
        int DecisionId PK "other module"
    }
    CaseEvidence {
        bigint EvidenceId PK "other module"
    }
    CaseTimelineEvents {
        bigint EventId PK "other module"
    }
    CustomerConfirmations {
        bigint ConfirmationId PK "other module"
    }
    Devices {
        int DeviceId PK "other module"
    }
    FraudCases {
        int CaseId PK "other module"
    }
    FraudRuleChanges {
        int RuleChangeId PK "other module"
    }
    FraudRules {
        int RuleId PK "other module"
    }
    FreezeRequests {
        int FreezeRequestId PK "other module"
    }
    LoginSessions {
        bigint SessionId PK "other module"
    }
    Notifications {
        bigint NotificationId PK "other module"
    }
    OpeningHours {
        int OpeningHoursId PK "other module"
    }
    Reports {
        int ReportId PK "other module"
    }
    SecuritySettings {
        int UserId PK "other module"
    }
    Subscriptions {
        int SubscriptionId PK "other module"
    }
    TransferLimits {
        int CustomerId PK "other module"
    }
    VerificationCodes {
        bigint VerificationCodeId PK "other module"
    }
    Customers ||--o{ Accounts : "owns"
    Branches |o--o{ Atms : "hosts"
    Users |o--o{ AuditLog : "performs"
    Customers ||--o{ Beneficiaries : "saves"
    Customers ||--o{ Budgets : "sets"
    Staff ||--o{ CaseDecisions : "decides"
    Staff ||--o{ CaseEvidence : "adds"
    Staff |o--o{ CaseTimelineEvents : "logs"
    Customers ||--o{ CustomerConfirmations : "answers"
    Users ||--o| Customers : "is a"
    Branches |o--o{ Customers : "home of"
    Staff |o--o{ Customers : "manages relationship"
    Users ||--o{ Devices : "uses"
    Customers ||--o{ FraudCases : "involved in"
    Staff |o--o{ FraudCases : "assigned"
    Staff ||--o{ FraudRuleChanges : "changes"
    Staff |o--o{ FraudRules : "updates"
    Customers ||--o{ FreezeRequests : "requests"
    Staff |o--o{ FreezeRequests : "approves"
    Users ||--o{ LoginSessions : "logs in"
    Users |o--o{ LoginSessions : "revokes"
    Users ||--o{ Notifications : "receives"
    Branches |o--o{ OpeningHours : "opens"
    Staff ||--o{ Reports : "generates"
    Users ||--o| SecuritySettings : "configures"
    Users ||--o| Staff : "is a"
    Staff |o--o{ Staff : "manages"
    Branches |o--o{ Staff : "employs"
    Customers ||--o{ Subscriptions : "subscribes"
    Customers ||--o| TransferLimits : "sets"
    Users ||--o{ VerificationCodes : "verifies with"
```

## Accounts, cards and transfers

```mermaid
erDiagram
    Accounts {
        int AccountId PK
        int CustomerId FK
        nvarchar(34) AccountNumber UK
        nvarchar(34) Iban UK "NULL"
        nvarchar(20) AccountType
        nvarchar(60) Nickname "NULL"
        char(3) Currency
        decimal Balance "(18,2)"
        decimal InterestRateApy "(5,2) NULL"
        decimal InterestAccrued "(18,2)"
        decimal DailyWireLimit "(18,2) NULL"
        nvarchar(20) Status
        datetime2 OpenedAt
        datetime2 ClosedAt "NULL"
    }
    Cards {
        int CardId PK
        int AccountId FK
        nvarchar(100) CardToken UK
        char(4) Last4
        nvarchar(20) CardType
        nvarchar(30) CardTier "NULL"
        nvarchar(150) HolderName
        tinyint ExpiryMonth
        smallint ExpiryYear
        nvarchar(20) Status
        bit OnlinePaymentsEnabled
        bit ContactlessEnabled
        decimal DailySpendingLimit "(18,2) NULL"
        datetime2 IssuedAt
    }
    TransferLimits {
        int CustomerId PK,FK
        decimal DailyLimit "(18,2)"
        decimal PerTransferLimit "(18,2)"
        datetime2 UpdatedAt
    }
    FreezeRequests {
        int FreezeRequestId PK
        int CustomerId FK
        nvarchar(10) TargetType
        int AccountId FK "NULL"
        int CardId FK "NULL"
        nvarchar(500) Reason "NULL"
        nvarchar(20) Status
        datetime2 RequestedAt
        int ReviewedBy FK "NULL"
        datetime2 ReviewedAt "NULL"
        nvarchar(500) ReviewNote "NULL"
    }
    Beneficiaries {
        int BeneficiaryId PK
        int CustomerId FK
        nvarchar(150) FullName
        nvarchar(150) BankName "NULL"
        nvarchar(34) AccountOrIban
        nvarchar(11) SwiftCode "NULL"
        char(2) Country "NULL"
        bit IsVerified
        datetime2 CreatedAt
    }
    Transactions {
        bigint TransactionId PK
        nvarchar(20) TransactionRef UK
        int AccountId FK
        int CardId FK "NULL"
        int BeneficiaryId FK "NULL"
        int CounterAccountId FK "NULL"
        bigint SessionId FK "NULL"
        int CategoryId FK "NULL"
        nvarchar(6) Direction
        nvarchar(20) TransactionType
        nvarchar(20) Rail "NULL"
        decimal Amount "(18,2)"
        char(3) Currency
        decimal Fee "(18,2)"
        nvarchar(255) Description "NULL"
        nvarchar(150) CounterpartyName "NULL"
        nvarchar(20) Status
        datetime2 CreatedAt
        datetime2 CompletedAt "NULL"
    }
    SpendingCategories {
        int CategoryId PK
        nvarchar(50) Name UK
    }
    Budgets {
        int BudgetId PK
        int CustomerId FK
        int CategoryId FK "NULL"
        date BudgetMonth
        decimal Amount "(18,2)"
        tinyint AlertAtPercent
    }
    Subscriptions {
        int SubscriptionId PK
        int CustomerId FK
        int AccountId FK
        int CategoryId FK "NULL"
        nvarchar(100) ServiceName
        decimal Amount "(18,2)"
        nvarchar(10) BillingCycle
        date NextPaymentDate
        tinyint ReminderDaysBefore "NULL"
        bit AutoPay
        bit IsAutoDetected
        nvarchar(20) Status
        datetime2 CreatedAt
    }
    CustomerConfirmations {
        bigint ConfirmationId PK "other module"
    }
    Customers {
        int CustomerId PK "other module"
    }
    FraudAlerts {
        bigint AlertId PK "other module"
    }
    FraudAssessments {
        bigint AssessmentId PK "other module"
    }
    LoginSessions {
        bigint SessionId PK "other module"
    }
    Staff {
        int StaffId PK "other module"
    }
    WatchlistChecks {
        bigint WatchlistCheckId PK "other module"
    }
    Customers ||--o{ Accounts : "owns"
    Customers ||--o{ Beneficiaries : "saves"
    Customers ||--o{ Budgets : "sets"
    SpendingCategories |o--o{ Budgets : "limits"
    Accounts ||--o{ Cards : "issues"
    Transactions ||--o{ CustomerConfirmations : "needs confirmation"
    FreezeRequests |o--o{ CustomerConfirmations : "triggers"
    Transactions ||--o| FraudAlerts : "flagged as"
    Transactions ||--o{ FraudAssessments : "assessed by"
    Customers ||--o{ FreezeRequests : "requests"
    Accounts |o--o{ FreezeRequests : "freeze target"
    Cards |o--o{ FreezeRequests : "freeze target"
    Staff |o--o{ FreezeRequests : "approves"
    Customers ||--o{ Subscriptions : "subscribes"
    Accounts ||--o{ Subscriptions : "pays"
    SpendingCategories |o--o{ Subscriptions : "categorizes"
    Accounts ||--o{ Transactions : "records"
    Cards |o--o{ Transactions : "pays with"
    Beneficiaries |o--o{ Transactions : "receives"
    Accounts |o--o{ Transactions : "counterparty"
    LoginSessions |o--o{ Transactions : "initiated in"
    SpendingCategories |o--o{ Transactions : "categorizes"
    Customers ||--o| TransferLimits : "sets"
    Beneficiaries ||--o{ WatchlistChecks : "screened by"
```

## Devices, sessions and notifications

```mermaid
erDiagram
    Devices {
        int DeviceId PK
        int UserId FK
        nvarchar(100) DeviceName
        nvarchar(20) DeviceType "NULL"
        nvarchar(50) OperatingSystem "NULL"
        nvarchar(255) Fingerprint
        bit IsTrusted
        bit IsPrimary
        nvarchar(100) LastLocation "NULL"
        datetime2 FirstSeenAt
        datetime2 LastActiveAt "NULL"
    }
    SecuritySettings {
        int UserId PK,FK
        bit SmsLoginAlerts
        bit TwoFactorEnabled
        bit BiometricEnabled
        datetime2 UpdatedAt
    }
    LoginSessions {
        bigint SessionId PK
        int UserId FK
        int DeviceId FK "NULL"
        nvarchar(45) IpAddress "NULL"
        nvarchar(100) Location "NULL"
        nvarchar(30) NetworkType "NULL"
        nvarchar(30) AuthMethod "NULL"
        bit IsRecognized
        bit IsSuccessful
        datetime2 StartedAt
        datetime2 EndedAt "NULL"
        datetime2 RevokedAt "NULL"
        int RevokedBy FK "NULL"
    }
    VerificationCodes {
        bigint VerificationCodeId PK
        int UserId FK
        nvarchar(30) Purpose
        nvarchar(255) CodeHash
        nvarchar(255) SentTo
        datetime2 ExpiresAt
        datetime2 ConsumedAt "NULL"
        tinyint Attempts
        datetime2 CreatedAt
    }
    Notifications {
        bigint NotificationId PK
        int UserId FK
        nvarchar(10) Channel
        nvarchar(30) NotificationType
        nvarchar(255) Recipient
        nvarchar(1000) Message
        bigint SessionId FK "NULL"
        nvarchar(20) Status
        datetime2 CreatedAt
        datetime2 SentAt "NULL"
    }
    CaseTimelineEvents {
        bigint EventId PK "other module"
    }
    CustomerConfirmations {
        bigint ConfirmationId PK "other module"
    }
    Transactions {
        bigint TransactionId PK "other module"
    }
    Users {
        int UserId PK "other module"
    }
    LoginSessions |o--o{ CaseTimelineEvents : "appears in"
    Notifications |o--o{ CustomerConfirmations : "delivers"
    Users ||--o{ Devices : "uses"
    Users ||--o{ LoginSessions : "logs in"
    Devices |o--o{ LoginSessions : "from"
    Users |o--o{ LoginSessions : "revokes"
    Users ||--o{ Notifications : "receives"
    LoginSessions |o--o{ Notifications : "login SMS"
    Users ||--o| SecuritySettings : "configures"
    LoginSessions |o--o{ Transactions : "initiated in"
    Users ||--o{ VerificationCodes : "verifies with"
```

## Multi-LLM fraud detection

```mermaid
erDiagram
    FraudModels {
        int ModelId PK
        nvarchar(50) Name
        nvarchar(20) Version
        nvarchar(20) ModelKind
        nvarchar(50) Provider "NULL"
        bit IsActive
    }
    FraudRules {
        int RuleId PK
        nvarchar(100) Name UK
        decimal RiskScoreThreshold "(4,3)"
        decimal AmountThreshold "(18,2) NULL"
        int VelocityCount "NULL"
        int VelocityWindowMinutes "NULL"
        bit IsActive
        datetime2 UpdatedAt
        int UpdatedBy FK "NULL"
    }
    FraudRuleChanges {
        int RuleChangeId PK
        int RuleId FK
        nvarchar(50) FieldName
        nvarchar(100) OldValue "NULL"
        nvarchar(100) NewValue "NULL"
        nvarchar(500) Reason
        int ChangedBy FK
        datetime2 ChangedAt
    }
    FraudAssessments {
        bigint AssessmentId PK
        bigint TransactionId FK
        int ModelId FK
        decimal RiskScore "(4,3)"
        nvarchar(10) RiskLevel
        decimal Confidence "(5,2) NULL"
        nvarchar(MAX) Reasoning "NULL"
        nvarchar(500) Recommendation "NULL"
        datetime2 AssessedAt
    }
    AssessmentFactors {
        bigint FactorId PK
        bigint AssessmentId FK
        nvarchar(100) FactorName
        decimal Weight "(4,3)"
    }
    FraudAlerts {
        bigint AlertId PK
        bigint TransactionId FK,UK
        int RuleId FK "NULL"
        decimal CombinedRiskScore "(4,3)"
        nvarchar(10) RiskLevel
        nvarchar(255) Indicators "NULL"
        nvarchar(20) Status
        datetime2 FlaggedAt
    }
    WatchlistChecks {
        bigint WatchlistCheckId PK
        int BeneficiaryId FK
        nvarchar(50) ListName
        nvarchar(20) Result
        datetime2 CheckedAt
    }
    CustomerConfirmations {
        bigint ConfirmationId PK
        bigint TransactionId FK
        int CustomerId FK
        bigint NotificationId FK "NULL"
        nvarchar(20) Response
        int FreezeRequestId FK "NULL"
        datetime2 RequestedAt
        datetime2 RespondedAt "NULL"
    }
    FraudCases {
        int CaseId PK
        nvarchar(20) CaseNumber UK
        bigint AlertId FK
        int CustomerId FK
        int AssignedTo FK "NULL"
        nvarchar(20) Stage
        nvarchar(10) Priority
        nvarchar(255) IncidentSummary "NULL"
        nvarchar(30) Disposition "NULL"
        bit IsEscalated
        datetime2 SlaDueAt "NULL"
        datetime2 OpenedAt
        datetime2 ClosedAt "NULL"
    }
    CaseTimelineEvents {
        bigint EventId PK
        int CaseId FK
        bigint SessionId FK "NULL"
        datetime2 EventAt
        nvarchar(30) EventType
        nvarchar(500) Description
        int CreatedBy FK "NULL"
    }
    CaseEvidence {
        bigint EvidenceId PK
        int CaseId FK
        nvarchar(30) EvidenceType
        nvarchar(1000) Description "NULL"
        nvarchar(500) FileUrl "NULL"
        int AddedBy FK
        datetime2 AddedAt
    }
    CaseDecisions {
        int DecisionId PK
        int CaseId FK
        int DecidedBy FK
        nvarchar(10) Decision
        nvarchar(1000) Reason
        bit LockAccount
        datetime2 DecidedAt
    }
    Beneficiaries {
        int BeneficiaryId PK "other module"
    }
    Customers {
        int CustomerId PK "other module"
    }
    FreezeRequests {
        int FreezeRequestId PK "other module"
    }
    LoginSessions {
        bigint SessionId PK "other module"
    }
    ModelPerformance {
        int PerformanceId PK "other module"
    }
    Notifications {
        bigint NotificationId PK "other module"
    }
    ReportCases {
        int ReportId PK "other module"
    }
    Staff {
        int StaffId PK "other module"
    }
    Transactions {
        bigint TransactionId PK "other module"
    }
    FraudAssessments ||--o{ AssessmentFactors : "explained by"
    FraudCases ||--o{ CaseDecisions : "resolved by"
    Staff ||--o{ CaseDecisions : "decides"
    FraudCases ||--o{ CaseEvidence : "supported by"
    Staff ||--o{ CaseEvidence : "adds"
    FraudCases ||--o{ CaseTimelineEvents : "tracks"
    LoginSessions |o--o{ CaseTimelineEvents : "appears in"
    Staff |o--o{ CaseTimelineEvents : "logs"
    Transactions ||--o{ CustomerConfirmations : "needs confirmation"
    Customers ||--o{ CustomerConfirmations : "answers"
    Notifications |o--o{ CustomerConfirmations : "delivers"
    FreezeRequests |o--o{ CustomerConfirmations : "triggers"
    Transactions ||--o| FraudAlerts : "flagged as"
    FraudRules |o--o{ FraudAlerts : "raises"
    Transactions ||--o{ FraudAssessments : "assessed by"
    FraudModels ||--o{ FraudAssessments : "produces"
    FraudAlerts ||--o{ FraudCases : "opens"
    Customers ||--o{ FraudCases : "involved in"
    Staff |o--o{ FraudCases : "assigned"
    FraudRules ||--o{ FraudRuleChanges : "history"
    Staff ||--o{ FraudRuleChanges : "changes"
    Staff |o--o{ FraudRules : "updates"
    FraudModels ||--o{ ModelPerformance : "measured by"
    FraudCases ||--o{ ReportCases : "included in"
    Beneficiaries ||--o{ WatchlistChecks : "screened by"
```

## Reports, audit and ATM locator

```mermaid
erDiagram
    ModelPerformance {
        int PerformanceId PK
        int ModelId FK
        date PeriodStart
        date PeriodEnd
        int SampleSize
        decimal PrecisionPct "(5,2) NULL"
        decimal RecallPct "(5,2) NULL"
        decimal FalsePositivePct "(5,2) NULL"
    }
    Reports {
        int ReportId PK
        nvarchar(150) Title
        nvarchar(30) ReportType
        nvarchar(10) Format
        date PeriodStart "NULL"
        date PeriodEnd "NULL"
        nvarchar(500) FileUrl "NULL"
        int GeneratedBy FK
        datetime2 GeneratedAt
    }
    ReportCases {
        int ReportId PK,FK
        int CaseId PK,FK
    }
    AuditLog {
        bigint AuditId PK
        int UserId FK "NULL"
        nvarchar(50) Action
        nvarchar(50) EntityType
        nvarchar(50) EntityId "NULL"
        nvarchar(MAX) Details "NULL"
        nvarchar(45) IpAddress "NULL"
        datetime2 CreatedAt
    }
    Atms {
        int AtmId PK
        int BranchId FK "NULL"
        nvarchar(100) Name
        nvarchar(100) City
        nvarchar(100) Area "NULL"
        decimal Latitude "(9,6) NULL"
        decimal Longitude "(9,6) NULL"
        bit Is24Hours
        bit IsActive
    }
    OpeningHours {
        int OpeningHoursId PK
        int BranchId FK "NULL"
        int AtmId FK "NULL"
        tinyint DayOfWeek
        time OpensAt "NULL"
        time ClosesAt "NULL"
        bit IsClosed
    }
    Branches {
        int BranchId PK "other module"
    }
    FraudCases {
        int CaseId PK "other module"
    }
    FraudModels {
        int ModelId PK "other module"
    }
    Staff {
        int StaffId PK "other module"
    }
    Users {
        int UserId PK "other module"
    }
    Branches |o--o{ Atms : "hosts"
    Users |o--o{ AuditLog : "performs"
    FraudModels ||--o{ ModelPerformance : "measured by"
    Branches |o--o{ OpeningHours : "opens"
    Atms |o--o{ OpeningHours : "opens"
    Reports ||--o{ ReportCases : "includes"
    FraudCases ||--o{ ReportCases : "included in"
    Staff ||--o{ Reports : "generates"
```

