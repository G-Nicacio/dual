using System.Security.Claims;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;

namespace Dualidade.Api;

public sealed class InviteCodec(IDataProtectionProvider protection) : IInviteCodec
{
    private readonly IDataProtector protector = protection.CreateProtector("Dualidade.InviteReceipt.v1");
    public string Protect(string code) => protector.Protect(code);
    public string Unprotect(string code) => protector.Unprotect(code);
}
public static class SessionIdentity
{
    public const string SessionClaim = "dualidade_session";
    public static UserIdentity User(ClaimsPrincipal principal) => new(Guid.Parse(principal.FindFirstValue(ClaimTypes.NameIdentifier)!),
        principal.FindFirstValue(ClaimTypes.Email)!, principal.FindFirstValue(ClaimTypes.Name)!);
    public static ClaimsPrincipal Principal(UserIdentity user, string session) => new(new ClaimsIdentity([
        new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), new Claim(ClaimTypes.Email, user.Email),
        new Claim(ClaimTypes.Name, user.DisplayName), new Claim(SessionClaim, session)], CookieAuthenticationDefaults.AuthenticationScheme));
}
public sealed class SessionEvents(AccountStore accounts) : CookieAuthenticationEvents
{
    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var token = context.Principal?.FindFirstValue(SessionIdentity.SessionClaim);
        var user = token is null ? null : await accounts.Session(token, context.HttpContext.RequestAborted);
        if (user is null)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync();
        }
        else context.ReplacePrincipal(SessionIdentity.Principal(user, token!));
    }
    public override Task RedirectToLogin(RedirectContext<CookieAuthenticationOptions> context)
    { context.Response.StatusCode = 401; return Task.CompletedTask; }
    public override Task RedirectToAccessDenied(RedirectContext<CookieAuthenticationOptions> context)
    { context.Response.StatusCode = 403; return Task.CompletedTask; }
}
