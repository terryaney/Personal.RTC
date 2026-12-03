using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin.Members;

public static class MemberSearch
{
	public static IQueryable<Member> Matching( IQueryable<Member> members, string? query )
	{
		foreach ( var word in ( query ?? "" ).Split( ' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries ) )
		{
			var like = $"%{word.Replace( "\\", "\\\\" ).Replace( "%", "\\%" ).Replace( "_", "\\_" )}%";
			members = members.Where( m => EF.Functions.Like( m.FirstName + " " + m.LastName + " " + ( m.Email ?? "" ) + " " + ( m.Phone ?? "" ), like, "\\" ) );
		}

		return members;
	}
}
