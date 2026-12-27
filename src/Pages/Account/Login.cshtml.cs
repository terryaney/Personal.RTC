using System.ComponentModel.DataAnnotations;
using System.Net;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Rtc.Web.Pages.Account;

[EnableRateLimiting( RateLimitPolicy )]
public sealed partial class LoginModel( IOptionsMonitor<RtcOptions> options, RtcDbContext db, SignInCodes codes, IEmailSender emailSender, ILogger<LoginModel> logger ) : PageModel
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
		var member = staff is null && options.CurrentValue.MemberSignIn ? await MemberPrincipal.FindAsync( db, Email, cancellationToken ) : null;
		var address = staff?.Email ?? member?.Email?.Trim();
		var firstName = member?.FirstName ?? staff?.Name.Split( ' ', StringSplitOptions.RemoveEmptyEntries ).FirstOrDefault();

		if ( address is null )
		{
			LogNotRegistered( Email );
		}
		else if ( codes.Create( address ) is not { } code )
		{
			LogCodeLimitReached( address );
		}
		else
		{
			var subject = $"Your RTC sign-in code: {code}";
			var greeting = string.IsNullOrWhiteSpace( firstName ) ? "Hi," : $"Hi {firstName},";
			var p = EmailLetter.Paragraph;

			await emailSender.SendAsync(
				address,
				subject,
				$"{greeting}\n\nYour sign-in code is {code}. It works for 10 minutes.\n\nIf you didn't ask for it, you can ignore this email.\n\nSee you on court,\nThe RTC Front Desk Staff",
				cancellationToken,
				html: EmailLetter.Html(
					subject,
					$"""
					<p style="{p}">{WebUtility.HtmlEncode( greeting )}</p>
					<p style="{p}">Here is your sign-in code. It works for 10 minutes.</p>
					<p style="{p}padding:16px 0;border-top:1px solid #d2d8de;border-bottom:1px solid #d2d8de;font-size:32px;line-height:1.2;font-weight:bold;letter-spacing:6px;">{code}</p>
					<p style="{p}">If you didn't ask for it, you can ignore this email.</p>
					<p style="{p}">See you on court,<br>The RTC Front Desk Staff</p>
					"""
				),
				toName: staff?.Name ?? ( member is null ? null : $"{member.FirstName} {member.LastName}" )
			);
		}

		CodeSent = true;

		return Page();
	}

	public async Task<IActionResult> OnPostVerifyAsync()
	{
		CodeSent = true;
		var check = Email is null || Code is null ? CodeCheck.Wrong : codes.Check( Email, Code );
		var staff = StaffPrincipal.Find( options.CurrentValue, Email );
		var member = staff is null && options.CurrentValue.MemberSignIn ? await MemberPrincipal.FindAsync( db, Email ) : null;

		if ( check == CodeCheck.Wrong )
		{
			ModelState.AddModelError( nameof( Code ), "That code isn't right. Check the email and try again." );
			return Page();
		}

		if ( check == CodeCheck.Expired || staff is null && member is null )
		{
			CodeSent = false;
			ModelState.AddModelError( nameof( Email ), "That code has expired. Ask for a new one." );
			return Page();
		}

		var principal = staff is not null ? StaffPrincipal.Create( staff ) : MemberPrincipal.Create( member! );
		await HttpContext.SignInAsync( principal, new AuthenticationProperties { IsPersistent = true } );
		LogSignedIn( staff?.Email ?? member!.Email! );

		return LocalRedirect( Landing( staff ) );
	}

	private string Landing( StaffMember? staff = null )
	{
		if ( Url.IsLocalUrl( ReturnUrl ) ) return ReturnUrl;

		return ( staff?.EditsContent() ?? User.EditsContent() ) ? "~/admin" : "~/";
	}

	[LoggerMessage( Level = LogLevel.Debug, Message = "Sign-in code not sent: {email} isn't on the staff list or a member's email" )]
	private partial void LogNotRegistered( string email );

	[LoggerMessage( Level = LogLevel.Debug, Message = "Sign-in code not sent: {email} has had its codes for this hour" )]
	private partial void LogCodeLimitReached( string email );

	[LoggerMessage( Level = LogLevel.Debug, Message = "Signed in {email}" )]
	private partial void LogSignedIn( string email );
}
