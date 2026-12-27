using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Models;

namespace NorthBank.Web.Data;

public class NorthBankDbContext(DbContextOptions<NorthBankDbContext> options) : DbContext(options)
{
    //DbSet properties represent the tables in the database. Each DbSet corresponds to a table, and each entity class corresponds to a row in that table.
    public DbSet<User> Users => Set<User>();
    public DbSet<LoginSession> LoginSessions => Set<LoginSession>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<Beneficiary> Beneficiaries => Set<Beneficiary>();
    public DbSet<FraudModel> FraudModels => Set<FraudModel>();
    public DbSet<FraudAssessment> FraudAssessments => Set<FraudAssessment>();
    public DbSet<AssessmentFactor> AssessmentFactors => Set<AssessmentFactor>();
    public DbSet<FraudAlert> FraudAlerts => Set<FraudAlert>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<CustomerConfirmation> CustomerConfirmations => Set<CustomerConfirmation>();
    public DbSet<FraudRule> FraudRules => Set<FraudRule>();
    public DbSet<SpendingCategory> SpendingCategories => Set<SpendingCategory>();
    public DbSet<Atm> Atms => Set<Atm>();
    public DbSet<Card> Cards => Set<Card>();
    public DbSet<TransferLimit> TransferLimits => Set<TransferLimit>();
    public DbSet<UserPhoto> UserPhotos => Set<UserPhoto>();
    public DbSet<SubscriptionPlan> SubscriptionPlans => Set<SubscriptionPlan>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<CaseNote> CaseNotes => Set<CaseNote>();
    public DbSet<CaseFile> CaseFiles => Set<CaseFile>();
    public DbSet<AiSummary> AiSummaries => Set<AiSummary>();
    public DbSet<ContactMessage> ContactMessages => Set<ContactMessage>();
    public DbSet<MoneyRequest> MoneyRequests => Set<MoneyRequest>();
    public DbSet<SavingsPot> SavingsPots => Set<SavingsPot>();



    //To connect to the database, we need to override the OnConfiguring method and provide the connection string.
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(NorthBankDbContext).Assembly);
    }
}
