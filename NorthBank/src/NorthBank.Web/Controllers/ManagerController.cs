using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NorthBank.Web.DTOs;
using NorthBank.Web.Services;
using System.Security.Claims;

namespace NorthBank.Web.Controllers;

[Authorize(Roles = "Manager")]
public class ManagerController(IAgentService agents, IAuditService audit, IAtmService atms, ICompanyService companies) : Controller
{
    // who changes something comes from the cookie, never from the form
    private int ManagerId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public async Task<IActionResult> Index() => View(await agents.GetAsync());

    // [FromQuery]: "action" is also the name of a route value, and the route would win
    public async Task<IActionResult> Audit([FromQuery] AuditFilterDto filter) => View(await audit.GetAsync(filter));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddAgent(AddAgentDto dto) =>
        Done(ModelState.IsValid ? await agents.AddAsync(dto, ManagerId) : FirstError(),
            $"{dto.FullName} was added. Give them the email and first password, and ask them to change it in My settings.");

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditAgent(int agentId, AgentFormDto dto) =>
        Done(ModelState.IsValid ? await agents.EditAsync(agentId, dto, ManagerId) : FirstError(), "Agent details saved.");

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetAgentActive(int agentId, bool active) =>
        Done(await agents.SetActiveAsync(agentId, active, ManagerId),
            active ? "Agent reactivated." : "Agent suspended. They cannot log in, and their open cases are free again.");

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAgent(int agentId) =>
        Done(await agents.DeleteAsync(agentId, ManagerId), "Agent deleted. Their past decisions stay in the reports.");

    public async Task<IActionResult> Atms() => View(await atms.GetForManagerAsync());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveAtm(AtmFormDto dto) =>
        Done(ModelState.IsValid ? await atms.SaveAsync(dto, ManagerId) : FirstError(), $"{dto.Name} saved. Customers see it now.", nameof(Atms));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAtm(int atmId) =>
        Done(await atms.DeleteAsync(atmId, ManagerId), "Location deleted.", nameof(Atms));

    public async Task<IActionResult> Companies() => View(await companies.GetAsync());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveCompany(CompanyFormDto dto) =>
        Done(ModelState.IsValid ? await companies.SaveAsync(dto, ManagerId) : FirstError(), $"{dto.Name} saved.", nameof(Companies));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetCompanyStopped(int planId, bool stopped) =>
        Done(await companies.SetStoppedAsync(planId, stopped, ManagerId),
            stopped ? "Stopped. Nobody new can subscribe; current subscribers keep it." : "Customers can subscribe again.", nameof(Companies));

    private string FirstError() => ModelState.Values.SelectMany(v => v.Errors).First().ErrorMessage;

    private RedirectToActionResult Done(string? error, string success, string page = nameof(Index))
    {
        TempData["Message"] = error ?? success;
        return RedirectToAction(page);
    }
}
