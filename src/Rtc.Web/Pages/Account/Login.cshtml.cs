using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Rtc.Web.Infrastructure;
using Rtc.Web.Infrastructure.Email;

namespace Rtc.Web.Pages.Account;

[EnableRateLimiting( RateLimitPolicy )]
public sealed partial class LoginModel( IOptionsMonitor<RtcOptions> options, SignInCodes codes, IEmailSender emailSender, ILogger<LoginModel> logger ) : PageModel
{
	public const string RateLimitPolicy = "login";

	[BindProperty]
	public string? Email { get; set; }

	[BindProperty]
	public string? Code { get; set; }

	[BindProperty( SupportsGet = true )]
	public string? ReturnUrl { get; set; }

	public bool CodeSent { get; private set; }

	public IActionResult OnGet() =>
		User.Identity?.IsAuthenticated == true ? LocalRedirect( Landing() ) : Page();

	public async Task<IActionResult> OnPostSendAsync( CancellationToken cancellationToken )
	{
		Email = Email?.Trim() ?? "";
		if ( Email.Length == 0 || !new EmailAddressAttribute().IsValid( Email ) )
		{
			ModelState.AddModelError( nameof( Email ), "Enter your email address." );
			return Page();
		}

		var staff = StaffPrincipal.Find( options.CurrentValue, Email );
		if ( staff is null )
		{
			LogNotOnStaffList( Email );
		}
		else if ( codes.Create( staff.Email ) is not { } code )
		{
			LogCodeLimitReached( staff.Email );
		}
		else
		{
			await emailSender.SendAsync(
				staff.Email,
				$"Your RTC sign-in code: {code}",
				$"Your sign-in code is {code}. It works for 10 minutes.\n\nIf you didn't ask for it, you can ignore this email.",
				cancellationToken );
		}

		CodeSent = true;
		return Page();
	}

	public async Task<IActionResult> OnPostVerifyAsync()
	{
		CodeSent = true;
		var check = Email is null || Code is null ? CodeCheck.Wrong : codes.Check( Email, Code );
		var staff = StaffPrincipal.Find( options.CurrentValue, Email );

		if ( check == CodeCheck.Wrong )
		{
			ModelState.AddModelError( nameof( Code ), "That code isn't right. Check the email and try again." );
			return Page();
		}

		if ( check == CodeCheck.Expired || staff is null )
		{
			CodeSent = false;
			ModelState.AddModelError( nameof( Email ), "That code has expired. Ask for a new one." );
			return Page();
		}

		await HttpContext.SignInAsync( StaffPrincipal.Create( staff ), new AuthenticationProperties { IsPersistent = true } );
		LogSignedIn( staff.Email );
		return LocalRedirect( Landing( staff.Role ) );
	}

	private string Landing( StaffRole? role = null )
	{
		if ( Url.IsLocalUrl( ReturnUrl ) )
		{
			return ReturnUrl;
		}
		return ( role ?? ( User.IsInRole( nameof( StaffRole.Admin ) ) ? StaffRole.Admin : StaffRole.Staff ) ) == StaffRole.Admin ? "~/admin" : "~/";
	}

	[LoggerMessage( Level = LogLevel.Debug, Message = "Sign-in code not sent: {email} isn't on the staff list" )]
	private partial void LogNotOnStaffList( string email );

	[LoggerMessage( Level = LogLevel.Debug, Message = "Sign-in code not sent: {email} has had its codes for this hour" )]
	private partial void LogCodeLimitReached( string email );

	[LoggerMessage( Level = LogLevel.Debug, Message = "Signed in {email}" )]
	private partial void LogSignedIn( string email );
}
