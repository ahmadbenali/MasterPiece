using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using Microsoft.AspNetCore.Identity;
using NorthBank.Web.Models;
using Microsoft.AspNetCore.Authentication.Cookies;
using NorthBank.Web;
using NorthBank.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using NorthBank.Web.Controllers;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddRouting(options => options.LowercaseUrls = true);
builder.Services.AddDbContext<NorthBankDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("NorthBank")));



//"this app logs users in with cookies".
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/account/login";          // not logged in -> sent here
        options.AccessDeniedPath = "/account/accessdenied";   // wrong role -> sent here 
        options.ExpireTimeSpan = TimeSpan.FromMinutes(SecurityService.CookieMinutes);
        options.SlidingExpiration = true;              // active users stay logged in
        options.Cookie.Name = "NorthBank.Auth";
        options.Cookie.HttpOnly = true;                // a bad script on the page can't steal the cookie.JavaScript can't read the cookie
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always; // only sent over HTTPS not over HTTP

        // an open page checks for new logins and messages by itself; without this it would stay logged in forever
        static bool AsksByItself(HttpRequest request) => request.Path.StartsWithSegments(CustomerController.OtherLoginPath)
            || request.Path.StartsWithSegments(NotificationController.UnreadPath);
        options.Events.OnCheckSlidingExpiration = context =>
        {
            if (AsksByItself(context.Request)) context.ShouldRenew = false;
            return Task.CompletedTask;
        };

        // the cookie stays valid after a suspend or a log-out from another device, so ask the database on every page that needs a login (not for css or images)
        options.Events.OnValidatePrincipal = async context =>
        {
            if (context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<IAuthorizeData>() is null) return;

            var userId = int.Parse(context.Principal!.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var auth = context.HttpContext.RequestServices.GetRequiredService<IAuthService>();
            if (await auth.IsActiveAsync(userId, context.Principal!.SessionId(), isActivity: !AsksByItself(context.Request))) return;

            context.RejectPrincipal();   // this request counts as not logged in
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);   // delete the cookie
        };
    });
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IPasswordHasher<Customer>, PasswordHasher<Customer>>();   // for the PIN
builder.Services.AddScoped<IPinService, PinService>();
builder.Services.AddScoped<ISecurityService, SecurityService>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<ICardService, CardService>();
builder.Services.AddScoped<IAtmService, AtmService>();
builder.Services.AddScoped<ITransferService, TransferService>();
builder.Services.AddScoped<IMoneyRequestService, MoneyRequestService>();
builder.Services.AddScoped<IPotService, PotService>();
builder.Services.AddScoped<ISpendingService, SpendingService>();
builder.Services.AddScoped<ISubscriptionService, SubscriptionService>();
builder.Services.AddScoped<ICompanyService, CompanyService>();
builder.Services.AddHostedService<SubscriptionWorker>();
builder.Services.AddScoped<IFraudReviewService, FraudReviewService>();
builder.Services.AddScoped<ICustomerAdminService, CustomerAdminService>();
builder.Services.AddScoped<ICustomerOverviewService, CustomerOverviewService>();
builder.Services.AddScoped<IConfirmationService, ConfirmationService>();
builder.Services.AddScoped<ICaseService, CaseService>();
builder.Services.AddScoped<ICashDeskService, CashDeskService>();
builder.Services.AddScoped<IContactService, ContactService>();
builder.Services.AddScoped<IAgentService, AgentService>();
builder.Services.AddScoped<IAuditService, AuditService>();
builder.Services.AddScoped<IFraudRuleService, FraudRuleService>();
// the three LLM opinions (Llm:ApiKey comes from dotnet user-secrets; without it the worker stays off)
builder.Services.Configure<LlmOptions>(builder.Configuration.GetSection(LlmOptions.Section));
builder.Services.AddSingleton<LlmTryCounter>();
builder.Services.AddHttpClient<IFraudLlmClient, GroqLlmClient>();
builder.Services.AddScoped<ILlmAssessmentService, LlmAssessmentService>();
builder.Services.AddHostedService<LlmAssessmentWorker>();

// the Help panel: answers questions from the articles in the Help folder
builder.Services.AddHttpClient<IHelpLlmClient, GroqLlmClient>();
builder.Services.AddScoped<IHelpService, HelpService>();
builder.Services.AddMemoryCache();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(HelpController.RateLimit, http => RateLimitPartition.GetFixedWindowLimiter(
        http.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "",   // each person has their own count
        _ => new FixedWindowRateLimiterOptions { PermitLimit = HelpController.QuestionsPerMinute, Window = TimeSpan.FromMinutes(1) }));
    // a visitor has no user id, so count per IP address. Behind a proxy or Docker, visitors can share one address and one count.
    options.AddPolicy(HomeController.ContactLimit, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 3, Window = TimeSpan.FromMinutes(10) }));
});
var app = builder.Build();

//Code at the start of Program.cs runs once, when the app starts. There is no request yet,
//so there is no box and nobody hands you the DbContext. You have to do the three steps yourself:

// Development only: create test users if the Users table is empty
if (app.Environment.IsDevelopment())
{
    //open a box yourself 
    using var scope = app.Services.CreateScope();
    // take the DbContext from the shelf
    var db = scope.ServiceProvider.GetRequiredService<NorthBankDbContext>();
    
    //A new PC has an empty database. This line creates the tables. It runs only in Development,
    //including when you run the app without Docker, so new migrations apply by themselves.
    db.Database.Migrate();   // create or update the tables before seeding

    if (!db.Users.Any())
    {
        var hasher = new PasswordHasher<User>();
        var testUsers = new[]
        {
            ("customer@northbank.test", "Test Customer", "Customer"),
            ("admin@northbank.test",    "Test Admin",    "Admin"),
            ("manager@northbank.test",  "Test Manager",  "Manager"),
        };

        foreach (var (email, name, role) in testUsers)
        {
            var user = new User { Email = email, FullName = name, Role = role, CreatedAt = DateTime.UtcNow };
            user.PasswordHash = hasher.HashPassword(user, "Test@12345");
            db.Users.Add(user);
        }

        db.SaveChanges();
    }

    // demo companies for the Subscriptions page. Each is a customer with an account, so it can receive money;
    // the password is random, so nobody can log in as a company.
    var companies = new[]
    {
        ("streaming@northbank.test", "Streaming Plus", 14.99m),
        ("cloud@northbank.test",     "Cloud Storage",  9.99m),
        ("fitness@northbank.test",   "Fitness Studio", 45.00m),
    };
    foreach (var (email, name, _) in companies)
    {
        if (db.Users.Any(u => u.Email == email)) continue;
        var company = new User { Email = email, FullName = name, Role = "Customer", CreatedAt = DateTime.UtcNow };
        company.PasswordHash = new PasswordHasher<User>().HashPassword(company, Guid.NewGuid().ToString());
        db.Users.Add(company);
        db.SaveChanges();
    }

    // customers who have no account yet get one
    using var transaction = db.Database.BeginTransaction();
    foreach (var user in db.Users.Where(u => u.Role == "Customer").ToList())
    {
        if (!db.Customers.Any(c => c.CustomerId == user.UserId))
        {
            db.Customers.Add(new Customer { CustomerId = user.UserId, CustomerNumber = $"NB-{user.UserId:D4}" });
            db.SaveChanges();
        }

        if (db.Accounts.Any(a => a.CustomerId == user.UserId)) continue;

        var account = Account.Open(user.UserId, companies.Any(c => c.Item1 == user.Email) ? "Company" : "Checking", user.Email == "customer@northbank.test" ? 8250 : 0);
        db.Accounts.Add(account);
        db.SaveChanges();   // SQL fills AccountId

        // money never appears without a transaction that explains it
        if (account.Balance > 0)
        {
            db.Transactions.Add(new Transaction
            {
                TransactionRef = $"OPEN-{account.AccountId}",
                AccountId = account.AccountId,
                Direction = "Credit",
                TransactionType = "Deposit",
                Amount = account.Balance,
                Description = "Opening deposit",
                CreatedAt = DateTime.UtcNow,
                CompletedAt = DateTime.UtcNow,
            });
            db.SaveChanges();
        }
    }
    transaction.Commit();

    // accounts opened before cards existed get one; a company has nobody to use a card
    foreach (var accountId in db.Accounts.Where(a => a.AccountType != "Company" && !db.Cards.Any(c => c.AccountId == a.AccountId)).Select(a => a.AccountId).ToList())
        db.Cards.Add(Card.Issue(accountId));
    db.SaveChanges();

    foreach (var (email, name, amount) in companies)
    {
        var number = db.Accounts.Where(a => db.Users.Any(u => u.UserId == a.CustomerId && u.Email == email)).Select(a => a.AccountNumber).Single();
        if (db.SubscriptionPlans.Any(p => p.AccountNumber == number)) continue;   // by account: a manager can change the name
        db.SubscriptionPlans.Add(new SubscriptionPlan { Name = name, Amount = amount, AccountNumber = number });
    }
    db.SaveChanges();
}// box closes, connection closes

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRequestLocalization("en-US");   // $1,250.00 on every PC
app.UseRouting();

//The order matters:
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();   // after the login check: it counts per person

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
