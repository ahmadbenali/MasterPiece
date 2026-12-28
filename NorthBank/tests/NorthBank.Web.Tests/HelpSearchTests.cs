using NorthBank.Web.Services;

namespace NorthBank.Web.Tests;

// real questions, as people type them. The right article must be one of the three that the AI gets.
public class HelpSearchTests
{
    [Theory]
    [InlineData("how do i send money to my friend", "Send money")]
    [InlineData("is there a fee for transfers?", "Send money")]
    [InlineData("add someone to favorites", "Favorites and Quick send")]
    [InlineData("how much can i still send today", "Transfer limits")]
    [InlineData("i want to raise my daily limit", "Transfer limits")]
    [InlineData("why is my transfer on hold??", "Transfers on hold")]
    [InlineData("my money is stuck", "Transfers on hold")]
    [InlineData("my transfer is pending since yesterday", "Transfers on hold")]
    [InlineData("someone stole money from my account", "\"Was this you?\" and transfers you did not make")]
    [InlineData("I sent money to the wrong person", "Cancel or correct a transfer")]
    [InlineData("can i undo a payment", "Cancel or correct a transfer")]
    [InlineData("it says this form has expired", "A transfer was refused")]
    [InlineData("i forgot my pin", "Your transfer PIN")]
    [InlineData("chnage pasword", "Password and login problems")]
    [InlineData("there is a phone i dont know logged in", "Devices and recent logins")]
    [InlineData("i lost my card", "Freeze or unfreeze your card")]
    [InlineData("can i shop online with my card", "Card settings and card payments")]
    [InlineData("what is my account number", "Your account, balance and account number")]
    [InlineData("can i open a second account", "Your account, balance and account number")]
    [InlineData("how to put cash in my account", "Deposit or withdraw cash")]
    [InlineData("nearest branch open now", "Find an ATM or a branch")]
    [InlineData("download my statement", "Transaction history")]
    [InlineData("where does my money go every month", "Spending insights and categories")]
    [InlineData("stop paying for the gym", "Subscriptions")]
    [InlineData("change my phone number", "Your profile")]
    [InlineData("do you send sms", "Notifications")]
    [InlineData("ask my friend to pay me back", "Request money")]
    [InlineData("somebody asked me for money", "Request money")]
    [InlineData("save money for a new laptop", "Savings pots")]
    [InlineData("how do i take money out of my pot", "Savings pots")]
    [InlineData("hello", "What Help can do")]
    [InlineData("ليش حوالتي معلقة", "Transfers on hold")]
    [InlineData("كيف أحوّل فلوس لصديقي", "Send money")]
    [InlineData("نسيت الرمز السري", "Your transfer PIN")]
    [InlineData("ضاعت البطاقة", "Freeze or unfreeze your card")]
    public void Customer_question_finds_the_article(string question, string title) => Finds("Customer", question, title);

    // The small model reads spoken Arabic badly, so here our own search must put the right article first.
    [Theory]
    [InlineData("ليش حوالتي معلقة؟", "Transfers on hold")]
    [InlineData("حوالتي موقوفة من مبارح", "Transfers on hold")]
    [InlineData("كم بقدر أحوّل اليوم؟", "Transfer limits")]
    [InlineData("بدي أزيد الحد اليومي", "Transfer limits")]
    [InlineData("بعثت مصاري لشخص غلط", "Cancel or correct a transfer")]
    [InlineData("ليش انرفضت الحوالة", "A transfer was refused")]
    [InlineData("كيف أبعت فلوس", "Send money")]
    [InlineData("نسيت كلمة السر", "Password and login problems")]
    [InlineData("بدي أغير رمز التحويل", "Your transfer PIN")]
    [InlineData("ضيعت الكرت", "Freeze or unfreeze your card")]
    [InlineData("شو رقم حسابي", "Your account, balance and account number")]
    [InlineData("وين أقرب صراف", "Find an ATM or a branch")]
    [InlineData("في حوالة مش أنا عملتها", "\"Was this you?\" and transfers you did not make")]
    [InlineData("بدي ألغي اشتراك نتفلكس", "Subscriptions")]
    [InlineData("كيف أعمل حصالة", "Savings pots")]
    public void Arabic_question_finds_the_article_first(string question, string title) =>
        Assert.Equal(title, HelpLibrary.Search("Customer", question)[0].Article.Title);

    [Theory]
    [InlineData("how do i approve a held transfer", "Approve or reject a held transfer")]
    [InlineData("can i undo a decision", "Approve or reject a held transfer")]
    [InlineData("what does popular new recipient mean", "Risk score and risk factors")]
    [InlineData("the ai models do not agree", "AI opinions")]
    [InlineData("upload a screenshot as evidence", "Investigate a transfer, notes and evidence")]
    [InlineData("give my case to a colleague", "Take and release cases")]
    [InlineData("customer said it was not him", "Customer confirmations")]
    [InlineData("somebody signed up, how do i let them in", "Approve new customers")]
    [InlineData("see the details of one customer", "See everything about one customer")]
    [InlineData("block a customer", "Suspend a customer or an account")]
    [InlineData("i recorded the wrong cash amount", "Cash desk")]
    [InlineData("difference between flagged and held", "Overview, live stream and flagged transfers")]
    [InlineData("export to excel", "Reports and audit")]
    [InlineData("change my email", "Your staff details, email and password")]
    [InlineData("answer a visitor who used the contact form", "Messages from the contact form")]
    public void Staff_question_finds_the_article(string question, string title)
    {
        Finds("Admin", question, title);
        Finds("Manager", question, title);
    }

    [Theory]
    [InlineData("too many false alarms, what should i change", "Change the fraud rules")]
    [InlineData("add a new employee", "Manage agents")]
    [InlineData("an agent left the bank", "Manage agents")]
    [InlineData("who suspended this customer", "Audit log")]
    [InlineData("what did my agent do yesterday", "Audit log")]
    public void Manager_question_finds_the_article(string question, string title) => Finds("Manager", question, title);

    private static void Finds(string role, string question, string title) =>
        Assert.Contains(title, HelpLibrary.Search(role, question).Select(m => m.Article.Title));

    [Fact]
    public void A_role_never_finds_the_articles_of_another_role()
    {
        // ask with the exact words of every article: the strongest search there is
        foreach (var article in HelpLibrary.All)
        {
            var text = $"{article.Title} {article.Keywords} {article.Body}";
            Assert.All(HelpLibrary.Search("Customer", text, 100), m => Assert.Contains(m.Article.Audience, new[] { "all", "customer" }));
            Assert.All(HelpLibrary.Search("Admin", text, 100), m => Assert.Contains(m.Article.Audience, new[] { "all", "staff" }));
            Assert.All(HelpLibrary.Search("Manager", text, 100), m => Assert.NotEqual("customer", m.Article.Audience));
            Assert.All(HelpLibrary.Search("", text, 100), m => Assert.Equal("all", m.Article.Audience));
        }
    }

    [Fact]
    public void Customer_articles_do_not_explain_the_fraud_rules()
    {
        foreach (var article in HelpLibrary.For("Customer"))
            foreach (var secret in new[] { "score", "hold score", "large amount", "new recipient", "risk factor", "10 minutes", "AI model" })
                Assert.DoesNotContain(secret, article.Body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Every_article_is_complete_and_its_page_exists()
    {
        Assert.True(HelpLibrary.All.Count >= 34);
        var pages = typeof(HelpLibrary).Assembly.GetTypes().Where(t => t.Name.EndsWith("Controller"))
            .SelectMany(t => t.GetMethods().Where(m => m.DeclaringType == t).Select(m => $"/{t.Name[..^10]}/{m.Name}".ToLowerInvariant())).ToHashSet();
        foreach (var a in HelpLibrary.All)
        {
            Assert.Contains(a.Audience, new[] { "all", "customer", "staff", "manager" });
            Assert.True(a.Body.Split(' ').Length is > 30 and < 220, a.Title);
            // every button and number in the Arabic text is in the English text too
            if (a.Audience is "all" or "customer")
            {
                Assert.False(string.IsNullOrWhiteSpace(a.Arabic), a.Title);
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(a.Arabic!, @"[A-Za-z]{3,}|\d+"))
                    Assert.Contains(m.Value, a.Title + a.Body);
            }
            if (a.Url is null) continue;
            Assert.False(string.IsNullOrEmpty(a.Label), a.Title);
            var page = a.Url.Split('#')[0];
            Assert.Contains(page.Count(c => c == '/') == 1 ? page + "/index" : page, pages);
        }
    }

    [Fact]
    public void Suggestions_start_with_the_open_page()
    {
        Assert.Equal("Why is my transfer on hold?", HelpLibrary.Suggestions("Customer", "/customer/fraudconfirmation")[0]);
        Assert.Equal("What happens if I lower the hold score?", HelpLibrary.Suggestions("Manager", "/admin/rules")[0]);
        Assert.DoesNotContain("What happens if I lower the hold score?", HelpLibrary.Suggestions("Admin", "/admin/rules", 100));
        Assert.Equal(4, HelpLibrary.Suggestions("Admin", null).Count);
    }

    [Theory]
    [InlineData("why did NB0000000401 get nothing", "why did [number] get nothing")]
    [InlineData("send to GB29NWBK60161331926819", "send to [number]")]
    [InlineData("send to GB29 6016 1331 9268", "send to GB[number]")]
    [InlineData("call me +962 79 123 4567 or a@b.com", "call me [number] or [email]")]
    [InlineData("my pin is 1234", "my pin is [number]")]
    [InlineData("can I send $2,500 or 3000 today", "can I send $2,500 or 3000 today")]
    [InlineData("change 4 digits after 15 minutes", "change 4 digits after 15 minutes")]
    public void Private_numbers_are_hidden(string typed, string sent) => Assert.Equal(sent, HelpPrompt.Hide(typed));
}
