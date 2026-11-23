using Microsoft.EntityFrameworkCore;
using NorthBank.Web.Data;
using Microsoft.AspNetCore.Identity;
using NorthBank.Web.Models;
using Microsoft.AspNetCore.Authentication.Cookies;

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
        options.AccessDeniedPath = "/account/login";   // wrong role -> sent here 
        options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
        options.SlidingExpiration = true;              // active users stay logged in
        options.Cookie.Name = "NorthBank.Auth";
        options.Cookie.HttpOnly = true;                // a bad script on the page can't steal the cookie.JavaScript can't read the cookie
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always; // only sent over HTTPS not over HTTP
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
}// box closes, connection closes

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

//The order matters:
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
