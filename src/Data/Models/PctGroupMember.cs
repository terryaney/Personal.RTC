namespace Rtc.Web.Data;

public class PctGroupMember
{
	public int Id { get; set; }
	public int PctGroupId { get; set; }
	public PctGroup PctGroup { get; set; } = null!;
	public int MemberId { get; set; }
	public Member Member { get; set; } = null!;
}
